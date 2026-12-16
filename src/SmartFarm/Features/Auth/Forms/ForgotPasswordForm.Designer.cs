#nullable enable
using System;
using System.Drawing;
using System.Windows.Forms;
using SmartFarm.UI.Controls;
using SmartFarm.UI.Theme;

namespace SmartFarm.Features.Auth.Forms;

partial class ForgotPasswordForm
{
    private System.ComponentModel.IContainer? components = null;
    private AppTextBox txtEmail = null!;
    private AppButton btnSend = null!;
    private LinkLabel lnkBack = null!;
    private Label lblStatus = null!;
    protected override void Dispose(bool disposing) { if (disposing) components?.Dispose(); base.Dispose(disposing); }

    private void InitializeComponent()
    {
        components = new System.ComponentModel.Container();

        // Form tự co giãn theo nội dung (AutoSize) nên chữ không bao giờ bị cắt.
        var root = new TableLayoutPanel
        {
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            ColumnCount = 1,
            RowCount = 8,
            Location = Point.Empty,
            Margin = Padding.Empty,
            Padding = new Padding(36, 24, 36, 20),
            BackColor = Color.White
        };
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 360));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 56));      // 0 logo
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));          // 1 tiêu đề
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));          // 2 mô tả
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));          // 3 nhãn Email
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 44));      // 4 ô Email
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 60));      // 5 nút gửi
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));          // 6 link quay lại
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 44));      // 7 trạng thái

        root.Controls.Add(new PictureBox
        {
            Image = UiAssets.Logo,
            Dock = DockStyle.Fill,
            SizeMode = PictureBoxSizeMode.Zoom,
            Margin = new Padding(20, 0, 20, 4)
        }, 0, 0);

        root.Controls.Add(new Label
        {
            Text = "Quên mật khẩu",
            AutoSize = true,
            Dock = DockStyle.Fill,
            Font = AppFonts.Heading,
            ForeColor = AppColors.TextPrimary,
            TextAlign = ContentAlignment.MiddleCenter
        }, 0, 1);

        root.Controls.Add(new Label
        {
            Text = "Nhập email đã đăng ký để nhận mã xác nhận",
            AutoSize = true,
            Dock = DockStyle.Fill,
            Font = AppFonts.Body,
            ForeColor = AppColors.TextMuted,
            TextAlign = ContentAlignment.MiddleCenter
        }, 0, 2);

        root.Controls.Add(new Label
        {
            Text = "Email",
            AutoSize = true,
            Dock = DockStyle.Fill,
            Font = AppFonts.Body,
            ForeColor = AppColors.TextSecondary,
            TextAlign = ContentAlignment.BottomLeft,
            Margin = new Padding(0, 10, 0, 0)
        }, 0, 3);

        txtEmail = new AppTextBox
        {
            Name = "txtEmail",
            Dock = DockStyle.Fill,
            PlaceholderText = "Nhập email",
            Margin = new Padding(0, 4, 0, 3),
            TabIndex = 0
        };
        root.Controls.Add(txtEmail, 0, 4);

        btnSend = new AppButton
        {
            Name = "btnSend",
            Text = "Gửi mã xác nhận",
            Dock = DockStyle.Fill,
            Margin = new Padding(0, 12, 0, 4),
            Font = new Font("Segoe UI", 12, FontStyle.Bold),
            TabIndex = 1
        };
        root.Controls.Add(btnSend, 0, 5);

        lnkBack = new LinkLabel
        {
            Name = "lnkBack",
            Text = "Quay lại đăng nhập",
            AutoSize = true,
            Dock = DockStyle.Fill,
            Font = AppFonts.Body,
            TextAlign = ContentAlignment.MiddleCenter,
            Margin = new Padding(0, 6, 0, 0),
            TabIndex = 2,
            LinkBehavior = LinkBehavior.HoverUnderline,
            LinkColor = AppColors.Primary,
            ActiveLinkColor = AppColors.PrimaryHover,
            VisitedLinkColor = AppColors.Primary,
            DisabledLinkColor = AppColors.TextDisabled,
            BackColor = Color.White
        };
        root.Controls.Add(lnkBack, 0, 6);

        lblStatus = new Label
        {
            Name = "lblStatus",
            Text = string.Empty,
            Dock = DockStyle.Fill,
            Font = AppFonts.Small,
            ForeColor = AppColors.TextMuted,
            TextAlign = ContentAlignment.MiddleCenter
        };
        root.Controls.Add(lblStatus, 0, 7);

        Controls.Add(root);
        Name = "ForgotPasswordForm";
        Text = "Quên mật khẩu | SmartFarm";
        Icon = UiAssets.CreateAppIcon();
        BackColor = Color.White;
        AutoScaleMode = AutoScaleMode.Dpi;
        AutoScaleDimensions = new SizeF(96F, 96F);
        AutoSize = true;
        AutoSizeMode = AutoSizeMode.GrowAndShrink;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        ShowInTaskbar = false;
        StartPosition = FormStartPosition.CenterParent;
    }
}