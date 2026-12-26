using System.Drawing;
using System.Windows.Forms;
using SmartFarm.Core.Common;
using SmartFarm.Features.Plants.Models;
using SmartFarm.UI.Controls;
using SmartFarm.UI.Theme;

namespace SmartFarm.Features.Plants.Views;

public sealed class PlantDialog : Form
{
    private readonly AppTextBox nameInput = new();
    private readonly AppTextBox descriptionInput = new();
    private readonly Label errorLabel = new()
    {
        AutoEllipsis = true,
        Dock = DockStyle.Fill,
        Font = AppFonts.Small,
        ForeColor = AppColors.Error,
        TextAlign = ContentAlignment.MiddleLeft
    };
    private readonly AppButton saveButton = new() { Text = "Lưu", Width = 120 };
    private readonly AppButton cancelButton = new()
    {
        Text = "Hủy",
        Width = 110,
        Kind = ButtonKind.Secondary,
        DialogResult = DialogResult.Cancel
    };

    public string PlantName => nameInput.Text.Trim();

    public string? PlantDescription =>
        string.IsNullOrWhiteSpace(descriptionInput.Text) ? null : descriptionInput.Text.Trim();

    public PlantDialog(Plant? existing = null)
    {
        FeaturePage.Demand(Permission.ManageCrops);

        bool isEdit = existing is not null;
        Text = isEdit ? "Sửa cây trồng" : "Thêm cây trồng";
        Icon = UiAssets.CreateAppIcon();
        AutoScaleMode = AutoScaleMode.Dpi;
        AutoScaleDimensions = new SizeF(96F, 96F);
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        ShowInTaskbar = false;
        StartPosition = FormStartPosition.CenterParent;
        BackColor = AppColors.Card;
        ClientSize = new Size(480, 360);
        Padding = new Padding(20, 16, 20, 12);

        nameInput.Dock = DockStyle.Fill;
        nameInput.TabIndex = 0;
        descriptionInput.Dock = DockStyle.Fill;
        descriptionInput.Multiline = true;
        descriptionInput.ScrollBars = ScrollBars.Vertical;
        descriptionInput.AcceptsReturn = true;
        descriptionInput.TabIndex = 1;
        if (existing is not null)
        {
            nameInput.Text = existing.Name;
            descriptionInput.Text = existing.Description ?? string.Empty;
        }

        saveButton.TabIndex = 2;
        cancelButton.TabIndex = 3;
        saveButton.Click += (_, _) => Save();

        var layout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 5,
            BackColor = AppColors.Card,
            Margin = Padding.Empty
        };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 38));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 70));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 28));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 44));
        layout.Controls.Add(new Label
        {
            Text = isEdit ? "Cập nhật thông tin cây trồng" : "Thêm loại cây trồng mới",
            Dock = DockStyle.Fill,
            Font = AppFonts.CardTitle,
            ForeColor = AppColors.TextPrimary,
            TextAlign = ContentAlignment.MiddleLeft
        }, 0, 0);
        layout.Controls.Add(CreateField("Tên cây *", nameInput), 0, 1);
        layout.Controls.Add(CreateField("Mô tả", descriptionInput), 0, 2);
        layout.Controls.Add(errorLabel, 0, 3);

        var actions = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.RightToLeft,
            WrapContents = false,
            Margin = Padding.Empty
        };
        saveButton.Margin = new Padding(8, 3, 0, 0);
        cancelButton.Margin = new Padding(8, 3, 0, 0);
        actions.Controls.Add(saveButton);
        actions.Controls.Add(cancelButton);
        layout.Controls.Add(actions, 0, 4);
        Controls.Add(layout);

        AcceptButton = saveButton;
        CancelButton = cancelButton;
        nameInput.TextChanged += (_, _) => errorLabel.Text = string.Empty;
        Shown += (_, _) => nameInput.Focus();
    }

    private static Control CreateField(string title, Control input)
    {
        var field = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 2,
            Margin = Padding.Empty,
            BackColor = AppColors.Card
        };
        field.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        field.RowStyles.Add(new RowStyle(SizeType.Absolute, 24));
        field.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        field.Controls.Add(new Label
        {
            Text = title,
            Dock = DockStyle.Fill,
            Font = AppFonts.Small,
            ForeColor = AppColors.TextSecondary,
            TextAlign = ContentAlignment.MiddleLeft
        }, 0, 0);
        field.Controls.Add(input, 0, 1);
        return field;
    }

    private void Save()
    {
        errorLabel.Text = string.Empty;
        if (string.IsNullOrWhiteSpace(nameInput.Text))
        {
            errorLabel.Text = "Vui lòng nhập tên cây.";
            nameInput.Focus();
            return;
        }

        DialogResult = DialogResult.OK;
        Close();
    }
}
