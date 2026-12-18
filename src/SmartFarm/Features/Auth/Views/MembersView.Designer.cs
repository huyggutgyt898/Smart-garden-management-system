#nullable enable
using System.Windows.Forms;
namespace SmartFarm.Features.Auth.Views;
public partial class MembersView
{
    private System.ComponentModel.IContainer? components = null;
    protected override void Dispose(bool disposing) { if (disposing) { ReleaseMembersResources(); components?.Dispose(); } base.Dispose(disposing); }
    private void InitializeComponent()
    {
        SuspendLayout();
        // 
        // MembersView
        // 
        Name = "MembersView";
        Size = new System.Drawing.Size(1159, 1242);
        ResumeLayout(false);
    }
}
