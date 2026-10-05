using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;
using SmartFarm.Core.Common;
using SmartFarm.UI.Theme;

namespace SmartFarm.UI.Controls;

public sealed class Sidebar : UserControl
{
    private readonly FlowLayoutPanel menu = new()
    {
        Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown, WrapContents = false,
        Padding = new Padding(9, 10, 6, 10), AutoScroll = true
    };
    private readonly Dictionary<string, Panel> buttons = new();
    private string selected = "";
    public event Action<string>? Navigate;
    public event Action? ChangePasswordRequested;
    public event Action? LogoutRequested;

    // Chỉ số icon gắn cố định với từng route (không phụ thuộc vị trí sau khi lọc theo quyền).
    private static readonly (string Route, int IconIndex)[] Pages =
    {
        (AppRoutes.Dashboard, 0), (AppRoutes.Greenhouses, 1), (AppRoutes.Members, 2), (AppRoutes.Plants, 3),
        (AppRoutes.Tasks, 4), (AppRoutes.IoT, 5), (AppRoutes.Statistics, 6), (AppRoutes.Accounts, 7)
    };

    public Sidebar()
    {
        Dock = DockStyle.Left;
        Width = 265;
        MinimumSize = new Size(265, 0);
        BackColor = AppColors.Sidebar;
        var brand = new TableLayoutPanel { Dock = DockStyle.Top, Height = 164, ColumnCount = 1, RowCount = 2, BackColor = AppColors.Sidebar };
        brand.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        brand.RowStyles.Add(new RowStyle(SizeType.Percent, 72));
        brand.RowStyles.Add(new RowStyle(SizeType.Percent, 28));
        brand.Controls.Add(new PictureBox { Image = UiAssets.Logo, Dock = DockStyle.Fill, SizeMode = PictureBoxSizeMode.Zoom, Margin = new Padding(58, 8, 58, 0) }, 0, 0);
        brand.Controls.Add(new Label { Text = "SMARTFARM", Dock = DockStyle.Fill, ForeColor = Color.White,
            TextAlign = ContentAlignment.MiddleCenter, Font = new Font("Segoe UI", 13f, FontStyle.Bold) }, 0, 1);
        Controls.Add(menu);
        Controls.Add(BuildUserFooter());
        Controls.Add(brand);

        // Menu hiển thị theo người dùng đang đăng nhập (Admin thấy toàn bộ, Kỹ thuật viên bị ẩn mục quản trị).
        var user = AppSession.CurrentUser;
        foreach (var (route, iconIndex) in Pages)
            if (AuthorizationService.CanAccess(route, user)) AddItem(route, iconIndex);
        menu.Resize += (_, _) =>
        {
            foreach (Panel item in buttons.Values)
                item.Width = Math.Max(205, menu.ClientSize.Width - menu.Padding.Horizontal - 3);
        };
    }

    private Control BuildUserFooter()
    {
        var user = AppSession.CurrentUser;
        var footer = new Panel { Dock = DockStyle.Bottom, Height = 118, BackColor = AppColors.Sidebar,
            Padding = new Padding(12, 8, 12, 12) };

        var actionRow = new TableLayoutPanel { Dock = DockStyle.Bottom, Height = 36, ColumnCount = 2, RowCount = 1,
            BackColor = AppColors.Sidebar, Margin = Padding.Empty, Padding = Padding.Empty };
        actionRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        actionRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        actionRow.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        var change = new AppButton { Text = "Đổi mật khẩu", Kind = ButtonKind.Secondary, Dock = DockStyle.Fill,
            Font = AppFonts.Small, Margin = new Padding(0, 0, 4, 0) };
        var logout = new AppButton { Text = "Đăng xuất", Kind = ButtonKind.Secondary, Dock = DockStyle.Fill,
            Font = AppFonts.Small, Margin = new Padding(4, 0, 0, 0) };
        change.Click += (_, _) => ChangePasswordRequested?.Invoke();
        logout.Click += (_, _) => LogoutRequested?.Invoke();
        actionRow.Controls.Add(change, 0, 0);
        actionRow.Controls.Add(logout, 1, 0);

        var role = new Label { Dock = DockStyle.Top, Height = 22, AutoEllipsis = true,
            Text = user?.RoleDisplayName ?? "", ForeColor = Color.FromArgb(190, 232, 213),
            Font = AppFonts.Small, TextAlign = ContentAlignment.MiddleLeft };
        var name = new Label { Dock = DockStyle.Top, Height = 26, AutoEllipsis = true,
            Text = user?.HoTen ?? "", ForeColor = Color.White,
            Font = new Font("Segoe UI", 10f, FontStyle.Bold), TextAlign = ContentAlignment.MiddleLeft };

        footer.Controls.Add(actionRow);
        footer.Controls.Add(role);
        footer.Controls.Add(name);
        return footer;
    }

    private void AddItem(string route, int imageIndex)
    {
        var item = new Panel { Width = 244, Height = 51, Margin = new Padding(0, 0, 0, 5),
            BackColor = AppColors.Sidebar, Cursor = Cursors.Hand };
        var icon = UiAssets.Icon(imageIndex);
        var picture = new PictureBox { Dock = DockStyle.Left, Width = 44, Image = icon,
            SizeMode = PictureBoxSizeMode.Zoom, BackColor = AppColors.Sidebar };
        picture.Disposed += (_, _) => icon.Dispose();
        var label = new Label { Dock = DockStyle.Fill, Text = route, ForeColor = Color.White,
            BackColor = AppColors.Sidebar, TextAlign = ContentAlignment.MiddleLeft, AutoEllipsis = true,
            Font = new Font("Segoe UI", 10f, FontStyle.Regular), Cursor = Cursors.Hand };
        item.Controls.Add(label);
        item.Controls.Add(picture);
        void Click(object? sender, EventArgs e) { SelectItem(route); Navigate?.Invoke(route); }
        item.Click += Click; label.Click += Click; picture.Click += Click;
        void Highlight(object? sender, EventArgs e)
        {
            if (selected != route) SetColor(item, Color.FromArgb(8, 116, 90));
        }
        void Restore(object? sender, EventArgs e)
        {
            if (selected != route && !item.ClientRectangle.Contains(item.PointToClient(Cursor.Position)))
                SetColor(item, AppColors.Sidebar);
        }
        item.MouseEnter += Highlight; label.MouseEnter += Highlight; picture.MouseEnter += Highlight;
        item.MouseLeave += Restore; label.MouseLeave += Restore; picture.MouseLeave += Restore;
        menu.Controls.Add(item);
        buttons.Add(route, item);
    }

    private static void SetColor(Panel item, Color color)
    {
        item.BackColor = color;
        foreach (Control child in item.Controls) child.BackColor = color;
    }

    public void SelectItem(string route)
    {
        selected = route;
        foreach (var pair in buttons)
            SetColor(pair.Value, pair.Key == route ? AppColors.SidebarActive : AppColors.Sidebar);
    }
}
