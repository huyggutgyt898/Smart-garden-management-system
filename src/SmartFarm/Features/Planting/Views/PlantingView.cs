using System;
using System.Windows.Forms;
using SmartFarm.Core.Common;
using SmartFarm.UI.Controls;

namespace SmartFarm.Features.Planting.Views;

public class PlantingView : UserControl
{
    public PlantingView()
    {
        FeaturePage.Demand(Permission.UpdateSeasons);
        string[] actions = AuthorizationService.HasPermission(Permission.ManageSeasons)
            ? new[] { "Tạo mùa vụ", "Cập nhật mùa vụ" } : Array.Empty<string>();
        FeaturePage.Attach(this, "Mùa vụ", "Theo dõi từng mùa vụ tại nhà kính, nhật ký, thu hoạch và chi phí.",
            new FeatureTab("Danh sách mùa vụ", FeaturePage.PendingSection(
                "Chọn một mùa vụ để xem các thông tin liên quan.",
                new[] { "Mã mùa vụ", "Nhà kính", "Cây trồng", "Ngày bắt đầu", "Ngày kết thúc", "Trạng thái" }, actions)),
            new FeatureTab("Thông tin mùa vụ", FeaturePage.PendingSection(
                "Thông tin ngày trồng, kết thúc, lý do kết thúc, giá bán trung bình và đơn vị sản lượng.",
                new[] { "Mùa vụ", "Ngày bắt đầu", "Ngày kết thúc", "Lý do kết thúc", "Giá bán trung bình", "Đơn vị sản lượng" })),
            new FeatureTab("Nhật ký", FeaturePage.PendingSection(
                "Ghi nhận quá trình sinh trưởng. Ảnh thực tế do người dùng tải lên là tùy chọn.",
                new[] { "Ngày ghi", "Người ghi", "Nội dung", "Ảnh đính kèm" }, "Ghi nhật ký")),
            new FeatureTab("Thu hoạch", FeaturePage.PendingSection(
                "Các đợt thu hoạch dùng đơn vị sản lượng được khai báo cho mùa vụ.",
                new[] { "Ngày thu hoạch", "Sản lượng", "Đơn vị", "Ghi chú" }, "Ghi đợt thu hoạch")),
            new FeatureTab("Chi phí", FeaturePage.PendingSection(
                "Ghi nhận chi phí phát sinh theo mùa vụ.",
                new[] { "Loại chi phí", "Số tiền", "Ngày phát sinh" }, "Ghi chi phí")));
    }
}
