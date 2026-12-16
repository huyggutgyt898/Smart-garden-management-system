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

    [Category("Appearance")]
    [DefaultValue(true)]
    public bool ShowGridLines { get; set; } = true;

    [Category("Appearance")]
    [DefaultValue(true)]
    public bool ShowPointMarkers { get; set; } = true;

    [Category("Appearance")]
    [DefaultValue(false)]
    public bool ShowLastPoint { get; set; }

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
        var area = ShowGridLines
            ? new Rectangle(18, 14, Math.Max(1, Width - 36), Math.Max(1, Height - 40))
            : new Rectangle(4, 3, Math.Max(1, Width - 8), Math.Max(1, Height - 6));

        if (ShowGridLines)
        {
            using var gridPen = new Pen(AppColors.Border);
            for (int i = 0; i < 4; i++)
            {
                int y = area.Top + i * area.Height / 3;
                graphics.DrawLine(gridPen, area.Left, y, area.Right, y);
            }
        }

        if (!HasTrend(Values) && !HasTrend(SecondaryValues))
        {
            TextRenderer.DrawText(graphics, "Chưa có dữ liệu", AppFonts.Body, ClientRectangle,
                AppColors.TextMuted, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
            return;
        }

        DrawSeries(graphics, Values, area, LineColor);
        DrawSeries(graphics, SecondaryValues, area, SecondaryLineColor);
    }

    private static bool HasTrend(float[] values) =>
        values.Count(float.IsFinite) >= 2;

    private void DrawSeries(Graphics graphics, float[] values, Rectangle area, Color color)
    {
        if (!HasTrend(values))
            return;

        float min = float.MaxValue;
        float max = float.MinValue;
        foreach (float value in values)
        {
            if (!float.IsFinite(value))
                continue;

            min = Math.Min(min, value);
            max = Math.Max(max, value);
        }

        float range = max - min;
        float verticalInset = ShowGridLines ? 12 : 2;
        float availableHeight = Math.Max(1, area.Height - verticalInset * 2);
        var points = new PointF?[values.Length];
        for (int i = 0; i < values.Length; i++)
        {
            if (!float.IsFinite(values[i]))
                continue;

            float y = range == 0 && !ShowGridLines
                ? area.Top + area.Height / 2f
                : area.Bottom - verticalInset -
                  (range == 0 ? 0 : (values[i] - min) / range) * availableHeight;
            points[i] = new PointF(
                area.Left + area.Width * i / (values.Length - 1f),
                y);
        }

        using var pen = new Pen(color, ShowGridLines ? 2.5f : 2f);
        var segment = new System.Collections.Generic.List<PointF>();
        foreach (PointF? point in points)
        {
            if (point is PointF validPoint)
            {
                segment.Add(validPoint);
                continue;
            }

            DrawSegment(graphics, pen, segment);
            segment.Clear();
        }
        DrawSegment(graphics, pen, segment);

        using (var dot = new SolidBrush(color))
        {
            if (ShowPointMarkers)
            {
                foreach (PointF? point in points)
                {
                    if (point is PointF validPoint)
                        graphics.FillEllipse(dot, validPoint.X - 3, validPoint.Y - 3, 6, 6);
                }
            }
            else if (ShowLastPoint)
            {
                for (int index = points.Length - 1; index >= 0; index--)
                {
                    if (points[index] is PointF lastPoint)
                    {
                        graphics.FillEllipse(dot, lastPoint.X - 3, lastPoint.Y - 3, 6, 6);
                        break;
                    }
                }
            }
        }
    }

    private static void DrawSegment(
        Graphics graphics,
        Pen pen,
        System.Collections.Generic.List<PointF> segment)
    {
        if (segment.Count >= 2)
            graphics.DrawLines(pen, segment.ToArray());
    }
}
