using System.Windows.Forms;
using SmartFarm.UI.Controls;

namespace SmartFarm.Features.Tasks.Views;

public partial class TasksView : UserControl
{
    public TasksView()
    {
        InitializeComponent();
        var page = ViewLayout.Page(this, "Công việc", "Theo dõi và lên lịch chăm sóc nông trại");
        var tabs = ViewLayout.Tabs(_ => { }, "Tất cả", "Đang thực hiện", "Hoàn thành");
        tabs.Controls.Add(new SearchBox { Width = 260, Margin = new Padding(12, 2, 0, 0) });
        ViewLayout.Add(page, tabs, 60);
        var split = ViewLayout.Columns(62, 38);
        var form = ViewLayout.Form(("Công việc", new AppTextBox()),
            ("Khu vực", ViewLayout.Select("Chọn khu vực")),
            ("Ngày thực hiện", new AppTextBox { PlaceholderText = "Chưa chọn ngày" }),
            ("Người phụ trách", ViewLayout.Select("Chọn thành viên")),
            ("Mức ưu tiên", ViewLayout.Select("Chọn mức ưu tiên", "Cao", "Trung bình", "Thấp")));
        var formCard = ViewLayout.Card("Tạo lịch chăm sóc", form);
        formCard.Controls.Add(ViewLayout.Actions(ViewLayout.PendingAction("Tạo lịch")));
        ViewLayout.Cells(split,
            ViewLayout.Card("Danh sách công việc", ViewLayout.Grid("Công việc", "Khu vực", "Người phụ trách", "Ưu tiên", "Trạng thái")),
            formCard);
        ViewLayout.Add(page, split, 552);
        ViewLayout.Add(page, ViewLayout.Card("Tiến độ theo khu vực", ViewLayout.EmptyState()), 190);
    }
}
