#nullable enable
using System;
using System.Drawing;
using System.Windows.Forms;
using SmartFarm.UI.Controls;
using SmartFarm.UI.Theme;

namespace SmartFarm.Features.Auth.Forms;

partial class ProfileView
{
    private System.ComponentModel.IContainer? components = null;
    private Label lblFullName = null!, lblUsername = null!, lblEmail = null!,
        lblRole = null!, lblGreenhouse = null!, lblAccountStatus = null!, lblNotice = null!;
    private AppButton btnChangePassword = null!, btnEditProfile = null!;
    private ToolTip toolTip = null!;

    protected override void Dispose(bool disposing) { if (disposing) components?.Dispose(); base.Dispose(disposing); }

    private static Label ValueLabel(string name) => new()
    {
        Name = name,
        Text = "—",
        Dock = DockStyle.Fill,
        Font = AppFonts.Body,
        ForeColor = AppColors.TextPrimary,
        TextAlign = ContentAlignment.MiddleLeft,
        AutoEllipsis = true
    };

    private void InitializeComponent()
    {
        components = new System.ComponentModel.Container();
        toolTip = new ToolTip(components);

        lblFullName = ValueLabel("lblFullName");
        lblUsername = ValueLabel("lblUsername");
        lblEmail = ValueLabel("lblEmail");
        lblRole = ValueLabel("lblRole");
        lblGreenhouse = ValueLabel("lblGreenhouse");
        lblAccountStatus = ValueLabel("lblAccountStatus");

        var info = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 6,
            AutoScroll = true,
            BackColor = AppColors.Card,
            Padding = new Padding(3, 2, 8, 2)
        };
        info.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 36));
        info.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 64));

        (string caption, Label value)[] rows =
        {
            ("Họ và tên", lblFullName),
            ("Tên đăng nhập", lblUsername),
            ("Email", lblEmail),
            ("Vai trò", lblRole),
            ("Nhà kính được giao", lblGreenhouse),
            ("Trạng thái tài khoản", lblAccountStatus)
        };
        for (int i = 0; i < rows.Length; i++)
        {
            info.RowStyles.Add(new RowStyle(SizeType.Absolute, 44));
            info.Controls.Add(new Label
            {
                Text = rows[i].caption,
                Dock = DockStyle.Fill,
                Font = AppFonts.Body,
                ForeColor = AppColors.TextSecondary,
                TextAlign = ContentAlignment.MiddleLeft
            }, 0, i);
            info.Controls.Add(rows[i].value, 1, i);
        }

        lblNotice = new Label
        {
            Name = "lblNotice",
            Text = string.Empty,
            Dock = DockStyle.Bottom,
            Height = 30,
            Font = AppFonts.Small,
            ForeColor = AppColors.TextMuted,
            TextAlign = ContentAlignment.MiddleLeft
        };

        btnChangePassword = new AppButton { Name = "btnChangePassword", Text = "Đổi mật khẩu", Width = 160 };
        // Chưa có service cập nhật hồ sơ => nút bị vô hiệu hóa (theo docs/UI-GUIDELINE.md), không tạo thông báo thành công giả.
        btnEditProfile = new AppButton
        {
            Name = "btnEditProfile",
            Text = "Chỉnh sửa hồ sơ",
            Width = 170,
            Kind = ButtonKind.Secondary,
            Enabled = false
        };
        toolTip.SetToolTip(btnEditProfile, "Chưa khả dụng: backend chưa hỗ trợ cập nhật hồ sơ.");

        var body = new Panel { Dock = DockStyle.Fill, BackColor = AppColors.Card };
        body.Controls.Add(info);                                                    // Fill
        body.Controls.Add(lblNotice);                                               // Bottom
        body.Controls.Add(ViewLayout.Actions(btnChangePassword, btnEditProfile));   // Bottom (sát đáy)

        FeaturePage.Attach(this, "Tài khoản cá nhân", "Thông tin tài khoản đang đăng nhập và đổi mật khẩu.",
            new FeatureTab("Hồ sơ cá nhân", ViewLayout.Card("Thông tin cá nhân", body)));

        Name = "ProfileView";
        AutoScaleMode = AutoScaleMode.Dpi;
        AutoScaleDimensions = new SizeF(96F, 96F);
        Dock = DockStyle.Fill;
    }
}
