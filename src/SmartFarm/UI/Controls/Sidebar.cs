using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Drawing;
using System.Windows.Forms;
using SmartFarm.Core.Common;
using SmartFarm.UI.Helpers;
using SmartFarm.UI.Theme;

namespace SmartFarm.UI.Controls;

public sealed class Sidebar : UserControl
{
    private readonly FlowLayoutPanel menu;
    private readonly Dictionary<string, MenuButton> buttons = new(StringComparer.Ordinal);
    private readonly ToolTip toolTip = new();
    private bool fittingMenu;
    private LinkLabel? userName;
    private Label? userRole;

    public event Action<string>? Navigate;
    public event Action? ChangePasswordRequested;
    public event Action? LogoutRequested;

    public Sidebar()
    {
        AutoScaleMode = AutoScaleMode.Dpi;
        AutoScaleDimensions = new SizeF(96F, 96F);
        Dock = DockStyle.Left;
        Width = 252;
        BackColor = AppColors.Sidebar;
        Font = AppFonts.Body;

        var layout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 3,
            Margin = Padding.Empty, Padding = Padding.Empty, BackColor = AppColors.Sidebar
        };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 88));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 132));

        menu = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown, WrapContents = false,
            Padding = new Padding(12, 8, 12, 8), Margin = Padding.Empty,
            AutoScroll = true, BackColor = AppColors.Sidebar, TabIndex = 0
        };
        layout.Controls.Add(BuildBrand(), 0, 0);
        layout.Controls.Add(menu, 0, 1);
        layout.Controls.Add(BuildUserFooter(), 0, 2);
        Controls.Add(layout);
        AppSession.CurrentUserChanged += OnCurrentUserChanged;

        bool designMode = LicenseManager.UsageMode == LicenseUsageMode.Designtime;
        foreach (NavigationItem page in NavigationHelper.Items)
        {
            if (AppSession.IsAdmin &&
                string.Equals(page.Route, AppRoutes.IoT, StringComparison.Ordinal))
                continue;
            if (!designMode && !AuthorizationService.CanAccess(page.Route)) continue;
            string title = NavigationHelper.DisplayTitle(page);
            SidebarIcon iconKind = string.Equals(page.Route, AppRoutes.Dashboard, StringComparison.Ordinal)
                && !AppSession.IsTechnician
                    ? SidebarIcon.Home
                    : page.Icon;
            var button = new MenuButton(title, SidebarIcons.Create(iconKind))
            {
                Name = "menu_" + page.Route, TabIndex = menu.Controls.Count,
                Margin = new Padding(0, 0, 0, 3), Width = 226, Height = 46,
                AccessibleName = title
            };
            // Chỉ đổi highlight sau khi màn hình chính đã chấp nhận điều hướng.
            button.Click += (_, _) => Navigate?.Invoke(page.Route);
            toolTip.SetToolTip(button, title);
            buttons.Add(page.Route, button);
            menu.Controls.Add(button);
        }
        menu.Resize += (_, _) => FitMenuWidth();
        menu.Layout += (_, _) => FitMenuWidth();
        FitMenuWidth();
    }

    private static Control BuildBrand()
    {
        var brand = new TableLayoutPanel
        {
            Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 2,
            Padding = new Padding(18, 16, 14, 12), Margin = Padding.Empty,
            BackColor = AppColors.Sidebar
        };
        brand.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 49));
        brand.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        brand.RowStyles.Add(new RowStyle(SizeType.Percent, 60));
        brand.RowStyles.Add(new RowStyle(SizeType.Percent, 40));
        var logo = new PictureBox
        {
            Image = UiAssets.Logo, Dock = DockStyle.Fill, SizeMode = PictureBoxSizeMode.Zoom,
            Margin = new Padding(0, 2, 9, 2), TabStop = false
        };
        brand.Controls.Add(logo, 0, 0);
        brand.SetRowSpan(logo, 2);
        brand.Controls.Add(new Label
        {
            Text = "SMARTFARM", Dock = DockStyle.Fill, ForeColor = Color.White,
            Font = new Font("Segoe UI", 13F, FontStyle.Bold), TextAlign = ContentAlignment.BottomLeft,
            Margin = Padding.Empty
        }, 1, 0);
        brand.Controls.Add(new Label
        {
            Text = "Hệ thống quản lý cây trồng", Dock = DockStyle.Fill, Font = AppFonts.Small,
            ForeColor = Color.FromArgb(190, 232, 213), TextAlign = ContentAlignment.TopLeft,
            Margin = Padding.Empty
        }, 1, 1);
        return brand;
    }

    private Control BuildUserFooter()
    {
        var user = AppSession.CurrentUser;
        var footer = new TableLayoutPanel
        {
            Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 3,
            Padding = new Padding(14, 12, 14, 14), Margin = Padding.Empty,
            BackColor = AppColors.Sidebar
        };
        footer.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        footer.RowStyles.Add(new RowStyle(SizeType.Percent, 50));
        footer.RowStyles.Add(new RowStyle(SizeType.Percent, 50));
        footer.RowStyles.Add(new RowStyle(SizeType.Absolute, 38));
        userName = new LinkLabel
        {
            Text = user?.HoTen ?? string.Empty, AutoEllipsis = true, Dock = DockStyle.Fill,
            LinkColor = Color.White, ActiveLinkColor = Color.White, VisitedLinkColor = Color.White,
            LinkBehavior = LinkBehavior.HoverUnderline, Font = new Font("Segoe UI", 10F, FontStyle.Bold),
            TextAlign = ContentAlignment.MiddleLeft, Margin = Padding.Empty,
            AccessibleName = "Mở tài khoản cá nhân"
        };
        userName.LinkClicked += (_, _) => Navigate?.Invoke(AppRoutes.Profile);
        toolTip.SetToolTip(userName, user?.HoTen ?? string.Empty);
        footer.Controls.Add(userName, 0, 0);
        userRole = new Label
        {
            Text = user?.RoleDisplayName ?? string.Empty, AutoEllipsis = true, Dock = DockStyle.Fill,
            ForeColor = Color.FromArgb(190, 232, 213), Font = AppFonts.Small,
            TextAlign = ContentAlignment.MiddleLeft, Margin = Padding.Empty
        };
        footer.Controls.Add(userRole, 0, 1);
        var actions = new TableLayoutPanel
        {
            Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1,
            Margin = Padding.Empty, Padding = Padding.Empty
        };
        actions.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        actions.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        actions.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        var change = new AppButton
        {
            Text = "Đổi mật khẩu", Kind = ButtonKind.Secondary, Dock = DockStyle.Fill,
            Font = AppFonts.Small, Margin = new Padding(0, 2, 4, 0),
            Enabled = AuthorizationService.HasPermission(Permission.ChangeOwnPassword)
        };
        var logout = new AppButton
        {
            Text = "Đăng xuất", Kind = ButtonKind.Secondary, Dock = DockStyle.Fill,
            Font = AppFonts.Small, Margin = new Padding(4, 2, 0, 0)
        };
        change.Click += (_, _) => ChangePasswordRequested?.Invoke();
        logout.Click += (_, _) => LogoutRequested?.Invoke();
        actions.Controls.Add(change, 0, 0);
        actions.Controls.Add(logout, 1, 0);
        footer.Controls.Add(actions, 0, 2);
        return footer;
    }

    private void OnCurrentUserChanged()
    {
        if (IsDisposed) return;
        if (InvokeRequired)
        {
            BeginInvoke(RefreshUser);
            return;
        }
        RefreshUser();
    }

    private void RefreshUser()
    {
        var user = AppSession.CurrentUser;
        if (userName is not null)
        {
            userName.Text = user?.HoTen ?? string.Empty;
            toolTip.SetToolTip(userName, user?.HoTen ?? string.Empty);
        }
        if (userRole is not null)
            userRole.Text = user?.RoleDisplayName ?? string.Empty;
    }

    private void FitMenuWidth()
    {
        if (fittingMenu) return;
        fittingMenu = true;
        try
        {
            int width = Math.Max(1, menu.ClientSize.Width - menu.Padding.Horizontal - 2);
            foreach (MenuButton button in buttons.Values)
                if (button.Width != width) button.Width = width;
        }
        finally { fittingMenu = false; }
    }

    public void SelectItem(string route)
    {
        foreach (var pair in buttons) pair.Value.Selected = pair.Key == route;
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            AppSession.CurrentUserChanged -= OnCurrentUserChanged;
            toolTip.Dispose();
        }
        base.Dispose(disposing);
    }

    private sealed class MenuButton : Button
    {
        private readonly Bitmap icon;
        private bool hover;
        private bool selected;
        public bool Selected
        {
            get => selected;
            set { if (selected == value) return; selected = value; Invalidate(); }
        }

        public MenuButton(string title, Bitmap image)
        {
            Text = title;
            icon = image;
            Font = new Font("Segoe UI", 9.5F);
            Cursor = Cursors.Hand;
            FlatStyle = FlatStyle.Flat;
            FlatAppearance.BorderSize = 0;
            BackColor = AppColors.Sidebar;
            ForeColor = Color.White;
            UseMnemonic = false;
            SetStyle(ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint, true);
        }

        protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); hover = true; Invalidate(); }
        protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); hover = false; Invalidate(); }
        protected override void OnGotFocus(EventArgs e) { base.OnGotFocus(e); Invalidate(); }
        protected override void OnLostFocus(EventArgs e) { base.OnLostFocus(e); Invalidate(); }

        protected override void OnPaint(PaintEventArgs e)
        {
            if (Width <= 0 || Height <= 0) return;
            float scale = DeviceDpi / 96F;
            int Px(int value) => (int)Math.Round(value * scale);
            e.Graphics.Clear(AppColors.Sidebar);
            Color fill = selected ? AppColors.SidebarActive : hover ? Color.FromArgb(8, 116, 90) : AppColors.Sidebar;
            using var path = ThemeHelper.RoundedPath(new Rectangle(0, 0, Width - 1, Height - 1), Px(7));
            using var brush = new SolidBrush(fill);
            e.Graphics.FillPath(brush, path);
            int size = Px(22);
            e.Graphics.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;
            e.Graphics.DrawImage(icon, new Rectangle(Px(12), (Height - size) / 2, size, size));
            var textBounds = new Rectangle(Px(46), 0, Math.Max(0, Width - Px(56)), Height);
            TextRenderer.DrawText(e.Graphics, Text, Font, textBounds, Color.White,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine |
                TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
            if (Focused && ShowFocusCues)
                ControlPaint.DrawFocusRectangle(e.Graphics, new Rectangle(Px(4), Px(4), Width - Px(8), Height - Px(8)), Color.White, fill);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) icon.Dispose();
            base.Dispose(disposing);
        }
    }
}
