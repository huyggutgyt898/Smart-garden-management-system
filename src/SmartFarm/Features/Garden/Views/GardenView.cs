using System.Windows.Forms;
using SmartFarm.UI.Controls;

namespace SmartFarm.Features.Garden.Views;

public partial class GardenView : UserControl
{
    public GardenView()
    {
        InitializeComponent();
        var page = ViewLayout.Page(this, "Khu vườn & ô đất", "Quản lý khu vực canh tác và thông tin từng ô đất");
        var areas = new Panel { Dock = DockStyle.Fill };
        var areaRow = ViewLayout.Columns(40, 60);
        ViewLayout.Cells(areaRow,
            ViewLayout.Card("Danh sách khu vực", ViewLayout.Grid("Khu vực", "Diện tích", "Trạng thái")),
            ViewLayout.Card("Sơ đồ khu vực", ViewLayout.EmptyState("Chưa có khu vực để hiển thị")));
        areas.Controls.Add(areaRow);
        var plots = new Panel { Dock = DockStyle.Fill, Visible = false };
        var plotRow = ViewLayout.Columns(62, 38);
        ViewLayout.Cells(plotRow,
            ViewLayout.Card("Sơ đồ ô đất", ViewLayout.EmptyState("Chưa có ô đất")),
            ViewLayout.Card("Chi tiết ô đất", ViewLayout.EmptyState("Chọn một ô đất để xem chi tiết")));
        plots.Controls.Add(plotRow);
        ViewLayout.Add(page, ViewLayout.Tabs(i => { areas.Visible = i == 0; plots.Visible = i == 1; },
            "Khu vực", "Ô đất"), 59);
        var tabHost = new Panel { Dock = DockStyle.Fill };
        tabHost.Controls.Add(plots);
        tabHost.Controls.Add(areas);
        ViewLayout.Add(page, tabHost, 402);
        var lower = ViewLayout.Columns(50, 50);
        ViewLayout.Cells(lower,
            ViewLayout.Card("Thông tin canh tác", ViewLayout.EmptyState()),
            ViewLayout.Card("Cảm biến theo khu vực", ViewLayout.EmptyState("Chưa kết nối cảm biến")));
        ViewLayout.Add(page, lower, 222);
        ViewLayout.Add(page, ViewLayout.Actions(ViewLayout.PendingAction("Thêm khu vực")), 58);
    }
}
