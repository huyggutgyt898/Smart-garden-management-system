using System.Windows.Forms;
using SmartFarm.Core.Common;
using SmartFarm.UI.Controls;

namespace SmartFarm.Features.Auth.Views;

public partial class MembersView : UserControl
{
    public MembersView()
    {
        FeaturePage.Demand(Permission.ManageMembers);
        InitializeComponent();
        FeaturePage.Attach(this, "Nhân viên", "Quản lý thông tin nhân viên, tài khoản và phân công nhà kính.",
            new FeatureTab("Thông tin nhân viên", FeaturePage.PendingSection(
                "Thông tin gồm họ tên, email, số điện thoại và nhà kính được phân công.",
                new[] { "Mã nhân viên", "Họ và tên", "Email", "Số điện thoại", "Nhà kính", "Trạng thái" },
                "Thêm nhân viên", "Cập nhật thông tin", "Phân công nhà kính")),
            new FeatureTab("Tài khoản & phân quyền", new AccountsView()));
    }
}
