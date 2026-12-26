using System;
using System.Drawing;
using System.Windows.Forms;
using SmartFarm.Features.Tasks.Models;
using SmartFarm.UI.Controls;
using SmartFarm.UI.Theme;

namespace SmartFarm.Features.Tasks.Views;

public sealed class TaskDetailsDialog : Form
{
    public TaskDetailsDialog(FarmTask task)
    {
        Text = "Chi tiết công việc";
        Size = new Size(620, 480);
        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        BackColor = AppColors.Card;

        string reportType = task.LoaiBaoCao switch
        {
            "su_co" => "Sự cố",
            "ket_qua" => "Kết quả",
            _ => ""
        };

        var content = new TextBox
        {
            Dock = DockStyle.Fill,
            Multiline = true,
            ReadOnly = true,
            ScrollBars = ScrollBars.Vertical,
            Font = AppFonts.Body,
            BackColor = AppColors.Card,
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
                $"Loại báo cáo: {reportType}{Environment.NewLine}" +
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
            BackColor = AppColors.Card
        };
        panel.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        panel.RowStyles.Add(new RowStyle(SizeType.Absolute, 48));
        panel.Controls.Add(content, 0, 0);

        var buttons = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.RightToLeft
        };
        var close = new AppButton { Text = "Đóng", Width = 90, Kind = ButtonKind.Secondary };
        var reload = new AppButton { Text = "Tải lại (F5)", Width = 120, Kind = ButtonKind.Primary };
        close.Click += (_, _) => { DialogResult = DialogResult.Cancel; Close(); };
        reload.Click += (_, _) => Reload();
        buttons.Controls.Add(close);
        buttons.Controls.Add(reload);
        panel.Controls.Add(buttons, 0, 1);
        Controls.Add(panel);
    }

    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        if (keyData == Keys.F5)
        {
            Reload();
            return true;
        }

        return base.ProcessCmdKey(ref msg, keyData);
    }

    private void Reload()
    {
        DialogResult = DialogResult.Retry;
        Close();
    }
}
