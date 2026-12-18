using System;
using System.Drawing;
using System.Windows.Forms;
using SmartFarm.Data.Repositories;
using SmartFarm.Features.Planting.Models;

namespace SmartFarm.Features.Planting.Views;

public class PlantingDialog : Form
{
    private readonly PlantingRecordRepository _repo = new();
    private readonly PlantingRecord? _editingRecord;
    public PlantingRecord ResultRecord { get; private set; } = new();

    private ComboBox cboGarden = null!;
    private ComboBox cboPlant = null!;
    private DateTimePicker dtpStartDate = null!;
    private DateTimePicker dtpEndDate = null!;
    private CheckBox chkHasEndDate = null!;
    private TextBox txtPrice = null!;
    private TextBox txtUnit = null!;
    private ComboBox cboStatus = null!;
    private TextBox txtEndReason = null!;
    private Label lblError = null!;
    private Button btnSave = null!;
    private Button btnCancel = null!;

    public PlantingDialog(PlantingRecord? recordToEdit = null)
    {
        _editingRecord = recordToEdit;
        InitializeComponents();
        LoadLookups();
        if (_editingRecord != null)
        {
            BindData(_editingRecord);
        }
        else
        {
            UpdateEndDateControlState();
        }
    }

    private void InitializeComponents()
    {
        Text = _editingRecord == null ? "Tạo mùa vụ mới" : "Cập nhật mùa vụ";
        Size = new Size(520, 540);
        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        BackColor = Color.White;

        var panel = new Panel { Dock = DockStyle.Fill, Padding = new Padding(20) };

        int y = 20;
        void AddRow(string labelText, Control ctrl, int height = 28)
        {
            var lbl = new Label
            {
                Text = labelText,
                Location = new Point(20, y),
                AutoSize = true,
                Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
                ForeColor = Color.FromArgb(40, 40, 40)
            };
            ctrl.Location = new Point(160, y - 3);
            ctrl.Size = new Size(300, height);
            ctrl.Font = new Font("Segoe UI", 9.5f);
            panel.Controls.Add(lbl);
            panel.Controls.Add(ctrl);
            y += height + 14;
        }

        cboGarden = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList };
        AddRow("Nhà kính (*):", cboGarden);

        cboPlant = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList };
        AddRow("Cây trồng (*):", cboPlant);

        dtpStartDate = new DateTimePicker { Format = DateTimePickerFormat.Short };
        AddRow("Ngày bắt đầu (*):", dtpStartDate);

        cboStatus = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList };
        cboStatus.SelectedIndexChanged += (s, e) => UpdateEndDateControlState();
        AddRow("Trạng thái (*):", cboStatus);

        var pnlEndDate = new Panel { Size = new Size(300, 28) };
        dtpEndDate = new DateTimePicker { Format = DateTimePickerFormat.Short, Width = 180, Enabled = false };
        chkHasEndDate = new CheckBox { Text = "Chốt ngày", Location = new Point(190, 3), AutoSize = true };
        chkHasEndDate.CheckedChanged += (s, e) => dtpEndDate.Enabled = chkHasEndDate.Checked;
        pnlEndDate.Controls.Add(dtpEndDate);
        pnlEndDate.Controls.Add(chkHasEndDate);
        AddRow("Ngày kết thúc:", pnlEndDate);

        txtPrice = new TextBox();
        AddRow("Giá bán TB (VNĐ):", txtPrice);

        txtUnit = new TextBox { Text = "kg" };
        AddRow("Đơn vị sản lượng:", txtUnit);

        txtEndReason = new TextBox { Multiline = true, Height = 48 };
        AddRow("Lý do kết thúc:", txtEndReason, 48);

        lblError = new Label
        {
            ForeColor = Color.Red,
            Location = new Point(20, y),
            Size = new Size(450, 40),
            Font = new Font("Segoe UI", 9f, FontStyle.Italic)
        };
        panel.Controls.Add(lblError);
        y += 42;

        btnSave = new Button
        {
            Text = "Lưu",
            Location = new Point(250, y),
            Size = new Size(100, 34),
            BackColor = Color.FromArgb(16, 124, 65),
            ForeColor = Color.White,
            FlatStyle = FlatStyle.Flat,
            Font = new Font("Segoe UI", 9.5f, FontStyle.Bold)
        };
        btnSave.Click += BtnSave_Click;

        btnCancel = new Button
        {
            Text = "Hủy",
            Location = new Point(360, y),
            Size = new Size(100, 34),
            BackColor = Color.LightGray,
            FlatStyle = FlatStyle.Flat,
            Font = new Font("Segoe UI", 9.5f)
        };
        btnCancel.Click += (s, e) => DialogResult = DialogResult.Cancel;

        panel.Controls.Add(btnSave);
        panel.Controls.Add(btnCancel);
        Controls.Add(panel);
    }

    private void UpdateEndDateControlState()
    {
        string status = cboStatus.SelectedItem?.ToString()?.Trim() ?? "";

        if (status.Equals("Đang diễn ra", StringComparison.OrdinalIgnoreCase) ||
            status.Equals("Growing", StringComparison.OrdinalIgnoreCase))
        {
            // Mùa vụ đang diễn ra: ck_season_growing yêu cầu Ngày kết thúc và Lý do phải là NULL
            chkHasEndDate.Checked = false;
            chkHasEndDate.Enabled = false;
            dtpEndDate.Enabled = false;
            txtEndReason.Text = string.Empty;
            txtEndReason.Enabled = false;
        }
        else if (status.Equals("Đang nghỉ", StringComparison.OrdinalIgnoreCase) ||
                 status.Equals("Resting", StringComparison.OrdinalIgnoreCase))
        {
            // Đang nghỉ: Người dùng tùy chọn chốt ngày hoặc không
            chkHasEndDate.Enabled = true;
            dtpEndDate.Enabled = chkHasEndDate.Checked;
            txtEndReason.Enabled = true;
        }
        else
        {
            // Đã kết thúc (Ended): Bắt buộc phải có ngày chốt kết thúc
            chkHasEndDate.Enabled = true;
            chkHasEndDate.Checked = true;
            dtpEndDate.Enabled = true;
            txtEndReason.Enabled = true;
        }
    }

    private void LoadLookups()
    {
        try
        {
            var dtGardens = _repo.GetGardensLookup();
            cboGarden.DisplayMember = "TenNhaKinh";
            cboGarden.ValueMember = "NhaKinhID";
            cboGarden.DataSource = dtGardens;

            var dtPlants = _repo.GetPlantsLookup();
            cboPlant.DisplayMember = "TenCay";
            cboPlant.ValueMember = "CayTrongID";
            cboPlant.DataSource = dtPlants;

            cboStatus.Items.Clear();
            cboStatus.Items.AddRange(new object[] { "Đang diễn ra", "Đang nghỉ", "Đã kết thúc" });
            cboStatus.SelectedIndex = 0;
        }
        catch (Exception ex)
        {
            lblError.Text = "* Lỗi nạp danh mục: " + ex.Message;
        }
    }

    private void BindData(PlantingRecord rec)
    {
        cboGarden.SelectedValue = rec.NhaKinhID;
        cboPlant.SelectedValue = rec.CayTrongID;
        dtpStartDate.Value = rec.NgayBatDau;

        cboStatus.SelectedItem = PlantingRecordRepository.MapStatusToDisplay(rec.TrangThai);
        if (cboStatus.SelectedIndex == -1)
        {
            cboStatus.SelectedIndex = 0;
        }

        if (rec.NgayKetThuc.HasValue)
        {
            chkHasEndDate.Checked = true;
            dtpEndDate.Value = rec.NgayKetThuc.Value;
        }
        else
        {
            chkHasEndDate.Checked = false;
        }

        txtPrice.Text = rec.GiaBanTrungBinh?.ToString();
        txtUnit.Text = rec.DonViSanLuong ?? "kg";
        txtEndReason.Text = rec.LyDoKetThuc;

        UpdateEndDateControlState();
    }

    private void BtnSave_Click(object? sender, EventArgs e)
    {
        lblError.Text = string.Empty;

        if (cboGarden.SelectedValue == null)
        {
            lblError.Text = "* Vui lòng chọn Nhà kính.";
            cboGarden.Focus();
            return;
        }

        if (cboPlant.SelectedValue == null)
        {
            lblError.Text = "* Vui lòng chọn Cây trồng.";
            cboPlant.Focus();
            return;
        }

        string status = cboStatus.SelectedItem?.ToString()?.Trim() ?? "";
        bool isGrowing = status.Equals("Đang diễn ra", StringComparison.OrdinalIgnoreCase) ||
                         status.Equals("Growing", StringComparison.OrdinalIgnoreCase);
        bool isEnded = status.Equals("Đã kết thúc", StringComparison.OrdinalIgnoreCase) ||
                       status.Equals("Ended", StringComparison.OrdinalIgnoreCase);

        DateTime? finalEndDate = null;
        string? finalReason = null;

        if (isGrowing)
        {
            finalEndDate = null;
            finalReason = null;
        }
        else if (isEnded)
        {
            if (!chkHasEndDate.Checked)
            {
                lblError.Text = "* Mùa vụ đã kết thúc bắt buộc phải chọn ngày kết thúc.";
                chkHasEndDate.Focus();
                return;
            }

            if (dtpEndDate.Value.Date < dtpStartDate.Value.Date)
            {
                lblError.Text = "* Ngày kết thúc không thể nhỏ hơn ngày bắt đầu.";
                dtpEndDate.Focus();
                return;
            }

            if (string.IsNullOrWhiteSpace(txtEndReason.Text))
            {
                lblError.Text = "* Mùa vụ đã kết thúc bắt buộc phải nhập Lý do kết thúc (ví dụ: Thu hoạch xong).";
                txtEndReason.Focus();
                return;
            }

            finalEndDate = dtpEndDate.Value.Date;
            finalReason = txtEndReason.Text.Trim();
        }
        else // Trạng thái "Đang nghỉ" (Resting)
        {
            if (chkHasEndDate.Checked)
            {
                if (dtpEndDate.Value.Date < dtpStartDate.Value.Date)
                {
                    lblError.Text = "* Ngày kết thúc không thể nhỏ hơn ngày bắt đầu.";
                    dtpEndDate.Focus();
                    return;
                }
                finalEndDate = dtpEndDate.Value.Date;
            }
            else
            {
                finalEndDate = null;
            }

            finalReason = string.IsNullOrWhiteSpace(txtEndReason.Text) ? null : txtEndReason.Text.Trim();
        }

        decimal? price = null;
        if (!string.IsNullOrWhiteSpace(txtPrice.Text))
        {
            if (!decimal.TryParse(txtPrice.Text.Trim(), out decimal p) || p < 0)
            {
                lblError.Text = "* Giá bán trung bình phải là số >= 0.";
                txtPrice.Focus();
                return;
            }
            price = p;
        }

        string dbStatus = status switch
        {
            "Đang diễn ra" => "Growing",
            "Đang nghỉ" => "Resting",
            "Đã kết thúc" => "Ended",
            _ => status
        };

        ResultRecord = new PlantingRecord
        {
            MuaVuID = _editingRecord?.MuaVuID ?? 0,
            NhaKinhID = Convert.ToInt32(cboGarden.SelectedValue),
            TenNhaKinh = cboGarden.Text,
            CayTrongID = Convert.ToInt32(cboPlant.SelectedValue),
            TenCay = cboPlant.Text,
            NgayBatDau = dtpStartDate.Value.Date,
            NgayKetThuc = finalEndDate,
            GiaBanTrungBinh = price,
            TrangThai = dbStatus,
            DonViSanLuong = string.IsNullOrWhiteSpace(txtUnit.Text) ? "kg" : txtUnit.Text.Trim(),
            LyDoKetThuc = finalReason
        };

        DialogResult = DialogResult.OK;
    }
}