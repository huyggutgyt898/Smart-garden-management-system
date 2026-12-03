#nullable enable
using System.Windows.Forms;
namespace SmartFarm.Dashboard.Views;
public partial class StatisticsView
{
    private System.ComponentModel.IContainer? components = null;
    protected override void Dispose(bool disposing) { if (disposing) components?.Dispose(); base.Dispose(disposing); }
    private void InitializeComponent() { components = new System.ComponentModel.Container(); Name = "StatisticsView"; Dock = DockStyle.Fill; }
}
