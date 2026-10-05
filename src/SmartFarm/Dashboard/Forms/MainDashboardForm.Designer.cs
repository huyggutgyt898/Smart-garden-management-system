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
    protected override void Dispose(bool disposing) { if (disposing) components?.Dispose(); base.Dispose(disposing); }

    private void InitializeComponent()
    {
        components = new System.ComponentModel.Container();
        pnlSidebar = new Sidebar { Name = "pnlSidebar" };
        pnlContent = new Panel { Name = "pnlContent", Dock = DockStyle.Fill,
            BackColor = AppColors.Background };
        SuspendLayout();
        Controls.Add(pnlContent);
        Controls.Add(pnlSidebar);
        Name = "MainDashboardForm";
        Text = "SmartFarm - Quản lý nông trại thông minh";
        Icon = UiAssets.CreateAppIcon();
        AutoScaleMode = AutoScaleMode.Dpi;
        AutoScaleDimensions = new SizeF(96F, 96F);
        MinimumSize = new Size(1040, 640);
        ClientSize = new Size(1366, 768);
        WindowState = FormWindowState.Maximized;
        StartPosition = FormStartPosition.CenterScreen;
        BackColor = AppColors.Background;
        ResumeLayout(false);
    }
}
