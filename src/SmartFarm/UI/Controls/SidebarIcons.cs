using System.Drawing;
using System.Drawing.Drawing2D;
using SmartFarm.UI.Theme;

namespace SmartFarm.UI.Controls;

internal enum SidebarIcon { Home, Greenhouse, People, Plant, Calendar, Task, Sensor, Sparkles, Report, Account, Warning, Notebook }

internal static class SidebarIcons
{
    internal static Bitmap Create(SidebarIcon kind)
    {
        int existing = kind switch
        {
            SidebarIcon.Home => 0, SidebarIcon.Greenhouse => 1, SidebarIcon.People => 2,
            SidebarIcon.Plant => 3, SidebarIcon.Task => 4, SidebarIcon.Sensor => 5,
            SidebarIcon.Report => 6, SidebarIcon.Account => 7, _ => -1
        };
        if (existing >= 0) return UiAssets.Icon(existing);

        // Hai biểu tượng mới được vẽ cùng phong cách nét trắng, không thêm thư viện.
        var image = new Bitmap(96, 96);
        using var graphics = Graphics.FromImage(image);
        graphics.SmoothingMode = SmoothingMode.AntiAlias;
        using var pen = new Pen(Color.White, 6) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round };
        if (kind == SidebarIcon.Warning)
        {
            graphics.DrawPolygon(pen, new[]
            {
                new Point(48, 14), new Point(84, 78), new Point(12, 78)
            });
            graphics.DrawLine(pen, 48, 35, 48, 58);
            graphics.DrawEllipse(pen, 45, 65, 6, 6);
        }
        else if (kind == SidebarIcon.Notebook)
        {
            graphics.DrawRectangle(pen, 22, 14, 56, 68);
            graphics.DrawLine(pen, 15, 29, 27, 29);
            graphics.DrawLine(pen, 15, 48, 27, 48);
            graphics.DrawLine(pen, 15, 67, 27, 67);
            graphics.DrawLine(pen, 36, 33, 66, 33);
            graphics.DrawLine(pen, 36, 48, 66, 48);
            graphics.DrawLine(pen, 36, 63, 56, 63);
        }
        else if (kind == SidebarIcon.Calendar)
        {
            graphics.DrawRectangle(pen, 15, 23, 66, 59);
            graphics.DrawLine(pen, 15, 40, 81, 40);
            graphics.DrawLine(pen, 32, 14, 32, 30);
            graphics.DrawLine(pen, 64, 14, 64, 30);
            graphics.DrawLine(pen, 30, 55, 38, 55);
            graphics.DrawLine(pen, 55, 55, 63, 55);
            graphics.DrawLine(pen, 30, 69, 38, 69);
        }
        else
        {
            DrawSparkle(graphics, pen, 41, 54, 27);
            DrawSparkle(graphics, pen, 73, 22, 13);
            graphics.DrawLine(pen, 73, 65, 73, 81);
            graphics.DrawLine(pen, 65, 73, 81, 73);
        }
        return image;
    }

    private static void DrawSparkle(Graphics graphics, Pen pen, int x, int y, int radius) =>
        graphics.DrawPolygon(pen, new[]
        {
            new Point(x, y - radius), new Point(x + 7, y - 7), new Point(x + radius, y),
            new Point(x + 7, y + 7), new Point(x, y + radius), new Point(x - 7, y + 7),
            new Point(x - radius, y), new Point(x - 7, y - 7)
        });
}
