
namespace SmartFarm.API.Models
{
    public class ChatResponse
    {
        // Kết quả xử lý thành công hay không
        public bool Success { get; set; }

        // Nội dung câu trả lời từ AI
        public string Answer { get; set; } = string.Empty;

        // Thông báo lỗi nếu có
        public string? ErrorMessage { get; set; }

        // Thời gian phản hồi
        public DateTime CreatedAt { get; set; } =
            DateTime.UtcNow;
    }
}
