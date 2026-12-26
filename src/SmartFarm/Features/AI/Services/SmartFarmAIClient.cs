using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace SmartFarm.Features.AI.Services
{
    public class SmartFarmAIClient
    {
        private static readonly HttpClient client = new HttpClient
        {
            Timeout = TimeSpan.FromMinutes(12)
        };

        // Địa chỉ backend: đặt biến môi trường SMARTFARM_AI_URL để đổi.
        // Mặc định dùng profile HTTP của SmartFarm.API (launchSettings: localhost:5201).
        private readonly string baseUrl =
            (Environment.GetEnvironmentVariable("SMARTFARM_AI_URL")
                ?? "http://localhost:5201").TrimEnd('/');
        private static readonly object ApiStartLock = new();
        private static Process? _apiProcess;

        private bool ShouldAutoStartApi =>
            string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("SMARTFARM_AI_URL"))
            && baseUrl.Equals("http://localhost:5201", StringComparison.OrdinalIgnoreCase);

        private async Task EnsureApiAvailableAsync(CancellationToken cancellationToken)
        {
            if (!ShouldAutoStartApi || await CanConnectAsync(cancellationToken))
                return;

            string? projectPath = FindApiProject();
            if (projectPath == null)
                throw new InvalidOperationException(
                    "Không tìm thấy SmartFarm.API.csproj. Hãy mở dự án bằng Visual Studio hoặc đặt SMARTFARM_AI_URL tới API đang chạy.");

            lock (ApiStartLock)
            {
                if (_apiProcess is { HasExited: false })
                    return;

                var startInfo = new ProcessStartInfo
                {
                    FileName = "dotnet",
                    Arguments = $"run --project \"{projectPath}\" --no-launch-profile",
                    WorkingDirectory = Path.GetDirectoryName(projectPath) ?? Environment.CurrentDirectory,
                    UseShellExecute = false,
                    CreateNoWindow = true
                };
                startInfo.Environment["ASPNETCORE_ENVIRONMENT"] = "Development";
                startInfo.Environment["ASPNETCORE_URLS"] = "http://localhost:5201";

                _apiProcess = Process.Start(startInfo)
                    ?? throw new InvalidOperationException("Không thể khởi động SmartFarm.API.");
            }

            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeout.CancelAfter(TimeSpan.FromSeconds(45));

            while (!timeout.IsCancellationRequested)
            {
                if (await CanConnectAsync(timeout.Token))
                    return;

                if (_apiProcess?.HasExited == true)
                {
                    throw new InvalidOperationException(
                        $"SmartFarm.API đã thoát khi khởi động (exit code {_apiProcess.ExitCode}).");
                }

                try
                {
                    await Task.Delay(500, timeout.Token);
                }
                catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
                {
                    break;
                }
            }

            throw new TimeoutException("SmartFarm.API không khởi động được tại http://localhost:5201.");
        }

        private static async Task<bool> CanConnectAsync(CancellationToken cancellationToken)
        {
            try
            {
                using var tcp = new TcpClient();
                await tcp.ConnectAsync("localhost", 5201, cancellationToken);
                return true;
            }
            catch
            {
                return false;
            }
        }

        private static string? FindApiProject()
        {
            var candidates = new[]
            {
                Environment.CurrentDirectory,
                AppContext.BaseDirectory
            };

            foreach (string start in candidates.Where(p => !string.IsNullOrWhiteSpace(p)))
            {
                var directory = new DirectoryInfo(start);
                for (int i = 0; i < 12 && directory != null; i++, directory = directory.Parent)
                {
                    string path = Path.Combine(directory.FullName, "SmartFarm.API", "SmartFarm.API.csproj");
                    if (File.Exists(path))
                        return path;

                    string direct = Path.Combine(directory.FullName, "SmartFarm.API.csproj");
                    if (File.Exists(direct))
                        return direct;
                }
            }

            return null;
        }

        /// <summary>Một lượt hội thoại gửi kèm. Role: "user" hoặc "assistant".</summary>
        public sealed record ChatTurn(string Role, string Content);

        public Task<string> ChatAsync(
            string question,
            CancellationToken cancellationToken = default) =>
            ChatAsync(question, null, null, cancellationToken);

        public async Task<string> ChatAsync(
            string question,
            IEnumerable<ChatTurn>? history,
            string? farmContext,
            CancellationToken cancellationToken = default)
        {
            var data = new
            {
                question,
                messages = (history ?? Enumerable.Empty<ChatTurn>())
                    .Select(h => new { role = h.Role, content = h.Content })
                    .ToArray(),
                context = farmContext
            };

            using var content = new StringContent(
                JsonSerializer.Serialize(data),
                Encoding.UTF8,
                "application/json");

            HttpResponseMessage response;
            try
            {
                await EnsureApiAvailableAsync(cancellationToken);
                response = await client.PostAsync(
                    $"{baseUrl}/api/ai/chat",
                    content,
                    cancellationToken);
            }
            catch (HttpRequestException) when (ShouldAutoStartApi)
            {
                await EnsureApiAvailableAsync(cancellationToken);
                response = await client.PostAsync(
                    $"{baseUrl}/api/ai/chat",
                    content,
                    cancellationToken);
            }
            using (response)
            {
                response.EnsureSuccessStatusCode();

                string json = await response.Content
                    .ReadAsStringAsync(cancellationToken);

                using var doc = JsonDocument.Parse(json);

                return doc.RootElement
                    .GetProperty("answer")
                    .GetString() ?? "";
            }
        }

        public async Task<string> AnalyzeImageAsync(string imagePath)
        {
            using var form = new MultipartFormDataContent();
            using var stream = File.OpenRead(imagePath);
            using var imageContent = new StreamContent(stream);

            string ext = Path.GetExtension(imagePath).ToLowerInvariant();

            imageContent.Headers.ContentType =
                new System.Net.Http.Headers.MediaTypeHeaderValue(
                    ext == ".png" ? "image/png" : "image/jpeg");

            form.Add(imageContent, "image", Path.GetFileName(imagePath));

            HttpResponseMessage response;
            try
            {
                await EnsureApiAvailableAsync(CancellationToken.None);
                response = await client.PostAsync(
                    $"{baseUrl}/api/ai/analyze-image", form);
            }
            catch (HttpRequestException) when (ShouldAutoStartApi)
            {
                await EnsureApiAvailableAsync(CancellationToken.None);
                response = await client.PostAsync(
                    $"{baseUrl}/api/ai/analyze-image", form);
            }
            using (response)
            {
                response.EnsureSuccessStatusCode();

                string json = await response.Content.ReadAsStringAsync();

                using var doc = JsonDocument.Parse(json);

                return doc.RootElement.GetProperty("answer").GetString() ?? "";
            }
        }
    }
}
