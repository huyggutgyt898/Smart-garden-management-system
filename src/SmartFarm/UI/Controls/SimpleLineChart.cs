using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using SmartFarm.UI.Theme;
namespace SmartFarm.UI.Controls;
public class SimpleLineChart : Control
{
    public float[] Values { get; set; } = Array.Empty<float>();
    public Color LineColor { get; set; } = AppColors.Primary;
    public SimpleLineChart() { DoubleBuffered = true; BackColor = AppColors.Card; }
    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e); var g = e.Graphics; g.SmoothingMode = SmoothingMode.AntiAlias;
        var area = new Rectangle(18, 14, Math.Max(1, Width - 36), Math.Max(1, Height - 40));
        using var gridPen = new Pen(AppColors.Border);
        for (int i = 0; i < 4; i++) { int y = area.Top + i * area.Height / 3; g.DrawLine(gridPen, area.Left, y, area.Right, y); }
        if (Values.Length < 2)
        {
            TextRenderer.DrawText(g, "Chưa có dữ liệu", AppFonts.Body, ClientRectangle,
                AppColors.TextMuted, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
            return;
        }
        float min = float.MaxValue, max = float.MinValue;
        foreach (float v in Values) { min = Math.Min(min, v); max = Math.Max(max, v); }
        float range = Math.Max(1, max - min);
        var points = new PointF[Values.Length];
        for (int i = 0; i < Values.Length; i++) points[i] = new PointF(area.Left + area.Width * i / (Values.Length - 1f), area.Bottom - 12 - (Values[i] - min) / range * (area.Height - 24));
        using var pen = new Pen(LineColor, 2.5f);
        g.DrawLines(pen, points);
        using var dot = new SolidBrush(LineColor);
        foreach (var p in points) g.FillEllipse(dot, p.X - 3, p.Y - 3, 6, 6);
    }
}
