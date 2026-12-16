using System;
using System.Drawing;
using System.Drawing.Drawing2D;

namespace SmartFarm.UI.Theme;

// Images are embedded so a published executable does not depend on the working directory.
public static class UiAssets
{
    public static Bitmap LoginBackground { get; } = Load("LoginBackground.png");
    public static Bitmap Logo { get; } = Load("SmartFarmLogo.png");
    private static Bitmap Sprite { get; } = Load("SidebarIcons.png");

    static UiAssets() => AppDomain.CurrentDomain.ProcessExit += (_, _) =>
    {
        LoginBackground.Dispose();
        Logo.Dispose();
        Sprite.Dispose();
    };

    private static Bitmap Load(string filename)
    {
        var assembly = typeof(UiAssets).Assembly;
        using var stream = assembly.GetManifestResourceStream("SmartFarm.Assets." + filename)
            ?? throw new InvalidOperationException("Không tìm thấy ảnh tích hợp: " + filename);
        using var decoded = Image.FromStream(stream);
        return new Bitmap(decoded);
    }

    public static Icon CreateAppIcon()
    {
        using var stream = typeof(UiAssets).Assembly.GetManifestResourceStream("SmartFarm.Assets.SmartFarm.ico")
            ?? throw new InvalidOperationException("Không tìm thấy biểu tượng ứng dụng tích hợp.");
        return new Icon(stream);
    }

    // Source positions follow the supplied 4-column / 2-row transparent icon sheet.
    public static Bitmap Icon(int index)
    {
        Rectangle[] bounds =
        {
            new(98, 145, 290, 282), new(531, 151, 278, 274),
            new(953, 162, 300, 263), new(1372, 150, 300, 278),
            new(108, 501, 260, 295), new(518, 513, 296, 283),
            new(978, 542, 266, 250), new(1379, 503, 291, 294)
        };
        if (index < 0 || index >= bounds.Length) throw new ArgumentOutOfRangeException(nameof(index));
        var icon = new Bitmap(96, 96);
        using var g = Graphics.FromImage(icon);
        g.CompositingQuality = CompositingQuality.HighQuality;
        g.InterpolationMode = InterpolationMode.HighQualityBicubic;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.DrawImage(Sprite, new Rectangle(2, 2, 92, 92), bounds[index], GraphicsUnit.Pixel);
        return icon;
    }
}
