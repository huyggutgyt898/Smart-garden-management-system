using System;
using System.Windows.Forms;
using SmartFarm.Core.Common;
using SmartFarm.UI.Controls;

namespace SmartFarm.Features.Plants.Views;

public partial class PlantsView : UserControl
{
    public PlantsView()
    {
        FeaturePage.Demand(Permission.ViewCrops);
        InitializeComponent();
        string[] actions = AuthorizationService.HasPermission(Permission.ManageCrops)
            ? new[] { "Thêm loại cây", "Cập nhật thông tin" } : Array.Empty<string>();
        FeaturePage.Attach(this, "Cây trồng", "Danh mục loại cây. Các lần trồng được quản lý trong Mùa vụ.",
            new FeatureTab("Danh mục cây trồng", FeaturePage.PendingSection(
                "Thông tin loại cây gồm tên cây và mô tả.",
                new[] { "Mã cây trồng", "Tên cây", "Mô tả" }, actions)));
    }
}
