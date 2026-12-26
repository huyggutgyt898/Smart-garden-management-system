using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using SmartFarm.UI.Theme;

namespace SmartFarm.UI.Controls;

public sealed class AppLoadingOverlay : Control
{
    private readonly System.Windows.Forms.Timer animationTimer = new() { Interval = 45 };
    private int angle;
    private string message = "Đang xử lý...";

    public string Message
    {
        get => message;
        set
        {
            message = value;
            Invalidate();
        }
    }

    public AppLoadingOverlay()
    {
        Size = new Size(280, 104);
        BackColor = AppColors.Card;
        Font = AppFonts.Body;
        SetStyle(
            ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint
                | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw,
            true);

        animationTimer.Tick += (_, _) =>
        {
            angle = (angle + 18) % 360;
            Invalidate();
        };
        VisibleChanged += (_, _) =>
        {
            if (Visible)
                animationTimer.Start();
            else
                animationTimer.Stop();
        };
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;

        Rectangle bounds = new(1, 1, ClientSize.Width - 3, ClientSize.Height - 3);
        using GraphicsPath path = ThemeHelper.RoundedPath(bounds, 12);
        using SolidBrush background = new(AppColors.Card);
        using Pen border = new(AppColors.Border);
        e.Graphics.FillPath(background, path);
        e.Graphics.DrawPath(border, path);

        Rectangle ring = new(24, (ClientSize.Height - 38) / 2, 38, 38);
        using Pen trackPen = new(AppColors.Border, 4);
        using Pen spinnerPen = new(AppColors.Primary, 4)
        {
            StartCap = LineCap.Round,
            EndCap = LineCap.Round
        };
        e.Graphics.DrawEllipse(trackPen, ring);
        e.Graphics.DrawArc(spinnerPen, ring, angle, 275);

        Rectangle textBounds = new(ring.Right + 16, 12, Math.Max(0, ClientSize.Width - ring.Right - 32), ClientSize.Height - 24);
        TextRenderer.DrawText(
            e.Graphics,
            message,
            Font,
            textBounds,
            AppColors.TextPrimary,
            TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.WordBreak);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            animationTimer.Stop();
            animationTimer.Dispose();
        }
        base.Dispose(disposing);
    }
}
