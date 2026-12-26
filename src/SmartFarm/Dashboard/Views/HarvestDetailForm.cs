using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;
using SmartFarm.Data.Repositories;

namespace SmartFarm.Dashboard.Views;

internal sealed class HarvestDetailForm : Form
{
    private readonly CostReportRepository repo = new();
    private readonly long seasonId;
    private readonly List<HarvestRow> rows = new();
    private readonly DataGridView grid = new()
    {
        Dock = DockStyle.Fill,
        ReadOnly = true,
        AllowUserToAddRows = false,
        AllowUserToDeleteRows = false,
        SelectionMode = DataGridViewSelectionMode.FullRowSelect,
        MultiSelect = false,
        AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill
    };

    public HarvestDetailForm(long seasonId)
    {
        this.seasonId = seasonId;
        Text = $"Chi tiết thu hoạch - Mùa vụ {seasonId}";
        Size = new Size(760, 480);
        StartPosition = FormStartPosition.CenterParent;

        grid.Columns.Add("Ngay", "Ngày thu hoạch");
        grid.Columns.Add("SanLuong", "Sản lượng (kg)");
        grid.Columns.Add("GhiChu", "Ghi chú");
        grid.CellDoubleClick += (_, e) => { if (e.RowIndex >= 0) EditSelected(); };

        var toolbar = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = 46, FlowDirection = FlowDirection.RightToLeft };
        var add = new Button { Text = "Thêm", Width = 90, Height = 32 };
        var edit = new Button { Text = "Sửa", Width = 90, Height = 32 };
        var delete = new Button { Text = "Xóa", Width = 90, Height = 32 };
        var reload = new Button { Text = "Tải lại", Width = 90, Height = 32 };
        add.Click += (_, _) => Add();
        edit.Click += (_, _) => EditSelected();
        delete.Click += (_, _) => DeleteSelected();
        reload.Click += (_, _) => LoadRows();
        toolbar.Controls.Add(add);
        toolbar.Controls.Add(edit);
        toolbar.Controls.Add(delete);
        toolbar.Controls.Add(reload);

        Controls.Add(grid);
        Controls.Add(toolbar);
        LoadRows();
    }

    private void LoadRows()
    {
        rows.Clear();
        rows.AddRange(repo.GetHarvests(seasonId));
        grid.Rows.Clear();
        foreach (HarvestRow row in rows)
            grid.Rows.Add(row.NgayThuHoach.ToString("dd/MM/yyyy"), row.SanLuong.ToString("0.00"), row.GhiChu);
    }

    private void Add()
    {
        using var dialog = new HarvestEditDialog(seasonId);
        if (dialog.ShowDialog(this) != DialogResult.OK || dialog.Result is not HarvestRow row) return;
        repo.InsertHarvest(seasonId, row.NgayThuHoach, row.SanLuong, row.GhiChu);
        LoadRows();
    }

    private void EditSelected()
    {
        if (grid.SelectedRows.Count != 1) return;
        int index = grid.SelectedRows[0].Index;
        if (index < 0 || index >= rows.Count) return;
        using var dialog = new HarvestEditDialog(seasonId, rows[index]);
        if (dialog.ShowDialog(this) != DialogResult.OK || dialog.Result is not HarvestRow row) return;
        repo.UpdateHarvest(rows[index].MaThuHoach, seasonId, row.NgayThuHoach, row.SanLuong, row.GhiChu);
        LoadRows();
    }

    private void DeleteSelected()
    {
        if (grid.SelectedRows.Count != 1) return;
        int index = grid.SelectedRows[0].Index;
        if (index < 0 || index >= rows.Count) return;
        if (MessageBox.Show(this, "Xóa dữ liệu thu hoạch này?", "Xác nhận", MessageBoxButtons.YesNo,
                MessageBoxIcon.Question) != DialogResult.Yes) return;
        repo.DeleteHarvest(rows[index].MaThuHoach);
        LoadRows();
    }
}
