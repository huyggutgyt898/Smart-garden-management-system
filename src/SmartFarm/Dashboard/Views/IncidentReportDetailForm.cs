using System;
using System.Drawing;
using System.Windows.Forms;
using SmartFarm.Features.Tasks.Models;

namespace SmartFarm.Dashboard.Views;

internal sealed class IncidentReportDetailForm : Form
{
    public IncidentReportDetailForm(FarmTask task)
    {
        Text = $"Chi tiết sự cố công việc #{task.MaCongViec}";
        Size = new Size(620, 620);
        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;

        var content = new TextBox
        {
            Dock = DockStyle.Fill,
            Multiline = true,
            ReadOnly = true,
            ScrollBars = ScrollBars.Vertical,
            BackColor = Color.White,
            BorderStyle = BorderStyle.None,
            Text =
                $"Mã công việc: {task.MaCongViec}{Environment.NewLine}" +
                $"Tiêu đề: {task.TieuDe}{Environment.NewLine}" +
                $"Phân loại: {(task.LoaiCongViec == "de_xuat" ? "Đề xuất" : "Giao việc")}{Environment.NewLine}" +
                $"Nhà kính: {task.TenNhaKinh}{Environment.NewLine}" +
                $"Người giao: {task.TenNguoiTao}{Environment.NewLine}" +
                $"Người thực hiện: {task.TenNguoiThucHien}{Environment.NewLine}" +
                $"Ngày giao: {task.NgayGiao:dd/MM/yyyy}{Environment.NewLine}" +
                $"Hạn hoàn thành: {task.HanHoanThanh:dd/MM/yyyy}{Environment.NewLine}" +
                $"Trạng thái: {task.TrangThai}{Environment.NewLine}" +
                $"Trạng thái duyệt: {task.TrangThaiPheDuyet}{Environment.NewLine}" +
                $"Loại báo cáo: {(task.LoaiBaoCao == "su_co" ? "Sự cố" : task.LoaiBaoCao == "ket_qua" ? "Kết quả" : "")}{Environment.NewLine}" +
                $"Nội dung kết quả / sự cố: {task.KetQuaBaoCao ?? ""}{Environment.NewLine}" +
                $"Thời gian nộp: {task.ThoiGianNop?.ToString("dd/MM/yyyy HH:mm") ?? ""}{Environment.NewLine}" +
                $"Tài liệu đính kèm: {task.TaiLieuDinhKem ?? ""}"
        };

        var panel = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 2,
            Padding = new Padding(18),
            BackColor = Color.White
        };
        panel.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        panel.RowStyles.Add(new RowStyle(SizeType.Absolute, 48));
        panel.Controls.Add(content, 0, 0);

        var buttons = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.RightToLeft };
        var close = new Button { Text = "Đóng", Width = 100, Height = 34 };
        close.Click += (_, _) => Close();
        buttons.Controls.Add(close);
        panel.Controls.Add(buttons, 0, 1);
        Controls.Add(panel);
    }
}
