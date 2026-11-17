using System;
using System.Drawing;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using SmartFarm.Core.Common;
using SmartFarm.Features.Auth.Services;
using SmartFarm.UI.Controls;
using SmartFarm.UI.Theme;

namespace SmartFarm.Features.Auth.Forms;

/// <summary>
/// Đổi mật khẩu của chính người đang đăng nhập (AppSession). Dialog chỉ validate đầu vào;
/// verify mật khẩu cũ, hash mật khẩu mới và cập nhật database do AuthService.ChangeOwnPasswordAsync đảm nhiệm.
/// (Backend đặt tên là ChangeOwnPasswordAsync, không phải ChangePasswordAsync.)
/// </summary>
public class ChangePasswordDialog : Form
{
    private readonly AuthService authService = new();
    private readonly AppTextBox txtCurrent = new() { UseSystemPasswordChar = true, MaxLength = Constants.PasswordMaxLength };
    private readonly AppTextBox txtNew = new() { UseSystemPasswordChar = true, MaxLength = Constants.PasswordMaxLength };
    private readonly AppTextBox txtConfirm = new() { UseSystemPasswordChar = true, MaxLength = Constants.PasswordMaxLength };
    private readonly Label lblStatus = new()
    {
        Dock = DockStyle.Bottom,
        Height = 42,
        Font = AppFonts.Small,
        ForeColor = AppColors.Error,
        TextAlign = ContentAlignment.MiddleLeft
    };
    private readonly AppButton btnSave = new() { Text = "Đổi mật khẩu", Width = 150 };
    private readonly AppButton btnCancel = new() { Text = "Hủy", Kind = ButtonKind.Secondary, Width = 110 };
    private CancellationTokenSource? saveCts;

    public ChangePasswordDialog()
    {
        Text = "Đổi mật khẩu";
        Icon = UiAssets.CreateAppIcon();
        AutoScaleMode = AutoScaleMode.Dpi;
        AutoScaleDimensions = new SizeF(96F, 96F);
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        ShowInTaskbar = false;
        StartPosition = FormStartPosition.CenterParent;
        BackColor = AppColors.Card;
        Padding = new Padding(20, 16, 20, 8);
        ClientSize = new Size(440, 400);

        var fields = ViewLayout.Form(
            ("Mật khẩu hiện tại", txtCurrent),
            ("Mật khẩu mới (tối thiểu " + Constants.PasswordMinLength + " ký tự)", txtNew),
            ("Xác nhận mật khẩu mới", txtConfirm));
        var actions = ViewLayout.Actions(btnSave, btnCancel);

        Controls.Add(fields);      // Fill
        Controls.Add(lblStatus);   // Bottom
        Controls.Add(actions);     // Bottom (sát đáy)

        AcceptButton = btnSave;
        CancelButton = btnCancel;
        btnSave.Click += OnSaveClick;
        btnCancel.Click += (_, _) => Close();
        FormClosing += (_, _) => saveCts?.Cancel();
        Shown += (_, _) => EnsureSignedIn();
    }

    /// <summary>Dialog chỉ có nghĩa khi có người đang đăng nhập; nếu không thì đóng ngay.</summary>
    private void EnsureSignedIn()
    {
        if (AppSession.IsLoggedIn)
        {
            txtCurrent.Focus();
            return;
        }

        MessageBox.Show(this, "Bạn cần đăng nhập để đổi mật khẩu.", Constants.AppName,
            MessageBoxButtons.OK, MessageBoxIcon.Warning);
        DialogResult = DialogResult.Cancel;
        Close();
    }

    // async void chỉ dùng cho event handler; SaveAsync tự xử lý mọi lỗi.
    private async void OnSaveClick(object? sender, EventArgs e) => await SaveAsync();

    private async Task SaveAsync()
    {
        if (!btnSave.Enabled) return;

        // AuthService vẫn kiểm tra lại phiên đăng nhập; đây chỉ là chặn sớm ở UI.
        if (!AppSession.IsLoggedIn)
        {
            EnsureSignedIn();
            return;
        }

        (string? error, Control? focus) = ValidateInput(txtCurrent.Text, txtNew.Text, txtConfirm.Text);
        if (error is not null)
        {
            ShowError(error);
            focus?.Focus();
            return;
        }

        SetBusy(true);
        lblStatus.Text = string.Empty;
        using var cts = new CancellationTokenSource();
        saveCts = cts;
        Result result;
        try
        {
            result = await authService.ChangeOwnPasswordAsync(txtCurrent.Text, txtNew.Text, cts.Token);
        }
        catch (OperationCanceledException)
        {
            return; // dialog đang đóng
        }
        finally
        {
            saveCts = null;
            if (!IsDisposed) SetBusy(false);
        }

        if (IsDisposed) return;
        if (!result.IsSuccess)
        {
            HandleFailure(result);
            return;
        }

        MessageBox.Show(this, "Đổi mật khẩu thành công.", Constants.AppName, MessageBoxButtons.OK, MessageBoxIcon.Information);
        DialogResult = DialogResult.OK;
        Close();
    }

    private (string? Error, Control? Focus) ValidateInput(string current, string newPassword, string confirm)
    {
        if (current.Length == 0)
            return ("Vui lòng nhập mật khẩu hiện tại.", txtCurrent);
        if (newPassword.Length == 0)
            return ("Vui lòng nhập mật khẩu mới.", txtNew);
        if (newPassword.Length < Constants.PasswordMinLength)
            return ("Mật khẩu mới phải có ít nhất " + Constants.PasswordMinLength + " ký tự.", txtNew);
        if (newPassword.Length > Constants.PasswordMaxLength)
            return ("Mật khẩu mới không được dài quá " + Constants.PasswordMaxLength + " ký tự.", txtNew);
        if (confirm.Length == 0)
            return ("Vui lòng nhập lại mật khẩu mới.", txtConfirm);
        if (newPassword != confirm)
            return ("Mật khẩu mới và phần xác nhận không khớp.", txtConfirm);
        return (null, null);
    }

    private void HandleFailure(Result result)
    {
        ShowError(result.Error);
        switch (result.ErrorKind)
        {
            case ResultErrorKind.InvalidCredentials: // mật khẩu hiện tại sai
                txtCurrent.Clear();
                txtCurrent.Focus();
                break;
            case ResultErrorKind.Unauthorized:       // phiên không còn hiệu lực
                MessageBox.Show(this, result.Message, Constants.AppName, MessageBoxButtons.OK, MessageBoxIcon.Warning);
                DialogResult = DialogResult.Cancel;
                Close();
                break;
            default:
                txtNew.Focus();
                break;
        }
    }

    private void SetBusy(bool busy)
    {
        btnSave.Enabled = !busy;
        btnCancel.Enabled = !busy;
        txtCurrent.Enabled = !busy;
        txtNew.Enabled = !busy;
        txtConfirm.Enabled = !busy;
        UseWaitCursor = busy;
    }

    private void ShowError(string message) => lblStatus.Text = message;
}