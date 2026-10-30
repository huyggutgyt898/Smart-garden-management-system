using System.Windows.Forms;
using SmartFarm.Core.Common;
using SmartFarm.UI.Controls;

namespace SmartFarm.Features.Auth.Views;

/// <summary>Phần quản lý tài khoản được nhúng trong trang Nhân viên, không tạo mục menu trùng.</summary>
public partial class AccountsView : UserControl
{
    public AccountsView()
    {
        FeaturePage.Demand(Permission.ManageAccounts);
        InitializeComponent();
        Dock = DockStyle.Fill;
        // Đường gọi cũ dùng cùng trang dữ liệu thật, không có bộ quản trị tài khoản thứ hai.
        Controls.Add(new MembersView { Dock = DockStyle.Fill });
    }
}
