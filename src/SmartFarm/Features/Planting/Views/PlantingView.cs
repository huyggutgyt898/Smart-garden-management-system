using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;
using SmartFarm.Core.Common;
using SmartFarm.Data.Repositories;
using SmartFarm.Features.Planting.Models;
using SmartFarm.UI.Controls;
using SmartFarm.UI.Theme;

namespace SmartFarm.Features.Planting.Views;

public class PlantingView : UserControl
{
    private readonly PlantingRecordRepository _repo = new();
    private List<PlantingRecord> _records = new();
    private AppDataGridView dgv = null!;
    private Button btnCreate = null!;
    private Button btnUpdate = null!;
    private bool canManage;
    private bool isLoading;
    private bool isSaving;

    public PlantingView()
    {
        FeaturePage.Demand(Permission.UpdateSeasons);
        canManage = AuthorizationService.HasPermission(Permission.ManageSeasons);

        var seasonListControl = CreateSeasonListSection();

        FeaturePage.Attach(this, "Mùa vụ", "Theo dõi từng mùa vụ tại nhà kính, nhật ký, thu hoạch và chi phí.",
            new FeatureTab("Danh sách mùa vụ", seasonListControl)
        );

        MoveSeasonContentUp();

        Load += async (_, _) => await LoadDataAsync();
    }

    private void MoveSeasonContentUp()
    {
        foreach (Control control in Controls)
        {
            if (control is not TableLayoutPanel layout || layout.RowCount < 2)
                continue;

            foreach (Control header in layout.Controls)
            {
                if (layout.GetRow(header) == 0)
                    header.Margin = new Padding(0, 0, 0, 0);
            }
            layout.RowStyles[0] = new RowStyle(SizeType.Absolute, 92);
            return;
        }
    }

    private Control CreateSeasonListSection()
    {
        var panel = new Panel { Dock = DockStyle.Fill, BackColor = AppColors.Card };

        dgv = new AppDataGridView
        {
            Dock = DockStyle.Fill,
            ToggleSelectionOnClick = true,
            AutoGenerateColumns = false
        };

        dgv.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = "MuaVuID", HeaderText = "Mã mùa vụ", Width = 90 });
        dgv.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = "TenNhaKinh", HeaderText = "Nhà kính", Width = 150 });
        dgv.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = "TenCay", HeaderText = "Cây trồng", Width = 150 });
        dgv.Columns.Add(new DataGridViewTextBoxColumn
        {
            DataPropertyName = "NgayBatDau",
            HeaderText = "Ngày bắt đầu",
            DefaultCellStyle = new DataGridViewCellStyle { Format = "dd/MM/yyyy" }
        });
        dgv.Columns.Add(new DataGridViewTextBoxColumn
        {
            DataPropertyName = "NgayKetThuc",
            HeaderText = "Ngày kết thúc",
            DefaultCellStyle = new DataGridViewCellStyle { Format = "dd/MM/yyyy", NullValue = "Chưa kết thúc" }
        });
        dgv.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = "TrangThai", HeaderText = "Trạng thái", Width = 120 });
        dgv.Columns.Add(new DataGridViewTextBoxColumn
        {
            DataPropertyName = "GiaBanTrungBinh",
            HeaderText = "Giá bán TB",
            DefaultCellStyle = new DataGridViewCellStyle { Format = "#,##0 VNĐ" }
        });
        dgv.SelectionChanged += (_, _) => UpdateActionButtons();
        dgv.CellDoubleClick += (_, e) =>
        {
            if (e.RowIndex < 0 || e.RowIndex >= dgv.Rows.Count)
                return;
            if (dgv.Rows[e.RowIndex].DataBoundItem is not PlantingRecord record)
                return;
            using var detail = new PlantingDetailForm(record);
            detail.ShowDialog(FindForm());
        };

        var pnlBottom = new Panel
        {
            Dock = DockStyle.Bottom,
            Height = 55,
            BackColor = AppColors.Card
        };

        btnCreate = new Button
        {
            Text = "Tạo mùa vụ",
            Size = new Size(130, 36),
            Location = new Point(10, 10),
            BackColor = Color.FromArgb(16, 124, 65),
            ForeColor = Color.White,
            FlatStyle = FlatStyle.Flat,
            Font = new Font("Segoe UI", 9.5f, FontStyle.Bold)
        };
        btnCreate.Click += async (_, _) => await CreatePlantingAsync();

        btnUpdate = new Button
        {
            Text = "Cập nhật mùa",
            Size = new Size(130, 36),
            Location = new Point(150, 10),
            BackColor = Color.FromArgb(235, 245, 240),
            ForeColor = Color.FromArgb(16, 75, 50),
            FlatStyle = FlatStyle.Flat,
            Font = new Font("Segoe UI", 9.5f, FontStyle.Bold)
        };
        btnUpdate.Click += async (_, _) => await UpdatePlantingAsync();

        var btnExportExcel = new Button
        {
            Text = "Xuất Excel",
            Size = new Size(120, 36),
            Location = new Point(canManage ? 290 : 10, 10),
            BackColor = Color.FromArgb(33, 115, 70),
            ForeColor = Color.White,
            FlatStyle = FlatStyle.Flat,
            Font = new Font("Segoe UI", 9.5f, FontStyle.Bold)
        };
        btnExportExcel.Click += (s, e) => ExportExcel();

        btnCreate.Visible = canManage;
        btnUpdate.Visible = canManage;
        UpdateActionButtons();

        pnlBottom.Controls.Add(btnCreate);
        pnlBottom.Controls.Add(btnUpdate);
        pnlBottom.Controls.Add(btnExportExcel);

        var btnReload = new Button
        {
            Text = "Tải lại",
            Size = new Size(100, 36),
            Location = new Point(canManage ? 420 : 140, 10),
            BackColor = Color.FromArgb(235, 245, 240),
            ForeColor = Color.FromArgb(16, 75, 50),
            FlatStyle = FlatStyle.Flat,
            Font = new Font("Segoe UI", 9.5f, FontStyle.Bold)
        };
        btnReload.Click += async (_, _) => await LoadDataAsync();
        pnlBottom.Controls.Add(btnReload);

        panel.Controls.Add(dgv);
        panel.Controls.Add(pnlBottom);

        return panel;
    }

    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        if (keyData == Keys.F5)
        {
            _ = LoadDataAsync();
            return true;
        }

        return base.ProcessCmdKey(ref msg, keyData);
    }

    private async Task LoadDataAsync()
    {
        if (isLoading) return;
        isLoading = true;
        UpdateActionButtons();
        using BusyOperation busy = AppBusyIndicator.Begin("Đang tải danh sách mùa vụ...");
        try
        {
            List<PlantingRecord> records = await Task.Run(() => _repo.GetAll());
            if (IsDisposed) return;
            _records = records;
            dgv.DataSource = null;
            dgv.DataSource = _records;
            dgv.ClearSelection();
            dgv.CurrentCell = null;
            UpdateActionButtons();
        }
        catch (Exception ex)
        {
            MessageBox.Show($"Lỗi nạp dữ liệu: {ex.Message}", "Lỗi", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
        finally
        {
            isLoading = false;
            if (!IsDisposed) UpdateActionButtons();
        }
    }

    private void UpdateActionButtons()
    {
        bool busy = isLoading || isSaving;
        bool hasSelection = !busy && dgv?.SelectedRows.Count == 1
            && dgv.SelectedRows[0].DataBoundItem is PlantingRecord;
        bool selectedIsCancelled = hasSelection &&
            dgv.SelectedRows[0].DataBoundItem is PlantingRecord selected &&
            (string.Equals(selected.TrangThai, "huy_bo", StringComparison.OrdinalIgnoreCase) ||
             string.Equals(selected.TrangThai, "Hủy bỏ", StringComparison.OrdinalIgnoreCase));
        btnCreate.Enabled = canManage && !busy && !hasSelection;
        btnUpdate.Enabled = canManage && hasSelection && !selectedIsCancelled;
    }

    private async Task CreatePlantingAsync()
    {
        using var dlg = new PlantingDialog();
        if (dlg.ShowDialog() == DialogResult.OK)
        {
            isSaving = true;
            UpdateActionButtons();
            using var busy = AppBusyIndicator.Begin("Đang thêm mùa vụ...");
            try
            {
                if (await Task.Run(() => _repo.Insert(dlg.ResultRecord)))
                {
                    MessageBox.Show("Thêm mùa vụ thành công!", "Thông báo", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    await LoadDataAsync();
                }
                else
                {
                    MessageBox.Show("Không thể thêm mùa vụ vào hệ thống.", "Lỗi", MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
            }
            catch (Npgsql.PostgresException pEx) when (pEx.SqlState == "23505")
            {
                MessageBox.Show("Nhà kính này hiện đã có một mùa vụ đang diễn ra!\n\n" +
                                "Theo quy định, mỗi nhà kính chỉ được có 1 vụ trồng tại một thời điểm. " +
                                "Bạn vui lòng chọn nhà kính khác hoặc kết thúc vụ mùa trước đó trước khi tạo mới.",
                                "Trùng mùa vụ đang trồng", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Lỗi khi thêm mùa vụ:\n{ex.Message}", "Lỗi dữ liệu", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            finally
            {
                isSaving = false;
                if (!IsDisposed) UpdateActionButtons();
            }
        }
    }

    private async Task UpdatePlantingAsync()
    {
        if (dgv.SelectedRows.Count != 1 || dgv.SelectedRows[0].DataBoundItem is not PlantingRecord selected)
        {
            MessageBox.Show("Vui lòng chọn mùa vụ cần cập nhật trên bảng.", "Thông báo", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }
        if (string.Equals(selected.TrangThai, "huy_bo", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(selected.TrangThai, "Hủy bỏ", StringComparison.OrdinalIgnoreCase))
        {
            MessageBox.Show("Mùa vụ đã hủy bỏ không thể cập nhật.", "Không thể cập nhật", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        using var dlg = new PlantingDialog(selected);
        if (dlg.ShowDialog() == DialogResult.OK)
        {
            isSaving = true;
            UpdateActionButtons();
            using var busy = AppBusyIndicator.Begin("Đang cập nhật mùa vụ...");
            try
            {
                if (await Task.Run(() => _repo.Update(dlg.ResultRecord)))
                {
                    MessageBox.Show("Cập nhật mùa vụ thành công!", "Thông báo", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    await LoadDataAsync();
                }
                else
                {
                    MessageBox.Show("Không thể cập nhật mùa vụ.", "Lỗi", MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
            }
            catch (Npgsql.PostgresException pEx) when (pEx.SqlState == "23505")
            {
                MessageBox.Show("Nhà kính này hiện đã có một mùa vụ đang diễn ra!\n\n" +
                                "Mỗi nhà kính chỉ được có một mùa vụ đang diễn ra tại một thời điểm.",
                                "Trùng mùa vụ đang trồng", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Lỗi khi cập nhật mùa vụ:\n{ex.Message}", "Lỗi dữ liệu", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            finally
            {
                isSaving = false;
                if (!IsDisposed) UpdateActionButtons();
            }
        }
    }

    private void ExportExcel()
    {
        if (_records == null || _records.Count == 0)
        {
            MessageBox.Show("Chưa có dữ liệu mùa vụ để xem báo cáo.", "Thông báo", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        // Mở cửa sổ xem trước Report theo mẫu
        using var reportForm = new SeasonReportPreviewForm(_records);
        reportForm.ShowDialog();
    }
}
