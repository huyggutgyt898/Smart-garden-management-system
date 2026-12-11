using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using SmartFarm.API.Models;

namespace SmartFarm.API.Services;

public class GrokService
{
    private const int MaxHistoryMessages = 20;
    private const int MaxContextChars = 16000;
    private const int MaxMessageChars = 4000;

    private readonly HttpClient _http;
    private readonly IConfiguration _config;

    public GrokService(HttpClient http, IConfiguration config)
    {
        _http = http;
        _config = config;
        _http.Timeout = TimeSpan.FromMinutes(10);
    }

    private const string ChatSystemPrompt =
        "Bạn là trợ lý AI chuyên về nông nghiệp của hệ thống SmartFarm. " +
        "Nhiệm vụ của bạn là tư vấn chăm sóc cây trồng, phòng trừ sâu bệnh, tưới nước, bón phân, " +
        "nhiệt độ, độ ẩm và quản lý nhà kính. " +
        "Luôn trả lời bằng tiếng Việt, rõ ràng, dễ hiểu, ưu tiên hướng dẫn thực tế. " +
        "Nếu thiếu thông tin, hãy hỏi thêm người dùng. " +
        "Chỉ dùng số liệu trong phần DỮ LIỆU NHÀ KÍNH (nếu có); không tự bịa dữ liệu cảm biến hoặc tình trạng nhà kính. " +
        "Nếu dữ liệu không có thông tin được hỏi, hãy nói rõ là hệ thống chưa có dữ liệu đó.";

    private const string ImageSystemPrompt =
        "Bạn là trợ lý nông nghiệp SmartFarm. Hãy phân tích hình ảnh cây trồng bằng tiếng Việt. " +
        "Mô tả tình trạng lá, thân và dấu hiệu bất thường. Nêu nguyên nhân có thể xảy ra, " +
        "đề xuất cách chăm sóc và phòng ngừa. Không khẳng định bệnh cây khi thiếu dữ liệu.";

    /// <summary>Hỏi đáp có lịch sử hội thoại và ngữ cảnh nhà kính (do ứng dụng gửi lên, đã lọc theo quyền).</summary>
    public Task<string> ChatAsync(
        string question,
        IReadOnlyList<ChatMessage>? history,
        string? farmContext)
    {
        var messages = new List<object>();

        string system = ChatSystemPrompt;
        if (!string.IsNullOrWhiteSpace(farmContext))
        {
            string ctx = farmContext.Trim();
            if (ctx.Length > MaxContextChars) ctx = ctx[..MaxContextChars];
            system += "\n\n=== DỮ LIỆU NHÀ KÍNH (từ hệ thống SmartFarm) ===\n" + ctx;
        }
        messages.Add(new { role = "system", content = system });

        if (history != null)
        {
            foreach (var m in history.TakeLast(MaxHistoryMessages))
            {
                string role = m.Role?.Trim().ToLowerInvariant() ?? "";
                if ((role != "user" && role != "assistant") || string.IsNullOrWhiteSpace(m.Content))
                    continue;
                string text = m.Content.Length > MaxMessageChars ? m.Content[..MaxMessageChars] : m.Content;
                messages.Add(new { role, content = text });
            }
        }

        messages.Add(new { role = "user", content = question });
        return SendAsync(messages.ToArray());
    }

    public Task<string> AskAsync(
        string question,
        byte[]? imageBytes = null,
        string? mimeType = null)
    {
        if (imageBytes == null)
            return ChatAsync(question, null, null);

        string base64 = Convert.ToBase64String(imageBytes);
        string imageMime = mimeType ?? "image/jpeg";

        object content = new object[]
        {
            new { type = "text", text = question },
            new { type = "image_url", image_url = new { url = $"data:{imageMime};base64,{base64}" } }
        };

        return SendAsync(new object[]
        {
            new { role = "system", content = ImageSystemPrompt },
            new { role = "user", content }
        });
    }

    private async Task<string> SendAsync(object[] messages)
    {
        string apiKey = _config["OpenRouter:ApiKey"]?.Trim()
            ?? throw new Exception("Chưa cấu hình OpenRouter API Key");

        string model = _config["OpenRouter:Model"]
            ?? "nvidia/nemotron-3.5-super-vl:free";

        var payload = new
        {
            model,
            messages,
            max_tokens = 3000
        };

        string body = JsonSerializer.Serialize(payload);
        string json = "";
        const int maxAttempts = 5;

        for (int attempt = 1; attempt <= maxAttempts; attempt++)
        {
            using var request = new HttpRequestMessage(
                HttpMethod.Post,
                "https://openrouter.ai/api/v1/chat/completions");

            request.Headers.Authorization =
                new AuthenticationHeaderValue("Bearer", apiKey);

            request.Content = new StringContent(body, Encoding.UTF8, "application/json");

            using var response = await _http.SendAsync(request);
            json = await response.Content.ReadAsStringAsync();

            if (response.IsSuccessStatusCode)
                break;

            bool canRetry =
                response.StatusCode == HttpStatusCode.RequestTimeout ||
                response.StatusCode == HttpStatusCode.TooManyRequests ||
                response.StatusCode == HttpStatusCode.BadGateway ||
                response.StatusCode == HttpStatusCode.ServiceUnavailable ||
                response.StatusCode == HttpStatusCode.GatewayTimeout;

            if (canRetry && attempt < maxAttempts)
            {
                await Task.Delay(TimeSpan.FromSeconds(attempt * 5));
                continue;
            }

            throw new HttpRequestException(
                $"OpenRouter HTTP {(int)response.StatusCode}: {json}");
        }

        using var document = JsonDocument.Parse(json);

        var message = document.RootElement
            .GetProperty("choices")[0]
            .GetProperty("message");

        if (message.TryGetProperty("content", out var result) &&
            result.ValueKind == JsonValueKind.String)
        {
            return result.GetString() ?? "Không có kết quả";
        }

        return "AI chưa trả về nội dung phân tích.";
    }
}
