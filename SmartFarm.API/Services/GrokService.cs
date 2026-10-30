
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Net;
namespace SmartFarm.API.Services;

public class GrokService
{
    private readonly HttpClient _http;
    private readonly IConfiguration _config;

    public GrokService(HttpClient http, IConfiguration config)
    {
        _http = http;
        _config = config;
        _http.Timeout = TimeSpan.FromMinutes(3);
    }

    public async Task<string> AskAsync(
        string question,
        byte[]? imageBytes = null,
        string? mimeType = null)
    {
        string apiKey = _config["OpenRouter:ApiKey"]?.Trim()
            ?? throw new Exception("Chưa cấu hình OpenRouter API Key");

        string model = _config["OpenRouter:Model"]
            ?? "nvidia/nemotron-3.5-super-vl:free";

        object content;

        if (imageBytes == null)
        {
            content = question;
        }
        else
        {
            string base64 = Convert.ToBase64String(imageBytes);
            string imageMime = mimeType ?? "image/jpeg";

            content = new object[]
            {
                new
                {
                    type = "text",
                    text = question
                },
                new
                {
                    type = "image_url",
                    image_url = new
                    {
                        url = $"data:{imageMime};base64,{base64}"
                    }
                }
            };
        }

        var payload = new
        {
            model,
            messages = new object[]
            {
                new
                {
                    role = "system",
                    content = imageBytes == null
    ? "Bạn là trợ lý AI chuyên về nông nghiệp của hệ thống SmartFarm. " +
      "Nhiệm vụ của bạn là tư vấn chăm sóc cây trồng, " +
      "phòng trừ sâu bệnh, tưới nước, bón phân, " +
      "nhiệt độ, độ ẩm và quản lý nhà kính. " +
      "Luôn trả lời bằng tiếng Việt, rõ ràng, dễ hiểu. " +
      "Ưu tiên hướng dẫn thực tế, phù hợp với người trồng cây. " +
      "Nếu thiếu thông tin, hãy hỏi thêm người dùng. " +
      "Không tự bịa ra dữ liệu cảm biến hoặc tình trạng nhà kính."
    : "Bạn là trợ lý nông nghiệp SmartFarm. " +
      "Hãy phân tích hình ảnh cây trồng bằng tiếng Việt. " +
      "Mô tả tình trạng lá, thân và dấu hiệu bất thường. " +
      "Nêu nguyên nhân có thể xảy ra, " +
      "đề xuất cách chăm sóc và phòng ngừa. " +
      "Không khẳng định bệnh cây khi thiếu dữ liệu."
                },
                new
                {
                    role = "user",
                    content
                }
            },
            max_tokens = 1200
        };

        using var request = new HttpRequestMessage(
            HttpMethod.Post,
            "https://openrouter.ai/api/v1/chat/completions");

        request.Headers.Authorization =
            new AuthenticationHeaderValue("Bearer", apiKey);

        request.Content = new StringContent(
            JsonSerializer.Serialize(payload),
            Encoding.UTF8,
            "application/json");


        string json = "";

        for (int attempt = 1; attempt <= 3; attempt++)
        {
            // Tạo request mới cho mỗi lần thử
            using var retryRequest = new HttpRequestMessage(
                HttpMethod.Post,
                "https://openrouter.ai/api/v1/chat/completions");

            retryRequest.Headers.Authorization =
                new AuthenticationHeaderValue("Bearer", apiKey);

            retryRequest.Content = new StringContent(
                JsonSerializer.Serialize(payload),
                Encoding.UTF8,
                "application/json");

            using var response =
                await _http.SendAsync(retryRequest);

            json = await response.Content.ReadAsStringAsync();

            if (response.IsSuccessStatusCode)
            {
                break;
            }

            bool canRetry =
                response.StatusCode == HttpStatusCode.BadGateway ||
                response.StatusCode == HttpStatusCode.ServiceUnavailable ||
                response.StatusCode == HttpStatusCode.GatewayTimeout;

            if (canRetry && attempt < 3)
            {
                await Task.Delay(
                    TimeSpan.FromSeconds(attempt * 2));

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
