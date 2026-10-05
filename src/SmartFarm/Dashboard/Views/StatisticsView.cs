using System.Windows.Forms;
using SmartFarm.UI.Controls;

namespace SmartFarm.Dashboard.Views;

public partial class StatisticsView : UserControl
{
    public StatisticsView()
    {
        InitializeComponent();
        var page = ViewLayout.Page(this, "Thống kê", "Xu hướng môi trường và kết quả canh tác");
        var metrics = ViewLayout.Columns(25, 25, 25, 25);
        ViewLayout.Cells(metrics, ViewLayout.Metric("Nhiệt độ"), ViewLayout.Metric("Độ ẩm đất"),
            ViewLayout.Metric("Sản lượng"), ViewLayout.Metric("Cảnh báo"));
        ViewLayout.Add(page, metrics, 154);
        var charts = ViewLayout.Columns(50, 50);
        ViewLayout.Cells(charts,
            ViewLayout.Card("Nhiệt độ theo thời gian", new SimpleLineChart()),
            ViewLayout.Card("Độ ẩm đất theo thời gian", new SimpleLineChart()));
        ViewLayout.Add(page, charts, 290);
        ViewLayout.Add(page, ViewLayout.Card("Tổng hợp theo khu vực",
            ViewLayout.Grid("Khu vực", "Ô đất", "Sản lượng", "Trạng thái")), 248);
    }
}
