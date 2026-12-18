using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Printing;
using System.IO;
using System.Text;
using System.Windows.Forms;
using SmartFarm.Data.Repositories;
using SmartFarm.Features.Planting.Models;

namespace SmartFarm.Features.Planting.Views;

public partial class SeasonReportPreviewForm : Form
{
    private readonly List<PlantingRecord> _records;
    private readonly PrintDocument _printDoc = new();
    private readonly PrintPreviewControl _previewControl = new();

    public SeasonReportPreviewForm(List<PlantingRecord> records)
    {
        _records = records;
        InitCustomComponents();
    }

    private void InitCustomComponents()
    {
        Text = "Xem trước báo cáo mùa vụ";
        Size = new Size(880, 720);
        StartPosition = FormStartPosition.CenterParent;
        BackColor = Color.FromArgb(240, 240, 240);

        // Thanh công cụ trên cùng giống FastReport
        var toolStrip = new ToolStrip { ImageScalingSize = new Size(20, 20), GripStyle = ToolStripGripStyle.Hidden };

        var btnPrint = new ToolStripButton(" In báo cáo")
        {
            Font = new Font("Segoe UI", 9f, FontStyle.Bold)
        };
        btnPrint.Click += (s, e) =>
        {
            using var printDlg = new PrintDialog { Document = _printDoc };
            if (printDlg.ShowDialog() == DialogResult.OK)
            {
                _printDoc.Print();
            }
        };

        var btnExportExcel = new ToolStripButton(" Xuất Excel (.csv)")
        {
            Font = new Font("Segoe UI", 9f, FontStyle.Bold)
        };
        btnExportExcel.Click += (s, e) => ExportToExcel();

        toolStrip.Items.Add(btnPrint);
        toolStrip.Items.Add(new ToolStripSeparator());
        toolStrip.Items.Add(btnExportExcel);

        // Thiết lập trang in A4 dọc
        _printDoc.DefaultPageSettings.PaperSize = new PaperSize("A4", 827, 1169);
        _printDoc.DefaultPageSettings.Margins = new Margins(40, 40, 40, 40);
        _printDoc.PrintPage += PrintDoc_PrintPage;

        // Vùng xem trước trang giấy A4
        _previewControl.Dock = DockStyle.Fill;
        _previewControl.Document = _printDoc;
        _previewControl.Zoom = 1.0;
        _previewControl.AutoZoom = false;

        Controls.Add(_previewControl);
        Controls.Add(toolStrip);
    }

    private void PrintDoc_PrintPage(object sender, PrintPageEventArgs e)
    {
        var g = e.Graphics;
        if (g == null) return;

        using var fontTitle = new Font("Arial", 14, FontStyle.Bold);
        using var fontSub = new Font("Arial", 9.5f, FontStyle.Italic);
        using var fontHeader = new Font("Arial", 9.5f, FontStyle.Bold);
        using var fontBody = new Font("Arial", 9f, FontStyle.Regular);
        using var fontFooter = new Font("Arial", 8.5f, FontStyle.Italic);

        using var pen = new Pen(Color.Black, 1);
        using var brush = new SolidBrush(Color.Black);
        using var headerBrush = new SolidBrush(Color.FromArgb(235, 235, 235));

        int startX = 40;
        int currentY = 50;
        int printableWidth = e.PageBounds.Width - 80;

        // 1. Tiêu đề báo cáo
        string title = "BÁO CÁO THEO DÕI MÙA VỤ NÔNG TRẠI";
        var titleSize = g.MeasureString(title, fontTitle);
        g.DrawString(title, fontTitle, brush, startX + (printableWidth - titleSize.Width) / 2, currentY);
        currentY += 28;

        string printDate = $"Ngày in: {DateTime.Now:dd/MM/yyyy HH:mm}";
        var subSize = g.MeasureString(printDate, fontSub);
        g.DrawString(printDate, fontSub, brush, startX + (printableWidth - subSize.Width) / 2, currentY);
        currentY += 30;

        // 2. Kích thước và tiêu đề cột bảng
        string[] headers = { "STT", "Mã vụ", "Nhà kính", "Cây trồng", "Bắt đầu", "Kết thúc", "Đơn vị", "Giá bán TB", "Trạng thái" };
        int[] colWidths = { 40, 50, 110, 110, 80, 80, 50, 95, 95 }; // Tổng = 710px
        int rowHeight = 26;

        // Vẽ Header
        int curX = startX;
        for (int i = 0; i < headers.Length; i++)
        {
            var rect = new Rectangle(curX, currentY, colWidths[i], rowHeight);
            g.FillRectangle(headerBrush, rect);
            g.DrawRectangle(pen, rect);

            var sf = new StringFormat
            {
                Alignment = (i == 0 || i == 1 || i == 4 || i == 5 || i == 6) ? StringAlignment.Center :
                            (i == 7 ? StringAlignment.Far : StringAlignment.Near),
                LineAlignment = StringAlignment.Center
            };

            int pad = (i == 7) ? -4 : 4;
            var textRect = new Rectangle(rect.X + pad, rect.Y, rect.Width - 8, rect.Height);
            g.DrawString(headers[i], fontHeader, brush, textRect, sf);
            curX += colWidths[i];
        }
        currentY += rowHeight;

        // 3. Vẽ từng dòng dữ liệu
        int stt = 1;
        foreach (var r in _records)
        {
            curX = startX;
            string start = r.NgayBatDau.ToString("dd/MM/yyyy");
            string end = r.NgayKetThuc.HasValue ? r.NgayKetThuc.Value.ToString("dd/MM/yyyy") : "-";
            string price = r.GiaBanTrungBinh.HasValue ? r.GiaBanTrungBinh.Value.ToString("#,##0") : "0";
            string status = PlantingRecordRepository.MapStatusToDisplay(r.TrangThai);

            string[] rowData = {
                stt.ToString(),
                r.MuaVuID.ToString(),
                r.TenNhaKinh,
                r.TenCay,
                start,
                end,
                r.DonViSanLuong ?? "kg",
                price,
                status
            };

            for (int i = 0; i < rowData.Length; i++)
            {
                var rect = new Rectangle(curX, currentY, colWidths[i], rowHeight);
                g.DrawRectangle(pen, rect);

                var sf = new StringFormat
                {
                    Alignment = (i == 0 || i == 1 || i == 4 || i == 5 || i == 6) ? StringAlignment.Center :
                                (i == 7 ? StringAlignment.Far : StringAlignment.Near),
                    LineAlignment = StringAlignment.Center,
                    Trimming = StringTrimming.EllipsisCharacter,
                    FormatFlags = StringFormatFlags.NoWrap
                };

                int pad = (i == 7) ? -4 : 4;
                var textRect = new Rectangle(rect.X + pad, rect.Y, rect.Width - 8, rect.Height);
                g.DrawString(rowData[i], fontBody, brush, textRect, sf);
                curX += colWidths[i];
            }

            currentY += rowHeight;
            stt++;
        }

        // 4. Số trang chân trang
        string pageFooter = "Trang 1/1";
        var footSize = g.MeasureString(pageFooter, fontFooter);
        g.DrawString(pageFooter, fontFooter, brush, startX + (printableWidth - footSize.Width) / 2, e.PageBounds.Height - 60);

        e.HasMorePages = false;
    }

    private void ExportToExcel()
    {
        using var sfd = new SaveFileDialog
        {
            Filter = "Excel CSV (*.csv)|*.csv",
            FileName = $"BaoCao_MuaVu_{DateTime.Now:yyyyMMdd_HHmmss}.csv"
        };

        if (sfd.ShowDialog() == DialogResult.OK)
        {
            try
            {
                var sb = new StringBuilder();

                // Dùng dấu Tab '\t' làm dấu phân cách cột.
                // Excel luôn tự nhận diện Tab để chia cột hoàn hảo mà không cần dòng sep=,
                sb.AppendLine("STT\tMã mùa vụ\tNhà kính\tCây trồng\tNgày bắt đầu\tNgày kết thúc\tGiá bán TB (VNĐ)\tĐơn vị\tTrạng thái\tLý do kết thúc");

                int idx = 1;
                foreach (var item in _records)
                {
                    string start = item.NgayBatDau.ToString("dd/MM/yyyy");
                    string end = item.NgayKetThuc.HasValue ? item.NgayKetThuc.Value.ToString("dd/MM/yyyy") : "Chưa kết thúc";
                    long price = item.GiaBanTrungBinh.HasValue ? Convert.ToInt64(item.GiaBanTrungBinh.Value) : 0;
                    string status = PlantingRecordRepository.MapStatusToDisplay(item.TrangThai);
                    string reason = (item.LyDoKetThuc ?? "").Replace("\t", " ").Replace("\r\n", " ");

                    sb.AppendLine($"{idx}\t{item.MuaVuID}\t{item.TenNhaKinh}\t{item.TenCay}\t{start}\t{end}\t{price}\t{item.DonViSanLuong ?? "kg"}\t{status}\t{reason}");
                    idx++;
                }

                // Xuất bằng Encoding.Unicode (UTF-16 LE) - bảng mã chuẩn gốc của Windows & Microsoft Office
                File.WriteAllText(sfd.FileName, sb.ToString(), Encoding.Unicode);

                MessageBox.Show("Xuất file Excel thành công!", "Thông báo", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Lỗi xuất file: {ex.Message}", "Lỗi", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }
    }
}