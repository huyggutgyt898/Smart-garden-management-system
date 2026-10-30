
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

        // Danh sách tin nhắn trong phiên hiện tại
        public List<ChatMessage> Messages { get; set; } = new();
    }

    public class ChatMessage
    {
        // user hoặc assistant
        public string Role { get; set; } = string.Empty;

        // Nội dung tin nhắn
        public string Content { get; set; } = string.Empty;
    }
}
