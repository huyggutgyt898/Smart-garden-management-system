namespace SmartFarm.Features.Garden.Views;

partial class GardenView
{
    private System.ComponentModel.IContainer components = null;

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            // Hủy tác vụ đang chạy, dừng timer và gỡ event (xem GardenView.cs).
            ReleaseResources();
            components?.Dispose();
        }
        base.Dispose(disposing);
    }

    private void InitializeComponent()
    {
        this.components = new System.ComponentModel.Container();
        this.SuspendLayout();
        // 
        // GardenView
        // 
        this.ClientSize = new System.Drawing.Size(800, 450);
        this.Name = "GardenView";
        this.ResumeLayout(false);
    }
}