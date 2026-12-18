
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;

namespace SmartFarm.API.Models
{
    public class ChatRequest
    {
        // Câu hỏi của người dùng
        [Required(ErrorMessage = "Vui lòng nhập câu hỏi.")]
        [StringLength(4000)]
        public string Question { get; set; } = string.Empty;

        // Danh sách tin nhắn trước đó trong phiên hiện tại (không gồm Question)
        public List<ChatMessage> Messages { get; set; } = new();

        // Dữ liệu nhà kính do ứng dụng gửi lên (đã lọc theo quyền người dùng)
        [StringLength(20000)]
        public string? Context { get; set; }
    }

    public class ChatMessage
    {
        // user hoặc assistant
        public string Role { get; set; } = string.Empty;

        // Nội dung tin nhắn
        public string Content { get; set; } = string.Empty;
    }
}
