using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;
using SmartFarm.Data.Repositories;

namespace SmartFarm.Dashboard.Views;

internal sealed class CostEditDialog : Form
{
    private readonly ComboBox season = new() { DropDownStyle = ComboBoxStyle.DropDownList };
    private readonly TextBox greenhouse = new() { ReadOnly = true };
    private readonly ComboBox costType = new() { DropDownStyle = ComboBoxStyle.DropDownList };
    private readonly TextBox amount = new();
    private readonly DateTimePicker date = new() { Format = DateTimePickerFormat.Short };
    private readonly Label error = new() { ForeColor = Color.Red, AutoSize = true };
    private readonly IReadOnlyList<CostSeasonChoice> choices;

    public CostEditDialog(CostReportRow? existing)
    {
        choices = new CostReportRepository().GetSeasonChoices();
        Text = existing is null ? "Tạo chi phí" : "Sửa chi phí";
        Size = new Size(520, 430);
        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;

        var panel = new TableLayoutPanel
        {
            Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 7,
            Padding = new Padding(20)
        };
        panel.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 150));
        panel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        panel.RowStyles.Clear();
        for (int i = 0; i < 5; i++)
            panel.RowStyles.Add(new RowStyle(SizeType.Absolute, 36));
        panel.RowStyles.Add(new RowStyle(SizeType.Absolute, 36));
        panel.RowStyles.Add(new RowStyle(SizeType.Absolute, 56));

        AddField(panel, "Mùa vụ (*):", season, 0);
        AddField(panel, "Nhà kính:", greenhouse, 1);
        AddField(panel, "Loại chi phí (*):", costType, 2);
        AddField(panel, "Số tiền (*):", amount, 3);
        AddField(panel, "Ngày phát sinh (*):", date, 4);

        foreach (CostSeasonChoice choice in choices)
            season.Items.Add(choice);
        season.DisplayMember = nameof(CostSeasonChoice.MaMuaVu);
        season.SelectedIndexChanged += (_, _) => UpdateGreenhouse();

        foreach (string type in CostReportRepository.CostTypes)
            costType.Items.Add(type);

        var buttons = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.RightToLeft,
            Padding = new Padding(0, 8, 0, 0)
        };
        var save = new Button
        {
            Text = "Lưu",
            DialogResult = DialogResult.OK,
            Width = 100,
            Height = 34,
            BackColor = Color.FromArgb(16, 124, 65),
            ForeColor = Color.White,
            FlatStyle = FlatStyle.Flat,
            TextAlign = ContentAlignment.MiddleCenter
        };
        var cancel = new Button
        {
            Text = "Hủy",
            DialogResult = DialogResult.Cancel,
            Width = 100,
            Height = 34,
            BackColor = Color.LightGray,
            ForeColor = Color.Black,
            FlatStyle = FlatStyle.Flat,
            TextAlign = ContentAlignment.MiddleCenter
        };
        save.Click += (_, _) =>
        {
            if (!ValidateAndSet(existing)) save.DialogResult = DialogResult.None;
        };
        buttons.Controls.Add(save);
        buttons.Controls.Add(cancel);
        panel.Controls.Add(error, 0, 5);
        panel.SetColumnSpan(error, 2);
        panel.Controls.Add(buttons, 0, 6);
        panel.SetColumnSpan(buttons, 2);

        if (existing is not null)
        {
            amount.Text = existing.SoTien.ToString("0.00");
            date.Value = existing.NgayPhatSinh;
            for (int i = 0; i < season.Items.Count; i++)
                if (season.Items[i] is CostSeasonChoice choice && choice.MaMuaVu == existing.MaMuaVu)
                { season.SelectedIndex = i; break; }
            costType.SelectedItem = existing.LoaiChiPhi;
        }
        else
        {
            season.SelectedIndex = season.Items.Count > 0 ? 0 : -1;
            costType.SelectedIndex = 0;
            date.Value = DateTime.Today;
            UpdateGreenhouse();
        }

        Controls.Add(panel);
    }

    public CostReportRow? Result { get; private set; }

    private static void AddField(TableLayoutPanel panel, string label, Control control, int row)
    {
        panel.Controls.Add(new Label { Text = label, Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft }, 0, row);
        control.Dock = DockStyle.Fill;
        panel.Controls.Add(control, 1, row);
    }

    private void UpdateGreenhouse()
    {
        if (season.SelectedItem is CostSeasonChoice choice)
            greenhouse.Text = $"{choice.TenNhaKinh} ({choice.MaNhaKinh})";
    }

    private bool ValidateAndSet(CostReportRow? existing)
    {
        error.Text = "";
        if (season.SelectedItem is not CostSeasonChoice choice)
        { error.Text = "* Vui lòng chọn mùa vụ."; return false; }
        if (costType.SelectedItem is not string type)
        { error.Text = "* Vui lòng chọn loại chi phí."; return false; }
        if (!decimal.TryParse(amount.Text.Trim(), out decimal value) || value < 0)
        { error.Text = "* Số tiền phải là số lớn hơn hoặc bằng 0."; return false; }

        Result = new CostReportRow(existing?.MaChiPhi ?? 0, choice.MaNhaKinh, choice.TenNhaKinh,
            choice.MaMuaVu, type, value, date.Value.Date);
        return true;
    }
}
