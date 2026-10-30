using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using SmartFarm.Core.Common;
using SmartFarm.Dashboard.Services;
using SmartFarm.Features.Auth.Forms;
using SmartFarm.Features.Auth.Views;
using SmartFarm.Features.Garden.Views;
using SmartFarm.UI.Controls;
using SmartFarm.UI.Helpers;

namespace SmartFarm.Dashboard.Forms;

public partial class MainDashboardForm : Form
{
    private readonly Dictionary<string, UserControl> openedViews = new(StringComparer.Ordinal);
    private string currentRoute = string.Empty;
    private readonly DashboardServices services;
    private readonly CancellationTokenSource lifetime = new();
    private readonly System.Windows.Forms.Timer sessionTimer = new() { Interval = 15_000 };
    private Task<bool>? pendingValidation;
    private bool closingSession;
    private bool resourcesReleased;
    private int navigationVersion;

    /// <summary>true nếu Dashboard đóng do người dùng chọn Đăng xuất (LoginForm sẽ hiện lại).</summary>
    public bool LogoutRequested { get; private set; }

    public MainDashboardForm() : this(new DashboardServices()) { }

    public MainDashboardForm(DashboardServices services)
    {
        bool designMode = LicenseManager.UsageMode == LicenseUsageMode.Designtime;
        if (!designMode && !AppSession.IsAuthenticated)
            throw new InvalidOperationException("Không thể mở màn hình chính khi chưa đăng nhập.");

        this.services = services ?? throw new ArgumentNullException(nameof(services));
        InitializeComponent();
        if (designMode) return;

        DoubleBuffered = true;
        pnlSidebar.Navigate += Navigate;
        pnlSidebar.ChangePasswordRequested += ShowChangePasswordDialog;
        pnlSidebar.LogoutRequested += ConfirmLogout;
        sessionTimer.Tick += async (_, _) => await CheckSessionAsync();
        Shown += (_, _) => { FitMinimumToWorkingArea(); sessionTimer.Start(); Navigate(AppRoutes.Dashboard); };
        Activated += async (_, _) => await CheckSessionAsync();
    }

    private Task<bool> CheckSessionAsync() => closingSession || resourcesReleased
        ? Task.FromResult(false) : pendingValidation ??= ValidateSessionAsync();

    private async Task<bool> ValidateSessionAsync()
    {
        // Yield để pendingValidation luôn được gán trước khi finally xóa, kể cả phiên đã kết thúc.
        await Task.Yield();
        try
        {
            // Tắt UI trong khi chưa xác minh được quyền, kể cả khi kiểm tra định kỳ bị chậm.
            pnlContent.Visible = false;
            pnlSidebar.Enabled = false;
            using var checkTimeout = CancellationTokenSource.CreateLinkedTokenSource(lifetime.Token);
            checkTimeout.CancelAfter(TimeSpan.FromSeconds(10));
            Result result = await services.Auth.ValidateCurrentSessionAsync(checkTimeout.Token);
            if (IsDisposed || closingSession) return false;
            if (result.IsSuccess)
            {
                pnlContent.Visible = true;
                pnlSidebar.Enabled = true;
                lblScope.Text = FeaturePage.ScopeDescription();
                return true;
            }
            pnlContent.Visible = false;
            pnlSidebar.Enabled = false;
            if (result.ErrorKind is ResultErrorKind.Unauthorized or ResultErrorKind.AccountLocked
                or ResultErrorKind.InvalidRole or ResultErrorKind.GreenhouseNotAssigned)
            {
                closingSession = true;
                sessionTimer.Stop();
                LogoutRequested = true;
                MessageBox.Show(this, result.Message, "Phiên đăng nhập", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                Close();
            }
            else
            {
                // Không dùng quyền cache trong lúc mất DB. Timer vẫn thử lại, UI không bị block luồng.
                lblScope.Text = result.Message + " Đang tạm dừng truy cập; sẽ tự kiểm tra lại.";
            }
            return false;
        }
        catch (OperationCanceledException)
        {
            if (!IsDisposed && !closingSession) lblScope.Text = "Quá thời gian kiểm tra phiên. Đang tạm dừng truy cập và sẽ thử lại.";
            return false;
        }
        catch (Exception)
        {
            if (!IsDisposed) { pnlContent.Visible = false; pnlSidebar.Enabled = false; lblScope.Text = "Không thể kiểm tra phiên. Đang tạm dừng truy cập."; }
            return false;
        }
        finally { pendingValidation = null; }
    }

    private async void Navigate(string route)
    {
        int version = ++navigationVersion;
        if (!await CheckSessionAsync() || IsDisposed || version != navigationVersion) return;
        if (!AuthorizationService.CanAccess(route) || NavigationHelper.Find(route) is not NavigationItem page)
        {
            DenyAccess();
            return;
        }

        bool reused = openedViews.TryGetValue(route, out UserControl? view);
        if (!reused)
        {
            try { view = NavigationHelper.CreateView(route, services); }
            catch (UnauthorizedAccessException) { DenyAccess(); return; }
            catch (Exception) { MessageBox.Show(this, "Không thể mở chức năng. Hãy thử lại.", "SmartFarm", MessageBoxButtons.OK, MessageBoxIcon.Error); return; }
            if (view is null) return;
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
            view!.Visible = true;
            view.BringToFront();
            currentRoute = route;
            pnlSidebar.SelectItem(route);
            lblPageTitle.Text = page.Title;
            lblScope.Text = FeaturePage.ScopeDescription();
            var user = AppSession.CurrentUser;
            Text = "SmartFarm - " + page.Title + " | " + user?.HoTen + " - " + user?.RoleDisplayName;
        }
        finally { pnlContent.ResumeLayout(true); }
        // Trang đã mở phải đọc lại dữ liệu thật khi trở lại từ module còn lại.
        if (reused)
        {
            try
            {
                if (view is MembersView members) await members.RefreshAsync();
                else if (view is GardenView gardens) await gardens.RefreshAsync();
            }
            catch (OperationCanceledException) { }
            catch (Exception) { if (!IsDisposed) lblScope.Text = "Không thể làm mới dữ liệu. Hãy bấm Làm mới."; }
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

    private async void ShowChangePasswordDialog()
    {
        if (!await CheckSessionAsync() || IsDisposed) return;
        if (!AuthorizationService.HasPermission(Permission.ChangeOwnPassword)) { DenyAccess(); return; }
        using var dialog = new ChangePasswordDialog();
        dialog.ShowDialog(this);
    }

    private void ReleaseDashboardResources()
    {
        if (resourcesReleased) return;
        resourcesReleased = true;
        closingSession = true;
        lifetime.Cancel();
        sessionTimer.Stop();
        sessionTimer.Dispose();
        lifetime.Dispose();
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
