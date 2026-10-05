using System.Windows.Forms;
using System.ComponentModel;
using SmartFarm.Core.Common;
using SmartFarm.Core.Enums;
using SmartFarm.UI.Controls;

namespace SmartFarm.Features.Auth.Views;

public partial class MembersView : UserControl
{
    public MembersView()
    {
        // Lớp bảo vệ thứ hai: chỉ Admin được quản lý thành viên.
        if (LicenseManager.UsageMode != LicenseUsageMode.Designtime)
            AuthorizationService.Demand(Permission.ManageMembers);
        InitializeComponent();
        var page = ViewLayout.Page(this, "Thành viên", "Quản lý thông tin nhân sự của nông trại");
        var toolbar = new FlowLayoutPanel { Dock = DockStyle.Fill, WrapContents = false,
            AutoScroll = true, FlowDirection = FlowDirection.LeftToRight };
        toolbar.Controls.Add(new SearchBox { Width = 290, Margin = new Padding(0, 3, 12, 0) });
        toolbar.Controls.Add(ViewLayout.Select("Tất cả vai trò", RoleMapper.AdminDisplayName, RoleMapper.TechnicianDisplayName));
        toolbar.Controls.Add(ViewLayout.Select("Tất cả trạng thái", "Hoạt động", "Tạm khóa"));
        toolbar.Controls.Add(ViewLayout.PendingAction("Thêm thành viên"));
        ViewLayout.Add(page, ViewLayout.Card("Tìm kiếm và lọc", toolbar), 115);
        var form = ViewLayout.Form(("Họ và tên", new AppTextBox()), ("Vai trò", ViewLayout.Select("Chọn vai trò", RoleMapper.AdminDisplayName, RoleMapper.TechnicianDisplayName)),
            ("Trạng thái", ViewLayout.Select("Chọn trạng thái", "Hoạt động", "Tạm khóa")),
            ("Số điện thoại", new AppTextBox()), ("Email", new AppTextBox()), ("Địa chỉ", new AppTextBox()),
            ("Ghi chú", new AppTextBox()));
        var details = ViewLayout.Card("Thông tin thành viên", form);
        details.Controls.Add(ViewLayout.Actions(ViewLayout.PendingAction("Lưu thông tin")));
        var split = ViewLayout.Columns(59, 41);
        ViewLayout.Cells(split,
            ViewLayout.Card("Danh sách thành viên", ViewLayout.Grid("Họ và tên", "Vai trò", "Trạng thái", "Số điện thoại")),
            details);
        ViewLayout.Add(page, split, 632);
    }
}
