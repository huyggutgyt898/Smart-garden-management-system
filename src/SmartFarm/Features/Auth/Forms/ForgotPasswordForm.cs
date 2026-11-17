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
/// Bước 1 của quên mật khẩu: nhập email và yêu cầu gửi mã xác nhận.
/// Form KHÔNG truy vấn user, KHÔNG tạo OTP, KHÔNG gửi email và KHÔNG đổi mật khẩu:
/// tất cả do AuthService.RequestPasswordResetAsync xử lý. Thành công thì mở ResetPasswordForm.
/// </summary>
[DesignerCategory("Code")] // luôn mở bằng code, không mở Designer (UI dựng bằng code)
public partial class ForgotPasswordForm : Form
{
    private static readonly Regex EmailRegex = new(@"^[^@\s]+@[^@\s]+\.[^@\s]+$",
        RegexOptions.Compiled | RegexOptions.CultureInvariant);
    private const int MaxEmailLength = 254;

    private readonly AuthService authService = new();
    private CancellationTokenSource? requestCts;

    private readonly record struct BackendResult(bool IsSuccess, string Message);

    public ForgotPasswordForm()
    {
        InitializeComponent();
        btnSend.Click += OnSendClick;
        lnkBack.LinkClicked += (_, _) => DialogResult = DialogResult.Cancel; // đóng form, LoginForm vẫn ở phía sau
        AcceptButton = btnSend;
        FormClosing += (_, _) => requestCts?.Cancel();
        Shown += (_, _) => txtEmail.Focus();
    }

    // async void chỉ dùng cho event handler của WinForms; mọi lỗi đều được xử lý bên trong SendAsync.
    private async void OnSendClick(object? sender, EventArgs e) => await SendAsync();

    private async Task SendAsync()
    {
        if (!btnSend.Enabled) return; // chống double-click / Enter lặp

        string email = txtEmail.Text.Trim();
        if (email.Length == 0)
        {
            ShowStatus("Vui lòng nhập email.", isError: true);
            txtEmail.Focus();
            return;
        }
        if (email.Length > MaxEmailLength || !EmailRegex.IsMatch(email))
        {
            ShowStatus("Email không đúng định dạng.", isError: true);
            txtEmail.Focus();
            return;
        }

        SetBusy(true);
        ShowStatus("Đang gửi mã xác nhận...", isError: false);
        using var cts = new CancellationTokenSource();
        requestCts = cts;
        BackendResult result;
        try
        {
            result = await CallRequestResetAsync(email, cts.Token);
        }
        catch (OperationCanceledException)
        {
            return; // form đang đóng
        }
        finally
        {
            requestCts = null;
            if (!IsDisposed) SetBusy(false);
        }

        if (IsDisposed) return;

        // Thất bại: hiện nguyên Result.Message của backend (không tự thêm thông tin về việc email có tồn tại hay không).
        if (!result.IsSuccess)
        {
            ShowStatus(string.IsNullOrWhiteSpace(result.Message)
                ? "Không thể gửi mã xác nhận. Vui lòng thử lại." : result.Message, isError: true);
            return;
        }

        // Thành công: luôn chuyển sang bước nhập OTP, kèm thông báo chung của backend.
        ShowStatus(string.Empty, isError: false);
        OpenResetForm(email, result.Message);
    }

    /// <summary>
    /// Gọi AuthService.RequestPasswordResetAsync(email, cancellationToken) → Task&lt;Result&gt;.
    /// Gọi trực tiếp (không dùng dynamic) để thiếu phương thức sẽ báo lỗi ngay lúc build.
    /// </summary>
    private async Task<BackendResult> CallRequestResetAsync(string email, CancellationToken cancellationToken)
    {
        try
        {
            Result r = await authService.RequestPasswordResetAsync(email, cancellationToken);
            return new BackendResult(r.IsSuccess, r.Message);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            Debug.WriteLine("[ForgotPasswordForm.CallRequestResetAsync] " + ex.GetType().Name + ": " + ex.Message);
            return new BackendResult(false, "Đã xảy ra lỗi không mong muốn. Vui lòng thử lại sau.");
        }
    }

    private void OpenResetForm(string email, string notice)
    {
        bool backToLogin;
        DialogResult outcome;
        Hide();
        try
        {
            using var reset = new ResetPasswordForm(email, notice);
            reset.ShowDialog(this);
            backToLogin = reset.ReturnToLogin;
            outcome = reset.DialogResult;
        }
        catch (Exception ex)
        {
            Debug.WriteLine("[ForgotPasswordForm.OpenResetForm] " + ex.GetType().Name + ": " + ex.Message);
            Show();
            ShowStatus("Không thể mở màn hình đặt lại mật khẩu. Vui lòng thử lại.", isError: true);
            return;
        }

        if (backToLogin)
        {
            // Đặt lại xong hoặc bấm "Quay lại đăng nhập": đóng luôn form này để về LoginForm.
            DialogResult = outcome == DialogResult.OK ? DialogResult.OK : DialogResult.Cancel;
            return;
        }

        // Người dùng đóng bằng nút X: ở lại để nhập lại email / yêu cầu mã mới.
        Show();
        Activate();
        txtEmail.Focus();
    }

    private void SetBusy(bool busy)
    {
        btnSend.Enabled = !busy;
        txtEmail.Enabled = !busy;
        lnkBack.Enabled = !busy;
        UseWaitCursor = busy;
    }

    private void ShowStatus(string message, bool isError)
    {
        lblStatus.ForeColor = isError ? AppColors.Error : AppColors.TextMuted;
        lblStatus.Text = message;
    }
}