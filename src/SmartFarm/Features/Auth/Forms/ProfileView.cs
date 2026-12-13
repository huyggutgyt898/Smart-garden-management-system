using System;
using System.Windows.Forms;
using SmartFarm.Core.Common;
using SmartFarm.Features.Auth.Models;
using SmartFarm.UI.Controls;
using SmartFarm.UI.Theme;

namespace SmartFarm.Features.Auth.Forms;

/// <summary>
/// Hiển thị hồ sơ của người đang đăng nhập (lấy từ AppSession, không truy cập database).
/// Họ tên và email được cập nhật qua EditProfileDialog; tên đăng nhập, vai trò, nhà kính và trạng thái chỉ đọc.
/// Không bao giờ hiển thị hash mật khẩu (AppSession vốn đã không giữ hash); đổi mật khẩu được giao cho ChangePasswordDialog.
/// </summary>
public partial class ProfileView : UserControl
{
    public ProfileView()
    {
        FeaturePage.Demand(Permission.ChangeOwnPassword);
        InitializeComponent();
        btnEditProfile.Click += OnEditProfileClick;
        btnChangePassword.Click += OnChangePasswordClick;
        // Nạp lại mỗi lần view hiện ra để luôn khớp với phiên đăng nhập hiện tại.
        VisibleChanged += (_, _) => { if (Visible) LoadProfile(); };
        Load += (_, _) => LoadProfile();
    }

    private void LoadProfile()
    {
        User? user = AppSession.CurrentUser;
        if (user is null)
        {
            ShowEmpty("Bạn chưa đăng nhập.");
            return;
        }

        lblFullName.Text = Display(user.HoTen);
        lblUsername.Text = Display(user.TenDangNhap);
        lblEmail.Text = Display(user.Email);
        lblRole.Text = user.RoleDisplayName;
        lblGreenhouse.Text = DescribeGreenhouse(user);
        lblAccountStatus.Text = user.TrangThai ? "Đang hoạt động" : "Đã bị khóa";
        lblAccountStatus.ForeColor = user.TrangThai ? AppColors.Primary : AppColors.Error;
        lblNotice.Text = string.Empty;
        btnEditProfile.Enabled = true;
        btnChangePassword.Enabled = true;
    }

    private void ShowEmpty(string message)
    {
        foreach (Label label in new[] { lblFullName, lblUsername, lblEmail, lblRole, lblGreenhouse, lblAccountStatus })
            label.Text = "—";
        lblAccountStatus.ForeColor = AppColors.TextPrimary;
        lblNotice.Text = message;
        btnEditProfile.Enabled = false;
        btnChangePassword.Enabled = false;
    }

    private static string Display(string? value) => string.IsNullOrWhiteSpace(value) ? "—" : value;

    // Hiện chưa có service tra tên nhà kính, nên chỉ hiển thị mã NhaKinhID đã có trong User.
    private static string DescribeGreenhouse(User user)
    {
        if (user.NhaKinhID is int id) return "Nhà kính #" + id;
        return user.IsAdmin ? "Tất cả nhà kính" : "Chưa được giao";
    }

    private void OnEditProfileClick(object? sender, EventArgs e)
    {
        User? user = AppSession.CurrentUser;
        if (user is null)
        {
            ShowEmpty("Bạn cần đăng nhập để chỉnh sửa hồ sơ.");
            return;
        }

        using var dialog = new EditProfileDialog(user);
        if (dialog.ShowDialog(FindForm()) == DialogResult.OK)
            LoadProfile();
    }

    private void OnChangePasswordClick(object? sender, EventArgs e)
    {
        if (!AppSession.IsLoggedIn)
        {
            ShowEmpty("Bạn cần đăng nhập để đổi mật khẩu.");
            return;
        }

        using var dialog = new ChangePasswordDialog();
        dialog.ShowDialog(FindForm());
        // Mật khẩu không nằm trong session nên không có gì để đồng bộ; nạp lại cho chắc.
        LoadProfile();
    }
}
