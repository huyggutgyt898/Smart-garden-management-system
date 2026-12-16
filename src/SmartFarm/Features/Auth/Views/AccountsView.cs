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
        Controls.Add(FeaturePage.PendingSection(
            "Quản lý tên đăng nhập, hai vai trò Quản trị viên/Kỹ thuật viên và trạng thái tài khoản.",
            new[] { "Họ và tên", "Tên đăng nhập", "Email", "Vai trò", "Trạng thái", "Nhà kính" },
            "Phân quyền", "Khóa / mở tài khoản"));
    }
}
