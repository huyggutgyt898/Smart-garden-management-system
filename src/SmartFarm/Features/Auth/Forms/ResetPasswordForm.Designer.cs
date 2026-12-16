#nullable enable
using System;
using System.Drawing;
using System.Windows.Forms;
using SmartFarm.UI.Controls;
using SmartFarm.UI.Theme;

namespace SmartFarm.Features.Auth.Forms;

partial class ResetPasswordForm
{
    private System.ComponentModel.IContainer? components = null;
    private AppTextBox txtOtp = null!, txtNewPassword = null!, txtConfirmPassword = null!;
    private AppButton btnReset = null!;
    private LinkLabel lnkBack = null!;
    private Label lblNotice = null!, lblStatus = null!;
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
            RowCount = 12,
            Location = Point.Empty,
            Margin = Padding.Empty,
            Padding = new Padding(36, 24, 36, 20),
            BackColor = Color.White
        };
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 360));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 56));      // 0  logo
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));          // 1  tiêu đề
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 44));      // 2  thông báo gửi mã
        for (int i = 0; i < 3; i++)
        {
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));      // 3,5,7  nhãn
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 44));  // 4,6,8  ô nhập
        }
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 60));      // 9  nút đặt lại
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));          // 10 link quay lại
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 44));      // 11 trạng thái

        Label FieldLabel(string text) => new Label
        {
            Text = text,
            AutoSize = true,
            Dock = DockStyle.Fill,
            Font = AppFonts.Body,
            ForeColor = AppColors.TextSecondary,
            TextAlign = ContentAlignment.BottomLeft,
            Margin = new Padding(0, 10, 0, 0)
        };

        AppTextBox Field(string name, string placeholder, bool password, int tabIndex) => new AppTextBox
        {
            Name = name,
            PlaceholderText = placeholder,
            UseSystemPasswordChar = password,
            Dock = DockStyle.Fill,
            Margin = new Padding(0, 4, 0, 3),
            TabIndex = tabIndex
        };

        root.Controls.Add(new PictureBox
        {
            Image = UiAssets.Logo,
            Dock = DockStyle.Fill,
            SizeMode = PictureBoxSizeMode.Zoom,
            Margin = new Padding(20, 0, 20, 4)
        }, 0, 0);

        root.Controls.Add(new Label
        {
            Text = "Đặt lại mật khẩu",
            AutoSize = true,
            Dock = DockStyle.Fill,
            Font = AppFonts.Heading,
            ForeColor = AppColors.TextPrimary,
            TextAlign = ContentAlignment.MiddleCenter
        }, 0, 1);

        lblNotice = new Label
        {
            Name = "lblNotice",
            Text = string.Empty,
            Dock = DockStyle.Fill,
            Font = AppFonts.Small,
            ForeColor = AppColors.TextMuted,
            TextAlign = ContentAlignment.MiddleCenter
        };
        root.Controls.Add(lblNotice, 0, 2);

        root.Controls.Add(FieldLabel("Mã xác nhận (OTP)"), 0, 3);
        txtOtp = Field("txtOtp", "Nhập mã xác nhận", false, 0);
        root.Controls.Add(txtOtp, 0, 4);

        root.Controls.Add(FieldLabel("Mật khẩu mới"), 0, 5);
        txtNewPassword = Field("txtNewPassword", "Nhập mật khẩu mới", true, 1);
        root.Controls.Add(txtNewPassword, 0, 6);

        root.Controls.Add(FieldLabel("Nhập lại mật khẩu mới"), 0, 7);
        txtConfirmPassword = Field("txtConfirmPassword", "Nhập lại mật khẩu mới", true, 2);
        root.Controls.Add(txtConfirmPassword, 0, 8);

        btnReset = new AppButton
        {
            Name = "btnReset",
            Text = "Đặt lại mật khẩu",
            Dock = DockStyle.Fill,
            Margin = new Padding(0, 12, 0, 4),
            Font = new Font("Segoe UI", 12, FontStyle.Bold),
            TabIndex = 3
        };
        root.Controls.Add(btnReset, 0, 9);

        lnkBack = new LinkLabel
        {
            Name = "lnkBack",
            Text = "Quay lại đăng nhập",
            AutoSize = true,
            Dock = DockStyle.Fill,
            Font = AppFonts.Body,
            TextAlign = ContentAlignment.MiddleCenter,
            Margin = new Padding(0, 6, 0, 0),
            TabIndex = 4,
            LinkBehavior = LinkBehavior.HoverUnderline,
            LinkColor = AppColors.Primary,
            ActiveLinkColor = AppColors.PrimaryHover,
            VisitedLinkColor = AppColors.Primary,
            DisabledLinkColor = AppColors.TextDisabled,
            BackColor = Color.White
        };
        root.Controls.Add(lnkBack, 0, 10);

        lblStatus = new Label
        {
            Name = "lblStatus",
            Text = string.Empty,
            Dock = DockStyle.Fill,
            Font = AppFonts.Small,
            ForeColor = AppColors.TextMuted,
            TextAlign = ContentAlignment.MiddleCenter
        };
        root.Controls.Add(lblStatus, 0, 11);

        Controls.Add(root);
        Name = "ResetPasswordForm";
        Text = "Đặt lại mật khẩu | SmartFarm";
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