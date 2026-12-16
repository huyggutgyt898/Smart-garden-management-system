using System;
using System.Diagnostics;
using System.Drawing;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using SmartFarm.Core.Common;
using SmartFarm.Dashboard.Forms;
using SmartFarm.Features.Auth.Models;
using SmartFarm.Features.Auth.Services;
using SmartFarm.UI.Theme;
namespace SmartFarm.Features.Auth.Forms;

/// <summary>
/// Màn hình đăng nhập. Chỉ lo phần giao diện: đọc ô nhập, kiểm tra rỗng, gọi AuthService, hiển thị kết quả
/// và điều hướng. Xác thực, hash mật khẩu, truy cập database và thiết lập AppSession đều do AuthService đảm nhiệm.
/// </summary>
[System.ComponentModel.DesignerCategory("Code")] // luôn mở bằng code, không mở Designer (UI dựng bằng code)
public partial class LoginForm : Form
{
    // ForgotPasswordForm / RegisterForm nằm ở file khác. Mở bằng tên kiểu để LoginForm vẫn biên dịch được
    // khi các form đó chưa hoàn thành; khi chúng đã có, có thể đổi thành "new ForgotPasswordForm()" / "new RegisterForm()".
    private const string ForgotPasswordFormTypeName = "SmartFarm.Features.Auth.Forms.ForgotPasswordForm";
    private const string RegisterFormTypeName = "SmartFarm.Features.Auth.Forms.RegisterForm";

    private readonly AuthService authService = new();
    private CancellationTokenSource? loginCts;

    public LoginForm()
    {
        InitializeComponent();
        btnLogin.Click += OnLoginClick;
        btnTogglePasswordVisibility.Click += (_, _) =>
            SetPasswordVisibility(txtPassword.UseSystemPasswordChar);
        lnkForgotPassword.LinkClicked += (_, _) => OpenAuthForm(ForgotPasswordFormTypeName, "Quên mật khẩu");
        lnkRegister.LinkClicked += (_, _) => OpenAuthForm(RegisterFormTypeName, "Đăng ký");
        AcceptButton = btnLogin;
        txtPassword.UseSystemPasswordChar = true;
        Shown += (_, _) => FitToWorkingArea();
        FormClosing += (_, _) => loginCts?.Cancel();
    }

    private void FitToWorkingArea()
    {
        var area = Screen.FromControl(this).WorkingArea;
        int maxWidth = Math.Max(280, area.Width - 24);
        int maxHeight = Math.Max(300, area.Height - 24);
        MinimumSize = new Size(Math.Min(780, maxWidth), Math.Min(530, maxHeight));
        Size = new Size(Math.Min(Width, maxWidth), Math.Min(Height, maxHeight));
        Location = new Point(area.Left + (area.Width - Width) / 2,
            area.Top + (area.Height - Height) / 2);
    }

    // async void chỉ dùng cho event handler của WinForms; mọi lỗi đều được xử lý bên trong LoginAsync.
    private async void OnLoginClick(object? sender, EventArgs e) => await LoginAsync();

    private async Task LoginAsync()
    {
        if (!btnLogin.Enabled) return; // chống double-click / Enter lặp

        // 1) Validate rỗng ở UI (AuthService vẫn kiểm tra lại ở backend).
        string username = txtUsername.Text.Trim();
        string password = txtPassword.Text;
        if (username.Length == 0)
        {
            ShowStatus("Vui lòng nhập tài khoản.", isError: true);
            txtUsername.Focus();
            return;
        }
        if (password.Length == 0)
        {
            ShowStatus("Vui lòng nhập mật khẩu.", isError: true);
            txtPassword.Focus();
            return;
        }

        // 2) Khóa giao diện trong lúc chờ AuthService.
        SetBusy(true);
        ShowStatus("Đang đăng nhập...", isError: false);
        using var cts = new CancellationTokenSource();
        loginCts = cts;
        Result<User> result;
        try
        {
            // 3) Toàn bộ xác thực nằm trong AuthService; thành công thì AuthService đã tự gọi AppSession.SignIn.
            result = await authService.LoginAsync(username, password, cts.Token);
        }
        catch (OperationCanceledException)
        {
            return; // form đang đóng
        }
        finally
        {
            loginCts = null;
            if (!IsDisposed) SetBusy(false);
        }

        if (IsDisposed) return;

        // 4) Thất bại: hiện Result.Message, giữ nguyên LoginForm.
        if (!result.IsSuccess)
        {
            HandleLoginFailure(result);
            return;
        }

        // 5) Thành công: chỉ điều hướng, không đụng vào AppSession.
        ShowStatus(string.Empty, isError: false);
        OpenDashboard();
    }

    private void HandleLoginFailure(Result<User> result)
    {
        ShowStatus(string.Empty, isError: false); // xóa dòng "Đang đăng nhập..."
        txtPassword.Clear();
        SetPasswordVisibility(false);

        // Thông điệp lấy nguyên từ AuthService (Result.Message).
        // Lỗi hệ thống (cấu hình, database, bất ngờ) dùng biểu tượng lỗi; còn lại là cảnh báo.
        MessageBoxIcon icon = result.ErrorKind switch
        {
            ResultErrorKind.Configuration or ResultErrorKind.DatabaseUnavailable
                or ResultErrorKind.DatabaseError or ResultErrorKind.Unexpected => MessageBoxIcon.Error,
            _ => MessageBoxIcon.Warning
        };
        MessageBox.Show(this, result.Message, "Không thể đăng nhập", MessageBoxButtons.OK, icon);

        (result.ErrorKind == ResultErrorKind.InvalidCredentials ? txtPassword : txtUsername).Focus();
    }

    private void SetBusy(bool busy)
    {
        btnLogin.Enabled = !busy;
        txtUsername.Enabled = !busy;
        txtPassword.Enabled = !busy;
        btnTogglePasswordVisibility.Enabled = !busy;
        lnkForgotPassword.Enabled = !busy;
        lnkRegister.Enabled = !busy;
        UseWaitCursor = busy;
    }

    private void SetPasswordVisibility(bool visible)
    {
        int selectionStart = txtPassword.SelectionStart;
        int selectionLength = txtPassword.SelectionLength;
        txtPassword.UseSystemPasswordChar = !visible;
        btnTogglePasswordVisibility.SetPasswordVisible(visible);
        txtPassword.SelectionStart = Math.Min(selectionStart, txtPassword.TextLength);
        txtPassword.SelectionLength = Math.Min(selectionLength, txtPassword.TextLength - txtPassword.SelectionStart);
    }

    private void ShowStatus(string message, bool isError)
    {
        lblStatus.ForeColor = isError ? AppColors.Error : AppColors.TextMuted;
        lblStatus.Text = message;
    }

    private void OpenDashboard()
    {
        // Chỉ đọc trạng thái phiên (do AuthService thiết lập); không tự SignIn lại.
        if (!AppSession.IsLoggedIn)
        {
            MessageBox.Show(this, "Phiên đăng nhập không hợp lệ. Vui lòng đăng nhập lại.", "SmartFarm",
                MessageBoxButtons.OK, MessageBoxIcon.Error);
            return;
        }

        bool loggedOut = false;
        Hide();
        try
        {
            using var dashboard = new MainDashboardForm();
            dashboard.ShowDialog(this);
            loggedOut = dashboard.LogoutRequested;
        }
        catch (Exception ex)
        {
            // Không nuốt lỗi: ghi log kỹ thuật, báo người dùng bằng tiếng Việt, rồi quay lại màn hình đăng nhập.
            Debug.WriteLine("[LoginForm.OpenDashboard] " + ex.GetType().Name + ": " + ex.Message);
            MessageBox.Show(this, "Không thể mở màn hình chính. Vui lòng thử lại.", "SmartFarm",
                MessageBoxButtons.OK, MessageBoxIcon.Error);
            loggedOut = true; // quay lại màn hình đăng nhập thay vì để form bị ẩn
        }
        finally
        {
            AppSession.SignOut(); // dù thoát bằng cách nào cũng không giữ người dùng cũ
        }

        if (loggedOut)
            ResetForNewLogin();
        else
            Close();
    }

    private void ResetForNewLogin()
    {
        txtUsername.Clear();
        txtPassword.Clear();
        SetPasswordVisibility(false);
        ShowStatus(string.Empty, isError: false);
        Show();
        Activate();
        txtUsername.Focus();
    }

    /// <summary>Mở form xác thực phụ (Quên mật khẩu / Đăng ký) dạng modal, LoginForm vẫn nằm phía sau.</summary>
    private void OpenAuthForm(string formTypeName, string featureName)
    {
        if (!btnLogin.Enabled) return; // đang đăng nhập dở thì không mở form khác

        Type? formType = typeof(LoginForm).Assembly.GetType(formTypeName);
        if (formType is null || !typeof(Form).IsAssignableFrom(formType)
            || formType.GetConstructor(Type.EmptyTypes) is null)
        {
            MessageBox.Show(this, "Chức năng \"" + featureName + "\" hiện chưa khả dụng.", "SmartFarm",
                MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        try
        {
            using var form = (Form)Activator.CreateInstance(formType)!;
            form.ShowDialog(this);
        }
        catch (Exception ex)
        {
            Debug.WriteLine("[LoginForm.OpenAuthForm] " + ex.GetType().Name + ": " + ex.Message);
            MessageBox.Show(this, "Không thể mở màn hình \"" + featureName + "\". Vui lòng thử lại.", "SmartFarm",
                MessageBoxButtons.OK, MessageBoxIcon.Error);
        }

        if (!IsDisposed) txtUsername.Focus();
    }
}

internal sealed class PasswordVisibilityButton : Button
{
    public bool IsPasswordVisible { get; private set; }

    public PasswordVisibilityButton()
    {
        FlatStyle = FlatStyle.Flat;
        FlatAppearance.BorderSize = 0;
        BackColor = AppColors.Card;
        ForeColor = AppColors.TextMuted;
        Cursor = Cursors.Hand;
        TabStop = true;
        AccessibleRole = AccessibleRole.PushButton;
        SetPasswordVisible(false);
        MouseEnter += (_, _) => ForeColor = AppColors.TextPrimary;
        MouseLeave += (_, _) => ForeColor = AppColors.TextMuted;
    }

    public void SetPasswordVisible(bool visible)
    {
        IsPasswordVisible = visible;
        AccessibleName = visible ? "Ẩn mật khẩu" : "Hiện mật khẩu";
        AccessibleDescription = visible
            ? "Ẩn nội dung mật khẩu đang hiển thị."
            : "Hiển thị nội dung mật khẩu.";
        Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        e.Graphics.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;

        float centerX = ClientSize.Width / 2f;
        float centerY = ClientSize.Height / 2f;
        float left = centerX - 9;
        float right = centerX + 9;
        using var pen = new Pen(ForeColor, 1.5f);
        using var pupil = new SolidBrush(ForeColor);
        using var eye = new System.Drawing.Drawing2D.GraphicsPath();
        eye.AddBezier(left, centerY, centerX - 5, centerY - 6, centerX + 5, centerY - 6, right, centerY);
        eye.AddBezier(right, centerY, centerX + 5, centerY + 6, centerX - 5, centerY + 6, left, centerY);
        e.Graphics.DrawPath(pen, eye);
        e.Graphics.FillEllipse(pupil, centerX - 2, centerY - 2, 4, 4);

        if (IsPasswordVisible)
            e.Graphics.DrawLine(pen, left + 1, centerY + 7, right - 1, centerY - 7);
    }
}