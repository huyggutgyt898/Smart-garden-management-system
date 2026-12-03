using System.Drawing;
using System.Windows.Forms;
using SmartFarm.UI.Theme;
namespace SmartFarm.UI.Controls;
public enum BadgeKind { Success, Warning, Error, Info, Neutral }
public class StatusBadge : Control
{
    private BadgeKind kind;
    public BadgeKind Kind { get => kind; set { kind = value; Invalidate(); } }
    public StatusBadge() { Height = 28; Width = 110; Font = AppFonts.Small; }
    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        Color color = Kind switch { BadgeKind.Success => AppColors.Success, BadgeKind.Warning => AppColors.Warning, BadgeKind.Error => AppColors.Error, BadgeKind.Info => AppColors.Info, _ => AppColors.TextMuted };
        using var path = ThemeHelper.RoundedPath(new Rectangle(0, 0, Width - 1, Height - 1), 7);
        using var wash = new SolidBrush(Color.FromArgb(32, color));
        using var ink = new SolidBrush(Color.FromArgb(220, color));
        e.Graphics.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
        e.Graphics.FillPath(wash, path);
        TextRenderer.DrawText(e.Graphics, Text, Font, ClientRectangle, ink.Color, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
    }
}
