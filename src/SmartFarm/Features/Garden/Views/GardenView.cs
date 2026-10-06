using System;
using System.Windows.Forms;
using SmartFarm.Core.Common;
using SmartFarm.UI.Controls;

namespace SmartFarm.Features.Garden.Views;

public partial class GardenView : UserControl
{
    public GardenView()
    {
        FeaturePage.Demand(Permission.ViewGreenhouses);
        InitializeComponent();
        if (AppSession.IsTechnician && AppSession.CurrentGreenhouseId is null)
        {
            FeaturePage.Attach(this, "Nhà kính", "Bạn chưa được phân công nhà kính.",
                new FeatureTab("Nhà kính được giao", FeaturePage.PendingSection(
                    "Liên hệ quản trị viên để được phân công nhà kính.")));
            return;
        }

        string description = AppSession.IsTechnician
            ? "Chỉ hiển thị nhà kính được phân công. " + FeaturePage.ScopeDescription()
            : "Quản lý tên nhà kính, vị trí, người quản lý và xem các thông tin liên quan.";
        string[] actions = AuthorizationService.HasPermission(Permission.ManageGreenhouses)
            ? new[] { "Thêm nhà kính", "Cập nhật thông tin" } : Array.Empty<string>();
        FeaturePage.Attach(this, "Nhà kính", description,
            new FeatureTab("Danh sách nhà kính", FeaturePage.PendingSection(
                "Danh sách sẽ được nạp trong phạm vi được phân quyền.",
                new[] { "Mã nhà kính", "Tên nhà kính", "Vị trí", "Người quản lý" }, actions)),
            new FeatureTab("Thông tin liên quan", FeaturePage.PendingSection(
                "Chọn nhà kính để xem nhân viên, mùa vụ, thiết bị và công việc liên quan.")));
    }
}
