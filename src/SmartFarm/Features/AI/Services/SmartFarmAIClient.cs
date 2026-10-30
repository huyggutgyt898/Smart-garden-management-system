
using System;
using System.IO;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;
using System.Threading;
namespace SmartFarm.Features.AI.Services
{
    public class SmartFarmAIClient
    {
        private static readonly HttpClient client = new HttpClient
        {
            Timeout = TimeSpan.FromMinutes(4)
        };

        // Thay bằng địa chỉ HTTPS thực tế của backend
        private readonly string baseUrl = "https://localhost:7023";


        public async Task<string> ChatAsync(
            string question,
            CancellationToken cancellationToken = default)
        {
            var data = new { question };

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
