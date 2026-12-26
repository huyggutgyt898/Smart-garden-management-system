using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.IO;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using OpenCvSharp.Extensions;
using Mat = OpenCvSharp.Mat;
using VideoCapture = OpenCvSharp.VideoCapture;
using VideoCaptureAPIs = OpenCvSharp.VideoCaptureAPIs;
using VideoCaptureProperties = OpenCvSharp.VideoCaptureProperties;
using SmartFarm.Core.Common;
using SmartFarm.Features.IoT.Models;
using SmartFarm.Features.IoT.Services;
using SmartFarm.UI.Controls;
using SmartFarm.UI.Theme;

namespace SmartFarm.Features.IoT.Views;

public partial class IoTDashboardForm : Form
{
    private readonly IoTService? ioTService;
    private bool resourcesCleanedUp;
    private readonly CancellationTokenSource lifetimeCancellation = new();
    private readonly Dictionary<string, bool> persistedDeviceStates = new();
    private readonly NumericUpDown nudMaximumThreshold = new();
    private readonly Label lblMinimumThreshold = new();
    private readonly Label lblMaximumThreshold = new();
    private readonly Label lblMaximumUnit = new();
    private readonly Label lblThresholdStatus = new();
    private readonly Button btnUpdateThresholds = new();
    private readonly Button btnMuteBuzzer = new();
    private readonly Button btnReconnectArduino = new();
    private readonly Button btnCameraToggle = new();
    private readonly TextBox txtPhoneCameraUrl = new();
    private readonly System.Windows.Forms.Timer arduinoConnectionTimer = new() { Interval = 2000 };
    private readonly System.Windows.Forms.Timer thresholdSuccessTimer = new() { Interval = 2000 };
    private readonly Label lblPumpDot = new();
    private IReadOnlyList<SensorData> sensorData = Array.Empty<SensorData>();
    private Task? cameraPreviewTask;
    private CancellationTokenSource? cameraCancellation;
    private volatile bool cameraStopping;
    private volatile bool cameraEnabled;
    private volatile bool cameraConnecting;
    private bool canControlDevices;
    private bool canConfigureThresholds;
    private bool applyingDeviceState;
    private bool initialDataLoadStarted;
    private bool pageActive;
    private bool growLightSupported;
    private bool boardAlarmActive;
    private bool alarmActive;
    private bool buzzerMuted;
    private bool? lastThresholdAlarmSent;
    private bool arduinoConnected;
    private int connectionProbeRunning;
    private DateTime lastAlertNotifyUtc = DateTime.MinValue;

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
        SetCameraPlaceholder();
        picCamera.AccessibleName = "Luồng video camera";
        lblCameraSubtitle.Text = "Nhập đường dẫn camera điện thoại rồi nhấn Bật camera.";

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
        ioTService.ConnectionChanged += (_, connected) =>
        {
            if (IsHandleCreated && pageActive)
                BeginInvoke(() =>
                {
                    if (!IsDisposed && pageActive)
                        SetConnectionNotice(
                            connected,
                            connected ? "Đã kết nối lại Arduino." : ioTService.ConnectionError);
                });
        };
        ioTService.CommunicationError += (_, message) =>
        {
            if (IsHandleCreated && pageActive)
                BeginInvoke(() =>
                {
                    if (!IsDisposed && pageActive)
                        SetStatusNotice(message, false);
                });
        };
        FormClosing += (_, _) => CleanupResources();
        Disposed += (_, _) => CleanupResources();
        FormClosed += (_, _) =>
        {
            CleanupResources();
            Image? cameraImage = picCamera.Image;
            picCamera.Image = null;
            cameraImage?.Dispose();
            cameraCancellation?.Dispose();
            cameraCancellation = null;
            arduinoConnectionTimer.Dispose();
            thresholdSuccessTimer.Dispose();
            lifetimeCancellation.Dispose();
        };

        SetConnectionNotice(ioTService.IsConnected, ioTService.ConnectionError);
        arduinoConnectionTimer.Tick += async (_, _) => await ProbeArduinoConnectionAsync();
    }

    private void CleanupResources()
    {
        if (resourcesCleanedUp) return;
        resourcesCleanedUp = true;

        cameraStopping = true;
        cameraEnabled = false;
        pageActive = false;
        cameraCancellation?.Cancel();
        lifetimeCancellation.Cancel();
        arduinoConnectionTimer.Stop();
        thresholdSuccessTimer.Stop();
        ioTService?.Dispose();
    }

    public void SetPageActive(bool active)
    {
        if (IsDisposed || pageActive == active) return;
        pageActive = active;
        if (!active)
        {
            arduinoConnectionTimer.Stop();
            if (cameraEnabled)
                _ = ToggleCameraAsync(showBusy: false);
            return;
        }

        SetConnectionNotice(ioTService?.IsConnected == true, ioTService?.ConnectionError);
        arduinoConnectionTimer.Start();
        _ = ProbeArduinoConnectionAsync();
        if (!initialDataLoadStarted)
        {
            initialDataLoadStarted = true;
            _ = LoadSupabaseAsync();
        }
    }

    private async Task ReconnectArduinoAsync()
    {
        if (IsDisposed || ioTService is null || !btnReconnectArduino.Enabled)
            return;

        btnReconnectArduino.Enabled = false;
        btnReconnectArduino.Text = "Đang kết nối...";
        SetStatusNotice("Đang thử kết nối lại Arduino...", false);
        try
        {
            bool connected = await Task.Run(ioTService.Reconnect).ConfigureAwait(true);
            if (IsDisposed) return;

            if (connected)
            {
                SetConnectionNotice(true, "Đã kết nối lại Arduino · Dữ liệu đang được đồng bộ Supabase.");
                await LoadSupabaseAsync().ConfigureAwait(true);
            }
            else
            {
                SetConnectionNotice(false, ioTService.ConnectionError ?? "Không tìm thấy cổng COM Arduino.");
            }
        }
        catch (Exception ex)
        {
            if (!IsDisposed)
                SetConnectionNotice(false, "Không thể kết nối lại Arduino: " + ex.Message);
        }
        finally
        {
            if (!IsDisposed)
            {
                btnReconnectArduino.Text = "Kết nối lại Arduino";
                btnReconnectArduino.Enabled = true;
            }
        }
    }

    private async Task ProbeArduinoConnectionAsync()
    {
        if (!pageActive || IsDisposed || ioTService is null
            || Interlocked.CompareExchange(ref connectionProbeRunning, 1, 0) != 0)
            return;

        IoTService service = ioTService;
        try
        {
            bool connected = await Task.Run(service.ProbeConnection).ConfigureAwait(true);
            if (!IsDisposed && pageActive && connected != arduinoConnected)
                SetConnectionNotice(
                    connected,
                    connected ? "Đã kết nối lại Arduino." : service.ConnectionError);
        }
        catch (Exception exception)
        {
            if (!IsDisposed && pageActive)
                SetConnectionNotice(false, "Không thể kiểm tra kết nối Arduino: " + exception.Message);
        }
        finally
        {
            Interlocked.Exchange(ref connectionProbeRunning, 0);
        }
    }

    private void StartCameraPreview()
    {
        if (cameraStopping || cameraEnabled)
            return;

        var previewCancellation = CancellationTokenSource.CreateLinkedTokenSource(lifetimeCancellation.Token);
        cameraCancellation = previewCancellation;
        cameraEnabled = true;
        cameraConnecting = true;
        UpdateCameraToggleButton(true);
        string phoneCameraUrl = txtPhoneCameraUrl.Text.Trim();
        if (!string.IsNullOrWhiteSpace(phoneCameraUrl))
        {
            if (!Uri.TryCreate(phoneCameraUrl, UriKind.Absolute, out Uri? phoneUri) ||
                (phoneUri.Scheme != Uri.UriSchemeHttp && phoneUri.Scheme != Uri.UriSchemeHttps))
            {
                cameraEnabled = false;
                cameraConnecting = false;
                UpdateCameraToggleButton(false);
                SetCameraStatus("Đường dẫn camera không hợp lệ. Vui lòng nhập địa chỉ http:// hoặc https://.", true);
                return;
            }
            Environment.SetEnvironmentVariable(
                "SMARTFARM_PHONE_CAMERA_URL",
                phoneCameraUrl,
                EnvironmentVariableTarget.Process);
            Environment.SetEnvironmentVariable(
                "SMARTFARM_PHONE_CAMERA_URL",
                phoneCameraUrl,
                EnvironmentVariableTarget.User);
            SetCameraStatus("Đang kết nối camera điện thoại...", false);
            cameraPreviewTask = Task.Run(() =>
                CapturePhoneCameraPreview(phoneCameraUrl, previewCancellation.Token));
        }
        else
        {
            SetCameraStatus("Đang kết nối với camera máy tính...", false);
            cameraPreviewTask = Task.Run(() => CaptureCameraPreview(previewCancellation.Token));
        }
    }

    private async Task ToggleCameraAsync(bool showBusy = true)
    {
        if (cameraStopping)
            return;

        if (!cameraEnabled)
        {
            StartCameraPreview();
            return;
        }

        using BusyOperation? busy = showBusy
            ? AppBusyIndicator.Begin("Đang dừng camera...")
            : null;
        cameraEnabled = false;
        btnCameraToggle.Enabled = false;
        btnCameraToggle.Text = "Đang tắt...";
        cameraCancellation?.Cancel();

        Task? previewTask = cameraPreviewTask;
        if (previewTask is not null)
            await previewTask.ConfigureAwait(true);

        cameraCancellation?.Dispose();
        cameraCancellation = null;
        cameraPreviewTask = null;

        if (cameraStopping || IsDisposed)
            return;

        SetCameraPlaceholder();
        lblCameraSubtitle.Text = "Camera đã tắt.";
        lblCameraSubtitle.ForeColor = Color.FromArgb(102, 116, 102);
        UpdateCameraToggleButton(false);
    }

    private void SetCameraPlaceholder()
    {
        Image? previousImage = picCamera.Image;
        picCamera.Image = new Bitmap(UiAssets.LoginBackground);
        previousImage?.Dispose();
    }

    private void UpdateCameraToggleButton(bool enabled)
    {
        bool urlBlank = string.IsNullOrWhiteSpace(txtPhoneCameraUrl.Text);
        if (cameraConnecting)
        {
            btnCameraToggle.Enabled = false;
            btnCameraToggle.Text = "Đang kết nối...";
        }
        else
        {
            btnCameraToggle.Enabled = enabled || urlBlank || IsValidPhoneCameraUrl(txtPhoneCameraUrl.Text);
            btnCameraToggle.Text = enabled ? "Ngắt kết nối" : "Kết nối";
        }
        btnCameraToggle.AccessibleName = enabled ? "Ngắt kết nối camera" : "Kết nối camera";
        btnCameraToggle.BackColor = enabled
            ? Color.FromArgb(245, 247, 247)
            : Color.FromArgb(22, 159, 86);
        btnCameraToggle.ForeColor = enabled
            ? Color.FromArgb(20, 92, 78)
            : Color.White;
    }

    private async Task CapturePhoneCameraPreview(string url, CancellationToken cancellationToken)
    {
        using var httpClient = new HttpClient
        {
            Timeout = System.Threading.Timeout.InfiniteTimeSpan
        };
        string[] candidates = BuildPhoneCameraCandidates(url);

        while (!cancellationToken.IsCancellationRequested)
        {
            bool connected = false;
            foreach (string candidate in candidates)
            {
                if (cancellationToken.IsCancellationRequested)
                    return;

                try
                {
                    using var connectCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
                    connectCts.CancelAfter(TimeSpan.FromSeconds(5));
                    using HttpResponseMessage response = await httpClient.GetAsync(
                        candidate,
                        HttpCompletionOption.ResponseHeadersRead,
                        connectCts.Token).ConfigureAwait(false);
                    response.EnsureSuccessStatusCode();
                    await using Stream stream = await response.Content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false);

                    connected = true;
                    SetCameraStatus("Đã kết nối camera IP, đang chờ hình ảnh...", false);
                    using var jpegBuffer = new MemoryStream();
                    var buffer = new byte[8192];
                    bool receivedFrame = false;

                    while (!cancellationToken.IsCancellationRequested)
                    {
                        int read = await stream.ReadAsync(buffer, cancellationToken).ConfigureAwait(false);
                        if (read == 0)
                            break;

                        jpegBuffer.Write(buffer, 0, read);
                        if (jpegBuffer.Length > 4 * 1024 * 1024)
                        {
                            jpegBuffer.SetLength(0);
                            continue;
                        }

                        while (TryExtractJpeg(jpegBuffer, out byte[] jpeg))
                        {
                            try
                            {
                                using var imageStream = new MemoryStream(jpeg, false);
                                using var bitmap = new Bitmap(imageStream);
                                Bitmap copy = new(bitmap);
                                if (!receivedFrame)
                                {
                                    SetCameraStatus("Đang hiển thị trực tiếp từ camera IP.", false);
                                    receivedFrame = true;
                                }
                                PublishCameraFrame(copy);
                            }
                            catch (ArgumentException)
                            {
                            }
                        }
                    }
                }
                catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
                {
                    return;
                }
                catch (Exception)
                {
                    // Thử endpoint khác hoặc kết nối lại tự động bên dưới.
                }

                if (cancellationToken.IsCancellationRequested)
                    return;
            }

            SetCameraStatus(
                connected ? "Camera IP đã ngắt kết nối. Đang thử kết nối lại..." : "Không thể kết nối camera IP. Đang thử lại...",
                true);
            try
            {
                await Task.Delay(TimeSpan.FromSeconds(2), cancellationToken).ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                return;
            }
        }
    }

    private static string[] BuildPhoneCameraCandidates(string configuredUrl)
    {
        if (!Uri.TryCreate(configuredUrl.Trim(), UriKind.Absolute, out Uri? uri))
            return Array.Empty<string>();

        var candidates = new List<string> { uri.AbsoluteUri };
        string path = uri.AbsolutePath.TrimEnd('/');
        bool rootUrl = string.IsNullOrWhiteSpace(path);

        if (rootUrl)
        {
            candidates.Add(new Uri(uri.GetLeftPart(UriPartial.Authority) + "/mjpegfeed").AbsoluteUri);
            candidates.Add(new Uri(uri.GetLeftPart(UriPartial.Authority) + "/video").AbsoluteUri);
            candidates.Add(new Uri(uri.GetLeftPart(UriPartial.Authority) + "/cam/1/mpeg4").AbsoluteUri);
        }
        else if (path.Equals("/video", StringComparison.OrdinalIgnoreCase) ||
                 path.Equals("/mjpegfeed", StringComparison.OrdinalIgnoreCase))
        {
            candidates.Add(new Uri(uri.GetLeftPart(UriPartial.Authority) + "/mjpegfeed").AbsoluteUri);
            candidates.Add(new Uri(uri.GetLeftPart(UriPartial.Authority) + "/video").AbsoluteUri);
        }

        return candidates.Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
    }

    private static bool TryExtractJpeg(MemoryStream buffer, out byte[] jpeg)
    {
        jpeg = Array.Empty<byte>();
        byte[] data = buffer.ToArray();
        int start = FindBytes(data, 0, new byte[] { 0xFF, 0xD8 });
        if (start < 0) return false;

        int end = FindBytes(data, start + 2, new byte[] { 0xFF, 0xD9 });
        if (end < 0)
        {
            if (start > 0)
                RemoveLeadingBytes(buffer, start);
            return false;
        }

        int jpegLength = end + 2 - start;
        jpeg = new byte[jpegLength];
        Array.Copy(data, start, jpeg, 0, jpegLength);
        RemoveLeadingBytes(buffer, end + 2);
        return true;
    }

    private static int FindBytes(byte[] data, int start, byte[] marker)
    {
        for (int i = start; i <= data.Length - marker.Length; i++)
        {
            bool match = true;
            for (int j = 0; j < marker.Length; j++)
            {
                if (data[i + j] != marker[j])
                {
                    match = false;
                    break;
                }
            }
            if (match) return i;
        }
        return -1;
    }

    private static void RemoveLeadingBytes(MemoryStream buffer, int count)
    {
        byte[] remaining = buffer.ToArray();
        buffer.SetLength(0);
        if (count < remaining.Length)
            buffer.Write(remaining, count, remaining.Length - count);
    }

    private void CaptureCameraPreview(CancellationToken cancellationToken)
    {
        try
        {
            using VideoCapture? capture = OpenPreferredComputerCamera(out string cameraName);
            if (capture is null || !capture.IsOpened())
            {
                SetCameraStatus("Không tìm thấy camera Iriun/Windows hoặc camera đang được ứng dụng khác sử dụng.", true);
                return;
            }

            capture.Set(VideoCaptureProperties.FrameWidth, 640);
            capture.Set(VideoCaptureProperties.FrameHeight, 360);
            SetCameraStatus($"Đã kết nối {cameraName}, đang chờ hình ảnh...", false);

            using var frame = new Mat();
            bool receivedFrame = false;
            while (!cancellationToken.IsCancellationRequested)
            {
                if (!capture.Read(frame) || frame.Empty())
                {
                    Thread.Sleep(100);
                    continue;
                }

                if (!receivedFrame)
                {
                    SetCameraStatus($"Đang hiển thị trực tiếp từ {cameraName}.", false);
                    receivedFrame = true;
                }

                PublishCameraFrame(BitmapConverter.ToBitmap(frame));
                Thread.Sleep(66);
            }
        }
        catch (Exception exception)
        {
            SetCameraStatus($"Không thể mở camera: {exception.Message}", true);
        }
    }

    private static VideoCapture? OpenPreferredComputerCamera(out string cameraName)
    {
        string[] iriunNames =
        {
            "Iriun Webcam",
            "Iriun 4K Webcam",
            "Iriun Webcam FHD",
            "Iriun Webcam HD"
        };

        foreach (string name in iriunNames)
        {
            var namedCapture = new VideoCapture(name, VideoCaptureAPIs.DSHOW);
            if (namedCapture.IsOpened())
            {
                cameraName = name;
                return namedCapture;
            }
            namedCapture.Dispose();
        }

        for (int index = 0; index < 10; index++)
        {
            var indexedCapture = new VideoCapture(index, VideoCaptureAPIs.DSHOW);
            if (indexedCapture.IsOpened())
            {
                cameraName = $"Camera {index}";
                return indexedCapture;
            }
            indexedCapture.Dispose();
        }

        cameraName = "Camera";
        return null;
    }

    private void SetCameraStatus(string message, bool isError)
    {
        if (!cameraEnabled || cameraStopping || IsDisposed || !IsHandleCreated)
            return;

        try
        {
            BeginInvoke(new Action(() =>
            {
                if (!cameraEnabled || cameraStopping || IsDisposed || lblCameraSubtitle.IsDisposed)
                    return;

                lblCameraSubtitle.Text = message;
                lblCameraSubtitle.ForeColor = isError
                    ? Color.FromArgb(180, 45, 54)
                    : Color.FromArgb(102, 116, 102);

                if (message.StartsWith("Đang hiển thị", StringComparison.Ordinal) ||
                    message.StartsWith("Không thể", StringComparison.Ordinal) ||
                    message.StartsWith("Không tìm thấy", StringComparison.Ordinal) ||
                    message.StartsWith("Camera IP đã ngắt", StringComparison.Ordinal))
                {
                    cameraConnecting = false;
                    UpdateCameraToggleButton(cameraEnabled);
                }
            }));
        }
        catch (InvalidOperationException) when (cameraStopping || IsDisposed || !IsHandleCreated)
        {
        }
    }

    private void PublishCameraFrame(Bitmap bitmap)
    {
        if (!cameraEnabled || cameraStopping || IsDisposed || !IsHandleCreated)
        {
            bitmap.Dispose();
            return;
        }

        try
        {
            BeginInvoke(new Action(() =>
            {
                if (!cameraEnabled || cameraStopping || IsDisposed || picCamera.IsDisposed)
                {
                    bitmap.Dispose();
                    return;
                }

                Image? previousImage = picCamera.Image;
                picCamera.Image = bitmap;
                previousImage?.Dispose();
            }));
        }
        catch (InvalidOperationException) when (cameraStopping || IsDisposed || !IsHandleCreated)
        {
            bitmap.Dispose();
        }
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

        int reconnectWidth = Scale(168);
        int reconnectGap = Scale(10);
        btnReconnectArduino.Name = "btnReconnectArduino";
        btnReconnectArduino.AccessibleName = "Kết nối lại Arduino";
        btnReconnectArduino.Text = "Kết nối lại Arduino";
        btnReconnectArduino.Size = new Size(reconnectWidth, lblNotice.Height);
        btnReconnectArduino.Location = new Point(lblNotice.Right - reconnectWidth, lblNotice.Top);
        btnReconnectArduino.Anchor = AnchorStyles.Top | AnchorStyles.Right;
        btnReconnectArduino.FlatStyle = FlatStyle.Flat;
        btnReconnectArduino.FlatAppearance.BorderSize = 0;
        btnReconnectArduino.BackColor = Color.FromArgb(22, 159, 86);
        btnReconnectArduino.ForeColor = Color.White;
        btnReconnectArduino.Font = new Font("Segoe UI", 9F, FontStyle.Bold);
        btnReconnectArduino.Cursor = Cursors.Hand;
        lblNotice.Width = Math.Max(Scale(180), lblNotice.Width - reconnectWidth - reconnectGap);
        Controls.Add(btnReconnectArduino);
        btnReconnectArduino.BringToFront();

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
        picCamera.Location = new Point(Scale(18), Scale(96));
        picCamera.Height = (int)Math.Round(picCamera.Width * 9f / 16f);

        txtPhoneCameraUrl.Name = "txtPhoneCameraUrl";
        txtPhoneCameraUrl.AccessibleName = "Địa chỉ luồng MJPEG camera điện thoại";
        txtPhoneCameraUrl.Width = picCamera.Right - txtPhoneCameraUrl.Left;
        txtPhoneCameraUrl.Location = new Point(Scale(18), picCamera.Bottom + Scale(14));
        txtPhoneCameraUrl.Font = new Font("Segoe UI", 9F);
        txtPhoneCameraUrl.Anchor = AnchorStyles.Left | AnchorStyles.Right | AnchorStyles.Bottom;
        txtPhoneCameraUrl.Text =
            Environment.GetEnvironmentVariable("SMARTFARM_PHONE_CAMERA_URL", EnvironmentVariableTarget.Process)
            ?? Environment.GetEnvironmentVariable("SMARTFARM_PHONE_CAMERA_URL", EnvironmentVariableTarget.User)
            ?? string.Empty;
        txtPhoneCameraUrl.PlaceholderText = "Dán địa chỉ MJPEG từ điện thoại, ví dụ: http://192.168.1.20:8080/video";
        lblCameraSubtitle.Location = new Point(Scale(18), Scale(70));
        lblCameraSubtitle.Width = picCamera.Width;

        btnCameraToggle.Name = "btnCameraToggle";
        btnCameraToggle.TabIndex = 3;
        btnCameraToggle.Size = new Size(Scale(108), Scale(34));
        btnCameraToggle.Location = new Point(picCamera.Right - btnCameraToggle.Width, Scale(11));
        btnCameraToggle.Anchor = AnchorStyles.Top | AnchorStyles.Right;
        btnCameraToggle.FlatStyle = FlatStyle.Flat;
        btnCameraToggle.FlatAppearance.BorderSize = 0;
        btnCameraToggle.Font = new Font("Segoe UI", 9F, FontStyle.Bold);
        btnCameraToggle.Text = "Kết nối";
        lblCameraTitle.Size = new Size(
            btnCameraToggle.Left - lblCameraTitle.Left - Scale(10),
            lblCameraTitle.Height);
        UpdateCameraToggleButton(false);
        btnCameraToggle.Enabled = cameraEnabled || IsValidPhoneCameraUrl(txtPhoneCameraUrl.Text);
        txtPhoneCameraUrl.TextChanged += (_, _) =>
        {
            if (!cameraEnabled)
            {
                string url = txtPhoneCameraUrl.Text.Trim();
                btnCameraToggle.Enabled = string.IsNullOrWhiteSpace(url) || IsValidPhoneCameraUrl(url);
            }
        };
        pnlCameraCard.Height = txtPhoneCameraUrl.Bottom + Scale(18);
        pnlCameraCard.Controls.Add(txtPhoneCameraUrl);
        pnlCameraCard.Controls.Add(btnCameraToggle);
    }

    private static bool IsValidPhoneCameraUrl(string value)
    {
        return Uri.TryCreate(value?.Trim(), UriKind.Absolute, out Uri? uri)
            && (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps);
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
            SetStatusNotice("Không đồng bộ được ngưỡng tưới tới Arduino: " + ex.Message, false);
        }
    }

    private void UpdatePumpIndicator(bool pumpOn)
    {
        lblPumpDot.ForeColor = pumpOn ? AppColors.Success : AppColors.Border;
    }

    private void UpdateGrowLightControlStatus()
    {
        tglLedGreen.Enabled = canControlDevices && arduinoConnected && growLightSupported;
        lblLedGreenStatus.Text = !arduinoConnected
            ? "Chưa kết nối Arduino · Đèn đang tắt"
            : !growLightSupported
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
        input.MouseWheel += (_, e) => ((HandledMouseEventArgs)e).Handled = true;
        foreach (Control child in input.Controls)
            child.MouseWheel += (_, e) => ((HandledMouseEventArgs)e).Handled = true;
    }

    private void ApplyControlPermissions()
    {
        tglSoilSensor.Enabled = canControlDevices && arduinoConnected;
        tglAirSensor.Enabled = canControlDevices && arduinoConnected;
        tglLightSensor.Enabled = canControlDevices && arduinoConnected;
        tglPump.Enabled = canControlDevices && arduinoConnected;
        cboAlertSensor.Enabled = canConfigureThresholds && arduinoConnected;
        nudAlertThreshold.Enabled = canConfigureThresholds && arduinoConnected;
        nudMaximumThreshold.Enabled = canConfigureThresholds && arduinoConnected;
        btnUpdateThresholds.Enabled = canConfigureThresholds && arduinoConnected;
        UpdateGrowLightControlStatus();
        UpdateMuteBuzzerButton();
    }

    private async Task LoadSupabaseAsync()
    {
        if (AppSession.CurrentGreenhouseId is not int greenhouseId)
        {
            SetStatusNotice("Tài khoản chưa được gán nhà kính; không thể tải dữ liệu cảm biến.", false);
            return;
        }

        using BusyOperation busy = AppBusyIndicator.Begin("Đang tải dữ liệu cảm biến...");
        try
        {
            sensorData = await (ioTService?.LoadAsync(greenhouseId, lifetimeCancellation.Token)
                ?? Task.FromResult<IReadOnlyList<SensorData>>(Array.Empty<SensorData>()))
                .ConfigureAwait(true);
            ApplySensorData();
        }
        catch (Exception ex)
        {
            SetStatusNotice("Không tải được dữ liệu Supabase: " + ex.Message, false);
        }
    }

    private void ApplySensorData()
    {
        if (sensorData.Count == 0 || !sensorData.Any(sensor => sensor.DeviceId > 0))
        {
            boardAlarmActive = false;
            UpdateWarningDisplay(false);
            SetStatusNotice("Không có thiết bị trong nhà kính này.", false);
            ClearAllDeviceDisplays();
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
                        lblAirSubtitle.Text = FormatDeviceSubtitle("temperature", sensor);
                        if (!sensor.IsOn)
                            chartAir.ClearPrimary();
                        break;
                    case "humidity":
                        lblHumidValue.Text = sensor.IsOn && sensor.LatestValue is decimal humidity
                            ? $"{humidity:0.#} %"
                            : "-- %";
                        lblAirSubtitle.Text = FormatDeviceSubtitle("humidity", sensor);
                        if (!sensor.IsOn)
                            chartAir.ClearSecondary();
                        break;
                    case "light":
                        lblLightValue.Text = sensor.IsOn && sensor.LatestValue is decimal light
                            ? light >= 1 ? "Sáng · 1" : "Tối · 0"
                            : "--";
                        lblLightSubtitle.Text = FormatDeviceSubtitle("light", sensor);
                        tglLightSensor.Checked = sensor.IsOn;
                        break;
                }

                string deviceType = sensor.DeviceType?.Trim().ToLowerInvariant() ?? "";
                string deviceName = sensor.DeviceName?.Trim().ToLowerInvariant() ?? "";
                if (deviceType.Contains("may_bom") || deviceName.Contains("bơm"))
                {
                    tglPump.Checked = sensor.IsOn;
                    UpdatePumpIndicator(sensor.IsOn);
                    lblPumpName.Text = FormatDeviceName(sensor);
                }
                else if (deviceType.Contains("den_quang_hop"))
                {
                    tglLedGreen.Checked = sensor.IsOn;
                    lblLedGreenName.Text = FormatDeviceName(sensor);
                }
                else if (deviceType.Contains("den_bao") || deviceType.Contains("coi_bao_dong"))
                {
                    boardAlarmActive |= sensor.IsOn;
                    lblLedRedName.Text = FormatDeviceName(sensor);
                }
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
        if (!arduinoConnected)
            ApplyDisconnectedState();
    }

    private static string FormatDeviceName(SensorData sensor)
    {
        string? name = sensor.DeviceName?.Trim();
        string? location = sensor.DeviceLocation?.Trim();
        if (!string.IsNullOrWhiteSpace(name) && !string.IsNullOrWhiteSpace(location))
            return $"{name} · {location}";
        return name ?? location ?? "Thiết bị";
    }

    private string FormatDeviceSubtitle(string category, SensorData sensor)
    {
        SensorData? locationSensor = sensorData.FirstOrDefault(item =>
        {
            string name = item.DeviceName?.ToLowerInvariant() ?? "";
            return category switch
            {
                "soil" => name.Contains("độ ẩm đất"),
                "temperature" or "humidity" => name.Contains("nhiệt độ") || name.Contains("dht"),
                "light" => name.Contains("ánh sáng"),
                _ => false
            };
        });

        string? location = locationSensor?.DeviceLocation?.Trim() ??
            sensor.DeviceLocation?.Trim();

        return string.IsNullOrWhiteSpace(location) ? "Chưa có vị trí lắp đặt" : location;
    }

    private void ClearAllDeviceDisplays()
    {
        lblSoilSubtitle.Text = "Không có thiết bị";
        lblLightSubtitle.Text = "Không có thiết bị";
        lblAirSubtitle.Text = "Không có thiết bị";
        lblSoilValue.Text = "--%";
        lblLightValue.Text = "--";
        lblTempValue.Text = "-- °C";
        lblHumidValue.Text = "-- %";
        lblLedGreenStatus.Text = "Không có thiết bị";
        lblPumpStatus.Text = "Không có thiết bị";
    }

    private void ApplySoilSensor(SensorData sensor)
    {
        lblSoilValue.Text = sensor.IsOn && sensor.LatestValue is decimal value
            ? $"{value:0.#}%"
            : "--%";
        lblSoilSubtitle.Text = FormatDeviceSubtitle("soil", sensor);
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

            bool allowAutoAlert = !IoTService.IsInConnectAlertGracePeriod;
            if (reading.Soil is decimal soilReading && IsSensorEnabled("soil"))
                await StoreSensorReadingAsync("soil", soilReading, allowAutoAlert).ConfigureAwait(true);
            if (reading.Temperature is decimal temperatureReading && IsSensorEnabled("temperature"))
                await StoreSensorReadingAsync("temperature", temperatureReading, allowAutoAlert).ConfigureAwait(true);
            if (reading.Humidity is decimal humidityReading && IsSensorEnabled("humidity"))
                await StoreSensorReadingAsync("humidity", humidityReading, allowAutoAlert).ConfigureAwait(true);
            if (reading.Light is decimal lightReading && IsSensorEnabled("light"))
                await StoreSensorReadingAsync("light", lightReading, allowAutoAlert).ConfigureAwait(true);

            if (allowAutoAlert
                && (thresholdAlarm || boardAlarmActive)
                && AppSession.CurrentGreenhouseId is int alertGreenhouseId
                && DateTime.UtcNow - lastAlertNotifyUtc >= TimeSpan.FromMinutes(5))
            {
                lastAlertNotifyUtc = DateTime.UtcNow;
                AlertsView.NotifyAlertsChanged(alertGreenhouseId);
            }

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
            SetStatusNotice("Không ghi dữ liệu Supabase: " + ex.Message, false);
        }
    }

    private async Task StoreSensorReadingAsync(string category, decimal value, bool allowAutoAlert = true)
    {
        SensorData? sensor = FindSensorByCategory(category);
        if (sensor is null)
            throw new InvalidOperationException(
                $"Không tìm thấy cảm biến '{category}' trong nhà kính đang chọn.");

        if (!sensor.IsOn)
            return;

        if (ioTService is not null)
            await ioTService.StoreReadingAsync(sensor.SensorId, value, lifetimeCancellation.Token, allowAutoAlert).ConfigureAwait(false);
    }

    private void UpdateCachedSensorValue(string category, decimal value)
    {
        sensorData = sensorData
            .Select(sensor => GetSensorCategory(sensor) == category
                ? sensor with { LatestValue = value, LastUpdated = DateTime.Now }
                : sensor)
            .ToArray();
    }

    private void UpdateCachedSensorPowerState(HashSet<long> sensorIds, bool isOn)
    {
        sensorData = sensorData
            .Select(sensor => sensorIds.Contains(sensor.SensorId)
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
            SetStatusNotice("Không gửi được lệnh cảnh báo tới Arduino: " + ex.Message, false);
        }
    }

    private async void SendDeviceCommand(string device, bool isOn)
    {
        using BusyOperation busy = AppBusyIndicator.Begin("Đang cập nhật trạng thái thiết bị...");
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
            SetStatusNotice(ex.Message, false);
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
        SensorData[] devicesOfType = sensorData
            .Where(sensor =>
                sensor.DeviceId > 0 &&
                string.Equals(sensor.DeviceType, type, StringComparison.OrdinalIgnoreCase))
            .ToArray();
        SensorData? targetDevice = devicesOfType.FirstOrDefault(sensor =>
            (sensor.DeviceName?.IndexOf(nameFragment, StringComparison.OrdinalIgnoreCase) ?? -1) >= 0);
        if (targetDevice is null && device == "growLight" && devicesOfType.Length == 1)
            targetDevice = devicesOfType[0];

        if (targetDevice is null)
            throw new InvalidOperationException(
                $"Không tìm thấy thiết bị '{device}' trong danh sách thiết bị của nhà kính {greenhouseId}.");

        await ioTService.UpdateDeviceStatusAsync(
            greenhouseId,
            targetDevice.DeviceId,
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
        btnReconnectArduino.Click += async (_, _) => await ReconnectArduinoAsync().ConfigureAwait(true);
        btnCameraToggle.Click += async (_, _) => await ToggleCameraAsync().ConfigureAwait(true);
        cboAlertSensor.SelectedIndexChanged += (_, _) => UpdateThresholdEditor();
        btnUpdateThresholds.Click += async (_, _) => await SaveThresholdsAsync().ConfigureAwait(true);
        thresholdSuccessTimer.Tick += (_, _) =>
            SetThresholdStatus("Đang dùng ngưỡng đã lưu trên Supabase.", true);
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
        using BusyOperation busy = AppBusyIndicator.Begin("Đang cập nhật trạng thái cảm biến...");

        SensorData[] targetSensors = sensorData
            .Where(sensor => categories.Contains(GetSensorCategory(sensor) ?? string.Empty))
            .ToArray();
        bool previousState = targetSensors.Length > 0 && targetSensors.All(sensor => sensor.IsOn);
        long[] sensorIds = targetSensors.Select(sensor => sensor.SensorId).Distinct().ToArray();
        var targetSensorIds = new HashSet<long>(sensorIds);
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
                UpdateCachedSensorPowerState(targetSensorIds, false);
                foreach (string category in categories)
                    ClearSensorDisplay(category);
            }

            await ioTService.UpdateSensorPowerStatusAsync(
                greenhouseId,
                sensorIds,
                requestedState,
                lifetimeCancellation.Token).ConfigureAwait(true);

            UpdateCachedSensorPowerState(targetSensorIds, requestedState);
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
            SetStatusNotice("Đã cập nhật trạng thái cảm biến trên Supabase.", true);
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
            SetStatusNotice("Không cập nhật được trạng thái cảm biến: " + ex.Message, false);
        }
        finally
        {
            toggle.Enabled = canControlDevices && arduinoConnected;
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

        string unit = GetSensorUnit(option.Sensor);
        DialogResult confirmation = MessageBox.Show(
            this,
            $"Bạn có chắc muốn cập nhật ngưỡng cho {option}?\n\n" +
                $"Ngưỡng dưới: {minimum:0.##} {unit}\n" +
                $"Ngưỡng trên: {maximum:0.##} {unit}",
            "Xác nhận cập nhật ngưỡng",
            MessageBoxButtons.OKCancel,
            MessageBoxIcon.Question,
            MessageBoxDefaultButton.Button2);
        if (confirmation != DialogResult.OK)
            return;

        using BusyOperation busy = AppBusyIndicator.Begin("Đang cập nhật ngưỡng cảm biến...");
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
            ShowThresholdSuccessStatus();
            bool thresholdAlarm = IsAnySensorOutsideThreshold();
            UpdateWarningDisplay(thresholdAlarm || boardAlarmActive);
            SyncThresholdAlarmCommand(thresholdAlarm);
            if (thresholdAlarm)
                AlertsView.NotifyAlertsChanged(greenhouseId);
            SetStatusNotice("Đã cập nhật ngưỡng Supabase.", true);
            SyncPumpRuleCommand();
        }
        catch (Exception ex)
        {
            SetThresholdStatus("Không lưu được ngưỡng: " + ex.Message, false);
            SetStatusNotice("Không cập nhật được ngưỡng Supabase: " + ex.Message, false);
        }
        finally
        {
            btnUpdateThresholds.Enabled = canConfigureThresholds && arduinoConnected;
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
        btnUpdateThresholds.Enabled = canConfigureThresholds && arduinoConnected;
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
            arduinoConnected &&
            alarmActive &&
            !buzzerMuted &&
            ioTService?.IsConnected == true;
    }

    private async Task MuteBuzzerAsync()
    {
        using BusyOperation busy = AppBusyIndicator.Begin("Đang tắt còi cảnh báo...");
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
            SetStatusNotice("Không gửi được lệnh tắt còi: " + ex.Message, false);
            return;
        }

        buzzerMuted = true;
        UpdateWarningDisplay(true);

        if (AppSession.CurrentGreenhouseId is not int greenhouseId)
        {
            SetStatusNotice("Tài khoản chưa được gán nhà kính; không thể cập nhật trạng thái còi.", false);
            return;
        }

        try
        {
            await PersistDeviceStatusAsync("buzzer", greenhouseId, false).ConfigureAwait(true);
            SetStatusNotice("Đã cập nhật trạng thái còi trên Supabase.", true);
        }
        catch (Exception ex)
        {
            SetStatusNotice(
                "Đã gửi lệnh tắt còi tới Arduino nhưng không cập nhật được trạng thái trên Supabase: " + ex.Message,
                false);
        }
    }

    private void ShowThresholdSuccessStatus()
    {
        SetThresholdStatus("Cập nhật ngưỡng thành công.", true);
        thresholdSuccessTimer.Start();
    }

    private void SetThresholdStatus(string message, bool? success)
    {
        thresholdSuccessTimer.Stop();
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
        bool wasConnected = arduinoConnected;
        arduinoConnected = connected && ioTService?.IsConnected == true;
        if (!arduinoConnected)
        {
            IoTService.ClearConnectAlertGracePeriod();
            ApplyDisconnectedState();
        }
        else
        {
            if (!wasConnected)
            {
                IoTService.BeginConnectAlertGracePeriod();
                applyingDeviceState = true;
                try
                {
                    tglSoilSensor.Checked = true;
                    tglAirSensor.Checked = true;
                    tglLightSensor.Checked = true;
                }
                finally
                {
                    applyingDeviceState = false;
                }
                UpdateSensorStatus(tglSoilSensor, lblSoilStatus);
                UpdateSensorStatus(tglAirSensor, lblAirStatus);
                UpdateSensorStatus(tglLightSensor, lblLightStatus);
            }
            ApplyControlPermissions();
        }

        SetStatusNotice(
            message ?? (arduinoConnected
                ? "Đã kết nối Arduino · Dữ liệu đang được đồng bộ Supabase."
                : "Mất kết nối Arduino/Supabase."),
            arduinoConnected);
    }

    private void SetStatusNotice(string message, bool success)
    {
        lblNotice.Text = message;
        lblNotice.BackColor = success
            ? Color.FromArgb(231, 247, 236)
            : Color.FromArgb(255, 244, 214);
    }

    private void ApplyDisconnectedState()
    {
        applyingDeviceState = true;
        try
        {
            tglPump.Checked = false;
            tglLedGreen.Checked = false;
            tglSoilSensor.Checked = false;
            tglAirSensor.Checked = false;
            tglLightSensor.Checked = false;
            tglBuzzer.Checked = false;
            tglLedRed.Checked = false;
            lblPumpStatus.Text = "Máy bơm đang tắt";
            UpdatePumpIndicator(false);
        }
        finally
        {
            applyingDeviceState = false;
        }

        buzzerMuted = false;
        alarmActive = false;
        growLightSupported = false;
        UpdateWarningDisplay(false);
        lblSoilStatus.Text = "●  Đã tắt";
        lblAirStatus.Text = "●  Đã tắt";
        lblLightStatus.Text = "●  Đã tắt";
        lblSoilStatus.ForeColor = AppColors.TextMuted;
        lblAirStatus.ForeColor = AppColors.TextMuted;
        lblLightStatus.ForeColor = AppColors.TextMuted;
        lblLedGreenStatus.Text = "Chưa kết nối Arduino · Đèn đang tắt";
        lblLedRedStatus.Text = "Chưa kết nối Arduino · Cảnh báo đang tắt";
        lblLedRedStatus.ForeColor = AppColors.TextMuted;
        lblLedRedDot.ForeColor = AppColors.Border;
        ApplyControlPermissions();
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
