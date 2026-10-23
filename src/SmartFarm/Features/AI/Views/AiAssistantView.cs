using System.Windows.Forms;
using SmartFarm.Core.Common;
using SmartFarm.UI.Controls;

namespace SmartFarm.Features.AI.Views;

public sealed class AiAssistantView : UserControl
{
    public AiAssistantView()
    {
        FeaturePage.Demand(Permission.UseAi);
        FeaturePage.Attach(this, "Trợ lý AI", "Hỗ trợ hỏi đáp và phân tích ảnh cây trồng khi dịch vụ AI được tích hợp.",
            new FeatureTab("Hỏi đáp", FeaturePage.PendingSection(
                "Đặt câu hỏi chăm sóc cây trồng và xem kết quả trả lời.", null, "Gửi câu hỏi")),
            new FeatureTab("Phân tích ảnh", FeaturePage.PendingSection(
                "Sử dụng ảnh thực tế do bạn tải lên cùng mô tả vấn đề cần phân tích.", null, "Chọn ảnh", "Gửi yêu cầu")),
            new FeatureTab("Lịch sử yêu cầu", FeaturePage.PendingSection(
                "Chỉ hiển thị lịch sử yêu cầu thuộc tài khoản đang đăng nhập.",
                new[] { "Chức năng", "Yêu cầu", "Ảnh đính kèm", "Kết quả", "Thời gian tạo" })));
    }
}
