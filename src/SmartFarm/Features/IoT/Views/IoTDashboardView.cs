using System.Windows.Forms;
using SmartFarm.UI.Controls;

namespace SmartFarm.Features.IoT.Views;

public partial class IoTDashboardView : UserControl
{
    public IoTDashboardView()
    {
        InitializeComponent();
        var page = ViewLayout.Page(this, "IoT & Điều khiển", "Giám sát cảm biến và thiết bị trong nông trại");
        var metrics = ViewLayout.Columns(25, 25, 25, 25);
        ViewLayout.Cells(metrics, ViewLayout.Metric("Nhiệt độ"), ViewLayout.Metric("Độ ẩm đất"),
            ViewLayout.Metric("Độ ẩm không khí"), ViewLayout.Metric("Ánh sáng"));
        ViewLayout.Add(page, metrics, 158);
        var monitoring = ViewLayout.Card("Trạng thái thiết bị",
            ViewLayout.Grid("Thiết bị", "Khu vực", "Trạng thái", "Lần cập nhật"));
        var controls = ViewLayout.Card("Điều khiển thiết bị",
            ViewLayout.EmptyState("Chưa kết nối thiết bị để điều khiển"));
        controls.Visible = false;
        ViewLayout.Add(page, ViewLayout.Tabs(i => { monitoring.Visible = i == 0; controls.Visible = i == 1; },
            "Giám sát", "Điều khiển"), 58);
        var host = new Panel { Dock = DockStyle.Fill };
        controls.Dock = DockStyle.Fill; monitoring.Dock = DockStyle.Fill;
        host.Controls.Add(controls); host.Controls.Add(monitoring);
        ViewLayout.Add(page, host, 313);
        var settings = ViewLayout.Columns(50, 50);
        ViewLayout.Cells(settings,
            ViewLayout.Card("Tưới tự động", ViewLayout.Form(
                ("Chế độ tưới", ViewLayout.Select("Chưa cấu hình")),
                ("Ngưỡng độ ẩm (%)", new AppTextBox { PlaceholderText = "Chưa cấu hình" }),
                ("Thời gian tưới (phút)", new AppTextBox { PlaceholderText = "Chưa cấu hình" }))),
            ViewLayout.Card("Ngưỡng cảnh báo", ViewLayout.Form(
                ("Nhiệt độ (°C)", new AppTextBox { PlaceholderText = "Chưa cấu hình" }),
                ("Độ ẩm đất (%)", new AppTextBox { PlaceholderText = "Chưa cấu hình" }),
                ("Ánh sáng (lux)", new AppTextBox { PlaceholderText = "Chưa cấu hình" }))));
        ViewLayout.Add(page, settings, 318);
    }
}
