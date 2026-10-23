using System.Drawing;
using System.Windows.Forms;
using SmartFarm.UI.Theme;
namespace SmartFarm.UI.Controls;
public class CardPanel : Panel
{
    public CardPanel()
    {
        BackColor = AppColors.Card; Padding = new Padding(16);
        Margin = new Padding(0, 0, 0, 16);
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true);
    }
    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        using var path = ThemeHelper.RoundedPath(new Rectangle(0, 0, Width - 1, Height - 1), 10);
        using var pen = new Pen(AppColors.Border);
        e.Graphics.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
        e.Graphics.DrawPath(pen, path);
    }
}
