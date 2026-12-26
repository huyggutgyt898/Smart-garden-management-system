using System;
using System.Drawing;
using System.Windows.Forms;
using SmartFarm.UI.Theme;
namespace SmartFarm.UI.Controls;
public class AppDataGridView : DataGridView
{
    private int clickedSelectedRow = -1;

    public bool ToggleSelectionOnClick { get; set; }

    public AppDataGridView()
    {
        BorderStyle = BorderStyle.None;
        BackgroundColor = AppColors.Card;
        EnableHeadersVisualStyles = false;
        ColumnHeadersDefaultCellStyle.BackColor = AppColors.Highlight;
        ColumnHeadersDefaultCellStyle.ForeColor = AppColors.TextSecondary;
        ColumnHeadersDefaultCellStyle.Font = AppFonts.CardTitle;
        ColumnHeadersHeight = 49; ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.AutoSize;
        DefaultCellStyle.BackColor = AppColors.Card;
        DefaultCellStyle.ForeColor = AppColors.TextPrimary;
        DefaultCellStyle.SelectionBackColor = AppColors.Highlight;
        DefaultCellStyle.SelectionForeColor = AppColors.TextPrimary;
        DefaultCellStyle.Font = AppFonts.Body;
        RowTemplate.Height = 46;
        RowHeadersVisible = false; AllowUserToAddRows = false; AllowUserToDeleteRows = false;
        ReadOnly = true; MultiSelect = false;
        SelectionMode = DataGridViewSelectionMode.FullRowSelect;
        AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
        ScrollBars = ScrollBars.Both;
        CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal;
        GridColor = AppColors.Border;
    }

    protected override void OnCellMouseDown(DataGridViewCellMouseEventArgs e)
    {
        clickedSelectedRow = ToggleSelectionOnClick && e.RowIndex >= 0 && Rows[e.RowIndex].Selected
            ? e.RowIndex
            : -1;
        base.OnCellMouseDown(e);
    }

    protected override void OnCellClick(DataGridViewCellEventArgs e)
    {
        bool shouldToggleOff = ToggleSelectionOnClick
            && e.RowIndex >= 0
            && e.RowIndex == clickedSelectedRow;
        clickedSelectedRow = -1;
        base.OnCellClick(e);

        if (!shouldToggleOff || e.RowIndex >= Rows.Count || !Rows[e.RowIndex].Selected)
            return;

        ClearSelection();
        CurrentCell = null;
        OnSelectionChanged(EventArgs.Empty);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        if (Rows.Count == 0)
        {
            var area = new Rectangle(0, ColumnHeadersHeight + 8, ClientSize.Width,
                System.Math.Max(0, ClientSize.Height - ColumnHeadersHeight - 12));
            TextRenderer.DrawText(e.Graphics, "Chưa có dữ liệu", AppFonts.Body, area,
                AppColors.TextMuted, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter |
                TextFormatFlags.EndEllipsis);
        }
    }

    protected override void OnCellPainting(DataGridViewCellPaintingEventArgs e)
    {
        if (e.RowIndex >= 0 && e.ColumnIndex >= 0 && Columns[e.ColumnIndex].HeaderText == "Trạng thái" && e.Value != null)
        {
            e.PaintBackground(e.CellBounds, true);
            string status = e.Value.ToString() ?? "";
            Color accent = status.Contains("Hoạt động") || status.Contains("Hoàn thành") || status.Contains("Phát triển") ? AppColors.Success :
                status.Contains("Cảnh báo") || status.Contains("Chú ý") || status.Contains("Cần") ? AppColors.Warning :
                status.Contains("khóa") || status.Contains("Lỗi") ? AppColors.Error : AppColors.Info;
            var bounds = new Rectangle(e.CellBounds.Left + 9, e.CellBounds.Top + 10, Math.Min(e.CellBounds.Width - 18, Math.Max(95, status.Length * 8 + 18)), 26);
            if (bounds.Width > 0)
            {
                using var path = ThemeHelper.RoundedPath(bounds, 7);
                using var brush = new SolidBrush(Color.FromArgb(32, accent));
                e.Graphics.FillPath(brush, path);
                TextRenderer.DrawText(e.Graphics, status, AppFonts.Small, bounds, AppColors.TextSecondary, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
            }
            e.Handled = true;
            return;
        }
        base.OnCellPainting(e);
    }

}
