using System;
using System.ComponentModel;
using System.Windows.Forms;
using SmartFarm.Core.Common;
using SmartFarm.Dashboard.Views;
using SmartFarm.Features.Auth.Forms;
using SmartFarm.Features.Auth.Models;
using SmartFarm.Features.Auth.Views;
using SmartFarm.Features.Garden.Views;
using SmartFarm.Features.IoT.Views;
using SmartFarm.Features.Plants.Views;
using SmartFarm.Features.Tasks.Views;

namespace SmartFarm.Dashboard.Forms;

public partial class MainDashboardForm : Form
{
    private string currentRoute = AppRoutes.Dashboard;

    /// <summary>true nếu Dashboard đóng do người dùng chọn Đăng xuất (LoginForm sẽ hiện lại).</summary>
    public bool LogoutRequested { get; private set; }

    public MainDashboardForm()
    {
        bool designMode = LicenseManager.UsageMode == LicenseUsageMode.Designtime;
        if (!designMode && !AppSession.IsAuthenticated)
            throw new InvalidOperationException("Không thể mở màn hình chính khi chưa đăng nhập.");

        InitializeComponent();
        if (designMode) return;

        ShowCurrentUserInTitle();
        pnlSidebar.Navigate += Navigate;
        pnlSidebar.ChangePasswordRequested += ShowChangePasswordDialog;
        pnlSidebar.LogoutRequested += ConfirmLogout;
        Navigate(AppRoutes.Dashboard);
    }

    private void ShowCurrentUserInTitle()
    {
        User? user = AppSession.CurrentUser;
        if (user != null) Text += " | " + user.HoTen + " - " + user.RoleDisplayName;
    }

    private void Navigate(string route)
    {
        // Phiên đã mất (ví dụ SignOut ở nơi khác) => quay về màn hình đăng nhập.
        if (!AppSession.IsAuthenticated)
        {
            LogoutRequested = true;
            Close();
            return;
        }

        // Lớp bảo vệ theo route: kiểm tra quyền TRƯỚC khi tạo View, bất kể route đến từ Sidebar hay từ code.
        if (!AuthorizationService.CanAccess(route, AppSession.CurrentUser))
        {
            DenyAccess();
            return;
        }

        UserControl view;
        try
        {
            view = CreateView(route);
        }
        catch (UnauthorizedAccessException)
        {
            // View tự kiểm tra quyền thêm một lần nữa (lớp bảo vệ thứ hai).
            DenyAccess();
            return;
        }

        currentRoute = route;
        pnlSidebar.SelectItem(route);
        var old = pnlContent.Controls.Count > 0 ? pnlContent.Controls[0] : null;
        pnlContent.Controls.Clear();
        old?.Dispose();
        view.Dock = DockStyle.Fill;
        pnlContent.Controls.Add(view);
    }

    private static UserControl CreateView(string route) => route switch
    {
        AppRoutes.Dashboard => new OverviewView(),
        AppRoutes.Greenhouses => new GardenView(),
        AppRoutes.Members => new MembersView(),
        AppRoutes.Plants => new PlantsView(),
        AppRoutes.Tasks => new TasksView(),
        AppRoutes.IoT => new IoTDashboardView(),
        AppRoutes.Statistics => new StatisticsView(),
        AppRoutes.Accounts => new AccountsView(),
        _ => throw new UnauthorizedAccessException("Route không hợp lệ: " + route)
    };

    private void DenyAccess()
    {
        MessageBox.Show(this, "Bạn không có quyền truy cập chức năng này.", "Không đủ quyền",
            MessageBoxButtons.OK, MessageBoxIcon.Warning);
        pnlSidebar.SelectItem(currentRoute); // trả highlight về mục đang xem
    }

    private void ShowChangePasswordDialog()
    {
        using var dialog = new ChangePasswordDialog();
        dialog.ShowDialog(this);
    }

    private void ConfirmLogout()
    {
        DialogResult answer = MessageBox.Show(this, "Bạn có chắc chắn muốn đăng xuất?", "Đăng xuất",
            MessageBoxButtons.YesNo, MessageBoxIcon.Question);
        if (answer != DialogResult.Yes) return;

        AppSession.SignOut();
        LogoutRequested = true;
        Close();
    }
}
