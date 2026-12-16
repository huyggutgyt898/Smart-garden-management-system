using System.Collections.Generic;
using System.Windows.Forms;
using SmartFarm.Core.Common;
using SmartFarm.UI.Controls;

namespace SmartFarm.Features.Tasks.Views;

public partial class TasksView : UserControl
{
    public TasksView()
    {
        FeaturePage.Demand(Permission.ViewTasks);
        InitializeComponent();
        var sections = new List<FeatureTab>
        {
            new( AppSession.IsTechnician ? "Việc của tôi" : "Danh sách công việc",
                FeaturePage.PendingSection("Theo dõi công việc theo người nhận và nhà kính được phép truy cập.",
                    new[] { "Tiêu đề", "Nhà kính", "Người giao", "Người nhận", "Ngày giao", "Hạn hoàn thành", "Trạng thái", "Trạng thái duyệt" },
                    AuthorizationService.HasPermission(Permission.CreateTasks)
                        ? new[] { "Giao công việc" } : System.Array.Empty<string>())),
            new("Báo cáo kết quả", FeaturePage.PendingSection(
                "Ghi nội dung đã thực hiện, kết quả, thời gian hoàn thành và tệp đính kèm.",
                new[] { "Công việc", "Nội dung kết quả", "Thời gian hoàn thành", "Ảnh đính kèm", "Tài liệu đính kèm" },
                "Nộp kết quả"))
        };
        if (AuthorizationService.HasPermission(Permission.ApproveTasks))
            sections.Add(new FeatureTab("Phê duyệt", FeaturePage.PendingSection(
                "Quản trị viên xem báo cáo và phê duyệt kết quả công việc.",
                new[] { "Công việc", "Người nhận", "Trạng thái duyệt", "Người duyệt", "Thời gian duyệt" },
                "Duyệt kết quả", "Yêu cầu bổ sung")));
        FeaturePage.Attach(this, "Công việc", "Theo dõi thực hiện, báo cáo kết quả và phê duyệt theo quyền.", sections.ToArray());
    }
}
