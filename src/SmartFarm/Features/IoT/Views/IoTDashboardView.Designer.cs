#nullable enable
namespace SmartFarm.Features.IoT.Views;

partial class IoTDashboardView
{
    private System.ComponentModel.IContainer? components = null;

    protected override void Dispose(bool disposing)
    {
        if (disposing && (components != null))
        {
            components.Dispose();
        }
        base.Dispose(disposing);
    }

    private void InitializeComponent()
    {
        this.components = new System.ComponentModel.Container();
        this.SuspendLayout();
        //
        // IoTDashboardView
        //
        this.AutoScaleDimensions = new System.Drawing.SizeF(96F, 96F);
        this.AutoScaleMode = System.Windows.Forms.AutoScaleMode.Dpi;
        this.BackColor = System.Drawing.Color.FromArgb(243, 250, 253);
        this.Name = "IoTDashboardView";
        this.Size = new System.Drawing.Size(1220, 880);
        this.ResumeLayout(false);
    }
}
