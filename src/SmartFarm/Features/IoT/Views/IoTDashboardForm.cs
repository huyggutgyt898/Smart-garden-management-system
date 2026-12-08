using System;
using System.ComponentModel;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Windows.Forms;
using SmartFarm.Core.Common;
using SmartFarm.Features.IoT.Models;
using SmartFarm.Features.IoT.Services;
using SmartFarm.UI.Controls;
using SmartFarm.UI.Theme;

namespace SmartFarm.Features.IoT.Views;

public partial class IoTDashboardForm : Form
{
    private readonly IoTService? ioTService;
    private IReadOnlyList<SensorData> sensorData = Array.Empty<SensorData>();
    private readonly CancellationTokenSource lifetimeCancellation = new();
    private readonly Dictionary<string, bool> persistedDeviceStates = new();
    private bool applyingDeviceState;

    public IoTDashboardForm()
    {
        bool designMode = LicenseManager.UsageMode == LicenseUsageMode.Designtime;
        if (!designMode)
            FeaturePage.Demand(Permission.ViewIoT);

        InitializeComponent();

        if (designMode)
            return;

        Icon = UiAssets.CreateAppIcon();
        picCamera.Image = UiAssets.LoginBackground;

        chartSoil.Values = new[] { 36f, 38f, 35f, 42f, 40f, 45f, 43f, 47f, 44f };
        chartAir.Values = new[] { 25f, 26f, 25.5f, 28f, 27f, 29f, 28.4f };
        chartAir.SecondaryValues = new[] { 63f, 66f, 65f, 70f, 68f, 72f, 68f };

        dtpLedGreenStart.Value = DateTime.Today.AddHours(18);
        dtpLedGreenEnd.Value = DateTime.Today.AddHours(22);
        dtpLedRedStart.Value = DateTime.Today.AddHours(18);
        dtpLedRedEnd.Value = DateTime.Today.AddHours(20);

        if (cboAlertSensor.Items.Count > 0) cboAlertSensor.SelectedIndex = 0;
        if (cboAlertDirection.Items.Count > 0) cboAlertDirection.SelectedIndex = 0;

        bool canControl = AuthorizationService.HasPermission(Permission.UpdateDeviceStatus);
        ApplyControlPermissions(canControl);
        BindEvents(canControl);

        ioTService = new IoTService();
        ioTService.ReadingReceived += OnReadingReceived;
        ioTService.CommunicationError += (_, message) =>
        {
            if (IsHandleCreated)
                BeginInvoke(() => SetConnectionNotice(false, message));
        };
        FormClosing += (_, _) =>
        {
            lifetimeCancellation.Cancel();
            ioTService.Dispose();
        };

        lblNotice.Text = ioTService.IsConnected
            ? "Đã kết nối cổng COM Arduino · Dữ liệu đang được đồng bộ với Supabase."
            : ioTService.ConnectionError ?? "Chưa tìm thấy Arduino trên cổng COM.";
        lblNotice.BackColor = ioTService.IsConnected
            ? System.Drawing.Color.FromArgb(231, 247, 236)
            : System.Drawing.Color.FromArgb(255, 244, 214);

        _ = LoadSupabaseAsync();
    }

    private void ApplyControlPermissions(bool canControl)
    {
        tglSoilSensor.Enabled = canControl;
        tglAirSensor.Enabled = canControl;
        tglLedGreen.Enabled = canControl;
        chkLedGreenSchedule.Enabled = canControl;
        dtpLedGreenStart.Enabled = canControl && chkLedGreenSchedule.Checked;
        dtpLedGreenEnd.Enabled = canControl && chkLedGreenSchedule.Checked;

        tglLedRed.Enabled = canControl;
        chkLedRedSchedule.Enabled = canControl;
        dtpLedRedStart.Enabled = canControl && chkLedRedSchedule.Checked;
        dtpLedRedEnd.Enabled = canControl && chkLedRedSchedule.Checked;

        tglPump.Enabled = canControl;
        tglBuzzer.Enabled = canControl;
        cboAlertSensor.Enabled = canControl;
        cboAlertDirection.Enabled = canControl;
        nudAlertThreshold.Enabled = canControl;
    }

    private async System.Threading.Tasks.Task LoadSupabaseAsync()
    {
        if (AppSession.CurrentGreenhouseId is not int greenhouseId)
        {
            SetConnectionNotice(false, "Tài khoản chưa được gán nhà kính; không thể tải dữ liệu cảm biến.");
            return;
        }

        try
        {
            sensorData = await (ioTService?.LoadAsync(greenhouseId, lifetimeCancellation.Token)
                ?? System.Threading.Tasks.Task.FromResult<IReadOnlyList<SensorData>>(Array.Empty<SensorData>()))
                .ConfigureAwait(true);
            ApplySensorData();
        }
        catch (Exception ex)
        {
            SetConnectionNotice(false, "Không tải được dữ liệu Supabase: " + ex.Message);
        }
    }

    private void ApplySensorData()
    {
        if (sensorData.Count == 0)
        {
            SetConnectionNotice(false, "Không tìm thấy cảm biến trong nhà kính này.");
            return;
        }

        foreach (SensorData sensor in sensorData)
        {
            string type = sensor.SensorType?.Trim().ToLowerInvariant() ?? "";
            if (type.Contains("am_dat") || type.Contains("soil"))
                ApplySoilSensor(sensor);
            else if (type.Contains("nhiet"))
                lblTempValue.Text = sensor.LatestValue is null ? "-- °C" : $"{sensor.LatestValue:0.#} °C";
            else if (type.Contains("am_khong_khi") || type.Contains("humidity"))
                lblHumidValue.Text = sensor.LatestValue is null ? "-- %" : $"{sensor.LatestValue:0.#} %";
            else if (type.Contains("anh_sang") || type.Contains("light"))
                lblLightValue.Text = sensor.LatestValue is null ? "--" : sensor.LatestValue >= 1 ? "Sáng" : "Tối";

            string deviceType = sensor.DeviceType?.Trim().ToLowerInvariant() ?? "";
            string deviceName = sensor.DeviceName?.Trim().ToLowerInvariant() ?? "";
            applyingDeviceState = true;
            try
            {
                if (deviceType.Contains("may_bom") || deviceName.Contains("bơm"))
                    tglPump.Checked = sensor.IsOn;
                else if (deviceType.Contains("den_quang_hop") && deviceName.Contains("xanh"))
                    tglLedGreen.Checked = sensor.IsOn;
                else if (deviceType.Contains("den_bao") && deviceName.Contains("đỏ"))
                    tglLedRed.Checked = sensor.IsOn;
            }
            finally
            {
                applyingDeviceState = false;
            }
        }
    }

    private void ApplySoilSensor(SensorData sensor)
    {
        lblSoilValue.Text = sensor.LatestValue is null
            ? "--%"
            : $"{sensor.LatestValue:0.#}%";
        lblSoilUpdated.Text = sensor.LastUpdated is null
            ? "Chưa có dữ liệu"
            : $"Cập nhật {sensor.LastUpdated:HH:mm dd/MM}";
        tglSoilSensor.Checked = sensor.IsActive;
    }

    private void OnReadingReceived(object? sender, IoTReading reading)
    {
        if (!IsHandleCreated) return;
        BeginInvoke(() => ApplyReading(reading));
    }

    private async void ApplyReading(IoTReading reading)
    {
        try
        {
            if (reading.Soil is decimal soil)
            {
                lblSoilValue.Text = $"{soil:0.#}%";
                lblSoilUpdated.Text = $"Cập nhật {DateTime.Now:HH:mm}";
                chartSoil.Append((float)soil);
                await StoreSensorReadingAsync("am_dat", soil, "soil").ConfigureAwait(true);
            }
            if (reading.Temperature is decimal temperature)
            {
                lblTempValue.Text = $"{temperature:0.#} °C";
                chartAir.Append((float)temperature);
                await StoreSensorReadingAsync("nhiet", temperature, "temperature").ConfigureAwait(true);
            }
            if (reading.Humidity is decimal humidity)
            {
                lblHumidValue.Text = $"{humidity:0.#} %";
                chartAir.AppendSecondary((float)humidity);
                await StoreSensorReadingAsync("am_khong_khi", humidity, "humidity").ConfigureAwait(true);
            }
            if (reading.Light is decimal light)
            {
                lblLightValue.Text = light >= 1 ? "Sáng" : "Tối";
                await StoreSensorReadingAsync("anh_sang", light, "light").ConfigureAwait(true);
            }
            applyingDeviceState = true;
            try
            {
                if (reading.Pump is bool pump) tglPump.Checked = pump;
                if (reading.LedGreen is bool ledGreen) tglLedGreen.Checked = ledGreen;
                if (reading.LedRed is bool ledRed) tglLedRed.Checked = ledRed;
                if (reading.Buzzer is bool buzzer) tglBuzzer.Checked = buzzer;
            }
            finally
            {
                applyingDeviceState = false;
            }

            if (reading.Pump is bool pumpState)
                await PersistDeviceStateIfChangedAsync("pump", pumpState).ConfigureAwait(true);
            if (reading.LedGreen is bool greenState)
                await PersistDeviceStateIfChangedAsync("ledGreen", greenState).ConfigureAwait(true);
            if (reading.LedRed is bool redState)
                await PersistDeviceStateIfChangedAsync("ledRed", redState).ConfigureAwait(true);
            SetConnectionNotice(true);
        }
        catch (Exception ex)
        {
            SetConnectionNotice(false, "Không ghi dữ liệu Supabase: " + ex.Message);
        }
    }

    private async System.Threading.Tasks.Task StoreSensorReadingAsync(
        string sensorTypeFragment,
        decimal value,
        string alternateFragment)
    {
        SensorData? sensor = sensorData.FirstOrDefault(item =>
            (item.SensorType?.ToLowerInvariant().Contains(sensorTypeFragment) == true) ||
            (item.SensorType?.ToLowerInvariant().Contains(alternateFragment) == true));
        if (sensor is null)
            throw new InvalidOperationException(
                $"Không tìm thấy cảm biến Supabase có loại '{sensorTypeFragment}' trong nhà kính đang chọn.");

        await (ioTService?.StoreReadingAsync(sensor.SensorId, value, lifetimeCancellation.Token)
            ?? System.Threading.Tasks.Task.CompletedTask).ConfigureAwait(true);
    }

    private async void SendDeviceCommand(string device, bool isOn)
    {
        if (applyingDeviceState || ioTService is null) return;
        try
        {
            string command = device switch
            {
                "pump" => isOn ? "PUMP_ON" : "PUMP_OFF",
                "ledGreen" => isOn ? "LED_GREEN_ON" : "LED_GREEN_OFF",
                "ledRed" => isOn ? "LED_RED_ON" : "LED_RED_OFF",
                "buzzer" => isOn ? "BUZZ_ON" : "BUZZ_OFF",
                _ => throw new ArgumentOutOfRangeException(nameof(device), "Thiết bị không được hỗ trợ.")
            };
            ioTService.SendCommand(command);

            if (AppSession.CurrentGreenhouseId is int greenhouseId)
            {
                await PersistDeviceStatusAsync(device, greenhouseId, isOn).ConfigureAwait(true);
            }
            else
            {
                throw new InvalidOperationException("Tài khoản chưa được gán nhà kính.");
            }
        }
        catch (Exception ex)
        {
            SetConnectionNotice(false, ex.Message);
        }
    }

    private async System.Threading.Tasks.Task PersistDeviceStateIfChangedAsync(string device, bool isOn)
    {
        if (persistedDeviceStates.TryGetValue(device, out bool previous) && previous == isOn)
            return;

        if (AppSession.CurrentGreenhouseId is not int greenhouseId || ioTService is null)
            return;

        await PersistDeviceStatusAsync(device, greenhouseId, isOn).ConfigureAwait(true);
    }

    private async System.Threading.Tasks.Task PersistDeviceStatusAsync(string device, int greenhouseId, bool isOn)
    {
        if (ioTService is null) return;
        (string type, string nameFragment) = device switch
        {
            "pump" => ("may_bom", "bơm"),
            "ledGreen" => ("den_quang_hop", "xanh"),
            "ledRed" => ("den_bao", "đỏ"),
            "buzzer" => ("coi_bao_dong", "còi"),
            _ => throw new ArgumentOutOfRangeException(nameof(device))
        };
        await ioTService.UpdateDeviceStatusAsync(
            greenhouseId,
            type,
            nameFragment,
            isOn,
            ioTService.IsConnected,
            lifetimeCancellation.Token).ConfigureAwait(true);
        persistedDeviceStates[device] = isOn;
    }

    private void SetConnectionNotice(bool connected, string? message = null)
    {
        lblNotice.Text = message ?? (connected
            ? "Đã kết nối Arduino · Dữ liệu đang được đồng bộ Supabase."
            : "Mất kết nối Arduino/Supabase.");
        lblNotice.BackColor = connected
            ? System.Drawing.Color.FromArgb(231, 247, 236)
            : System.Drawing.Color.FromArgb(255, 244, 214);
    }

    private void BindEvents(bool canControl)
    {
        tglSoilSensor.CheckedChanged += (_, _) => UpdateSensorStatus(tglSoilSensor, lblSoilStatus);
        tglAirSensor.CheckedChanged += (_, _) => UpdateSensorStatus(tglAirSensor, lblAirStatus);
        UpdateSensorStatus(tglSoilSensor, lblSoilStatus);
        UpdateSensorStatus(tglAirSensor, lblAirStatus);

        void RefreshGreenLed(object? sender, EventArgs args) =>
            UpdateLedStatus(tglLedGreen, chkLedGreenSchedule, dtpLedGreenStart, dtpLedGreenEnd, lblLedGreenStatus, canControl);
        tglLedGreen.CheckedChanged += RefreshGreenLed;
        chkLedGreenSchedule.CheckedChanged += RefreshGreenLed;
        dtpLedGreenStart.ValueChanged += RefreshGreenLed;
        dtpLedGreenEnd.ValueChanged += RefreshGreenLed;
        RefreshGreenLed(null, EventArgs.Empty);

        void RefreshRedLed(object? sender, EventArgs args) =>
            UpdateLedStatus(tglLedRed, chkLedRedSchedule, dtpLedRedStart, dtpLedRedEnd, lblLedRedStatus, canControl);
        tglLedRed.CheckedChanged += RefreshRedLed;
        chkLedRedSchedule.CheckedChanged += RefreshRedLed;
        dtpLedRedStart.ValueChanged += RefreshRedLed;
        dtpLedRedEnd.ValueChanged += RefreshRedLed;
        RefreshRedLed(null, EventArgs.Empty);

        tglPump.CheckedChanged += (_, _) =>
        {
            lblPumpStatus.Text = tglPump.Checked ? "Đang bật · Bơm số 1" : "Đang tắt · Bơm số 1";
            SendDeviceCommand("pump", tglPump.Checked);
        };
        tglBuzzer.CheckedChanged += (_, _) =>
        {
            lblBuzzerStatus.Text = tglBuzzer.Checked ? "Đang bật cảnh báo" : "Đã tắt cảnh báo";
            SendDeviceCommand("buzzer", tglBuzzer.Checked);
        };
        tglLedGreen.CheckedChanged += (_, _) => SendDeviceCommand("ledGreen", tglLedGreen.Checked);
        tglLedRed.CheckedChanged += (_, _) => SendDeviceCommand("ledRed", tglLedRed.Checked);

        cboAlertSensor.SelectedIndexChanged += (_, _) =>
        {
            lblAlertUnit.Text = cboAlertSensor.SelectedIndex == 1 ? "°C" :
                cboAlertSensor.SelectedIndex == 3 ? "lux" : "%";
            if (cboAlertDirection.Items.Count > 1)
                cboAlertDirection.SelectedIndex = cboAlertSensor.SelectedIndex == 1 ? 1 : 0;
        };
    }

    private static void UpdateSensorStatus(ToggleSwitch toggle, Label statusLabel)
    {
        statusLabel.Text = "●  " + (toggle.Checked ? "Đang hoạt động" : "Đã tắt");
        statusLabel.ForeColor = toggle.Checked ? AppColors.Success : AppColors.TextMuted;
    }

    private static void UpdateLedStatus(
        ToggleSwitch toggle,
        CheckBox scheduled,
        DateTimePicker start,
        DateTimePicker end,
        Label statusLabel,
        bool canControl)
    {
        bool on = toggle.Checked;
        string mode = scheduled.Checked
            ? $"Theo lịch · {start.Value:HH:mm}–{end.Value:HH:mm}"
            : "Thủ công";
        statusLabel.Text = (on ? "Đang bật" : "Đang tắt") + " · " + mode;
        statusLabel.ForeColor = on ? AppColors.TextSecondary : AppColors.TextMuted;
        start.Enabled = canControl && scheduled.Checked;
        end.Enabled = canControl && scheduled.Checked;
    }
}
