using System;
using System.ComponentModel;
using System.Drawing;
using System.Windows.Forms;
using SmartFarm.Core.Common;
using SmartFarm.UI.Theme;

namespace SmartFarm.UI.Controls;

public sealed record FeatureTab(string Title, Control Content);

/// <summary>Khung trang và trạng thái đang phát triển dùng chung. Không truy cập dữ liệu.</summary>
public static class FeaturePage
{
    public static void Demand(Permission permission)
    {
        if (LicenseManager.UsageMode != LicenseUsageMode.Designtime)
            AuthorizationService.Demand(permission);
    }

    public static void Attach(Control host, string title, string description, params FeatureTab[] sections)
    {
        host.SuspendLayout();
        host.BackColor = AppColors.Background;
        host.Dock = DockStyle.Fill;
        var layout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 2,
            Padding = new Padding(24, 18, 24, 24), BackColor = AppColors.Background
        };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        layout.Controls.Add(Header(title, description), 0, 0);

        if (sections.Length == 1)
        {
            sections[0].Content.Dock = DockStyle.Fill;
            layout.Controls.Add(sections[0].Content, 0, 1);
        }
        else
        {
            var tabs = new TabControl
            {
                Dock = DockStyle.Fill, Font = AppFonts.Body, Multiline = true,
                Padding = new Point(14, 7), Margin = Padding.Empty
            };
            foreach (FeatureTab section in sections)
            {
                var tab = new TabPage(section.Title) { BackColor = AppColors.Background, Padding = new Padding(12) };
                section.Content.Dock = DockStyle.Fill;
                tab.Controls.Add(section.Content);
                tabs.TabPages.Add(tab);
            }
            layout.Controls.Add(tabs, 0, 1);
        }
        host.Controls.Add(layout);
        host.ResumeLayout(true);
    }

    public static Control Header(string title, string description)
    {
        var header = new TableLayoutPanel
        {
            Dock = DockStyle.Top, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink,
            ColumnCount = 1, RowCount = 2, Margin = new Padding(0, 0, 0, 18)
        };
        header.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        header.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        header.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        var heading = new Label
        {
            Text = title, AutoSize = true, Dock = DockStyle.Fill, ForeColor = AppColors.TextPrimary,
            Font = new Font("Segoe UI", 20F, FontStyle.Bold), Margin = Padding.Empty
        };
        var subtitle = new Label
        {
            Text = description, AutoSize = true, Dock = DockStyle.Fill,
            ForeColor = AppColors.TextMuted, Font = AppFonts.Body, Margin = new Padding(0, 7, 0, 0)
        };
        header.Controls.Add(heading, 0, 0);
        header.Controls.Add(subtitle, 0, 1);
        WrapToWidth(header, heading, subtitle);
        return header;
    }

    public static Control PendingSection(string description, string[]? columns = null, params string[] actions)
    {
        var card = new CardPanel { Dock = DockStyle.Fill, Padding = new Padding(16), Margin = Padding.Empty };
        var layout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill, ColumnCount = 1, RowCount = actions.Length > 0 ? 3 : 2,
            BackColor = AppColors.Card, Margin = Padding.Empty
        };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        var notice = new Label
        {
            Text = "Chức năng đang được phát triển.\n" + description,
            AutoSize = true, Dock = DockStyle.Fill, Font = AppFonts.Body,
            ForeColor = AppColors.TextSecondary, BackColor = AppColors.Highlight,
            Padding = new Padding(12), Margin = new Padding(0, 0, 0, 16)
        };
        layout.Controls.Add(notice, 0, 0);
        WrapToWidth(layout, notice);

        Control body;
        if (columns is { Length: > 0 })
        {
            AppDataGridView grid = ViewLayout.Grid(columns);
            grid.ReadOnly = true;
            grid.AllowUserToAddRows = false;
            grid.AllowUserToDeleteRows = false;
            grid.AccessibleName = "Bảng dữ liệu chưa kết nối";
            body = grid;
        }
        else
        {
            body = ViewLayout.EmptyState("Chưa triển khai chức năng này.");
        }
        body.Dock = DockStyle.Fill;
        body.Margin = Padding.Empty;
        layout.Controls.Add(body, 0, 1);

        if (actions.Length > 0)
        {
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 56));
            var toolbar = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill, AutoScroll = true, WrapContents = false,
                FlowDirection = FlowDirection.LeftToRight, Margin = new Padding(0, 12, 0, 0)
            };
            foreach (string action in actions)
                toolbar.Controls.Add(ViewLayout.PendingAction(action));
            layout.Controls.Add(toolbar, 0, 2);
        }
        card.Controls.Add(layout);
        return card;
    }

    private static void WrapToWidth(Control container, params Label[] labels)
    {
        void Fit(object? sender, EventArgs args)
        {
            int width = Math.Max(1, container.ClientSize.Width - container.Padding.Horizontal - 8);
            foreach (Label label in labels)
                if (label.MaximumSize.Width != width) label.MaximumSize = new Size(width, 0);
        }
        container.Resize += Fit;
        Fit(container, EventArgs.Empty);
    }

    private static string? scopeLocation;
    private static bool? scopeHasActiveSeason;

    public static event Action? ScopeChanged;

    public static void UpdateScopeContext(string? greenhouseName, string? location, bool? hasActiveSeason)
    {
        scopeLocation = string.IsNullOrWhiteSpace(location) ? null : location.Trim();
        scopeHasActiveSeason = hasActiveSeason;
        if (!string.IsNullOrWhiteSpace(greenhouseName) && AppSession.CurrentUser is { } user &&
            string.IsNullOrWhiteSpace(user.TenNhaKinh))
        {
            // Keep session display consistent if TenNhaKinh was not populated at login
        }
        ScopeChanged?.Invoke();
    }

    public static void ClearScopeContext()
    {
        scopeLocation = null;
        scopeHasActiveSeason = null;
        ScopeChanged?.Invoke();
    }

    public static string? ScopeLocation => scopeLocation;
    public static bool? ScopeHasActiveSeason => scopeHasActiveSeason;

    public static string ScopeDescription()
    {
        var user = AppSession.CurrentUser;
        if (user is null) return string.Empty;

        string baseScope = user.NhaKinhID is int id
            ? "Phạm vi: " + (string.IsNullOrWhiteSpace(user.TenNhaKinh) ? "Nhà kính #" + id : user.TenNhaKinh)
            : user.IsAdmin
                ? "Phạm vi: Nhà kính do bạn phụ trách"
                : "Bạn chưa được phân công nhà kính.";

        if (!string.IsNullOrWhiteSpace(scopeLocation) && user.NhaKinhID.HasValue)
            return $"{baseScope} · {scopeLocation}";

        return baseScope;
    }
}
