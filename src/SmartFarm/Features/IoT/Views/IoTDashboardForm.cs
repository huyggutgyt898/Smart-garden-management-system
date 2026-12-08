using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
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
    private readonly CancellationTokenSource lifetimeCancellation = new();
    private readonly Dictionary<string, bool> persistedDeviceStates = new();
    private readonly NumericUpDown nudMaximumThreshold = new();
    private readonly Label lblMinimumThreshold = new();
    private readonly Label lblMaximumThreshold = new();
    private readonly Label lblMaximumUnit = new();
    private readonly Label lblThresholdStatus = new();
    private readonly Button btnUpdateThresholds = new();
    private readonly Button btnMuteBuzzer = new();
    private readonly Label lblPumpDot = new();
    private IReadOnlyList<SensorData> sensorData = Array.Empty<SensorData>();
    private bool canControlDevices;
    private bool canConfigureThresholds;
    private bool applyingDeviceState;
    private bool growLightSupported;
    private bool boardAlarmActive;
    private bool alarmActive;
    private bool buzzerMuted;
    private bool? lastThresholdAlarmSent;

    public IoTDashboardForm()
    {
        bool designMode = LicenseManager.UsageMode == LicenseUsageMode.Designtime;
        if (!designMode)
            FeaturePage.Demand(Permission.ViewIoT);

        InitializeComponent();
        ConfigureCards();

        if (designMode)
            return;

        Icon = UiAssets.CreateAppIcon();
        picCamera.Image = UiAssets.LoginBackground;

        chartSoil.Clear();
        chartAir.Clear();
        lblHumidTitle.Text = "Độ ẩm không khí";
        lblLegendHumid.Text = "● Độ ẩm không khí";

        canControlDevices = AuthorizationService.HasPermission(Permission.UpdateDeviceStatus);
        canConfigureThresholds = AuthorizationService.HasPermission(Permission.ConfigureThresholds);
        ApplyControlPermissions();
        BindEvents();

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
        FormClosed += (_, _) => lifetimeCancellation.Dispose();

        SetConnectionNotice(ioTService.IsConnected, ioTService.ConnectionError);
        _ = LoadSupabaseAsync();
    }

    private void ConfigureCards()
    {
        ReplaceCardContent(pnlLedCard, new Control[]
        {
            lblLedTitle, lblLedSubtitle,
            lblLedGreenDot, lblLedGreenName, lblLedGreenStatus, tglLedGreen,
            lblPumpDot, lblPumpName, lblPumpStatus, tglPump,
            lblLedRedDot, lblLedRedName, lblLedRedStatus
        });
        pnlLedCard.Controls.Clear();
        pnlLedCard.Size = new Size(Scale(680), Scale(316));
        lblLedTitle.Text = "Điều khiển thiết bị";
        lblLedSubtitle.Text = "Đèn quang hợp và máy bơm điều khiển thủ công; cảnh báo tự động.";

        lblLedGreenName.Text = "Đèn quang hợp";
        lblLedGreenStatus.Text = "Chờ Arduino xác nhận khả năng đèn";
        lblLedGreenName.Location = new Point(Scale(46), Scale(80));
        lblLedGreenStatus.Location = new Point(Scale(46), Scale(108));
        lblLedGreenDot.Location = new Point(Scale(18), Scale(80));
        tglLedGreen.AccessibleName = "Đèn quang hợp";
        tglLedGreen.Checked = false;
        tglLedGreen.Text = "Tắt";
        tglLedGreen.Location = new Point(Scale(550), Scale(82));

        lblPumpName.Text = "Máy bơm nước";
        lblPumpName.Location = new Point(Scale(46), Scale(144));
        lblPumpName.Size = new Size(Scale(480), Scale(26));
        lblPumpDot.AutoSize = true;
        lblPumpDot.Font = new Font("Segoe UI", 13F, FontStyle.Bold);
        lblPumpDot.Text = "●";
        lblPumpDot.Location = new Point(Scale(18), Scale(144));
        lblPumpDot.ForeColor = AppColors.Border;
        lblPumpStatus.Location = new Point(Scale(46), Scale(172));
        lblPumpStatus.Size = new Size(Scale(480), Scale(22));
        tglPump.Location = new Point(Scale(550), Scale(146));
        tglPump.Checked = false;
        tglPump.Text = "Tắt";

        lblLedRedDot.Location = new Point(Scale(18), Scale(210));
        lblLedRedName.Text = "Đèn cảnh báo & còi";
        lblLedRedName.Location = new Point(Scale(46), Scale(212));
        lblLedRedStatus.Text = "Tự động theo ngưỡng cảm biến";
        lblLedRedStatus.Location = new Point(Scale(46), Scale(240));
        lblLedRedStatus.ForeColor = AppColors.TextMuted;

        btnMuteBuzzer.Name = "btnMuteBuzzer";
        btnMuteBuzzer.AccessibleName = "Tắt còi báo động";
        btnMuteBuzzer.Text = "Tắt còi";
        btnMuteBuzzer.Location = new Point(Scale(550), Scale(212));
        btnMuteBuzzer.Size = new Size(Scale(112), Scale(40));
        btnMuteBuzzer.FlatStyle = FlatStyle.Flat;
        btnMuteBuzzer.FlatAppearance.BorderSize = 0;
        btnMuteBuzzer.BackColor = Color.FromArgb(245, 247, 247);
        btnMuteBuzzer.ForeColor = Color.FromArgb(20, 92, 78);
        btnMuteBuzzer.Font = new Font("Segoe UI", 9F, FontStyle.Bold);
        btnMuteBuzzer.Enabled = false;

        pnlLedCard.Controls.AddRange(new Control[]
        {
            lblLedTitle, lblLedSubtitle,
            lblLedGreenDot, lblLedGreenName, lblLedGreenStatus, tglLedGreen,
            lblPumpDot, lblPumpName, lblPumpStatus, tglPump,
            lblLedRedDot, lblLedRedName, lblLedRedStatus, btnMuteBuzzer
        });

        ReplaceCardContent(pnlDeviceCard, new Control[]
        {
            lblDeviceTitle, lblDeviceSubtitle, lblAlertRule, cboAlertSensor,
            nudAlertThreshold, lblAlertUnit
        });
        pnlDeviceCard.Controls.Clear();
        pnlDeviceCard.Size = new Size(Scale(472), Scale(316));
        lblDeviceTitle.Text = "Ngưỡng cảnh báo";
        lblDeviceSubtitle.Text = "Lưu giới hạn cảm biến lên Supabase.";
        lblAlertRule.Text = "Cảm biến";
        lblAlertRule.Location = new Point(Scale(18), Scale(76));
        lblAlertRule.Size = new Size(Scale(436), Scale(20));
        cboAlertSensor.Location = new Point(Scale(18), Scale(99));
        cboAlertSensor.Size = new Size(Scale(436), Scale(27));
        cboAlertSensor.DropDownStyle = ComboBoxStyle.DropDownList;
        cboAlertSensor.Items.Clear();

        lblMinimumThreshold.Text = "Ngưỡng dưới";
        lblMinimumThreshold.Location = new Point(Scale(18), Scale(136));
        lblMinimumThreshold.Size = new Size(Scale(190), Scale(20));
        lblMaximumThreshold.Text = "Ngưỡng trên";
        lblMaximumThreshold.Location = new Point(Scale(240), Scale(136));
        lblMaximumThreshold.Size = new Size(Scale(190), Scale(20));
        ConfigureThresholdInput(nudAlertThreshold, "Ngưỡng dưới", new Point(Scale(18), Scale(158)), 190);
        ConfigureThresholdInput(nudMaximumThreshold, "Ngưỡng trên", new Point(Scale(240), Scale(158)), 190);

        lblAlertUnit.AutoSize = true;
        lblAlertUnit.Location = new Point(Scale(212), Scale(163));
        lblMaximumUnit.AutoSize = true;
        lblMaximumUnit.Location = new Point(Scale(434), Scale(163));

        btnUpdateThresholds.Name = "btnUpdateThresholds";
        btnUpdateThresholds.AccessibleName = "Cập nhật ngưỡng lên Supabase";
        btnUpdateThresholds.Text = "Cập nhật ngưỡng";
        btnUpdateThresholds.Location = new Point(Scale(18), Scale(204));
        btnUpdateThresholds.Size = new Size(Scale(166), Scale(38));
        btnUpdateThresholds.FlatStyle = FlatStyle.Flat;
        btnUpdateThresholds.FlatAppearance.BorderSize = 0;
        btnUpdateThresholds.BackColor = Color.FromArgb(22, 159, 86);
        btnUpdateThresholds.ForeColor = Color.White;
        btnUpdateThresholds.Font = new Font("Segoe UI", 9F, FontStyle.Bold);

        lblThresholdStatus.AutoSize = false;
        lblThresholdStatus.Location = new Point(Scale(196), Scale(203));
        lblThresholdStatus.Size = new Size(Scale(258), Scale(42));
        lblThresholdStatus.Font = new Font("Segoe UI", 8.5F);
        lblThresholdStatus.ForeColor = AppColors.TextMuted;
        lblThresholdStatus.TextAlign = ContentAlignment.MiddleLeft;

        pnlDeviceCard.Controls.AddRange(new Control[]
        {
            lblDeviceTitle, lblDeviceSubtitle,
            lblAlertRule, cboAlertSensor,
            lblMinimumThreshold, nudAlertThreshold, lblAlertUnit,
            lblMaximumThreshold, nudMaximumThreshold, lblMaximumUnit,
            btnUpdateThresholds, lblThresholdStatus
        });

        picCamera.SizeMode = PictureBoxSizeMode.Zoom;
        picCamera.Height = (int)Math.Round(picCamera.Width * 9f / 16f);
        pnlCameraCard.Height = picCamera.Bottom + Scale(18);
    }

    private static void ReplaceCardContent(CardPanel card, Control[] retainedControls)
    {
        var retained = new HashSet<Control>(retainedControls);
        foreach (Control control in card.Controls.Cast<Control>().ToArray())
        {
            if (!retained.Contains(control))
                control.Dispose();
        }
    }

    private void SyncPumpRuleCommand()
    {
        if (ioTService?.IsConnected != true)
            return;

        SensorData? temperatureSensor = FindSensorByCategory("temperature");
        SensorData? soilSensor = FindSensorByCategory("soil");
        string command = "PUMP_RULE_OFF";

        if (temperatureSensor is not null &&
            soilSensor is not null &&
            temperatureSensor.IsOn &&
            soilSensor.IsOn &&
            temperatureSensor.IsActive &&
            soilSensor.IsActive &&
            temperatureSensor.MaximumThreshold is decimal temperatureMaximum &&
            soilSensor.MinimumThreshold is decimal soilMinimum)
        {
            command = string.Format(
                CultureInfo.InvariantCulture,
                "PUMP_RULE,{0:0.##},{1:0.##}",
                temperatureMaximum,
                soilMinimum);
        }

        try
        {
            ioTService.SendCommand(command);
        }
        catch (Exception ex)
        {
            SetConnectionNotice(false, "Không đồng bộ được ngưỡng tưới tới Arduino: " + ex.Message);
        }
    }

    private void UpdatePumpIndicator(bool pumpOn)
    {
        lblPumpDot.ForeColor = pumpOn ? AppColors.Success : AppColors.Border;
    }

    private void UpdateGrowLightControlStatus()
    {
        tglLedGreen.Enabled = canControlDevices && growLightSupported;
        lblLedGreenStatus.Text = !growLightSupported
            ? "Chưa xác nhận kết nối đèn tại D7"
            : !canControlDevices
                ? "Tài khoản chỉ có quyền xem"
                : tglLedGreen.Checked
                    ? "Điều khiển thủ công · Đang bật"
                    : "Điều khiển thủ công · Đang tắt";
    }

    private int Scale(int value) => (int)Math.Round(value * (DeviceDpi / 96f));

    private void ConfigureThresholdInput(NumericUpDown input, string accessibleName, Point location, int width)
    {
        input.AccessibleName = accessibleName;
        input.DecimalPlaces = 2;
        input.Increment = 0.1m;
        input.Minimum = -10000m;
        input.Maximum = 1000000m;
        input.Value = 0m;
        input.Font = new Font("Segoe UI", 10F);
        input.Location = location;
        input.Size = new Size(Scale(width), Scale(25));
        input.TextAlign = HorizontalAlignment.Left;
    }

    private void ApplyControlPermissions()
    {
        tglSoilSensor.Enabled = canControlDevices;
        tglAirSensor.Enabled = canControlDevices;
        tglLightSensor.Enabled = canControlDevices;
        tglPump.Enabled = canControlDevices;
        cboAlertSensor.Enabled = canConfigureThresholds;
        nudAlertThreshold.Enabled = canConfigureThresholds;
        nudMaximumThreshold.Enabled = canConfigureThresholds;
        btnUpdateThresholds.Enabled = canConfigureThresholds;
        UpdateGrowLightControlStatus();
        UpdateMuteBuzzerButton();
    }

    private async Task LoadSupabaseAsync()
    {
        if (AppSession.CurrentGreenhouseId is not int greenhouseId)
        {
            SetConnectionNotice(false, "Tài khoản chưa được gán nhà kính; không thể tải dữ liệu cảm biến.");
            return;
        }

        try
        {
            sensorData = await (ioTService?.LoadAsync(greenhouseId, lifetimeCancellation.Token)
                ?? Task.FromResult<IReadOnlyList<SensorData>>(Array.Empty<SensorData>()))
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
            boardAlarmActive = false;
            UpdateWarningDisplay(false);
            SetConnectionNotice(false, "Không tìm thấy cảm biến trong nhà kính này.");
            return;
        }

        boardAlarmActive = false;
        PopulateThresholdSensors();
        applyingDeviceState = true;
        try
        {
            foreach (SensorData sensor in sensorData)
            {
                switch (GetSensorCategory(sensor))
                {
                    case "soil":
                        ApplySoilSensor(sensor);
                        break;
                    case "temperature":
                        lblTempValue.Text = sensor.IsOn && sensor.LatestValue is decimal temperature
                            ? $"{temperature:0.#} °C"
                            : "-- °C";
                        if (!sensor.IsOn)
                            chartAir.ClearPrimary();
                        break;
                    case "humidity":
                        lblHumidValue.Text = sensor.IsOn && sensor.LatestValue is decimal humidity
                            ? $"{humidity:0.#} %"
                            : "-- %";
                        if (!sensor.IsOn)
                            chartAir.ClearSecondary();
                        break;
                    case "light":
                        lblLightValue.Text = sensor.IsOn && sensor.LatestValue is decimal light
                            ? light >= 1 ? "Sáng · 1" : "Tối · 0"
                            : "--";
                        tglLightSensor.Checked = sensor.IsOn;
                        break;
                }

                string deviceType = sensor.DeviceType?.Trim().ToLowerInvariant() ?? "";
                string deviceName = sensor.DeviceName?.Trim().ToLowerInvariant() ?? "";
                if (deviceType.Contains("may_bom") || deviceName.Contains("bơm"))
                {
                    tglPump.Checked = sensor.IsOn;
                    UpdatePumpIndicator(sensor.IsOn);
                }
                else if (deviceType.Contains("den_quang_hop"))
                    tglLedGreen.Checked = sensor.IsOn;
                else if (deviceType.Contains("den_bao") || deviceType.Contains("coi_bao_dong"))
                    boardAlarmActive |= sensor.IsOn;
            }

            SensorData[] airSensors = sensorData
                .Where(sensor => GetSensorCategory(sensor) is "temperature" or "humidity")
                .ToArray();
            tglAirSensor.Checked = airSensors.Length > 0 && airSensors.All(sensor => sensor.IsOn);
        }
        finally
        {
            applyingDeviceState = false;
        }

        UpdateSensorStatus(tglSoilSensor, lblSoilStatus);
        UpdateSensorStatus(tglAirSensor, lblAirStatus);
        UpdateSensorStatus(tglLightSensor, lblLightStatus);
        foreach (string category in new[] { "soil", "temperature", "humidity", "light" })
        {
            if (!IsSensorEnabled(category))
                ClearSensorDisplay(category);
        }
        UpdateThresholdEditor();
        bool thresholdAlarm = IsAnySensorOutsideThreshold();
        UpdateWarningDisplay(thresholdAlarm || boardAlarmActive);
        SyncThresholdAlarmCommand(thresholdAlarm);
        SyncPumpRuleCommand();
    }

    private void ApplySoilSensor(SensorData sensor)
    {
        lblSoilValue.Text = sensor.IsOn && sensor.LatestValue is decimal value
            ? $"{value:0.#}%"
            : "--%";
        string range = FormatThresholdRange(sensor);
        string updated = sensor.LastUpdated is DateTime lastUpdated
            ? $"Cập nhật {lastUpdated:HH:mm dd/MM}"
            : "Chưa có dữ liệu";
        lblSoilUpdated.Text = range + Environment.NewLine +
            (sensor.IsOn ? updated : "Cảm biến đã tắt");
        tglSoilSensor.Checked = sensor.IsOn;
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
            if (reading.LampSupported is bool supported)
            {
                growLightSupported = supported;
                if (!growLightSupported)
                {
                    applyingDeviceState = true;
                    tglLedGreen.Checked = false;
                    applyingDeviceState = false;
                }
            }

            if (reading.Soil is decimal soil && IsSensorEnabled("soil"))
            {
                UpdateCachedSensorValue("soil", soil);
                lblSoilValue.Text = $"{soil:0.#}%";
                lblSoilUpdated.Text = FormatThresholdRange(FindSensorByCategory("soil")) +
                    Environment.NewLine + $"Cập nhật {DateTime.Now:HH:mm dd/MM}";
                chartSoil.Append((float)soil);
            }
            if (reading.Temperature is decimal temperature && IsSensorEnabled("temperature"))
            {
                UpdateCachedSensorValue("temperature", temperature);
                lblTempValue.Text = $"{temperature:0.#} °C";
                chartAir.Append((float)temperature);
            }
            if (reading.Humidity is decimal humidity && IsSensorEnabled("humidity"))
            {
                UpdateCachedSensorValue("humidity", humidity);
                lblHumidValue.Text = $"{humidity:0.#} %";
                chartAir.AppendSecondary((float)humidity);
            }
            if (reading.Light is decimal light && IsSensorEnabled("light"))
            {
                UpdateCachedSensorValue("light", light);
                lblLightValue.Text = light >= 1 ? "Sáng · 1" : "Tối · 0";
            }

            applyingDeviceState = true;
            try
            {
                if (reading.Pump is bool pump)
                {
                    tglPump.Checked = pump;
                    UpdatePumpIndicator(pump);
                }
                if (reading.Lamp is bool lamp) tglLedGreen.Checked = lamp;
            }
            finally
            {
                applyingDeviceState = false;
            }
            UpdateGrowLightControlStatus();

            bool thresholdAlarm = IsAnySensorOutsideThreshold();
            boardAlarmActive = reading.LedRed == true || reading.Buzzer == true || reading.Error == true;
            UpdateWarningDisplay(thresholdAlarm || boardAlarmActive, reading.BuzzerMuted);
            SyncThresholdAlarmCommand(thresholdAlarm);

            if (reading.Soil is decimal soilReading && IsSensorEnabled("soil"))
                await StoreSensorReadingAsync("soil", soilReading).ConfigureAwait(true);
            if (reading.Temperature is decimal temperatureReading && IsSensorEnabled("temperature"))
                await StoreSensorReadingAsync("temperature", temperatureReading).ConfigureAwait(true);
            if (reading.Humidity is decimal humidityReading && IsSensorEnabled("humidity"))
                await StoreSensorReadingAsync("humidity", humidityReading).ConfigureAwait(true);
            if (reading.Light is decimal lightReading && IsSensorEnabled("light"))
                await StoreSensorReadingAsync("light", lightReading).ConfigureAwait(true);

            if (reading.Pump is bool pumpState)
                await PersistDeviceStateIfChangedAsync("pump", pumpState).ConfigureAwait(true);
            if (reading.Lamp is bool lampState && growLightSupported)
                await PersistDeviceStateIfChangedAsync("growLight", lampState).ConfigureAwait(true);
            if (reading.LedRed is bool warningLightState)
                await PersistDeviceStateIfChangedAsync("warningLight", warningLightState).ConfigureAwait(true);
            if (reading.Buzzer.HasValue || reading.LedRed.HasValue ||
                reading.Error.HasValue || reading.BuzzerMuted.HasValue)
            {
                bool buzzerOn = boardAlarmActive && reading.BuzzerMuted != true;
                await PersistDeviceStateIfChangedAsync("buzzer", buzzerOn).ConfigureAwait(true);
            }

            SetConnectionNotice(true);
        }
        catch (Exception ex)
        {
            SetConnectionNotice(false, "Không ghi dữ liệu Supabase: " + ex.Message);
        }
    }

    private async Task StoreSensorReadingAsync(string category, decimal value)
    {
        SensorData? sensor = FindSensorByCategory(category);
        if (sensor is null)
            throw new InvalidOperationException(
                $"Không tìm thấy cảm biến '{category}' trong nhà kính đang chọn.");

        if (!sensor.IsOn)
            return;

        if (ioTService is not null)
            await ioTService.StoreReadingAsync(sensor.SensorId, value, lifetimeCancellation.Token).ConfigureAwait(false);
    }

    private void UpdateCachedSensorValue(string category, decimal value)
    {
        sensorData = sensorData
            .Select(sensor => GetSensorCategory(sensor) == category
                ? sensor with { LatestValue = value, LastUpdated = DateTime.Now }
                : sensor)
            .ToArray();
    }

    private void UpdateCachedSensorPowerState(HashSet<long> deviceIds, bool isOn)
    {
        sensorData = sensorData
            .Select(sensor => deviceIds.Contains(sensor.DeviceId)
                ? sensor with { IsOn = isOn }
                : sensor)
            .ToArray();
    }

    private void ClearSensorDisplay(string category)
    {
        switch (category)
        {
            case "soil":
                chartSoil.Clear();
                lblSoilValue.Text = "--%";
                lblSoilUpdated.Text = FormatThresholdRange(FindSensorByCategory("soil")) +
                    Environment.NewLine + (IsSensorEnabled("soil") ? "Đang chờ dữ liệu mới" : "Cảm biến đã tắt");
                break;
            case "temperature":
                chartAir.ClearPrimary();
                lblTempValue.Text = "-- °C";
                break;
            case "humidity":
                chartAir.ClearSecondary();
                lblHumidValue.Text = "-- %";
                break;
            case "light":
                lblLightValue.Text = "--";
                break;
        }
    }

    private SensorData? FindSensorByCategory(string category) =>
        sensorData.FirstOrDefault(sensor => GetSensorCategory(sensor) == category);

    private bool IsSensorEnabled(string category)
    {
        SensorData[] sensors = sensorData
            .Where(sensor => GetSensorCategory(sensor) == category)
            .ToArray();
        return sensors.Length > 0 && sensors.All(sensor => sensor.IsOn);
    }

    private bool IsAnySensorOutsideThreshold() =>
        sensorData.Any(sensor =>
            sensor.IsOn &&
            sensor.IsActive &&
            sensor.LatestValue is decimal value &&
            SensorThresholdEvaluator.IsOutside(value, sensor.MinimumThreshold, sensor.MaximumThreshold));

    private void SyncThresholdAlarmCommand(bool alarmOn)
    {
        if (ioTService?.IsConnected != true || lastThresholdAlarmSent == alarmOn)
            return;

        try
        {
            ioTService.SendCommand(alarmOn ? "ALARM_ON" : "ALARM_OFF");
            lastThresholdAlarmSent = alarmOn;
        }
        catch (Exception ex)
        {
            SetConnectionNotice(false, "Không gửi được lệnh cảnh báo tới Arduino: " + ex.Message);
        }
    }

    private async void SendDeviceCommand(string device, bool isOn)
    {
        if (applyingDeviceState || ioTService is null) return;
        try
        {
            if (device == "growLight" && !growLightSupported)
                throw new InvalidOperationException("Đèn quang hợp chưa được xác nhận kết nối tại D7.");

            string command = device switch
            {
                "pump" => isOn ? "PUMP_ON" : "PUMP_OFF",
                "growLight" => isOn ? "LAMP_ON" : "LAMP_OFF",
                _ => throw new ArgumentOutOfRangeException(nameof(device), "Thiết bị không được hỗ trợ.")
            };
            ioTService.SendCommand(command);

            if (AppSession.CurrentGreenhouseId is int greenhouseId)
                await PersistDeviceStatusAsync(device, greenhouseId, isOn).ConfigureAwait(true);
            else
                throw new InvalidOperationException("Tài khoản chưa được gán nhà kính.");
        }
        catch (Exception ex)
        {
            SetConnectionNotice(false, ex.Message);
        }
    }

    private async Task PersistDeviceStateIfChangedAsync(string device, bool isOn)
    {
        if (persistedDeviceStates.TryGetValue(device, out bool previous) && previous == isOn)
            return;

        if (AppSession.CurrentGreenhouseId is not int greenhouseId || ioTService is null)
            return;

        await PersistDeviceStatusAsync(device, greenhouseId, isOn).ConfigureAwait(true);
    }

    private async Task PersistDeviceStatusAsync(string device, int greenhouseId, bool isOn)
    {
        if (ioTService is null) return;
        (string type, string nameFragment) = device switch
        {
            "pump" => ("may_bom", "bơm"),
            "growLight" => ("den_quang_hop", "xanh"),
            "warningLight" => ("den_bao", "đỏ"),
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

    private void BindEvents()
    {
        tglSoilSensor.CheckedChanged += async (_, _) =>
            await UpdateSensorDevicePowerAsync(tglSoilSensor, lblSoilStatus, "soil").ConfigureAwait(true);
        tglAirSensor.CheckedChanged += async (_, _) =>
            await UpdateSensorDevicePowerAsync(
                tglAirSensor,
                lblAirStatus,
                "temperature",
                "humidity").ConfigureAwait(true);
        tglLightSensor.CheckedChanged += async (_, _) =>
            await UpdateSensorDevicePowerAsync(tglLightSensor, lblLightStatus, "light").ConfigureAwait(true);
        tglPump.CheckedChanged += (_, _) =>
        {
            UpdatePumpIndicator(tglPump.Checked);
            lblPumpStatus.Text = tglPump.Checked ? "Đang bật · Bơm số 1" : "Đang tắt · Bơm số 1";
            SendDeviceCommand("pump", tglPump.Checked);
        };
        tglLedGreen.CheckedChanged += (_, _) =>
        {
            UpdateGrowLightControlStatus();
            SendDeviceCommand("growLight", tglLedGreen.Checked);
        };
        btnMuteBuzzer.Click += async (_, _) => await MuteBuzzerAsync().ConfigureAwait(true);
        cboAlertSensor.SelectedIndexChanged += (_, _) => UpdateThresholdEditor();
        btnUpdateThresholds.Click += async (_, _) => await SaveThresholdsAsync().ConfigureAwait(true);
        UpdateSensorStatus(tglSoilSensor, lblSoilStatus);
        UpdateSensorStatus(tglAirSensor, lblAirStatus);
        UpdateSensorStatus(tglLightSensor, lblLightStatus);
    }

    private async Task UpdateSensorDevicePowerAsync(
        ToggleSwitch toggle,
        Label statusLabel,
        params string[] categories)
    {
        if (applyingDeviceState) return;

        SensorData[] targetSensors = sensorData
            .Where(sensor => categories.Contains(GetSensorCategory(sensor) ?? string.Empty))
            .ToArray();
        bool previousState = targetSensors.Length > 0 && targetSensors.All(sensor => sensor.IsOn);
        long[] deviceIds = targetSensors.Select(sensor => sensor.DeviceId).Distinct().ToArray();
        var targetDeviceIds = new HashSet<long>(deviceIds);
        var previousSensorStates = targetSensors.ToDictionary(sensor => sensor.SensorId, sensor => sensor.IsOn);
        bool requestedState = toggle.Checked;
        toggle.Enabled = false;
        statusLabel.Text = "Đang cập nhật…";
        statusLabel.ForeColor = AppColors.TextMuted;

        try
        {
            if (!canControlDevices)
                throw new UnauthorizedAccessException("Bạn không có quyền bật/tắt thiết bị.");
            if (targetSensors.Length == 0)
                throw new InvalidOperationException("Không tìm thấy cảm biến tương ứng trong nhà kính.");
            if (AppSession.CurrentGreenhouseId is not int greenhouseId ||
                !AuthorizationService.CanAccessGreenhouse(greenhouseId))
                throw new UnauthorizedAccessException("Tài khoản không có quyền truy cập nhà kính này.");
            if (ioTService is null)
                throw new InvalidOperationException("Dịch vụ IoT chưa sẵn sàng.");

            if (!requestedState)
            {
                UpdateCachedSensorPowerState(targetDeviceIds, false);
                foreach (string category in categories)
                    ClearSensorDisplay(category);
            }

            await ioTService.UpdateDevicePowerStatusAsync(
                greenhouseId,
                deviceIds,
                requestedState,
                lifetimeCancellation.Token).ConfigureAwait(true);

            UpdateCachedSensorPowerState(targetDeviceIds, requestedState);
            UpdateSensorStatus(toggle, statusLabel);
            if (requestedState)
            {
                foreach (string category in categories)
                    ClearSensorDisplay(category);
            }
            bool thresholdAlarm = IsAnySensorOutsideThreshold();
            UpdateWarningDisplay(thresholdAlarm || boardAlarmActive);
            SyncThresholdAlarmCommand(thresholdAlarm);
            SyncPumpRuleCommand();
            SetConnectionNotice(true, "Đã cập nhật trạng thái thiết bị trên Supabase.");
        }
        catch (Exception ex)
        {
            sensorData = sensorData
                .Select(sensor => previousSensorStates.TryGetValue(sensor.SensorId, out bool originalState)
                    ? sensor with { IsOn = originalState }
                    : sensor)
                .ToArray();
            applyingDeviceState = true;
            toggle.Checked = previousState;
            applyingDeviceState = false;
            UpdateSensorStatus(toggle, statusLabel);
            foreach (string category in categories)
                ClearSensorDisplay(category);
            SetConnectionNotice(false, "Không cập nhật được trạng thái thiết bị: " + ex.Message);
        }
        finally
        {
            toggle.Enabled = canControlDevices;
        }
    }

    private async Task SaveThresholdsAsync()
    {
        if (!canConfigureThresholds)
        {
            SetThresholdStatus("Bạn không có quyền cập nhật ngưỡng.", false);
            return;
        }

        if (cboAlertSensor.SelectedItem is not ThresholdSensorOption option)
        {
            SetThresholdStatus("Không có cảm biến để cấu hình.", false);
            return;
        }

        decimal minimum = nudAlertThreshold.Value;
        decimal maximum = nudMaximumThreshold.Value;
        if (minimum > maximum)
        {
            SetThresholdStatus("Ngưỡng dưới phải nhỏ hơn hoặc bằng ngưỡng trên.", false);
            return;
        }

        if (AppSession.CurrentGreenhouseId is not int greenhouseId ||
            !AuthorizationService.CanAccessGreenhouse(greenhouseId))
        {
            SetThresholdStatus("Tài khoản không có quyền truy cập nhà kính này.", false);
            return;
        }

        btnUpdateThresholds.Enabled = false;
        SetThresholdStatus("Đang cập nhật Supabase…", null);
        try
        {
            if (ioTService is null)
                throw new InvalidOperationException("Dịch vụ IoT chưa sẵn sàng.");

            await ioTService.UpdateSensorThresholdAsync(
                greenhouseId,
                option.Sensor.SensorId,
                minimum,
                maximum,
                lifetimeCancellation.Token).ConfigureAwait(true);

            sensorData = sensorData
                .Select(sensor => sensor.SensorId == option.Sensor.SensorId
                    ? sensor with { MinimumThreshold = minimum, MaximumThreshold = maximum }
                    : sensor)
                .ToArray();
            PopulateThresholdSensors(option.Sensor.SensorId);
            UpdateThresholdEditor();
            SetThresholdStatus("Đã lưu ngưỡng lên Supabase.", true);
            bool thresholdAlarm = IsAnySensorOutsideThreshold();
            UpdateWarningDisplay(thresholdAlarm || boardAlarmActive);
            SyncThresholdAlarmCommand(thresholdAlarm);
            SetConnectionNotice(true);
            SyncPumpRuleCommand();
        }
        catch (Exception ex)
        {
            SetThresholdStatus("Không lưu được ngưỡng: " + ex.Message, false);
            SetConnectionNotice(false, "Không cập nhật được ngưỡng Supabase: " + ex.Message);
        }
        finally
        {
            btnUpdateThresholds.Enabled = canConfigureThresholds;
        }
    }

    private void PopulateThresholdSensors(long? selectedSensorId = null)
    {
        cboAlertSensor.Items.Clear();
        foreach (SensorData sensor in sensorData.Where(item => GetSensorCategory(item) is not null))
        {
            string category = GetSensorCategory(sensor)!;
            string name = SensorCategoryName(category);
            if (!string.IsNullOrWhiteSpace(sensor.DeviceName))
                name += " · " + sensor.DeviceName;
            cboAlertSensor.Items.Add(new ThresholdSensorOption(sensor, name));
        }

        if (cboAlertSensor.Items.Count == 0)
        {
            SetThresholdStatus("Không tìm thấy cảm biến có thể cấu hình.", false);
            return;
        }

        int index = 0;
        if (selectedSensorId is long sensorId)
        {
            for (int i = 0; i < cboAlertSensor.Items.Count; i++)
            {
                if (cboAlertSensor.Items[i] is ThresholdSensorOption option &&
                    option.Sensor.SensorId == sensorId)
                {
                    index = i;
                    break;
                }
            }
        }
        cboAlertSensor.SelectedIndex = index;
    }

    private void UpdateThresholdEditor()
    {
        if (cboAlertSensor.SelectedItem is not ThresholdSensorOption option)
        {
            nudAlertThreshold.Value = 0;
            nudMaximumThreshold.Value = 0;
            lblAlertUnit.Text = "";
            lblMaximumUnit.Text = "";
            btnUpdateThresholds.Enabled = false;
            return;
        }

        (decimal suggestedMinimum, decimal suggestedMaximum) = GetSuggestedThresholds(GetSensorCategory(option.Sensor)!);
        nudAlertThreshold.Value = ClampToInput(option.Sensor.MinimumThreshold ?? suggestedMinimum, nudAlertThreshold);
        nudMaximumThreshold.Value = ClampToInput(option.Sensor.MaximumThreshold ?? suggestedMaximum, nudMaximumThreshold);
        string unit = GetSensorUnit(option.Sensor);
        lblAlertUnit.Text = unit;
        lblMaximumUnit.Text = unit;
        btnUpdateThresholds.Enabled = canConfigureThresholds;
        ApplyControlPermissions();

        if (option.Sensor.MinimumThreshold.HasValue && option.Sensor.MaximumThreshold.HasValue)
            SetThresholdStatus("Đang dùng ngưỡng đã lưu trên Supabase.", true);
        else
            SetThresholdStatus("Giá trị gợi ý chưa có hiệu lực; hãy cập nhật để lưu.", null);
    }

    private static decimal ClampToInput(decimal value, NumericUpDown input) =>
        Math.Clamp(value, input.Minimum, input.Maximum);

    private static (decimal Minimum, decimal Maximum) GetSuggestedThresholds(string category) => category switch
    {
        "soil" => (35m, 100m),
        "temperature" => (18m, 38m),
        "humidity" => (40m, 90m),
        "light" => (0m, 1m),
        _ => (0m, 100m)
    };

    private static string GetSensorUnit(SensorData sensor)
    {
        if (GetSensorCategory(sensor) == "light")
            return "";
        if (!string.IsNullOrWhiteSpace(sensor.Unit))
            return sensor.Unit;
        return GetSensorCategory(sensor) switch
        {
            "temperature" => "°C",
            "humidity" or "soil" => "%",
            _ => ""
        };
    }

    private static string FormatThresholdRange(SensorData? sensor)
    {
        if (sensor is null || (!sensor.MinimumThreshold.HasValue && !sensor.MaximumThreshold.HasValue))
            return "Chưa cấu hình ngưỡng";

        string unit = GetSensorUnit(sensor);
        string minimum = sensor.MinimumThreshold?.ToString("0.##") ?? "—";
        string maximum = sensor.MaximumThreshold?.ToString("0.##") ?? "—";
        return $"Ngưỡng {minimum}–{maximum} {unit}";
    }

    private static string? GetSensorCategory(SensorData sensor)
    {
        string type = sensor.SensorType?.Trim().ToLowerInvariant() ?? "";
        if (type.Contains("am_dat") || type.Contains("soil")) return "soil";
        if (type.Contains("nhiet") || type.Contains("temperature")) return "temperature";
        if (type.Contains("am_khong_khi") || type.Contains("humidity")) return "humidity";
        if (type.Contains("anh_sang") || type.Contains("light")) return "light";
        return null;
    }

    private static string SensorCategoryName(string category) => category switch
    {
        "soil" => "Độ ẩm đất",
        "temperature" => "Nhiệt độ",
        "humidity" => "Độ ẩm không khí",
        "light" => "Ánh sáng (sáng/tối)",
        _ => "Cảm biến"
    };

    private void UpdateWarningDisplay(bool alarmOn, bool? reportedMuted = null)
    {
        alarmActive = alarmOn;
        if (!alarmOn)
            buzzerMuted = false;
        else if (reportedMuted.HasValue)
            buzzerMuted = reportedMuted.Value;

        lblLedRedStatus.Text = alarmOn
            ? buzzerMuted
                ? "Cảnh báo đang hoạt động · Còi đã tắt · Đèn đỏ sáng"
                : "Cảnh báo đang hoạt động · Còi kêu ngắt quãng · Đèn đỏ sáng"
            : sensorData.Any(sensor => sensor.MinimumThreshold.HasValue || sensor.MaximumThreshold.HasValue)
                ? "Trong ngưỡng đã lưu · Còi và đèn cảnh báo đang tắt"
                : "Chưa có ngưỡng đã lưu · Cảnh báo phần cứng vẫn hoạt động";
        lblLedRedStatus.ForeColor = alarmOn
            ? Color.FromArgb(180, 45, 54)
            : AppColors.TextMuted;
        lblLedRedDot.ForeColor = alarmOn
            ? Color.FromArgb(224, 82, 82)
            : AppColors.Border;
        UpdateMuteBuzzerButton();
    }

    private void UpdateMuteBuzzerButton()
    {
        btnMuteBuzzer.Text = buzzerMuted ? "Đã tắt còi" : "Tắt còi";
        btnMuteBuzzer.Enabled =
            canControlDevices &&
            alarmActive &&
            !buzzerMuted &&
            ioTService?.IsConnected == true;
    }

    private async Task MuteBuzzerAsync()
    {
        if (!canControlDevices || !alarmActive || buzzerMuted)
            return;

        if (ioTService?.IsConnected != true)
        {
            SetConnectionNotice(false, "Chưa kết nối Arduino; không gửi được lệnh tắt còi.");
            return;
        }

        try
        {
            ioTService.SendCommand("BUZZ_OFF");
        }
        catch (Exception ex)
        {
            SetConnectionNotice(false, "Không gửi được lệnh tắt còi: " + ex.Message);
            return;
        }

        buzzerMuted = true;
        UpdateWarningDisplay(true);

        if (AppSession.CurrentGreenhouseId is not int greenhouseId)
        {
            SetConnectionNotice(false, "Tài khoản chưa được gán nhà kính; không thể cập nhật trạng thái còi.");
            return;
        }

        try
        {
            await PersistDeviceStatusAsync("buzzer", greenhouseId, false).ConfigureAwait(true);
            SetConnectionNotice(true);
        }
        catch (Exception ex)
        {
            SetConnectionNotice(
                false,
                "Đã gửi lệnh tắt còi tới Arduino nhưng không cập nhật được trạng thái trên Supabase: " + ex.Message);
        }
    }

    private void SetThresholdStatus(string message, bool? success)
    {
        lblThresholdStatus.Text = message;
        lblThresholdStatus.ForeColor = success switch
        {
            true => AppColors.Success,
            false => Color.FromArgb(180, 45, 54),
            _ => AppColors.TextMuted
        };
    }

    private void SetConnectionNotice(bool connected, string? message = null)
    {
        lblNotice.Text = message ?? (connected
            ? "Đã kết nối Arduino · Dữ liệu đang được đồng bộ Supabase."
            : "Mất kết nối Arduino/Supabase.");
        lblNotice.BackColor = connected
            ? Color.FromArgb(231, 247, 236)
            : Color.FromArgb(255, 244, 214);
    }

    private static void UpdateSensorStatus(ToggleSwitch toggle, Label statusLabel)
    {
        statusLabel.Text = "●  " + (toggle.Checked ? "Đang bật" : "Đã tắt");
        statusLabel.ForeColor = toggle.Checked ? AppColors.Success : AppColors.TextMuted;
    }

    private sealed class ThresholdSensorOption
    {
        public SensorData Sensor { get; }
        private string DisplayName { get; }

        public ThresholdSensorOption(SensorData sensor, string displayName)
        {
            Sensor = sensor;
            DisplayName = displayName;
        }

        public override string ToString() => DisplayName;
    }
}
