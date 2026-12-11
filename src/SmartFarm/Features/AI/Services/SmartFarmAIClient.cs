using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.Http;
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

        // Địa chỉ backend: đặt biến môi trường SMARTFARM_AI_URL để đổi, mặc định https://localhost:7023
        private readonly string baseUrl =
            (Environment.GetEnvironmentVariable("SMARTFARM_AI_URL")
                ?? "https://localhost:7023").TrimEnd('/');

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

            using var response = await client.PostAsync(
                $"{baseUrl}/api/ai/chat",
                content,
                cancellationToken);

            response.EnsureSuccessStatusCode();

            string json = await response.Content
                .ReadAsStringAsync(cancellationToken);

            using var doc = JsonDocument.Parse(json);

            return doc.RootElement
                .GetProperty("answer")
                .GetString() ?? "";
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

            using var response = await client.PostAsync(
                $"{baseUrl}/api/ai/analyze-image", form);

            response.EnsureSuccessStatusCode();

            string json = await response.Content.ReadAsStringAsync();

            using var doc = JsonDocument.Parse(json);

            return doc.RootElement.GetProperty("answer").GetString() ?? "";
        }
    }
}
