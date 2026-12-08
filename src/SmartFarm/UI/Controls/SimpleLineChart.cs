using System;
using System.ComponentModel;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Windows.Forms;
using SmartFarm.UI.Theme;

namespace SmartFarm.UI.Controls;

public class SimpleLineChart : Control
{
    [Browsable(false)]
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public float[] Values { get; set; } = Array.Empty<float>();

    [Browsable(false)]
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public float[] SecondaryValues { get; set; } = Array.Empty<float>();

    [Category("Appearance")]
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Visible)]
    public Color LineColor { get; set; } = AppColors.Primary;

    [Category("Appearance")]
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Visible)]
    public Color SecondaryLineColor { get; set; } = AppColors.Info;

    public SimpleLineChart()
    {
        DoubleBuffered = true;
        BackColor = AppColors.Card;
    }

    public void Append(float value)
    {
        const int maximumPoints = 30;
        Values = AppendValue(Values, value, maximumPoints);
        Invalidate();
    }

    public void AppendSecondary(float value)
    {
        SecondaryValues = AppendValue(SecondaryValues, value, 30);
        Invalidate();
    }

    public void Clear()
    {
        Values = Array.Empty<float>();
        SecondaryValues = Array.Empty<float>();
        Invalidate();
    }

    public void ClearPrimary()
    {
        Values = Array.Empty<float>();
        Invalidate();
    }

    public void ClearSecondary()
    {
        SecondaryValues = Array.Empty<float>();
        Invalidate();
    }

    private static float[] AppendValue(float[] values, float value, int maximumPoints) =>
        values.Length == 0
            ? new[] { value }
            : values.Length < maximumPoints
                ? values.Concat(new[] { value }).ToArray()
                : values.Skip(1).Concat(new[] { value }).ToArray();

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        Graphics graphics = e.Graphics;
        graphics.SmoothingMode = SmoothingMode.AntiAlias;
        var area = new Rectangle(18, 14, Math.Max(1, Width - 36), Math.Max(1, Height - 40));

        using (var gridPen = new Pen(AppColors.Border))
        {
            for (int i = 0; i < 4; i++)
            {
                int y = area.Top + i * area.Height / 3;
                graphics.DrawLine(gridPen, area.Left, y, area.Right, y);
            }
        }

        if (Values.Length < 2 && SecondaryValues.Length < 2)
        {
            TextRenderer.DrawText(graphics, "Chưa có dữ liệu", AppFonts.Body, ClientRectangle,
                AppColors.TextMuted, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
            return;
        }

        DrawSeries(graphics, Values, area, LineColor);
        DrawSeries(graphics, SecondaryValues, area, SecondaryLineColor);
    }

    private static void DrawSeries(Graphics graphics, float[] values, Rectangle area, Color color)
    {
        if (values.Length < 2)
            return;

        float min = float.MaxValue;
        float max = float.MinValue;
        foreach (float value in values)
        {
            min = Math.Min(min, value);
            max = Math.Max(max, value);
        }

        float range = Math.Max(1, max - min);
        var points = new PointF[values.Length];
        for (int i = 0; i < values.Length; i++)
        {
            points[i] = new PointF(
                area.Left + area.Width * i / (values.Length - 1f),
                area.Bottom - 12 - (values[i] - min) / range * (area.Height - 24));
        }

        using (var pen = new Pen(color, 2.5f))
            graphics.DrawLines(pen, points);
        using (var dot = new SolidBrush(color))
        {
            foreach (PointF point in points)
                graphics.FillEllipse(dot, point.X - 3, point.Y - 3, 6, 6);
        }
    }
}
