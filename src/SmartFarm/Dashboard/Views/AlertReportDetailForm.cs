using System;
using System.Drawing;
using System.Windows.Forms;
using SmartFarm.Data.Repositories;

namespace SmartFarm.Dashboard.Views;

internal sealed class AlertReportDetailForm : Form
{
    public AlertReportDetailForm(AlertReportRow row)
    {
        Text = $"Chi tiết cảnh báo #{row.Id}";
        Size = new Size(560, 520);
        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;

        var layout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            Padding = new Padding(20),
            BackColor = Color.White
        };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 150));
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));

        void Add(string label, string value)
        {
            int r = layout.RowCount++;
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 34));
            layout.Controls.Add(new Label
            {
                Text = label,
                Dock = DockStyle.Fill,
                TextAlign = ContentAlignment.MiddleLeft,
                Font = new Font("Segoe UI", 9f, FontStyle.Bold)
            }, 0, r);
            layout.Controls.Add(new Label
            {
                Text = value,
                Dock = DockStyle.Fill,
                TextAlign = ContentAlignment.MiddleLeft
            }, 1, r);
        }

        Add("Mã cảnh báo:", row.Id.ToString());
        Add("Mã cảm biến:", row.SensorId.ToString());
        Add("Cảm biến:", row.SensorType);
        Add("Thiết bị:", row.DeviceName);
        Add("Vị trí:", row.DeviceLocation ?? "");
        Add("Giá trị:", $"{row.MeasuredValue:#,##0.00}{(string.IsNullOrWhiteSpace(row.Unit) ? "" : " " + row.Unit)}");
        Add("Mức độ:", row.Severity);
        Add("Trạng thái:", row.Status);
        Add("Thời gian tạo:", row.CreatedAt.ToLocalTime().ToString("dd/MM/yyyy HH:mm"));
        Add("Mã người xử lý:", row.ProcessorId?.ToString() ?? "");
        Add("Thời gian xử lý:", row.ProcessedAt?.ToLocalTime().ToString("dd/MM/yyyy HH:mm") ?? "");
        Add("Người xử lý:", string.IsNullOrWhiteSpace(row.ProcessorName) ? "Chưa xử lý" : row.ProcessorName);
        Add("Số điện thoại:", row.ProcessorPhone);

        var close = new Button
        {
            Text = "Đóng",
            Width = 100,
            Height = 34,
            Dock = DockStyle.Right
        };
        close.Click += (_, _) => Close();
        layout.Controls.Add(close, 1, layout.RowCount++);
        Controls.Add(layout);
    }
}
