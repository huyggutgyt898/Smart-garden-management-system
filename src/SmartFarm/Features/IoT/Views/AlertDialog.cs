using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Windows.Forms;
using SmartFarm.Data.Repositories;
using SmartFarm.Features.IoT.Models;
using SmartFarm.UI.Controls;
using SmartFarm.UI.Theme;

namespace SmartFarm.Features.IoT.Views;

public sealed class AlertDialog : Form
{
    private readonly ComboBox cboSensor = new();
    private readonly Label lblThresholdHint = new();
    private readonly AppTextBox txtMeasuredValue = new();
    private readonly ComboBox cboSeverity = new();
    private readonly ComboBox cboStatus = new();
    private readonly Label lblError = new();
    private readonly AppButton btnSave = new();
    private readonly AppButton btnCancel = new();

    public long SelectedSensorId { get; private set; }
    public decimal MeasuredValue { get; private set; }
    public string SelectedSeverity { get; private set; } = "nghiem_trong";
    public string SelectedStatus { get; private set; } = "chua_xu_ly";

    private sealed record ChoiceItem(string Code, string Display)
    {
        public override string ToString() => Display;
    }

    public AlertDialog(
        IReadOnlyList<AlertSensorOption> sensors,
        AlertRecord? existing = null,
        IReadOnlyList<string>? allowedSeverities = null,
        IReadOnlyList<string>? allowedStatuses = null)
    {
        bool isEdit = existing is not null;
        Text = isEdit ? $"Sửa cảnh báo #{existing!.Id}" : "Thêm cảnh báo mới";
        Icon = UiAssets.CreateAppIcon();
        BackColor = Color.White;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        ShowInTaskbar = false;
        StartPosition = FormStartPosition.CenterParent;
        AutoScaleMode = AutoScaleMode.Dpi;
        AutoScaleDimensions = new SizeF(96F, 96F);
        ClientSize = new Size(460, 400);

        int y = 20;
        Controls.Add(new Label
        {
            Text = isEdit ? "Cập nhật thông tin cảnh báo" : "Tạo cảnh báo cảm biến",
            Font = AppFonts.CardTitle,
            ForeColor = AppColors.TextPrimary,
            Location = new Point(24, y),
            Size = new Size(412, 26)
        });
        y += 34;

        Controls.Add(FieldLabel("Cảm biến *", y));
        y += 22;
        cboSensor.Location = new Point(24, y);
        cboSensor.Size = new Size(412, 28);
        cboSensor.DropDownStyle = ComboBoxStyle.DropDownList;
        cboSensor.Font = AppFonts.Body;
        foreach (AlertSensorOption sensor in sensors)
            cboSensor.Items.Add(sensor);
        Controls.Add(cboSensor);
        y += 32;

        lblThresholdHint.Location = new Point(24, y);
        lblThresholdHint.Size = new Size(412, 20);
        lblThresholdHint.Font = AppFonts.Small;
        lblThresholdHint.ForeColor = AppColors.TextMuted;
        Controls.Add(lblThresholdHint);
        y += 26;

        Controls.Add(FieldLabel("Giá trị đo được *", y));
        y += 22;
        txtMeasuredValue.Location = new Point(24, y);
        txtMeasuredValue.Size = new Size(412, 32);
        txtMeasuredValue.PlaceholderText = "Ví dụ: 22 hoặc 41.5";
        Controls.Add(txtMeasuredValue);
        y += 40;

        Controls.Add(FieldLabel("Mức độ nghiêm trọng *", y));
        y += 22;
        cboSeverity.Location = new Point(24, y);
        cboSeverity.Size = new Size(412, 28);
        cboSeverity.DropDownStyle = ComboBoxStyle.DropDownList;
        cboSeverity.Font = AppFonts.Body;
        var severities = allowedSeverities is { Count: > 0 }
            ? allowedSeverities
            : new[] { "nghiem_trong", "cao", "trung_binh", "thap" };
        foreach (string code in severities)
            cboSeverity.Items.Add(new ChoiceItem(code, FormatSeverity(code)));
        Controls.Add(cboSeverity);
        y += 36;

        Controls.Add(FieldLabel("Trạng thái xử lý *", y));
        y += 22;
        cboStatus.Location = new Point(24, y);
        cboStatus.Size = new Size(412, 28);
        cboStatus.DropDownStyle = ComboBoxStyle.DropDownList;
        cboStatus.Font = AppFonts.Body;
        var statuses = allowedStatuses is { Count: > 0 }
            ? allowedStatuses
            : new[] { "chua_xu_ly", "dang_xu_ly", "da_xu_ly" };
        int minimumStatusRank = existing is not null ? AlertRepository.GetStatusRank(existing.Status) : 0;
        foreach (string code in statuses)
        {
            if (AlertRepository.GetStatusRank(code) >= minimumStatusRank)
                cboStatus.Items.Add(new ChoiceItem(code, FormatStatus(code)));
        }
        Controls.Add(cboStatus);
        y += 34;

        lblError.Location = new Point(24, y);
        lblError.Size = new Size(412, 34);
        lblError.Font = AppFonts.Small;
        lblError.ForeColor = AppColors.Error;
        Controls.Add(lblError);
        y += 38;

        btnCancel.Text = "Hủy";
        btnCancel.Kind = ButtonKind.Secondary;
        btnCancel.Size = new Size(100, 38);
        btnCancel.Location = new Point(226, y);
        btnCancel.Click += (_, _) =>
        {
            DialogResult = DialogResult.Cancel;
            Close();
        };

        btnSave.Text = isEdit ? "Lưu thay đổi" : "Tạo cảnh báo";
        btnSave.Kind = ButtonKind.Primary;
        btnSave.Size = new Size(124, 38);
        btnSave.Location = new Point(312, y); // Wait: 226 + 100 + 10 = 336 -> adjust below
        btnCancel.Location = new Point(200, y);
        btnSave.Location = new Point(312, y);
        btnSave.Click += OnSaveClick;

        Controls.Add(btnCancel);
        Controls.Add(btnSave);
        AcceptButton = btnSave;
        CancelButton = btnCancel;

        cboSensor.SelectedIndexChanged += (_, _) => UpdateSensorHint(isEdit);

        if (existing is not null)
        {
            SelectSensor(existing.SensorId);
            txtMeasuredValue.Text = existing.MeasuredValue.ToString("0.##", CultureInfo.InvariantCulture);

            cboSensor.Enabled = false;
            txtMeasuredValue.ReadOnly = true;
            txtMeasuredValue.Enabled = false;
            cboSeverity.Enabled = false;

            AlertSensorOption? matchedSensor = cboSensor.SelectedItem as AlertSensorOption;
            string evaluatedSeverity = AlertRepository.EvaluateSeverity(
                existing.MeasuredValue,
                matchedSensor?.MinimumThreshold,
                matchedSensor?.MaximumThreshold,
                severities);
            SelectChoice(cboSeverity, evaluatedSeverity, 0);
            SelectChoice(cboStatus, existing.Status, 0);
        }
        else
        {
            if (cboSensor.Items.Count > 0) cboSensor.SelectedIndex = 0;
            cboSeverity.SelectedIndex = 0;
            cboStatus.SelectedIndex = 0;
        }

        UpdateSensorHint(isEdit);
    }

    private static Label FieldLabel(string text, int y) => new()
    {
        Text = text,
        Font = AppFonts.Small,
        ForeColor = AppColors.TextSecondary,
        Location = new Point(24, y),
        Size = new Size(412, 20)
    };

    private void SelectSensor(long sensorId)
    {
        for (int i = 0; i < cboSensor.Items.Count; i++)
        {
            if (cboSensor.Items[i] is AlertSensorOption option && option.SensorId == sensorId)
            {
                cboSensor.SelectedIndex = i;
                return;
            }
        }
        if (cboSensor.Items.Count > 0) cboSensor.SelectedIndex = 0;
    }

    private static void SelectChoice(ComboBox combo, string code, int fallbackIndex)
    {
        string normalized = code.Trim().ToLowerInvariant();
        for (int i = 0; i < combo.Items.Count; i++)
        {
            if (combo.Items[i] is ChoiceItem item &&
                string.Equals(item.Code, normalized, StringComparison.OrdinalIgnoreCase))
            {
                combo.SelectedIndex = i;
                return;
            }
        }
        if (combo.Items.Count > fallbackIndex) combo.SelectedIndex = fallbackIndex;
    }

    private void UpdateSensorHint(bool isEdit)
    {
        if (cboSensor.SelectedItem is not AlertSensorOption sensor)
        {
            lblThresholdHint.Text = "Chưa có cảm biến khả dụng.";
            return;
        }

        string min = sensor.MinimumThreshold?.ToString("0.##", CultureInfo.GetCultureInfo("vi-VN")) ?? "—";
        string max = sensor.MaximumThreshold?.ToString("0.##", CultureInfo.GetCultureInfo("vi-VN")) ?? "—";
        string unit = string.IsNullOrWhiteSpace(sensor.Unit) ? string.Empty : $" {sensor.Unit}";
        string latest = sensor.LatestValue?.ToString("0.##", CultureInfo.GetCultureInfo("vi-VN")) ?? "chưa có";
        lblThresholdHint.Text = $"Ngưỡng: {min}{unit} – {max}{unit} · Đo gần nhất: {latest}{unit}";

        if (!isEdit && string.IsNullOrWhiteSpace(txtMeasuredValue.Text) && sensor.LatestValue is decimal current)
            txtMeasuredValue.Text = current.ToString("0.##", CultureInfo.InvariantCulture);
    }

    private void OnSaveClick(object? sender, EventArgs e)
    {
        lblError.Text = string.Empty;

        if (cboSensor.SelectedItem is not AlertSensorOption sensor)
        {
            ShowValidationError("Vui lòng chọn cảm biến.", cboSensor);
            return;
        }

        string rawValue = txtMeasuredValue.Text.Trim();
        if (string.IsNullOrWhiteSpace(rawValue))
        {
            ShowValidationError("Vui lòng nhập giá trị đo được.", txtMeasuredValue);
            return;
        }

        string normalizedNumber = rawValue.Replace(',', '.');
        if (!decimal.TryParse(normalizedNumber, NumberStyles.Number, CultureInfo.InvariantCulture, out decimal parsedValue))
        {
            ShowValidationError("Giá trị đo được phải là số hợp lệ.", txtMeasuredValue);
            return;
        }

        if (!ValidateSensorRange(sensor.SensorType, parsedValue, out string rangeError))
        {
            ShowValidationError(rangeError, txtMeasuredValue);
            return;
        }

        if (cboSeverity.SelectedItem is not ChoiceItem severity)
        {
            ShowValidationError("Vui lòng chọn mức độ nghiêm trọng.", cboSeverity);
            return;
        }

        if (cboStatus.SelectedItem is not ChoiceItem status)
        {
            ShowValidationError("Vui lòng chọn trạng thái xử lý.", cboStatus);
            return;
        }

        SelectedSensorId = sensor.SensorId;
        MeasuredValue = parsedValue;
        SelectedSeverity = severity.Code;
        SelectedStatus = status.Code;
        DialogResult = DialogResult.OK;
        Close();
    }

    private static bool ValidateSensorRange(string sensorType, decimal value, out string error)
    {
        switch (sensorType)
        {
            case "do_am_dat":
            case "do_am_khong_khi":
                if (value < 0m || value > 100m)
                {
                    error = "Giá trị độ ẩm phải nằm trong khoảng 0% đến 100%.";
                    return false;
                }
                break;
            case "nhiet_do":
                if (value < -50m || value > 100m)
                {
                    error = "Giá trị nhiệt độ phải nằm trong khoảng -50°C đến 100°C.";
                    return false;
                }
                break;
            case "cuong_do_anh_sang":
            case "anh_sang":
                if (value < 0m)
                {
                    error = "Giá trị ánh sáng không được nhỏ hơn 0.";
                    return false;
                }
                break;
            default:
                if (value < -10000m || value > 100000m)
                {
                    error = "Giá trị đo được nằm ngoài phạm vi hợp lệ (-10.000 đến 100.000).";
                    return false;
                }
                break;
        }

        error = string.Empty;
        return true;
    }

    private void ShowValidationError(string message, Control focusTarget)
    {
        lblError.Text = message;
        focusTarget.Focus();
    }

    private static string FormatSeverity(string code) => code.Trim().ToLowerInvariant() switch
    {
        "khan_cap" or "khẩn cấp" or "urgent" => "Khẩn cấp",
        "nghiem_trong" or "critical" => "Nghiêm trọng",
        "cao" or "high" => "Cao",
        "trung_binh" or "medium" => "Trung bình",
        "canh_bao" or "warning" => "Cảnh báo",
        "thap" or "low" => "Thấp",
        _ => code
    };

    private static string FormatStatus(string code) => code.Trim().ToLowerInvariant() switch
    {
        "da_xu_ly" or "đã xử lý" or "resolved" or "closed" or "hoan_thanh" => "Đã xử lý",
        "dang_xu_ly" or "đang xử lý" or "in_progress" => "Đang xử lý",
        "chua_xu_ly" or "chưa xử lý" or "moi" or "open" or "pending" => "Chưa xử lý",
        _ => code
    };
}
