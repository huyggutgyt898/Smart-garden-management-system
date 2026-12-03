using System;
using System.ComponentModel;
using System.Diagnostics;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using SmartFarm.Core.Common;
using SmartFarm.Features.Auth.Services;
using SmartFarm.UI.Theme;
namespace SmartFarm.Features.Auth.Forms;

/// <summary>
/// Màn hình đăng ký. Chỉ lo giao diện: đọc ô nhập, kiểm tra cơ bản, gọi AuthService.RegisterAsync, hiện kết quả.
/// Kiểm tra trùng username/email, hash mật khẩu, gán vai trò và lưu database đều do AuthService đảm nhiệm.
/// Form KHÔNG gửi vai trò: tài khoản đăng ký luôn là RoleEnum.Technician do AuthService quyết định.
/// </summary>
[DesignerCategory("Code")] // luôn mở bằng code, không mở Designer (UI dựng bằng code)
public partial class RegisterForm : Form
{
    private static readonly Regex EmailRegex = new(@"^[^@\s]+@[^@\s]+\.[^@\s]+$",
        RegexOptions.Compiled | RegexOptions.CultureInvariant);
    private const int MaxEmailLength = 254;

    private readonly AuthService authService = new();
    private CancellationTokenSource? registerCts;

    private readonly record struct BackendResult(bool IsSuccess, string Message);

    public RegisterForm()
    {
        InitializeComponent();
        btnRegister.Click += OnRegisterClick;
        lnkLogin.LinkClicked += (_, _) => DialogResult = DialogResult.Cancel; // đóng form, LoginForm vẫn ở phía sau
        AcceptButton = btnRegister;
        FormClosing += (_, _) => registerCts?.Cancel();
        Shown += (_, _) => txtFullName.Focus();
    }

    // async void chỉ dùng cho event handler của WinForms; mọi lỗi đều được xử lý bên trong RegisterAsync.
    private async void OnRegisterClick(object? sender, EventArgs e) => await RegisterAsync();

    private async Task RegisterAsync()
    {
        if (!btnRegister.Enabled) return; // chống double-click / Enter lặp

        string fullName = txtFullName.Text.Trim();
        string username = txtUsername.Text.Trim();
        string email = txtEmail.Text.Trim();
        string password = txtPassword.Text;
        string confirm = txtConfirmPassword.Text;

        // 1) Kiểm tra ở UI (AuthService vẫn kiểm tra lại toàn bộ ở backend).
        string? error = Validate(fullName, username, email, password, confirm, out Control? focus);
        if (error is not null)
        {
            ShowStatus(error, isError: true);
            focus?.Focus();
            return;
        }

        // 2) Khóa giao diện trong lúc chờ backend.
        SetBusy(true);
        ShowStatus("Đang đăng ký...", isError: false);
        using var cts = new CancellationTokenSource();
        registerCts = cts;
        BackendResult result;
        try
        {
            result = await CallRegisterAsync(fullName, username, email, password, cts.Token);
        }
        catch (OperationCanceledException)
        {
            return; // form đang đóng
        }
        finally
        {
            registerCts = null;
            if (!IsDisposed) SetBusy(false);
        }

        if (IsDisposed) return;

        // 3) Thất bại: hiện Result.Message, giữ nguyên form để người dùng sửa.
        if (!result.IsSuccess)
        {
            ShowStatus(string.IsNullOrWhiteSpace(result.Message)
                ? "Không thể đăng ký. Vui lòng thử lại." : result.Message, isError: true);
            return;
        }

        // 4) Thành công: thông báo rồi đóng form để quay lại LoginForm.
        ShowStatus(string.Empty, isError: false);
        MessageBox.Show(this,
            string.IsNullOrWhiteSpace(result.Message)
                ? "Đăng ký tài khoản thành công. Vui lòng đăng nhập để tiếp tục."
                : result.Message,
            "Đăng ký thành công", MessageBoxButtons.OK, MessageBoxIcon.Information);
        DialogResult = DialogResult.OK;
    }

    /// <summary>
    /// Gọi AuthService.RegisterAsync(fullName, username, email, password, cancellationToken) → Task&lt;Result&gt;.
    /// Gọi trực tiếp (không dùng dynamic) để thiếu phương thức sẽ báo lỗi ngay lúc build.
    /// </summary>
    private async Task<BackendResult> CallRegisterAsync(string fullName, string username, string email,
        string password, CancellationToken cancellationToken)
    {
        try
        {
            Result r = await authService.RegisterAsync(fullName, username, email, password, cancellationToken);
            return new BackendResult(r.IsSuccess, r.Message);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            Debug.WriteLine("[RegisterForm.CallRegisterAsync] " + ex.GetType().Name + ": " + ex.Message);
            return new BackendResult(false, "Đã xảy ra lỗi không mong muốn. Vui lòng thử lại sau.");
        }
    }

    private string? Validate(string fullName, string username, string email,
        string password, string confirm, out Control? focus)
    {
        focus = null;
        if (fullName.Length == 0) { focus = txtFullName; return "Vui lòng nhập họ và tên."; }
        if (username.Length == 0) { focus = txtUsername; return "Vui lòng nhập tên đăng nhập."; }
        if (email.Length == 0) { focus = txtEmail; return "Vui lòng nhập email."; }
        if (!IsValidEmail(email)) { focus = txtEmail; return "Email không đúng định dạng."; }
        if (password.Length == 0) { focus = txtPassword; return "Vui lòng nhập mật khẩu."; }
        if (password.Length < Constants.PasswordMinLength)
        {
            focus = txtPassword;
            return "Mật khẩu phải có ít nhất " + Constants.PasswordMinLength + " ký tự.";
        }
        if (password.Length > Constants.PasswordMaxLength)
        {
            focus = txtPassword;
            return "Mật khẩu không được dài quá " + Constants.PasswordMaxLength + " ký tự.";
        }
        if (confirm.Length == 0) { focus = txtConfirmPassword; return "Vui lòng nhập lại mật khẩu."; }
        if (!string.Equals(password, confirm, StringComparison.Ordinal))
        {
            focus = txtConfirmPassword;
            return "Mật khẩu nhập lại không khớp.";
        }
        return null;
    }

    private static bool IsValidEmail(string email) =>
        email.Length <= MaxEmailLength && EmailRegex.IsMatch(email);

    private void SetBusy(bool busy)
    {
        btnRegister.Enabled = !busy;
        txtFullName.Enabled = !busy;
        txtUsername.Enabled = !busy;
        txtEmail.Enabled = !busy;
        txtPassword.Enabled = !busy;
        txtConfirmPassword.Enabled = !busy;
        lnkLogin.Enabled = !busy;
        UseWaitCursor = busy;
    }

    private void ShowStatus(string message, bool isError)
    {
        lblStatus.ForeColor = isError ? AppColors.Error : AppColors.TextMuted;
        lblStatus.Text = message;
    }
}