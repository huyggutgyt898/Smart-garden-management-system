using System;
using System.Drawing;
using System.Windows.Forms;
using SmartFarm.Features.Garden.Models;
using SmartFarm.UI.Controls;
using SmartFarm.UI.Theme;

namespace SmartFarm.Features.Garden.Views;

public sealed class GardenDetailsDialog : Form
{
    public GardenDetailsDialog(GardenDto garden)
    {
        ArgumentNullException.ThrowIfNull(garden);

        Text = "Chi tiết nhà kính";
        Icon = UiAssets.CreateAppIcon();
        AutoScaleMode = AutoScaleMode.Dpi;
        AutoScaleDimensions = new SizeF(96F, 96F);
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        ShowInTaskbar = false;
        StartPosition = FormStartPosition.CenterParent;
        BackColor = AppColors.Card;
        Padding = new Padding(20, 16, 20, 12);
        ClientSize = new Size(520, 390);

        var title = new Label
        {
            Text = "Chi tiết nhà kính",
            Dock = DockStyle.Top,
            Height = 46,
            Font = new Font("Segoe UI", 14F, FontStyle.Bold),
            ForeColor = AppColors.TextPrimary,
            TextAlign = ContentAlignment.MiddleLeft
        };
        var fields = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 5,
            BackColor = AppColors.Card,
            Padding = new Padding(3, 4, 3, 4)
        };
        fields.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        AddField(fields, 0, "Mã nhà kính", garden.NhaKinhID.ToString());
        AddField(fields, 1, "Tên nhà kính", garden.TenNhaKinh);
        AddField(fields, 2, "Vị trí", garden.ViTri ?? "Chưa cập nhật");
        AddField(fields, 3, "Người quản lý", garden.TenNguoiQuanLy ?? "Chưa phân công");
        AddField(fields, 4, "Nhân viên được phân công", garden.TenNhanVienDuocPhanCong ?? "Chưa có nhân viên");

        var close = new AppButton
        {
            Text = "Đóng",
            Kind = ButtonKind.Secondary,
            Width = 110,
            Anchor = AnchorStyles.Right | AnchorStyles.Bottom
        };
        close.Click += (_, _) => Close();

        var actions = new Panel { Dock = DockStyle.Bottom, Height = 48, BackColor = AppColors.Card };
        actions.Controls.Add(close);
        close.Location = new Point(actions.Width - close.Width, 6);
        actions.Resize += (_, _) => close.Location = new Point(actions.ClientSize.Width - close.Width, 6);

        Controls.Add(fields);
        Controls.Add(title);
        Controls.Add(actions);
        AcceptButton = close;
        CancelButton = close;
    }

    private static void AddField(TableLayoutPanel table, int row, string label, string value)
    {
        table.RowStyles.Add(new RowStyle(SizeType.Percent, 20));
        var group = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 2,
            BackColor = AppColors.Card,
            Margin = new Padding(0, 3, 0, 3)
        };
        group.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        group.RowStyles.Add(new RowStyle(SizeType.Absolute, 24));
        group.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        group.Controls.Add(new Label
        {
            Text = label,
            Dock = DockStyle.Fill,
            Font = AppFonts.Small,
            ForeColor = AppColors.TextSecondary,
            TextAlign = ContentAlignment.MiddleLeft
        }, 0, 0);
        group.Controls.Add(new Label
        {
            Text = value,
            Dock = DockStyle.Fill,
            Font = AppFonts.Body,
            ForeColor = AppColors.TextPrimary,
            AutoEllipsis = true,
            TextAlign = ContentAlignment.MiddleLeft
        }, 0, 1);
        table.Controls.Add(group, 0, row);
    }
}
