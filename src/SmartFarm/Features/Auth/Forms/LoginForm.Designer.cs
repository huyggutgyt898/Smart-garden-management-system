#nullable enable
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;
using SmartFarm.UI.Controls;
using SmartFarm.UI.Theme;

namespace SmartFarm.Features.Auth.Forms;

partial class LoginForm
{
    private System.ComponentModel.IContainer? components = null;
    private AppTextBox txtUsername = null!, txtPassword = null!;
    private AppButton btnLogin = null!;
    private PasswordVisibilityButton btnTogglePasswordVisibility = null!;
    private Label lblStatus = null!;
    private LinkLabel lnkForgotPassword = null!, lnkRegister = null!;
    protected override void Dispose(bool disposing) { if (disposing) components?.Dispose(); base.Dispose(disposing); }

    private void InitializeComponent()
    {
        components = new System.ComponentModel.Container();
        var layout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 1,
            Margin = Padding.Empty,
            Padding = Padding.Empty,
            BackColor = AppColors.Background
        };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 57));
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 43));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        var photo = new LoginBackgroundPanel { Dock = DockStyle.Fill, Margin = Padding.Empty };
        var right = new Panel
        {
            Dock = DockStyle.Fill,
            Margin = Padding.Empty,
            BackColor = Color.FromArgb(244, 251, 249),
            AutoScroll = false
        };
        var card = new CardPanel
        {
            Name = "loginCard",
            Padding = new Padding(26, 20, 26, 20),
            BackColor = Color.White,
            AutoScroll = false,
            Margin = Padding.Empty
        };
        var fields = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 11,
            AutoSize = false,
            AutoScroll = false,
            BackColor = Color.White,
            Margin = Padding.Empty,
            Padding = Padding.Empty
        };
        fields.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));

        // Chiều cao gốc (pixel ở 96 DPI) của các hàng sau logo: tiêu đề, mô tả, nhãn+ô tài khoản,
        // nhãn+ô mật khẩu, link quên mật khẩu, nút đăng nhập, dòng đăng ký, dòng trạng thái.
        // Hàng 0 (logo) co giãn lấy phần còn lại. Khi cửa sổ lớn, ApplyScale sẽ nhân các số này lên.
        int[] rowBase = { 56, 27, 27, 42, 27, 42, 26, 49, 30, 28 };
        fields.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        foreach (int height in rowBase)
            fields.RowStyles.Add(new RowStyle(SizeType.Absolute, height));

        // Các control có chữ: lưu cỡ chữ gốc để phóng to theo card.
        var baseFonts = new Dictionary<Control, (string Family, float Size, FontStyle Style)>();
        var createdFonts = new Dictionary<Control, Font>();
        void Track(Control c) => baseFonts[c] = (c.Font.FontFamily.Name, c.Font.SizeInPoints, c.Font.Style);

        fields.Controls.Add(new PictureBox
        {
            Image = UiAssets.Logo,
            Dock = DockStyle.Fill,
            SizeMode = PictureBoxSizeMode.Zoom,
            Margin = new Padding(20, 0, 20, 4)
        }, 0, 0);

        var lblTitle = new Label
        {
            Text = "Đăng nhập",
            Dock = DockStyle.Fill,
            Font = AppFonts.Heading,
            ForeColor = AppColors.TextPrimary,
            TextAlign = ContentAlignment.MiddleCenter,
            AutoEllipsis = true
        };
        Track(lblTitle);
        fields.Controls.Add(lblTitle, 0, 1);

        var lblSubtitle = new Label
        {
            Text = "Quản lý nông trại thông minh",
            Dock = DockStyle.Fill,
            Font = AppFonts.Body,
            ForeColor = AppColors.TextMuted,
            TextAlign = ContentAlignment.MiddleCenter,
            AutoEllipsis = true
        };
        Track(lblSubtitle);
        fields.Controls.Add(lblSubtitle, 0, 2);  

        var lblUsername = new Label
        {
            Text = "Tài khoản",
            Dock = DockStyle.Fill,
            Font = AppFonts.Body,
            ForeColor = AppColors.TextSecondary,
            TextAlign = ContentAlignment.BottomLeft
        };
        Track(lblUsername);
        fields.Controls.Add(lblUsername, 0, 3);

        txtUsername = new AppTextBox
        {
            Name = "txtUsername",
            Dock = DockStyle.Fill,
            PlaceholderText = "Nhập tài khoản ",
            Margin = new Padding(0, 4, 0, 3),
            TabIndex = 0
        };
        Track(txtUsername);
        fields.Controls.Add(txtUsername, 0, 4);

        var lblPassword = new Label
        {
            Text = "Mật khẩu",
            Dock = DockStyle.Fill,
            Font = AppFonts.Body,
            ForeColor = AppColors.TextSecondary,
            TextAlign = ContentAlignment.BottomLeft
        };
        Track(lblPassword);
        fields.Controls.Add(lblPassword, 0, 5);

        txtPassword = new AppTextBox
        {
            Name = "txtPassword",
            Dock = DockStyle.Fill,
            BorderStyle = BorderStyle.None,
            UseSystemPasswordChar = true,
            PlaceholderText = "Nhập mật khẩu",
            Margin = Padding.Empty,
            TabIndex = 0
        };
        Track(txtPassword);

        btnTogglePasswordVisibility = new PasswordVisibilityButton
        {
            Name = "btnTogglePasswordVisibility",
            Dock = DockStyle.Fill,
            Margin = Padding.Empty,
            TabIndex = 1
        };
        var passwordContent = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 1,
            Margin = Padding.Empty,
            Padding = Padding.Empty,
            BackColor = AppColors.Card
        };
        passwordContent.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        passwordContent.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 36));
        passwordContent.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        passwordContent.Controls.Add(txtPassword, 0, 0);
        passwordContent.Controls.Add(btnTogglePasswordVisibility, 1, 0);
        var passwordField = new Panel
        {
            Name = "passwordField",
            Dock = DockStyle.Fill,
            BackColor = AppColors.Border,
            Padding = new Padding(1),
            Margin = new Padding(0, 4, 0, 3),
            TabIndex = 1
        };
        passwordField.Controls.Add(passwordContent);
        fields.Controls.Add(passwordField, 0, 6);

        // Link "Quên mật khẩu?" căn phải, nằm ngay dưới ô mật khẩu.
        lnkForgotPassword = new LinkLabel
        {
            Name = "lnkForgotPassword",
            Text = "Quên mật khẩu?",
            Dock = DockStyle.Fill,
            Font = AppFonts.Small,
            TextAlign = ContentAlignment.MiddleRight,
            Margin = Padding.Empty,
            TabIndex = 2,
            LinkBehavior = LinkBehavior.HoverUnderline,
            LinkColor = AppColors.Primary,
            ActiveLinkColor = AppColors.PrimaryHover,
            VisitedLinkColor = AppColors.Primary,
            DisabledLinkColor = AppColors.TextDisabled,
            BackColor = Color.White,
            Cursor = Cursors.Hand
        };
        Track(lnkForgotPassword);
        fields.Controls.Add(lnkForgotPassword, 0, 7);

        btnLogin = new AppButton
        {
            Name = "btnLogin",
            Text = "Đăng nhập",
            Dock = DockStyle.Fill,
            Margin = new Padding(0, 3, 0, 3),
            Font = new Font("Segoe UI", 12, FontStyle.Bold),
            TabIndex = 3
        };
        Track(btnLogin);
        fields.Controls.Add(btnLogin, 0, 8);

        // Một LinkLabel duy nhất: cả dòng "Chưa có tài khoản? Đăng ký" căn giữa, nhưng chỉ chữ "Đăng ký" là link.
        const string registerPrompt = "Chưa có tài khoản? ";
        const string registerLinkText = "Đăng ký";
        lnkRegister = new LinkLabel
        {
            Name = "lnkRegister",
            Text = registerPrompt + registerLinkText,
            Dock = DockStyle.Fill,
            Font = AppFonts.Body,
            TextAlign = ContentAlignment.MiddleCenter,
            Margin = Padding.Empty,
            TabIndex = 4,
            ForeColor = AppColors.TextMuted,
            LinkArea = new LinkArea(registerPrompt.Length, registerLinkText.Length),
            LinkBehavior = LinkBehavior.HoverUnderline,
            LinkColor = AppColors.Primary,
            ActiveLinkColor = AppColors.PrimaryHover,
            VisitedLinkColor = AppColors.Primary,
            DisabledLinkColor = AppColors.TextDisabled,
            BackColor = Color.White
        };
        Track(lnkRegister);
        fields.Controls.Add(lnkRegister, 0, 9);

        lblStatus = new Label
        {
            Name = "lblStatus",
            Text = string.Empty,
            Dock = DockStyle.Fill,
            Font = AppFonts.Small,
            ForeColor = AppColors.TextMuted,
            TextAlign = ContentAlignment.MiddleCenter
        };
        Track(lblStatus);
        fields.Controls.Add(lblStatus, 0, 10);

        card.Controls.Add(fields);
        right.Controls.Add(card);

        // s = hệ số phóng to card (1.0 - 1.6), u = hệ số DPI của màn hình (1.0 = 96 DPI).
        float lastScale = -1f, lastDpi = -1f;
        void ApplyScale(float s, float u)
        {
            fields.SuspendLayout();
            for (int i = 0; i < rowBase.Length; i++)
                fields.RowStyles[i + 1].Height = (float)Math.Round(rowBase[i] * s * u);
            card.Padding = new Padding((int)Math.Round(26 * s * u), (int)Math.Round(20 * s * u),
                (int)Math.Round(26 * s * u), (int)Math.Round(20 * s * u));
            foreach (var (control, font) in baseFonts)
            {
                var scaled = new Font(font.Family, font.Size * s, font.Style);
                createdFonts.TryGetValue(control, out Font? old);
                control.Font = scaled;
                createdFonts[control] = scaled;
                old?.Dispose();
            }
            fields.ResumeLayout(true);
        }

        void CenterCard(object? sender, EventArgs args)
        {
            float u = right.DeviceDpi / 96f;
            float availW = right.ClientSize.Width - 32 * u;
            float availH = right.ClientSize.Height - 32 * u;
            float s = Math.Clamp(Math.Min(availW / (438 * u), availH / (520 * u)), 1f, 1.6f);
            if (Math.Abs(s - lastScale) > 0.01f || Math.Abs(u - lastDpi) > 0.01f)
            {
                lastScale = s;
                lastDpi = u;
                ApplyScale(s, u);
            }
            int width = (int)Math.Min(438 * u * s, Math.Max(280 * u, availW));
            int height = (int)Math.Min(520 * u * s, Math.Max(450 * u, availH));
            card.Bounds = new Rectangle((right.ClientSize.Width - width) / 2,
                (right.ClientSize.Height - height) / 2, width, height);
        }
        right.Resize += CenterCard;
        layout.Controls.Add(photo, 0, 0);
        layout.Controls.Add(right, 1, 0);
        Controls.Add(layout);
        Name = "LoginForm";
        Text = "Đăng nhập | SmartFarm";
        Icon = UiAssets.CreateAppIcon();
        AutoScaleMode = AutoScaleMode.Dpi;
        AutoScaleDimensions = new SizeF(96F, 96F);
        MinimumSize = new Size(780, 530);
        ClientSize = new Size(1180, 720);
        StartPosition = FormStartPosition.CenterScreen;
        Shown += (_, _) => CenterCard(right, EventArgs.Empty);
    }
}