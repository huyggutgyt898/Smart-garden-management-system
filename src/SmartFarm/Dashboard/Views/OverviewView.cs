using System.Windows.Forms;
using SmartFarm.UI.Controls;

namespace SmartFarm.Dashboard.Views;

public sealed class OverviewView : UserControl
{
    public OverviewView()
    {
        var page = ViewLayout.Page(this, "Dashboard", "Tổng quan nông trại · dữ liệu sẽ xuất hiện sau khi kết nối hệ thống");
        var metrics = ViewLayout.Columns(25, 25, 25, 25);
        ViewLayout.Cells(metrics, ViewLayout.Metric("Nhiệt độ trung bình"),
            ViewLayout.Metric("Độ ẩm đất"), ViewLayout.Metric("Ô đất hoạt động"),
            ViewLayout.Metric("Công việc hôm nay"));
        ViewLayout.Add(page, metrics, 154);

        var charts = ViewLayout.Columns(50, 50);
        ViewLayout.Cells(charts,
            ViewLayout.Card("Diễn biến môi trường", new SimpleLineChart()),
            ViewLayout.Card("Tình trạng tưới tiêu", ViewLayout.EmptyState()));
        ViewLayout.Add(page, charts, 279);

        var lower = ViewLayout.Columns(34, 33, 33);
        ViewLayout.Cells(lower,
            ViewLayout.Card("Thiết bị", ViewLayout.EmptyState("Chưa kết nối thiết bị")),
            ViewLayout.Card("Ô đất", ViewLayout.EmptyState("Chưa có ô đất")),
            ViewLayout.Card("Công việc", ViewLayout.EmptyState("Chưa có công việc")));
        ViewLayout.Add(page, lower, 215);
    }
}
