using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Text;
using System.Windows.Forms;
using SmartFarm.Core.Common;
using SmartFarm.Data.Repositories;
using SmartFarm.Features.Planting.Models;
using SmartFarm.UI.Controls;

namespace SmartFarm.Features.Planting.Views;

public class PlantingView : UserControl
{
    private readonly PlantingRecordRepository _repo = new();
    private List<PlantingRecord> _records = new();
    private DataGridView dgv = null!;

    public PlantingView()
    {
        FeaturePage.Demand(Permission.UpdateSeasons);

        var seasonListControl = CreateSeasonListSection();

        FeaturePage.Attach(this, "Mùa vụ", "Theo dõi từng mùa vụ tại nhà kính, nhật ký, thu hoạch và chi phí.",
            new FeatureTab("Danh sách mùa vụ", seasonListControl)
        );

        HideTabHeader();

        LoadData();
    }

    private void HideTabHeader()
    {
        foreach (Control c in Controls)
        {
            if (c is TabControl tc)
            {
                tc.Appearance = TabAppearance.FlatButtons;
                tc.ItemSize = new Size(0, 1);
                tc.SizeMode = TabSizeMode.Fixed;
                tc.Top = 75; 
                tc.Height = Height - tc.Top - 10;
                tc.Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;
                break;
            }
        }
    }

    private Control CreateSeasonListSection()
    {
        var panel = new Panel { Dock = DockStyle.Fill, BackColor = Color.White };

        dgv = new DataGridView
        {
            Dock = DockStyle.Fill,
            BackgroundColor = Color.White,
            BorderStyle = BorderStyle.None,
            AllowUserToAddRows = false,
            ReadOnly = true,
            SelectionMode = DataGridViewSelectionMode.FullRowSelect,
            MultiSelect = false,
            AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
            RowHeadersVisible = false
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
        dgv.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = "DonViSanLuong", HeaderText = "Đơn vị", Width = 80 });

        var pnlBottom = new Panel
        {
            Dock = DockStyle.Bottom,
            Height = 55,
            BackColor = Color.White
        };

        var btnCreate = new Button
        {
            Text = "Tạo mùa vụ",
            Size = new Size(130, 36),
            Location = new Point(10, 10),
            BackColor = Color.FromArgb(16, 124, 65),
            ForeColor = Color.White,
            FlatStyle = FlatStyle.Flat,
            Font = new Font("Segoe UI", 9.5f, FontStyle.Bold)
        };
        btnCreate.Click += (s, e) => CreatePlanting();

        var btnUpdate = new Button
        {
            Text = "Cập nhật mùa",
            Size = new Size(130, 36),
            Location = new Point(150, 10),
            BackColor = Color.FromArgb(235, 245, 240),
            ForeColor = Color.FromArgb(16, 75, 50),
            FlatStyle = FlatStyle.Flat,
            Font = new Font("Segoe UI", 9.5f, FontStyle.Bold)
        };
        btnUpdate.Click += (s, e) => UpdatePlanting();

        var btnExportExcel = new Button
        {
            Text = "Xuất Excel",
            Size = new Size(120, 36),
            Location = new Point(290, 10),
            BackColor = Color.FromArgb(33, 115, 70),
            ForeColor = Color.White,
            FlatStyle = FlatStyle.Flat,
            Font = new Font("Segoe UI", 9.5f, FontStyle.Bold)
        };
        btnExportExcel.Click += (s, e) => ExportExcel();

        bool canManage = AuthorizationService.HasPermission(Permission.ManageSeasons);
        btnCreate.Visible = canManage;
        btnUpdate.Visible = canManage;

        pnlBottom.Controls.Add(btnCreate);
        pnlBottom.Controls.Add(btnUpdate);
        pnlBottom.Controls.Add(btnExportExcel);

        panel.Controls.Add(dgv);
        panel.Controls.Add(pnlBottom);

        return panel;
    }

    private void LoadData()
    {
        try
        {
            _records = _repo.GetAll();
            dgv.DataSource = null;
            dgv.DataSource = _records;
        }
        catch (Exception ex)
        {
            MessageBox.Show($"Lỗi nạp dữ liệu: {ex.Message}", "Lỗi", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private void CreatePlanting()
    {
        using var dlg = new PlantingDialog();
        if (dlg.ShowDialog() == DialogResult.OK)
        {
            try
            {
                if (_repo.Insert(dlg.ResultRecord))
                {
                    MessageBox.Show("Thêm mùa vụ thành công!", "Thông báo", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    LoadData();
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
        }
    }

    private void UpdatePlanting()
    {
        if (dgv.CurrentRow?.DataBoundItem is not PlantingRecord selected)
        {
            MessageBox.Show("Vui lòng chọn mùa vụ cần cập nhật trên bảng.", "Thông báo", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        using var dlg = new PlantingDialog(selected);
        if (dlg.ShowDialog() == DialogResult.OK)
        {
            try
            {
                if (_repo.Update(dlg.ResultRecord))
                {
                    MessageBox.Show("Cập nhật mùa vụ thành công!", "Thông báo", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    LoadData();
                }
                else
                {
                    MessageBox.Show("Không thể cập nhật mùa vụ.", "Lỗi", MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Lỗi khi cập nhật mùa vụ:\n{ex.Message}", "Lỗi dữ liệu", MessageBoxButtons.OK, MessageBoxIcon.Error);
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

