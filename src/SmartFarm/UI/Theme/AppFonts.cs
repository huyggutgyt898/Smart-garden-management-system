using System.Drawing;
namespace SmartFarm.UI.Theme;
public static class AppFonts
{
    public static Font Body => new Font("Segoe UI", 10F);
    public static Font Small => new Font("Segoe UI", 9F);
    public static Font Heading => new Font("Segoe UI", 23F, FontStyle.Bold);
    public static Font CardTitle => new Font("Segoe UI", 11F, FontStyle.Bold);
    public static Font Metric => new Font("Segoe UI", 22F, FontStyle.Bold);
}
