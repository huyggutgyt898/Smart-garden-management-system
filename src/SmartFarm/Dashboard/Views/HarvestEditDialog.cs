using System;
using System.Drawing;
using System.Windows.Forms;
using SmartFarm.Data.Repositories;

namespace SmartFarm.Dashboard.Views;

internal sealed class HarvestEditDialog : Form
{
    public HarvestRow? Result { get; private set; }

    public HarvestEditDialog(long seasonId, HarvestRow? existing = null)
    {
        Text = existing is null ? "Thêm dữ liệu thu hoạch" : "Sửa dữ liệu thu hoạch";
        Size = new Size(460, 300);
        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;

        var date = new DateTimePicker { Format = DateTimePickerFormat.Short, Value = existing?.NgayThuHoach ?? DateTime.Today };
        var yield = new TextBox { Text = existing?.SanLuong.ToString("0.00") };
        var note = new TextBox { Multiline = true, Height = 70 };
        if (existing is not null) note.Text = existing.GhiChu;
        var error = new Label { ForeColor = Color.Red, Height = 30 };
        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, Padding = new Padding(20) };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 130));
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        layout.Controls.Add(new Label { Text = "Ngày thu hoạch (*):", Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft }, 0, 0);
        layout.Controls.Add(date, 1, 0);
        layout.Controls.Add(new Label { Text = "Sản lượng (kg) (*):", Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft }, 0, 1);
        layout.Controls.Add(yield, 1, 1);
        layout.Controls.Add(new Label { Text = "Ghi chú:", Dock = DockStyle.Fill, TextAlign = ContentAlignment.TopLeft }, 0, 2);
        layout.Controls.Add(note, 1, 2);
        layout.Controls.Add(error, 0, 3);
        layout.SetColumnSpan(error, 2);

        var buttons = new FlowLayoutPanel { Dock = DockStyle.Bottom, FlowDirection = FlowDirection.RightToLeft, Height = 50 };
        var save = new Button { Text = "Lưu", Width = 100, Height = 34, DialogResult = DialogResult.None };
        var cancel = new Button { Text = "Hủy", Width = 100, Height = 34, DialogResult = DialogResult.Cancel };
        save.Click += (_, _) =>
        {
            if (!decimal.TryParse(yield.Text.Trim(), out decimal value) || value < 0)
            {
                error.Text = "* Sản lượng phải là số lớn hơn hoặc bằng 0.";
                return;
            }
            Result = new HarvestRow(existing?.MaThuHoach ?? 0, seasonId, date.Value.Date, value,
                string.IsNullOrWhiteSpace(note.Text) ? null : note.Text.Trim());
            DialogResult = DialogResult.OK;
        };
        buttons.Controls.Add(save);
        buttons.Controls.Add(cancel);
        Controls.Add(layout);
        Controls.Add(buttons);
    }
}
