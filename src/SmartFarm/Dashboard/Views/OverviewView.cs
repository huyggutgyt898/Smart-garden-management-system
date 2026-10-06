using System.Windows.Forms;
using SmartFarm.Core.Common;
using SmartFarm.UI.Controls;

namespace SmartFarm.Dashboard.Views;

public sealed class OverviewView : UserControl
{
    public OverviewView()
    {
        FeaturePage.Demand(Permission.ViewDashboard);
        FeaturePage.Attach(this, "Tổng quan", "Theo dõi nhà kính, mùa vụ, công việc và giám sát môi trường.",
            new FeatureTab("Nhà kính & mùa vụ", FeaturePage.PendingSection(
                "Tổng hợp nhà kính và mùa vụ trong phạm vi được phân quyền.",
                new[] { "Nhà kính", "Mùa vụ", "Cây trồng", "Trạng thái" })),
            new FeatureTab("Công việc", FeaturePage.PendingSection(
                "Theo dõi công việc được giao và thời hạn hoàn thành.",
                new[] { "Công việc", "Nhà kính", "Người nhận", "Hạn hoàn thành", "Trạng thái" })),
            new FeatureTab("Giám sát & cảnh báo", FeaturePage.PendingSection(
                "Hiển thị dữ liệu đo mới nhất và cảnh báo khi nguồn dữ liệu được kết nối.",
                new[] { "Nhà kính", "Cảm biến", "Giá trị đo", "Thời gian ghi", "Cảnh báo" })));
    }
}
