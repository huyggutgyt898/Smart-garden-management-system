using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using SmartFarm.Core.Common;
using SmartFarm.Features.Tasks.Models;
using SmartFarm.UI.Controls;
using SmartFarm.UI.Theme;

namespace SmartFarm.Features.Tasks.Views;

public class TaskDialog : Form
{
    private readonly FarmTask? _existing;
    private readonly bool _isProposalMode;
    private readonly bool _filterTechniciansByGreenhouse;
    private readonly List<LookupItem> _technicians;

    private readonly TextBox txtTitle = new() { Font = AppFonts.Body, Dock = DockStyle.Fill };
    private readonly ComboBox cboGreenhouse = new() { Font = AppFonts.Body, DropDownStyle = ComboBoxStyle.DropDownList, Dock = DockStyle.Fill };
    private readonly ComboBox cboAssignee = new() { Font = AppFonts.Body, DropDownStyle = ComboBoxStyle.DropDownList, Dock = DockStyle.Fill };
    private readonly DateTimePicker dtpDeadline = new() { Font = AppFonts.Body, Format = DateTimePickerFormat.Short, Dock = DockStyle.Fill };
    private readonly ComboBox cboStatus = new() { Font = AppFonts.Body, DropDownStyle = ComboBoxStyle.DropDownList, Dock = DockStyle.Fill };
    private readonly TextBox txtDesc = new() { Font = AppFonts.Body, Multiline = true, Height = 85, ScrollBars = ScrollBars.Vertical, Dock = DockStyle.Fill };

    public FarmTask ResultTask { get; private set; } = new();

    public TaskDialog(List<LookupItem> greenhouses, List<LookupItem> technicians, FarmTask? existing = null, bool isProposalMode = false)
    {
        _existing = existing;
        _isProposalMode = isProposalMode;
        _filterTechniciansByGreenhouse = AppSession.IsAdmin && AppSession.CurrentGreenhouseId is null;
        _technicians = isProposalMode && AppSession.CurrentUser is { } currentUser
            ? new List<LookupItem>
            {
                new(currentUser.NguoiDungID, $"{currentUser.HoTen} ({currentUser.TenDangNhap})", currentUser.NhaKinhID)
            }
            : technicians;
        dtpDeadline.MinDate = DateTime.Today;

        Text = isProposalMode
            ? "Đề xuất công việc với Quản trị viên"
            : (existing == null ? "Giao công việc mới" : "Cập nhật thông tin công việc");
        Size = new Size(510, 460);
        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        BackColor = AppColors.Card;

        BuildLayout(greenhouses);
        LoadValues();
    }

    private void BuildLayout(List<LookupItem> greenhouses)
    {
        var table = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 7,
            Padding = new Padding(20),
            BackColor = AppColors.Card
        };
        table.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 150));
        table.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));

        cboGreenhouse.DisplayMember = "Name";
        cboGreenhouse.ValueMember = "Id";
        cboGreenhouse.DataSource = greenhouses;
        cboGreenhouse.SelectedIndexChanged += (_, _) => UpdateAssigneeOptions();

        cboAssignee.DisplayMember = "Name";
        cboAssignee.ValueMember = "Id";
        cboAssignee.DataSource = _technicians;

        cboStatus.Items.AddRange(new object[] { "Mới tạo", "Đang thực hiện", "Hoàn thành" });
        cboStatus.SelectedIndex = 0;

        AddRow(table, 0, "Tiêu đề công việc *:", txtTitle, 36);
        AddRow(table, 1, "Nhà kính áp dụng:", cboGreenhouse, 36);
        AddRow(table, 2, _isProposalMode ? "Người đề xuất:" : "Người thực hiện *:", cboAssignee, 36);
        AddRow(table, 3, "Hạn hoàn thành *:", dtpDeadline, 36);
        AddRow(table, 4, "Trạng thái:", cboStatus, 36);
        AddRow(table, 5, "Mô tả chi tiết:", txtDesc, 95);

        if (_isProposalMode)
        {
            cboGreenhouse.Enabled = false;
            cboAssignee.Enabled = false;
            cboStatus.Enabled = false;
            if (AppSession.CurrentGreenhouseId is int ghId)
                cboGreenhouse.SelectedValue = ghId;
        }
        else if (AppSession.CurrentGreenhouseId.HasValue)
        {
            cboGreenhouse.Enabled = false;
        }

        if (!_isProposalMode && _existing == null)
            cboStatus.Enabled = false;

        UpdateAssigneeOptions();

        var btnPanel = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.RightToLeft, Padding = new Padding(0, 8, 0, 0) };
        var btnSave = new AppButton { Text = _isProposalMode ? "Gửi đề xuất" : "Lưu công việc", Width = 140, Kind = ButtonKind.Primary };
        var btnCancel = new AppButton { Text = "Hủy bỏ", Width = 100, Kind = ButtonKind.Secondary };

        btnCancel.Click += (_, _) => { DialogResult = DialogResult.Cancel; Close(); };
        btnSave.Click += (_, _) => OnSave();

        btnPanel.Controls.Add(btnSave);
        btnPanel.Controls.Add(btnCancel);

        table.RowStyles.Add(new RowStyle(SizeType.Absolute, 54));
        table.Controls.Add(btnPanel, 0, 6);
        table.SetColumnSpan(btnPanel, 2);

        Controls.Add(table);
    }

    private static void AddRow(TableLayoutPanel table, int row, string labelText, Control input, int height)
    {
        table.RowStyles.Add(new RowStyle(SizeType.Absolute, height));
        table.Controls.Add(new Label
        {
            Text = labelText,
            Font = AppFonts.Body,
            ForeColor = AppColors.TextPrimary,
            TextAlign = ContentAlignment.MiddleLeft,
            Dock = DockStyle.Fill
        }, 0, row);
        table.Controls.Add(input, 1, row);
    }

    private void LoadValues()
    {
        if (_isProposalMode && AppSession.CurrentUserId is int uid)
        {
            cboAssignee.SelectedValue = uid;
            dtpDeadline.Value = DateTime.Now.AddDays(2);
            return;
        }

        if (_existing == null)
        {
            dtpDeadline.Value = DateTime.Today.AddDays(1);
            return;
        }

        txtTitle.Text = _existing.TieuDe;
        txtDesc.Text = _existing.MoTa ?? "";
        if (_existing.MaNhaKinh.HasValue)
            cboGreenhouse.SelectedValue = _existing.MaNhaKinh.Value;
        if (_existing.MaNguoiThucHien.HasValue)
            cboAssignee.SelectedValue = _existing.MaNguoiThucHien.Value;
        dtpDeadline.Value = _existing.HanHoanThanh.Date < DateTime.Today
            ? DateTime.Today
            : _existing.HanHoanThanh;
        cboStatus.SelectedIndex = _existing.TrangThai switch
        {
            "dang_thuc_hien" => 1,
            "hoan_thanh" => 2,
            _ => 0
        };
    }

    private void OnSave()
    {
        if (string.IsNullOrWhiteSpace(txtTitle.Text))
        {
            MessageBox.Show("Vui lòng nhập tiêu đề công việc.", "Thiếu thông tin", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            txtTitle.Focus();
            return;
        }

        if (cboAssignee.SelectedItem is not LookupItem assignee)
        {
            MessageBox.Show("Vui lòng chọn kỹ thuật viên thực hiện.", "Thiếu thông tin", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        var greenhouse = cboGreenhouse.SelectedItem as LookupItem;
        if (dtpDeadline.Value.Date < DateTime.Today)
        {
            MessageBox.Show("Hạn hoàn thành phải từ hôm nay trở đi.", "Ngày không hợp lệ", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            dtpDeadline.Focus();
            return;
        }

        string statusCode = cboStatus.SelectedIndex switch
        {
            1 => "dang_thuc_hien",
            2 => "hoan_thanh",
            _ => "moi_tao"
        };

        ResultTask = new FarmTask
        {
            MaCongViec = _existing?.MaCongViec ?? 0,
            MaNhaKinh = greenhouse?.Id,
            TenNhaKinh = greenhouse?.Name ?? "Chung",
            TieuDe = txtTitle.Text.Trim(),
            MoTa = string.IsNullOrWhiteSpace(txtDesc.Text) ? null : txtDesc.Text.Trim(),
            MaNguoiTao = _existing?.MaNguoiTao ?? (AppSession.CurrentUserId ?? 1),
            MaNguoiThucHien = assignee.Id,
            LoaiCongViec = _isProposalMode ? "de_xuat" : (_existing?.LoaiCongViec ?? "giao_viec"),
            HanHoanThanh = dtpDeadline.Value,
            TrangThai = _isProposalMode ? "moi_tao" : statusCode,
            TrangThaiPheDuyet = _isProposalMode
                ? "chua_duyet"
                : (_existing?.TrangThaiPheDuyet ?? "da_duyet"),
            KetQuaBaoCao = _existing?.KetQuaBaoCao,
            LoaiBaoCao = _existing?.LoaiBaoCao,
            ThoiGianNop = _existing?.ThoiGianNop
        };

        DialogResult = DialogResult.OK;
        Close();
    }

    private void UpdateAssigneeOptions()
    {
        int? greenhouseId = (cboGreenhouse.SelectedItem as LookupItem)?.Id;
        int? selectedId = (cboAssignee.SelectedItem as LookupItem)?.Id;
        var availableTechnicians = _technicians
            .Where(item => !_filterTechniciansByGreenhouse || item.GreenhouseId == greenhouseId)
            .ToList();

        cboAssignee.DataSource = null;
        cboAssignee.DisplayMember = "Name";
        cboAssignee.ValueMember = "Id";
        cboAssignee.DataSource = availableTechnicians;

        if (selectedId.HasValue && availableTechnicians.Any(item => item.Id == selectedId.Value))
            cboAssignee.SelectedValue = selectedId.Value;
    }
}