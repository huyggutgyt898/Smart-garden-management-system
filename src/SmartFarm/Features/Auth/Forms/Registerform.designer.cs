#nullable enable
using System;
using System.Drawing;
using System.Windows.Forms;
using SmartFarm.UI.Controls;
using SmartFarm.UI.Theme;

namespace SmartFarm.Features.Auth.Forms;

partial class RegisterForm
{
    private System.ComponentModel.IContainer? components = null;
    private AppTextBox txtFullName = null!, txtUsername = null!, txtEmail = null!,
        txtPassword = null!, txtConfirmPassword = null!;
    private AppButton btnRegister = null!;
    private LinkLabel lnkLogin = null!;
    private Label lblStatus = null!;
    protected override void Dispose(bool disposing) { if (disposing) components?.Dispose(); base.Dispose(disposing); }

    private void InitializeComponent()
    {
        components = new System.ComponentModel.Container();
        const int columnWidth = 290;

        // Form tự co giãn theo nội dung (AutoSize) nên chữ không bao giờ bị cắt, dù DPI hay cỡ chữ thế nào.
        var root = new TableLayoutPanel
        {
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            ColumnCount = 2,
            RowCount = 12,
            Location = Point.Empty,
            Margin = Padding.Empty,
            Padding = new Padding(36, 24, 36, 20),
            BackColor = Color.White
        };
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, columnWidth));
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, columnWidth));

        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 56));      // 0  logo
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));          // 1  tiêu đề
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));          // 2  mô tả
        for (int i = 0; i < 3; i++)
        {
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));      // 3,5,7  nhãn
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 44));  // 4,6,8  ô nhập
        }
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 60));      // 9  nút Đăng ký
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));          // 10 link Đăng nhập
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 44));      // 11 trạng thái

        Label FieldLabel(string text, bool rightColumn) => new Label
        {
            Text = text,
            AutoSize = true,
            Dock = DockStyle.Fill,
            Font = AppFonts.Body,
            ForeColor = AppColors.TextSecondary,
            TextAlign = ContentAlignment.BottomLeft,
            Margin = new Padding(rightColumn ? 12 : 0, 10, rightColumn ? 0 : 12, 0)
        };

        AppTextBox Field(string name, string placeholder, bool password, bool rightColumn, int tabIndex) => new AppTextBox
        {
            Name = name,
            PlaceholderText = placeholder,
            UseSystemPasswordChar = password,
            Dock = DockStyle.Fill,
            Margin = new Padding(rightColumn ? 12 : 0, 4, rightColumn ? 0 : 12, 3),
            TabIndex = tabIndex
        };

        root.Controls.Add(new PictureBox
        {
            Image = UiAssets.Logo,
            Dock = DockStyle.Fill,
            SizeMode = PictureBoxSizeMode.Zoom,
            Margin = new Padding(20, 0, 20, 4)
        }, 0, 0);
        root.SetColumnSpan(root.GetControlFromPosition(0, 0)!, 2);

        var lblTitle = new Label
        {
            Text = "Tạo tài khoản",
            AutoSize = true,
            Dock = DockStyle.Fill,
            Font = AppFonts.Heading,
            ForeColor = AppColors.TextPrimary,
            TextAlign = ContentAlignment.MiddleCenter
        };
        root.Controls.Add(lblTitle, 0, 1);
        root.SetColumnSpan(lblTitle, 2);

        var lblSubtitle = new Label
        {
            Text = "Đăng ký tài khoản kỹ thuật viên SmartFarm",
            AutoSize = true,
            Dock = DockStyle.Fill,
            Font = AppFonts.Body,
            ForeColor = AppColors.TextMuted,
            TextAlign = ContentAlignment.MiddleCenter
        };
        root.Controls.Add(lblSubtitle, 0, 2);
        root.SetColumnSpan(lblSubtitle, 2);

        // Hàng 3-4: Họ và tên | Tên đăng nhập
        root.Controls.Add(FieldLabel("Họ và tên", false), 0, 3);
        root.Controls.Add(FieldLabel("Tên đăng nhập", true), 1, 3);
        txtFullName = Field("txtFullName", "Nhập họ và tên", false, false, 0);
        txtUsername = Field("txtUsername", "Nhập tên đăng nhập", false, true, 1);
        root.Controls.Add(txtFullName, 0, 4);
        root.Controls.Add(txtUsername, 1, 4);

        // Hàng 5-6: Email (chiếm cả 2 cột)
        var lblEmail = FieldLabel("Email", false);
        lblEmail.Margin = new Padding(0, 10, 0, 0);
        root.Controls.Add(lblEmail, 0, 5);
        root.SetColumnSpan(lblEmail, 2);
        txtEmail = Field("txtEmail", "Nhập email", false, false, 2);
        txtEmail.Margin = new Padding(0, 4, 0, 3);
        root.Controls.Add(txtEmail, 0, 6);
        root.SetColumnSpan(txtEmail, 2);

        // Hàng 7-8: Mật khẩu | Nhập lại mật khẩu
        root.Controls.Add(FieldLabel("Mật khẩu", false), 0, 7);
        root.Controls.Add(FieldLabel("Nhập lại mật khẩu", true), 1, 7);
        txtPassword = Field("txtPassword", "Nhập mật khẩu", true, false, 3);
        txtConfirmPassword = Field("txtConfirmPassword", "Nhập lại mật khẩu", true, true, 4);
        root.Controls.Add(txtPassword, 0, 8);
        root.Controls.Add(txtConfirmPassword, 1, 8);

        btnRegister = new AppButton
        {
            Name = "btnRegister",
            Text = "Đăng ký",
            Dock = DockStyle.Fill,
            Margin = new Padding(0, 12, 0, 4),
            Font = new Font("Segoe UI", 12, FontStyle.Bold),
            TabIndex = 5
        };
        root.Controls.Add(btnRegister, 0, 9);
        root.SetColumnSpan(btnRegister, 2);

        // Một LinkLabel: cả dòng căn giữa, chỉ chữ "Đăng nhập" là link.
        const string loginPrompt = "Đã có tài khoản? ";
        const string loginLinkText = "Đăng nhập";
        lnkLogin = new LinkLabel
        {
            Name = "lnkLogin",
            Text = loginPrompt + loginLinkText,
            AutoSize = true,
            Dock = DockStyle.Fill,
            Font = AppFonts.Body,
            TextAlign = ContentAlignment.MiddleCenter,
            Margin = new Padding(0, 6, 0, 0),
            TabIndex = 6,
            ForeColor = AppColors.TextMuted,
            LinkArea = new LinkArea(loginPrompt.Length, loginLinkText.Length),
            LinkBehavior = LinkBehavior.HoverUnderline,
            LinkColor = AppColors.Primary,
            ActiveLinkColor = AppColors.PrimaryHover,
            VisitedLinkColor = AppColors.Primary,
            DisabledLinkColor = AppColors.TextDisabled,
            BackColor = Color.White
        };
        root.Controls.Add(lnkLogin, 0, 10);
        root.SetColumnSpan(lnkLogin, 2);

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
        root.SetColumnSpan(lblStatus, 2);

        Controls.Add(root);
        Name = "RegisterForm";
        Text = "Đăng ký | SmartFarm";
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