
using Microsoft.AspNetCore.Mvc;
using SmartFarm.API.Services;
using SmartFarm.API.Models;

namespace SmartFarm.API.Controllers;

[ApiController]
[Route("api/ai")]
public class AIController : ControllerBase
{
    private readonly GrokService _grok;

    public AIController(GrokService grok)
    {
        _grok = grok;
    }

    // ============================
    // 1. HỎI ĐÁP AI
    // ============================

    [HttpPost("chat")]
    public async Task<IActionResult> Chat(
        [FromBody] ChatRequest request)
    {
        if (request == null ||
            string.IsNullOrWhiteSpace(request.Question))
        {
            return BadRequest(new
            {
                answer = "Câu hỏi không được để trống."
            });
        }

        string result = await _grok.ChatAsync(
            request.Question,
            request.Messages,
            request.Context
        );

        return Ok(new ChatResponse
        {
            Success = true,
            Answer = result
        });
    }

    // ============================
    // 2. PHÂN TÍCH ẢNH AI
    // ============================

    [HttpPost("analyze-image")]
    [RequestSizeLimit(20 * 1024 * 1024)]
    public async Task<IActionResult> AnalyzeImage(
        [FromForm] IFormFile image)
    {
        if (image == null ||
            image.Length == 0 ||
            image.Length > 15 * 1024 * 1024)
        {
            return BadRequest(
                "Ảnh phải có dung lượng từ 1 byte đến 15 MB."
            );
        }

        string ext = Path.GetExtension(
            image.FileName
        ).ToLowerInvariant();

        if (ext != ".jpg" &&
            ext != ".jpeg" &&
            ext != ".png")
        {
            return BadRequest(
                "Chỉ nhận ảnh JPG hoặc PNG."
            );
        }

        string mime = ext == ".png"
            ? "image/png"
            : "image/jpeg";

        using var ms = new MemoryStream();

        await image.CopyToAsync(ms);

        string prompt =
            "Phân tích ảnh cây trồng: " +
            "dấu hiệu bất thường, " +
            "nguyên nhân có thể, " +
            "mức độ nghi ngờ và " +
            "khuyến nghị chăm sóc an toàn. " +
            "Không kết luận chắc chắn bệnh chỉ từ một ảnh.";

        string result = await _grok.AskAsync(
            prompt,
            ms.ToArray(),
            mime
        );

        return Ok(new
        {
            answer = result
        });
    }
}
