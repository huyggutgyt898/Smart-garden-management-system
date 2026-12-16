#nullable enable
using System.Drawing;
using System.Windows.Forms;
using SmartFarm.UI.Controls;
using SmartFarm.UI.Theme;

namespace SmartFarm.Dashboard.Forms;

partial class MainDashboardForm
{
    private System.ComponentModel.IContainer? components = null;
    private Sidebar pnlSidebar = null!;
    private Panel pnlContent = null!;
    private Label lblPageTitle = null!;
    private Label lblScope = null!;
    private Label lblClockTime = null!;
    private Label lblClockZone = null!;
    protected override void Dispose(bool disposing) { if (disposing) components?.Dispose(); base.Dispose(disposing); }

    private void InitializeComponent()
    {
        components = new System.ComponentModel.Container();
        SuspendLayout();
        pnlSidebar = new Sidebar { Name = "pnlSidebar" };
        pnlContent = new Panel
        {
            Name = "pnlContent", Dock = DockStyle.Fill, BackColor = AppColors.Background
        };
        lblPageTitle = new Label
        {
            Name = "lblPageTitle", Text = "Tổng quan", Dock = DockStyle.Fill,
            Font = new Font("Segoe UI", 12F, FontStyle.Bold), ForeColor = AppColors.TextPrimary,
            TextAlign = ContentAlignment.MiddleLeft, AutoEllipsis = true, Margin = Padding.Empty
        };
        lblScope = new Label
        {
            Name = "lblScope", Dock = DockStyle.Fill, Font = AppFonts.Small,
            ForeColor = AppColors.TextMuted, AutoEllipsis = true,
            TextAlign = ContentAlignment.MiddleLeft, Margin = Padding.Empty
        };
        lblClockTime = new Label
        {
            Name = "lblClockTime", Dock = DockStyle.Fill, Font = new Font("Segoe UI", 10F, FontStyle.Bold),
            ForeColor = AppColors.TextPrimary, TextAlign = ContentAlignment.BottomRight, Margin = Padding.Empty
        };
        lblClockZone = new Label
        {
            Name = "lblClockZone", Dock = DockStyle.Fill, Font = AppFonts.Small,
            ForeColor = AppColors.TextMuted, TextAlign = ContentAlignment.TopRight, Margin = Padding.Empty
        };
        var clockPanel = new TableLayoutPanel
        {
            Name = "pnlClock", Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 2,
            Margin = Padding.Empty, Padding = Padding.Empty, BackColor = AppColors.Card
        };
        clockPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        clockPanel.RowStyles.Add(new RowStyle(SizeType.Percent, 55));
        clockPanel.RowStyles.Add(new RowStyle(SizeType.Percent, 45));
        clockPanel.Controls.Add(lblClockTime, 0, 0);
        clockPanel.Controls.Add(lblClockZone, 0, 1);
        var topbar = new TableLayoutPanel
        {
            Name = "pnlTopbar", Dock = DockStyle.Top, Height = 74, ColumnCount = 2, RowCount = 2,
            Padding = new Padding(24, 10, 24, 10), BackColor = AppColors.Card
        };
        topbar.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 68));
        topbar.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 32));
        topbar.RowStyles.Add(new RowStyle(SizeType.Percent, 60));
        topbar.RowStyles.Add(new RowStyle(SizeType.Percent, 40));
        topbar.Controls.Add(lblPageTitle, 0, 0);
        topbar.Controls.Add(lblScope, 0, 1);
        topbar.Controls.Add(clockPanel, 1, 0);
        topbar.SetRowSpan(clockPanel, 2);
        var workspace = new Panel { Name = "pnlWorkspace", Dock = DockStyle.Fill, BackColor = AppColors.Background };
        workspace.Controls.Add(pnlContent);
        workspace.Controls.Add(topbar);
        Controls.Add(workspace);
        Controls.Add(pnlSidebar);
        Name = "MainDashboardForm";
        Text = "SmartFarm - Quản lý nhà kính";
        Icon = UiAssets.CreateAppIcon();
        AutoScaleMode = AutoScaleMode.Dpi;
        AutoScaleDimensions = new SizeF(96F, 96F);
        MinimumSize = new Size(940, 560);
        ClientSize = new Size(1366, 768);
        WindowState = FormWindowState.Maximized;
        StartPosition = FormStartPosition.CenterScreen;
        BackColor = AppColors.Background;
        ResumeLayout(true);
    }
}
