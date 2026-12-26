using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;
using SmartFarm.Features.Tasks.Models;
using SmartFarm.UI.Controls;
using SmartFarm.UI.Theme;

namespace SmartFarm.Features.Tasks.Views;

public class TaskAssignDialog : Form
{
    private readonly ComboBox cboTask = new() { Font = AppFonts.Body, DropDownStyle = ComboBoxStyle.DropDownList, Dock = DockStyle.Fill };
    private readonly ComboBox cboReportType = new() { Font = AppFonts.Body, DropDownStyle = ComboBoxStyle.DropDownList, Dock = DockStyle.Fill };
    private readonly TextBox txtContent = new()
    {
        Font = AppFonts.Body,
        Multiline = true,
        Height = 105,
        ScrollBars = ScrollBars.Vertical,
        Dock = DockStyle.Fill,
        ReadOnly = false,
        Enabled = true,
        TabStop = true
    };
    private readonly TextBox txtAttachment = new() { Font = AppFonts.Body, ReadOnly = true, Dock = DockStyle.Fill };

    public int SelectedTaskId { get; private set; }
    public string ReportTypeCode { get; private set; } = "ket_qua";
    public string ReportContent { get; private set; } = string.Empty;
    public string? AttachmentPath { get; private set; }

    public TaskAssignDialog(List<FarmTask> tasks, int? preselectedTaskId = null, bool isIncident = false)
    {
        Text = isIncident ? "Báo cáo sự cố phát sinh" : "Nộp báo cáo kết quả công việc";
        Size = new Size(530, 390);
        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        BackColor = AppColors.Card;

        BuildUI(tasks, preselectedTaskId, isIncident);
    }

    private void BuildUI(List<FarmTask> tasks, int? preselectedTaskId, bool isIncident)
    {
        var table = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 3,
            RowCount = 5,
            Padding = new Padding(20),
            BackColor = AppColors.Card
        };
        table.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 145));
        table.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        table.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 95));

        cboTask.DisplayMember = "TieuDe";
        cboTask.ValueMember = "MaCongViec";
        cboTask.DataSource = tasks;
        if (preselectedTaskId.HasValue)
            cboTask.SelectedValue = preselectedTaskId.Value;

        cboReportType.Items.AddRange(new object[] { "Báo cáo kết quả hoàn thành", "Báo cáo sự cố kỹ thuật" });
        cboReportType.SelectedIndex = isIncident ? 1 : 0;

        AddRow(table, 0, "Công việc *:", cboTask, null, 36);
        AddRow(table, 1, "Loại báo cáo:", cboReportType, null, 36);
        AddRow(table, 2, "Nội dung chi tiết *:", txtContent, null, 115);

        var btnBrowse = new AppButton { Text = "Chọn tệp", Width = 85, Height = 30, Kind = ButtonKind.Secondary };
        btnBrowse.Click += (_, _) =>
        {
            using var dlg = new OpenFileDialog { Filter = "Ảnh & Tài liệu|*.jpg;*.jpeg;*.png;*.pdf;*.doc;*.docx;*.xlsx" };
            if (dlg.ShowDialog() == DialogResult.OK)
                txtAttachment.Text = dlg.FileName;
        };
        AddRow(table, 3, "Ảnh / Tài liệu:", txtAttachment, btnBrowse, 36);

        var btnPanel = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.RightToLeft, Padding = new Padding(0, 10, 0, 0) };
        var btnSubmit = new AppButton { Text = "Gửi báo cáo", Width = 135, Kind = ButtonKind.Primary };
        var btnCancel = new AppButton { Text = "Hủy", Width = 90, Kind = ButtonKind.Secondary };

        btnCancel.Click += (_, _) => { DialogResult = DialogResult.Cancel; Close(); };
        btnSubmit.Click += (_, _) => OnSubmit();

        btnPanel.Controls.Add(btnSubmit);
        btnPanel.Controls.Add(btnCancel);

        table.RowStyles.Add(new RowStyle(SizeType.Absolute, 55));
        table.Controls.Add(btnPanel, 0, 4);
        table.SetColumnSpan(btnPanel, 3);

        Controls.Add(table);
    }

    private static void AddRow(TableLayoutPanel table, int row, string label, Control input, Control? actionBtn, int height)
    {
        table.RowStyles.Add(new RowStyle(SizeType.Absolute, height));
        table.Controls.Add(new Label
        {
            Text = label,
            Font = AppFonts.Body,
            ForeColor = AppColors.TextPrimary,
            TextAlign = ContentAlignment.MiddleLeft,
            Dock = DockStyle.Fill
        }, 0, row);

        table.Controls.Add(input, 1, row);
        if (actionBtn != null)
            table.Controls.Add(actionBtn, 2, row);
        else
            table.SetColumnSpan(input, 2);
    }

    private void OnSubmit()
    {
        if (cboTask.SelectedItem is not FarmTask selectedTask)
        {
            MessageBox.Show("Chưa có công việc để báo cáo.", "Thông báo", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }
        if (string.IsNullOrWhiteSpace(txtContent.Text))
        {
            MessageBox.Show("Vui lòng nhập nội dung báo cáo.", "Thiếu thông tin", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            txtContent.Focus();
            return;
        }

        SelectedTaskId = selectedTask.MaCongViec;
        ReportTypeCode = cboReportType.SelectedIndex == 1 ? "su_co" : "ket_qua";
        ReportContent = txtContent.Text.Trim();
        AttachmentPath = string.IsNullOrWhiteSpace(txtAttachment.Text) ? null : txtAttachment.Text.Trim();

        DialogResult = DialogResult.OK;
        Close();
    }
}