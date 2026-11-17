using System.Windows.Forms;
using SmartFarm.Core.Common;
using SmartFarm.UI.Controls;

namespace SmartFarm.Dashboard.Views;

public partial class StatisticsView : UserControl
{
    public StatisticsView()
    {
        FeaturePage.Demand(Permission.ViewReports);
        InitializeComponent();
        FeaturePage.Attach(this, "Báo cáo & thống kê", "Tổng hợp dữ liệu trong phạm vi nhà kính được phân quyền.",
            new FeatureTab("Sản lượng", FeaturePage.PendingSection(
                "Tổng hợp theo mùa vụ, nhà kính và loại cây; chỉ cộng sản lượng có đơn vị phù hợp.",
                new[] { "Nhà kính", "Mùa vụ", "Cây trồng", "Tổng sản lượng", "Đơn vị" })),
            new FeatureTab("Chi phí", FeaturePage.PendingSection(
                "Tổng chi phí và cơ cấu chi phí theo mùa vụ.",
                new[] { "Nhà kính", "Mùa vụ", "Loại chi phí", "Tổng chi phí" })),
            new FeatureTab("Hiệu quả mùa vụ", FeaturePage.PendingSection(
                "Doanh thu và lợi nhuận là ước tính từ sản lượng, giá bán trung bình và chi phí.",
                new[] { "Mùa vụ", "Tổng chi phí", "Giá bán trung bình", "Doanh thu ước tính", "Lợi nhuận ước tính" })),
            new FeatureTab("Công việc", FeaturePage.PendingSection(
                "Tỷ lệ hoàn thành và đúng hạn dựa trên thời gian hoàn thành thực tế.",
                new[] { "Nhà kính", "Người nhận", "Công việc", "Trạng thái", "Hạn hoàn thành", "Hoàn thành lúc" })),
            new FeatureTab("Cảnh báo", FeaturePage.PendingSection(
                "Tổng hợp số cảnh báo và thời gian xử lý theo dữ liệu thực tế.",
                new[] { "Nhà kính", "Cảm biến", "Mức độ", "Trạng thái xử lý", "Thời gian xử lý" })));
    }
}
