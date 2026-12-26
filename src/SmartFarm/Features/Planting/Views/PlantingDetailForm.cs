using System;
using System.Drawing;
using System.Windows.Forms;
using SmartFarm.Features.Planting.Models;
using SmartFarm.Data.Repositories;
using SmartFarm.UI.Controls;
using SmartFarm.UI.Theme;

namespace SmartFarm.Features.Planting.Views;

internal sealed class PlantingDetailForm : Form
{
    public PlantingDetailForm(PlantingRecord record)
    {
        ArgumentNullException.ThrowIfNull(record);

        Text = $"Chi tiết mùa vụ #{record.MuaVuID}";
        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        ClientSize = new Size(560, 520);
        BackColor = AppColors.Card;

        var panel = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 9,
            Padding = new Padding(24),
            BackColor = AppColors.Card
        };
        panel.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 150));
        panel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        for (int i = 0; i < 9; i++)
            panel.RowStyles.Add(new RowStyle(SizeType.Absolute, 44));

        AddRow(panel, 0, "Mã mùa vụ", record.MuaVuID.ToString());
        AddRow(panel, 1, "Nhà kính", record.TenNhaKinh);
        AddRow(panel, 2, "Cây trồng", record.TenCay);
        AddRow(panel, 3, "Ngày bắt đầu", record.NgayBatDau.ToString("dd/MM/yyyy"));
        AddRow(panel, 4, "Ngày kết thúc", record.NgayKetThuc?.ToString("dd/MM/yyyy") ?? "Chưa kết thúc");
        AddRow(panel, 5, "Trạng thái", PlantingRecordRepository.MapStatusToDisplay(record.TrangThai));
        AddRow(panel, 6, "Giá bán TB", record.GiaBanTrungBinh.HasValue
            ? record.GiaBanTrungBinh.Value.ToString("N0") + " VNĐ"
            : "Chưa có");
        AddRow(panel, 7, "Lý do kết thúc", string.IsNullOrWhiteSpace(record.LyDoKetThuc)
            ? "Không có"
            : record.LyDoKetThuc);

        var close = new AppButton
        {
            Text = "Đóng",
            Kind = ButtonKind.Secondary,
            Width = 110,
            Anchor = AnchorStyles.Right
        };
        close.Click += (_, _) => Close();
        panel.Controls.Add(close, 1, 8);
        Controls.Add(panel);
        AcceptButton = close;
    }

    private static void AddRow(TableLayoutPanel panel, int row, string label, string value)
    {
        panel.Controls.Add(new Label
        {
            Text = label,
            Dock = DockStyle.Fill,
            Font = AppFonts.Body,
            ForeColor = AppColors.TextMuted,
            TextAlign = ContentAlignment.MiddleLeft
        }, 0, row);
        panel.Controls.Add(new Label
        {
            Text = value,
            Dock = DockStyle.Fill,
            Font = AppFonts.Body,
            ForeColor = AppColors.TextPrimary,
            AutoEllipsis = true,
            TextAlign = ContentAlignment.MiddleLeft
        }, 1, row);
    }
}
