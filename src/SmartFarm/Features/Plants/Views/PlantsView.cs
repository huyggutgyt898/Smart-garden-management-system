using System;
using System.ComponentModel;
using System.Windows.Forms;
using SmartFarm.Core.Common;
using SmartFarm.Features.Plants.Models;
using SmartFarm.Features.Plants.Services;
using SmartFarm.UI.Controls;

namespace SmartFarm.Features.Plants.Views;

public partial class PlantsView : UserControl
{
    private readonly PlantService service = new();
    private readonly AppDataGridView grid;

    public PlantsView()
    {
        FeaturePage.Demand(Permission.ViewCrops);
        InitializeComponent();

        grid = ViewLayout.Grid("Mã cây trồng", "Tên cây", "Mô tả");
        grid.ReadOnly = true;
        grid.AllowUserToAddRows = false;
        grid.AllowUserToDeleteRows = false;
        grid.MultiSelect = false;
        grid.SelectionMode = DataGridViewSelectionMode.FullRowSelect;

        FeaturePage.Attach(this, "Cây trồng", "Danh mục loại cây. Các lần trồng được quản lý trong Mùa vụ.",
            new FeatureTab("Danh mục cây trồng", BuildSection()));

        Load += async (_, _) =>
        {
            if (LicenseManager.UsageMode != LicenseUsageMode.Designtime) await ReloadAsync();
        };
    }

    private Control BuildSection()
    {
        var card = new CardPanel { Dock = DockStyle.Fill, Padding = new Padding(16) };
        card.Controls.Add(grid);

        if (AuthorizationService.HasPermission(Permission.ManageCrops))
        {
            var add = new AppButton { Text = "Thêm loại cây" };
            var edit = new AppButton { Text = "Cập nhật", Kind = ButtonKind.Secondary };
            var del = new AppButton { Text = "Xóa", Kind = ButtonKind.Danger };
            add.Click += async (_, _) => await AddAsync();
            edit.Click += async (_, _) => await EditAsync();
            del.Click += async (_, _) => await DeleteAsync();
            card.Controls.Add(ViewLayout.Actions(del, edit, add)); // RightToLeft nên đảo thứ tự
        }
        return card;
    }

    private Plant? Selected => grid.CurrentRow?.Tag as Plant;

    private async System.Threading.Tasks.Task ReloadAsync()
    {
        var result = await service.GetAllAsync();
        if (result.IsFailure) { MessageBox.Show(result.Message, "Lỗi", MessageBoxButtons.OK, MessageBoxIcon.Warning); return; }

        grid.Rows.Clear();
        foreach (Plant p in result.Data!)
        {
            int i = grid.Rows.Add(p.Id, p.TenCay, p.MoTa ?? string.Empty);
            grid.Rows[i].Tag = p;
        }
    }

    private async System.Threading.Tasks.Task AddAsync() => await ShowDialogAndSaveAsync(null);

    private async System.Threading.Tasks.Task EditAsync()
    {
        if (Selected is null) { MessageBox.Show("Hãy chọn một loại cây."); return; }
        await ShowDialogAndSaveAsync(Selected);
    }

    private async System.Threading.Tasks.Task ShowDialogAndSaveAsync(Plant? existing)
    {
        using var dlg = new PlantDialog(existing);
        if (dlg.ShowDialog(FindForm()) != DialogResult.OK) return;

        var result = await service.SaveAsync(dlg.Result);
        if (result.IsFailure) { MessageBox.Show(result.Message, "Không lưu được", MessageBoxButtons.OK, MessageBoxIcon.Warning); return; }
        await ReloadAsync();
    }

    private async System.Threading.Tasks.Task DeleteAsync()
    {
        Plant? p = Selected;
        if (p is null) { MessageBox.Show("Hãy chọn một loại cây."); return; }
        if (MessageBox.Show($"Xóa cây \"{p.TenCay}\"?", "Xác nhận", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;

        var result = await service.DeleteAsync(p.Id);
        if (result.IsFailure) { MessageBox.Show(result.Message, "Không xóa được", MessageBoxButtons.OK, MessageBoxIcon.Warning); return; }
        await ReloadAsync();
    }
}