using System.Drawing;
using System.Windows.Forms;
using SmartFarm.UI.Controls;
using SmartFarm.Features.Plants.Models;

namespace SmartFarm.Features.Plants.Views;

public class PlantDialog : Form
{
    private readonly AppTextBox txtName = new();
    private readonly AppTextBox txtDesc = new() { Multiline = true, Height = 90 };
    private readonly Plant plant;

    public Plant Result => plant;

    public PlantDialog(Plant? existing = null)
    {
        plant = existing is null
            ? new Plant()
            : new Plant { Id = existing.Id, TenCay = existing.TenCay, MoTa = existing.MoTa };

        Text = existing is null ? "Thêm loại cây" : "Cập nhật loại cây";
        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = MinimizeBox = false;
        ClientSize = new Size(440, 300);

        txtName.Text = plant.TenCay;
        txtDesc.Text = plant.MoTa;

        var btnOk = new AppButton { Text = "Lưu", DialogResult = DialogResult.None };
        var btnCancel = new AppButton { Text = "Hủy", Kind = ButtonKind.Secondary, DialogResult = DialogResult.Cancel };
        btnOk.Click += (_, _) =>
        {
            plant.TenCay = txtName.Text;
            plant.MoTa = txtDesc.Text;
            DialogResult = DialogResult.OK;
        };
        AcceptButton = btnOk; CancelButton = btnCancel;

        Controls.Add(ViewLayout.Form(("Tên cây", txtName), ("Mô tả", txtDesc)));
        Controls.Add(ViewLayout.Actions(btnCancel, btnOk));
    }
}