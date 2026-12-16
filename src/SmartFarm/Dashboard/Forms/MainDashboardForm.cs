using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Globalization;
using System.Windows.Forms;
using SmartFarm.Core.Common;
using SmartFarm.Features.Auth.Forms;
using SmartFarm.UI.Controls;
using SmartFarm.UI.Helpers;

namespace SmartFarm.Dashboard.Forms;

public partial class MainDashboardForm : Form
{
    private readonly Dictionary<string, UserControl> openedViews = new(StringComparer.Ordinal);
    private string currentRoute = string.Empty;
    private Timer? clockTimer;

    /// <summary>true nếu Dashboard đóng do người dùng chọn Đăng xuất (LoginForm sẽ hiện lại).</summary>
    public bool LogoutRequested { get; private set; }

    public MainDashboardForm()
    {
        bool designMode = LicenseManager.UsageMode == LicenseUsageMode.Designtime;
        if (!designMode && !AppSession.IsAuthenticated)
            throw new InvalidOperationException("Không thể mở màn hình chính khi chưa đăng nhập.");

        InitializeComponent();
        if (designMode) return;

        DoubleBuffered = true;
        UpdateClock();
        clockTimer = new Timer { Interval = 1000 };
        clockTimer.Tick += (_, _) => UpdateClock();
        clockTimer.Start();
        FormClosed += (_, _) => clockTimer?.Dispose();
        pnlSidebar.Navigate += Navigate;
        pnlSidebar.ChangePasswordRequested += ShowChangePasswordDialog;
        pnlSidebar.LogoutRequested += ConfirmLogout;
        FeaturePage.ScopeChanged += ApplyScopeHeader;
        FormClosed += (_, _) => FeaturePage.ScopeChanged -= ApplyScopeHeader;
        Shown += (_, _) => FitMinimumToWorkingArea();
        Navigate(AppRoutes.Dashboard);
    }

    private void UpdateClock()
    {
        TimeZoneInfo vietnamTimeZone = TimeZoneInfo.FindSystemTimeZoneById("SE Asia Standard Time");
        DateTime vietnamTime = TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, vietnamTimeZone);
        lblClockTime.Text = vietnamTime.ToString("HH:mm:ss", CultureInfo.InvariantCulture) + " · ICT";
        lblClockZone.Text = "UTC+07:00 · Asia/Ho_Chi_Minh";
    }

    private bool EnsureSession()
    {
        if (AppSession.CurrentUser is { TrangThai: true }) return true;
        LogoutRequested = true;
        Close();
        return false;
    }

    private void Navigate(string route)
    {
        if (!EnsureSession()) return;
        if (!AuthorizationService.CanAccess(route) || NavigationHelper.Find(route) is not NavigationItem page)
        {
            DenyAccess();
            return;
        }

        if (!openedViews.TryGetValue(route, out UserControl? view))
        {
            try { view = NavigationHelper.CreateView(route); }
            catch (UnauthorizedAccessException) { DenyAccess(); return; }
            view.Dock = DockStyle.Fill;
            view.Visible = false;
            openedViews.Add(route, view);
            pnlContent.Controls.Add(view);
        }

        pnlContent.SuspendLayout();
        try
        {
            // Giữ lại mỗi trang cho tới khi Dashboard đóng: không mất tab hoặc dữ liệu đang nhập.
            foreach (UserControl opened in openedViews.Values)
                if (!ReferenceEquals(opened, view)) opened.Visible = false;
            view.Visible = true;
            view.BringToFront();
            currentRoute = route;
            pnlSidebar.SelectItem(route);
            string title = NavigationHelper.DisplayTitle(page);
            lblPageTitle.Text = title;
            var user = AppSession.CurrentUser;
            ApplyScopeHeader();
            Text = "SmartFarm - " + title + " | " + user?.HoTen + " - " + user?.RoleDisplayName;
        }
        finally { pnlContent.ResumeLayout(true); }
    }

    private void ApplyScopeHeader()
    {
        if (IsDisposed) return;
        if (InvokeRequired)
        {
            BeginInvoke(ApplyScopeHeader);
            return;
        }

        lblScope.Text = FeaturePage.ScopeDescription();
        if (FeaturePage.ScopeHasActiveSeason is bool hasActiveSeason)
        {
            badgeScope.Text = hasActiveSeason ? "Đang trồng" : "Tạm nghỉ";
            badgeScope.Kind = hasActiveSeason ? BadgeKind.Success : BadgeKind.Neutral;
            badgeScope.Visible = true;
        }
        else
        {
            badgeScope.Visible = false;
        }
    }

    private void FitMinimumToWorkingArea()
    {
        var area = Screen.FromControl(this).WorkingArea;
        MinimumSize = new System.Drawing.Size(Math.Min(MinimumSize.Width, area.Width), Math.Min(MinimumSize.Height, area.Height));
    }

    private void DenyAccess()
    {
        MessageBox.Show(this, "Bạn không có quyền truy cập chức năng này.", "Không đủ quyền",
            MessageBoxButtons.OK, MessageBoxIcon.Warning);
        pnlSidebar.SelectItem(currentRoute);
    }

    private void ShowChangePasswordDialog()
    {
        if (!EnsureSession()) return;
        if (!AuthorizationService.HasPermission(Permission.ChangeOwnPassword)) { DenyAccess(); return; }
        using var dialog = new ChangePasswordDialog();
        dialog.ShowDialog(this);
    }

    private void ConfirmLogout()
    {
        DialogResult answer = MessageBox.Show(this, "Bạn có chắc chắn muốn đăng xuất?", "Đăng xuất",
            MessageBoxButtons.YesNo, MessageBoxIcon.Question);
        if (answer != DialogResult.Yes) return;
        AppSession.SignOut();
        FeaturePage.ClearScopeContext();
        LogoutRequested = true;
        Close();
    }
}
