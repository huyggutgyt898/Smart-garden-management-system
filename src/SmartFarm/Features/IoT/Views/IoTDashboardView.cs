using System;
using System.Windows.Forms;
using SmartFarm.Core.Common;
using SmartFarm.UI.Controls;

namespace SmartFarm.Features.IoT.Views;

public partial class IoTDashboardView : UserControl
{
    public IoTDashboardView()
    {
        FeaturePage.Demand(Permission.ViewIoT);
        InitializeComponent();
        FeaturePage.Attach(this, "Thiết bị & cảm biến", "Quản lý thiết bị, cấu hình cảm biến và giám sát dữ liệu đo.",
            new FeatureTab("Thiết bị", FeaturePage.PendingSection(
                "Thiết bị được gắn với nhà kính và mã Arduino.",
                new[] { "Tên thiết bị", "Nhà kính", "Loại thiết bị", "Vị trí lắp đặt", "Mã Arduino", "Trạng thái kết nối" },
                AuthorizationService.HasPermission(Permission.ManageDevices)
                    ? new[] { "Thêm thiết bị", "Cập nhật thiết bị" } : Array.Empty<string>())),
            new FeatureTab("Cảm biến", FeaturePage.PendingSection(
                "Mỗi cảm biến có loại, đơn vị, ngưỡng tối thiểu/tối đa và trạng thái hoạt động.",
                new[] { "Mã cảm biến", "Thiết bị", "Loại cảm biến", "Đơn vị", "Ngưỡng min", "Ngưỡng max", "Trạng thái" },
                AuthorizationService.HasPermission(Permission.ManageSensors)
                    ? new[] { "Thêm cảm biến", "Cấu hình ngưỡng" } : Array.Empty<string>())),
            new FeatureTab("Dữ liệu đo", FeaturePage.PendingSection(
                "Giá trị cảm biến theo thời gian; dữ liệu và biểu đồ sẽ được kết nối ở giai đoạn nghiệp vụ.",
                new[] { "Cảm biến", "Giá trị", "Đơn vị", "Thời gian ghi" })),
            new FeatureTab("Cảnh báo", FeaturePage.PendingSection(
                "Theo dõi mức độ, trạng thái, người xử lý và thời gian xử lý cảnh báo.",
                new[] { "Cảm biến", "Giá trị đo", "Mức độ", "Thời gian phát sinh", "Trạng thái xử lý", "Người xử lý", "Thời gian xử lý" },
                "Nhận xử lý", "Đánh dấu đã xử lý")));
    }
}
