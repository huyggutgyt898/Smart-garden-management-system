using System;
using System.Drawing;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using SmartFarm.Core.Common;
using SmartFarm.Features.Auth.Models;
using SmartFarm.Features.Auth.Services;
using SmartFarm.UI.Controls;
using SmartFarm.UI.Theme;

namespace SmartFarm.Features.Auth.Forms;

public sealed class EditProfileDialog : Form
{
    private readonly AuthService authService = new();
    private readonly AppTextBox txtFullName = new() { MaxLength = 100 };
    private readonly AppTextBox txtEmail = new() { MaxLength = 254 };
    private readonly Label lblStatus = new()
    {
        Dock = DockStyle.Bottom,
        Height = 42,
        Font = AppFonts.Small,
        ForeColor = AppColors.Error,
        TextAlign = ContentAlignment.MiddleLeft
    };
    private readonly AppButton btnSave = new() { Text = "Lưu thay đổi", Width = 150 };
    private readonly AppButton btnCancel = new() { Text = "Hủy", Kind = ButtonKind.Secondary, Width = 110 };
    private CancellationTokenSource? saveCts;

    public EditProfileDialog(User user)
    {
        ArgumentNullException.ThrowIfNull(user);

        Text = "Chỉnh sửa hồ sơ";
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
        ClientSize = new Size(460, 360);

        txtFullName.Text = user.HoTen;
        txtEmail.Text = user.Email;

        var fields = ViewLayout.Form(
            ("Họ và tên", txtFullName),
            ("Email", txtEmail));
        var actions = ViewLayout.Actions(btnSave, btnCancel);

        Controls.Add(fields);
        Controls.Add(lblStatus);
        Controls.Add(actions);

        AcceptButton = btnSave;
        CancelButton = btnCancel;
        btnSave.Click += OnSaveClick;
        btnCancel.Click += (_, _) => Close();
        FormClosing += (_, _) => saveCts?.Cancel();
        Shown += (_, _) => txtFullName.Focus();
    }

    private async void OnSaveClick(object? sender, EventArgs e) => await SaveAsync();

    private async Task SaveAsync()
    {
        if (!btnSave.Enabled) return;

        if (!AppSession.IsLoggedIn)
        {
            lblStatus.Text = "Bạn cần đăng nhập để chỉnh sửa hồ sơ.";
            return;
        }

        if (string.IsNullOrWhiteSpace(txtFullName.Text))
        {
            lblStatus.Text = "Vui lòng nhập họ và tên.";
            txtFullName.Focus();
            return;
        }
        if (string.IsNullOrWhiteSpace(txtEmail.Text))
        {
            lblStatus.Text = "Vui lòng nhập email.";
            txtEmail.Focus();
            return;
        }

        SetBusy(true);
        lblStatus.Text = string.Empty;
        using var cts = new CancellationTokenSource();
        saveCts = cts;
        Result result;
        try
        {
            result = await authService.UpdateOwnProfileAsync(
                txtFullName.Text, txtEmail.Text, cts.Token);
        }
        catch (OperationCanceledException)
        {
            return;
        }
        finally
        {
            saveCts = null;
            if (!IsDisposed) SetBusy(false);
        }

        if (IsDisposed) return;
        if (!result.IsSuccess)
        {
            lblStatus.Text = result.Message;
            return;
        }

        MessageBox.Show(this, "Cập nhật hồ sơ thành công.", Constants.AppName,
            MessageBoxButtons.OK, MessageBoxIcon.Information);
        DialogResult = DialogResult.OK;
        Close();
    }

    private void SetBusy(bool busy)
    {
        btnSave.Enabled = !busy;
        btnCancel.Enabled = !busy;
        txtFullName.Enabled = !busy;
        txtEmail.Enabled = !busy;
        UseWaitCursor = busy;
    }
}
