using System.Windows.Forms;
using System.ComponentModel;
using SmartFarm.Core.Common;
using SmartFarm.Core.Enums;
using SmartFarm.UI.Controls;

namespace SmartFarm.Features.Auth.Views;

public partial class AccountsView : UserControl
{
    public AccountsView()
    {
        // Lớp bảo vệ thứ hai: dù ai đó tạo view này bằng đường khác, chỉ Admin mới được vào.
        if (LicenseManager.UsageMode != LicenseUsageMode.Designtime)
            AuthorizationService.Demand(Permission.ManageAccounts);
        InitializeComponent();
        var page = ViewLayout.Page(this, "Tài khoản & phân quyền", "Quản lý tài khoản và quyền truy cập hệ thống");
        var toolbar = new FlowLayoutPanel { Dock = DockStyle.Fill, WrapContents = false, AutoScroll = true };
        toolbar.Controls.Add(new SearchBox { Width = 280, Margin = new Padding(0, 3, 12, 0) });
        toolbar.Controls.Add(ViewLayout.Select("Tất cả vai trò", RoleMapper.AdminDisplayName, RoleMapper.TechnicianDisplayName));
        toolbar.Controls.Add(ViewLayout.Select("Tất cả trạng thái", "Hoạt động", "Tạm khóa"));
        toolbar.Controls.Add(ViewLayout.PendingAction("Thêm tài khoản"));
        ViewLayout.Add(page, ViewLayout.Card("Tìm kiếm và lọc", toolbar), 111);
        var details = new Panel { Dock = DockStyle.Fill };
        var fields = ViewLayout.Form(("Họ tên", new AppTextBox()), ("Tài khoản", new AppTextBox()),
            ("Mật khẩu", new AppTextBox { UseSystemPasswordChar = true }),
            ("Vai trò", ViewLayout.Select("Chọn vai trò", RoleMapper.AdminDisplayName, RoleMapper.TechnicianDisplayName)),
            ("Trạng thái", ViewLayout.Select("Chọn trạng thái", "Hoạt động", "Tạm khóa")));
        var permissions = ViewLayout.Card("Phân quyền",
            ViewLayout.EmptyState("Chọn một tài khoản để xem quyền truy cập"));
        permissions.Dock = DockStyle.Bottom; permissions.Height = 179;
        details.Controls.Add(fields);
        details.Controls.Add(permissions);
        var accountCard = ViewLayout.Card("Thông tin tài khoản", details);
        accountCard.Controls.Add(ViewLayout.Actions(ViewLayout.PendingAction("Lưu thay đổi")));
        var split = ViewLayout.Columns(52, 48);
        ViewLayout.Cells(split,
            ViewLayout.Card("Danh sách tài khoản", ViewLayout.Grid("Họ tên", "Tài khoản", "Vai trò", "Trạng thái")),
            accountCard);
        ViewLayout.Add(page, split, 665);
    }
}
