using SmartFarm.Core.Common;
using SmartFarm.Features.Auth.Services;
using SmartFarm.UI.Theme;
using Supabase.Gotrue.Mfa;
using System;
using System.ComponentModel;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
namespace SmartFarm.Features.Auth.Forms;

/// <summary>
/// Bước 2 của quên mật khẩu: nhập OTP + mật khẩu mới. Nhận email từ ForgotPasswordForm.
/// Form chỉ kiểm tra cơ bản rồi gọi AuthService.ResetPasswordAsync(email, otp, newPassword).
/// Kiểm tra OTP (đúng/hết hạn/đã dùng), hash mật khẩu mới và cập nhật database đều do AuthService xử lý.
/// </summary>
[DesignerCategory("Code")] // luôn mở bằng code, không mở Designer (UI dựng bằng code)
public partial class ResetPasswordForm : Form
{
    private readonly AuthService authService = new();
    private readonly string email;
    private CancellationTokenSource? resetCts;

    private readonly record struct BackendResult(bool IsSuccess, string Message);

    /// <summary>true khi người dùng muốn về màn hình đăng nhập (đã đặt lại xong hoặc bấm "Quay lại đăng nhập").</summary>
    public bool ReturnToLogin { get; private set; }

    /// <param name="email">Email đã nhập ở ForgotPasswordForm (định danh phiên đặt lại mật khẩu).</param>
    /// <param name="notice">Thông báo chung của backend sau khi yêu cầu gửi mã; null thì dùng câu mặc định.</param>
    public ResetPasswordForm(string email, string? notice = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(email);
        this.email = email.Trim();

        InitializeComponent();
        // Không khẳng định email có tồn tại: dùng thông báo chung của backend nếu có.
        lblNotice.Text = string.IsNullOrWhiteSpace(notice)
            ? "Nếu email " + this.email + " hợp lệ, mã xác nhận đã được gửi. Vui lòng kiểm tra hộp thư."
            : notice;

        btnReset.Click += OnResetClick;
        lnkBack.LinkClicked += (_, _) =>
        {
            ReturnToLogin = true;
            DialogResult = DialogResult.Cancel;
        };
        AcceptButton = btnReset;
        FormClosing += (_, _) => resetCts?.Cancel();
        Shown += (_, _) => txtOtp.Focus();
    }

    // async void chỉ dùng cho event handler của WinForms; mọi lỗi đều được xử lý bên trong ResetAsync.
    private async void OnResetClick(object? sender, EventArgs e) => await ResetAsync();

    private async Task ResetAsync()
    {
        if (!btnReset.Enabled) return; // chống double-click / Enter lặp

        string otp = txtOtp.Text.Trim();
        string newPassword = txtNewPassword.Text;
        string confirm = txtConfirmPassword.Text;

        // 1) Kiểm tra ở UI (AuthService vẫn kiểm tra lại ở backend).
        string? error = Validate(otp, newPassword, confirm, out Control? focus);
        if (error is not null)
        {
            ShowStatus(error, isError: true);
            focus?.Focus();
            return;
        }

        // 2) Khóa giao diện trong lúc chờ backend.
        SetBusy(true);
        ShowStatus("Đang đặt lại mật khẩu...", isError: false);
        using var cts = new CancellationTokenSource();
        resetCts = cts;
        BackendResult result;
        try
        {
            result = await CallResetAsync(otp, newPassword, cts.Token);
        }
        catch (OperationCanceledException)
        {
            return; // form đang đóng
        }
        finally
        {
            resetCts = null;
            if (!IsDisposed) SetBusy(false);
        }

        if (IsDisposed) return;

        // 3) Thất bại: hiện Result.Message (OTP sai / hết hạn / đã dùng...), giữ form để thử lại.
        if (!result.IsSuccess)
        {
            ShowStatus(string.IsNullOrWhiteSpace(result.Message)
                ? "Không thể đặt lại mật khẩu. Vui lòng thử lại." : result.Message, isError: true);
            return;
        }

        // 4) Thành công: thông báo rồi đóng để quay về LoginForm.
        ShowStatus(string.Empty, isError: false);
        MessageBox.Show(this,
            string.IsNullOrWhiteSpace(result.Message)
                ? "Đặt lại mật khẩu thành công. Vui lòng đăng nhập bằng mật khẩu mới."
                : result.Message,
            "Đặt lại mật khẩu", MessageBoxButtons.OK, MessageBoxIcon.Information);
        ReturnToLogin = true;
        DialogResult = DialogResult.OK;
    }

    /// <summary>
    /// Gọi AuthService.ResetPasswordAsync(email, otp, newPassword, cancellationToken) → Task&lt;Result&gt;.
    /// Gọi trực tiếp (không dùng dynamic) để thiếu phương thức sẽ báo lỗi ngay lúc build.
    /// </summary>
    private async Task<BackendResult> CallResetAsync(string otp, string newPassword, CancellationToken cancellationToken)
    {
        try
        {
            Result r = await authService.ResetPasswordAsync(email, otp, newPassword, cancellationToken);
            return new BackendResult(r.IsSuccess, r.Message);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            Debug.WriteLine("[ResetPasswordForm.CallResetAsync] " + ex.GetType().Name + ": " + ex.Message);
            return new BackendResult(false, "Đã xảy ra lỗi không mong muốn. Vui lòng thử lại sau.");
        }
    }

    private string? Validate(string otp, string newPassword, string confirm, out Control? focus)
    {
        focus = null;
        if (otp.Length == 0) { focus = txtOtp; return "Vui lòng nhập mã xác nhận."; }
        if (newPassword.Length == 0) { focus = txtNewPassword; return "Vui lòng nhập mật khẩu mới."; }
        if (newPassword.Length < Constants.PasswordMinLength)
        {
            focus = txtNewPassword;
            return "Mật khẩu mới phải có ít nhất " + Constants.PasswordMinLength + " ký tự.";
        }
        if (newPassword.Length > Constants.PasswordMaxLength)
        {
            focus = txtNewPassword;
            return "Mật khẩu mới không được dài quá " + Constants.PasswordMaxLength + " ký tự.";
        }
        if (confirm.Length == 0) { focus = txtConfirmPassword; return "Vui lòng nhập lại mật khẩu mới."; }
        if (!string.Equals(newPassword, confirm, StringComparison.Ordinal))
        {
            focus = txtConfirmPassword;
            return "Mật khẩu nhập lại không khớp.";
        }
        return null;
    }

    private void SetBusy(bool busy)
    {
        btnReset.Enabled = !busy;
        txtOtp.Enabled = !busy;
        txtNewPassword.Enabled = !busy;
        txtConfirmPassword.Enabled = !busy;
        lnkBack.Enabled = !busy;
        UseWaitCursor = busy;
    }

    private void ShowStatus(string message, bool isError)
    {
        lblStatus.ForeColor = isError ? AppColors.Error : AppColors.TextMuted;
        lblStatus.Text = message;
    }
}