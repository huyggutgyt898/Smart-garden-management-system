using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using SmartFarm.UI.Theme;

namespace SmartFarm.UI.Controls;

public sealed class FarmBanner : Control
{
    public string Title { get; set; }
    public string Subtitle { get; set; }

    public FarmBanner(string title, string subtitle)
    {
        Title = title;
        Subtitle = subtitle;
        Height = 175;
        DoubleBuffered = true;
        BackColor = AppColors.Background;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        if (Width <= 0 || Height <= 0) return;
        var g = e.Graphics;
        g.InterpolationMode = InterpolationMode.HighQualityBicubic;
        // Reuse the real farm photograph as a restrained landscape header.
        var source = new Rectangle(0, 215, UiAssets.LoginBackground.Width, 505);
        g.DrawImage(UiAssets.LoginBackground, ClientRectangle, source, GraphicsUnit.Pixel);
        using (var wash = new LinearGradientBrush(ClientRectangle,
                   Color.FromArgb(251, 255, 255, 255), Color.FromArgb(20, 255, 255, 255),
                   LinearGradientMode.Horizontal))
            g.FillRectangle(wash, ClientRectangle);
        using var titleFont = new Font("Segoe UI", 25f, FontStyle.Bold);
        using var subtitleFont = AppFonts.Body;
        int textWidth = Math.Max(100, Width - 58);
        TextRenderer.DrawText(g, Title, titleFont, new Rectangle(25, 29, textWidth, 59),
            AppColors.TextPrimary, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.SingleLine);
        using var accent = new SolidBrush(AppColors.Primary);
        g.FillRectangle(accent, 28, 99, 76, 5);
        TextRenderer.DrawText(g, Subtitle, subtitleFont, new Rectangle(25, 113, textWidth, 40),
            AppColors.TextSecondary, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.SingleLine);
    }
}
