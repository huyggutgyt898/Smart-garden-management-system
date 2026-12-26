using OpenCvSharp;
using OpenCvSharp.Extensions;
using SmartFarm.Features.AI.Services;
using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Windows.Forms;



namespace SmartFarm.Features.AI.Views
{
    public partial class AiCameraView : UserControl
    {
        
        // Camera đang sử dụng
        private VideoCapture? _camera;

        // Timer cập nhật hình ảnh
        private System.Windows.Forms.Timer _timer;

        // Lưu ảnh chờ từ Designer
        private Image? _cameraPlaceholder;
        private Image? _capturedPlaceholder;

        // Khung hình mới nhất
        private Bitmap? _lastFrame;

        public AiCameraView()
        {
            InitializeComponent();

            // Lưu ảnh chờ đã import
            _cameraPlaceholder = pictureBox1.Image;
            _capturedPlaceholder = pictureBox2.Image;

            pictureBox1.SizeMode =
                PictureBoxSizeMode.Zoom;

            pictureBox2.SizeMode =
                PictureBoxSizeMode.Zoom;

            // Danh sách camera thử nghiệm
            comboBox1.Items.Clear();
            comboBox1.Items.Add("Camera 0 - Mặc định");
            comboBox1.Items.Add("Camera 1");
            comboBox1.Items.Add("Camera 2");
            comboBox1.SelectedIndex = 0;

            // Timer webcam
            _timer = new System.Windows.Forms.Timer();
            _timer.Interval = 100;
            _timer.Tick += CameraTimer_Tick;
            VisibleChanged += (_, _) =>
            {
                if (!Visible)
                    _timer.Stop();
                else if (_camera?.IsOpened() == true)
                    _timer.Start();
            };

            // Gắn sự kiện các Button
            button1.Click += button1_Click;
            button2.Click += button2_Click;
            button3.Click += button3_Click;
            button4.Click += button4_Click;

            button2.Enabled = false;
            button3.Enabled = false;
            button4.Enabled = false;

            richTextBox1.ReadOnly = true;
            richTextBox1.Text =
                "SmartFarm AI Camera sẵn sàng.";

            // Giải phóng camera khi đóng
            Disposed += AiCameraView_Disposed;
        }

        // =========================
        // 1. MỞ CAMERA
        // =========================
        private void button1_Click(
            object? sender, EventArgs e)
        {
            try
            {
                StopCamera();

                int index = comboBox1.SelectedIndex;
                if (index < 0) index = 0;

                _camera = new VideoCapture(
                    index,
                    VideoCaptureAPIs.DSHOW
                );

                if (!_camera.IsOpened())
                {
                    StopCamera();

                    MessageBox.Show(
                        "Không tìm thấy camera!",
                        "SmartFarm",
                        MessageBoxButtons.OK,
                        MessageBoxIcon.Warning
                    );

                    return;
                }

                _timer.Start();

                button1.Enabled = false;
                button2.Enabled = true;
                button4.Enabled = true;

                richTextBox1.Text =
                    "Camera đã kết nối thành công.\n" +
                    "Đưa cây trồng trước webcam " +
                    "và nhấn Chụp ảnh.";
            }
            catch (Exception ex)
            {
                StopCamera();

                MessageBox.Show(
                    "Lỗi mở camera:\n" +
                    ex.Message
                );
            }
        }

        // =========================
        // 2. HIỂN THỊ WEBCAM
        // =========================
        private void CameraTimer_Tick(
            object? sender, EventArgs e)
        {
            if (_camera == null ||
                !_camera.IsOpened())
                return;

            try
            {
                using var frame = new Mat();

                if (!_camera.Read(frame) ||
                    frame.Empty())
                    return;

                Bitmap bitmap =
                    BitmapConverter.ToBitmap(frame);

                // Lưu ảnh mới nhất
                _lastFrame?.Dispose();
                _lastFrame =
                    (Bitmap)bitmap.Clone();

                Image? oldImage =
                    pictureBox1.Image;

                pictureBox1.Image = bitmap;

                if (oldImage != _cameraPlaceholder)
                    oldImage?.Dispose();
            }
            catch (Exception ex)
            {
                StopCamera();
                richTextBox1.Text =
                    "Lỗi đọc camera:\n" +
                    ex.Message;
            }
        }

        // =========================
        // 3. CHỤP ẢNH
        // =========================
        private void button2_Click(
            object? sender, EventArgs e)
        {
            if (_lastFrame == null)
            {
                MessageBox.Show(
                    "Camera chưa có hình ảnh!");
                return;
            }

            Bitmap captured =
                (Bitmap)_lastFrame.Clone();

            Image? oldImage =
                pictureBox2.Image;

            pictureBox2.Image = captured;

            if (oldImage != _capturedPlaceholder)
                oldImage?.Dispose();

            button3.Enabled = true;

            richTextBox1.Text =
                "Chụp ảnh thành công!\n" +
                "Có thể phân tích bằng GROK AI.";
        }

        // =========================
        // 4. PHÂN TÍCH AI
        // =========================

        private async void button3_Click(
            object? sender, EventArgs e)
        {
            // Kiểm tra ảnh chụp
            if (pictureBox2.Image is not Image capturedImage ||
    ReferenceEquals(capturedImage, _capturedPlaceholder))
            {
                MessageBox.Show( 
                    "Vui lòng chụp ảnh trước khi phân tích!",
                    "SmartFarm",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Warning);

                return;
            }

            // Không cho nhấn nhiều lần
            button3.Enabled = false;
            using var busy = SmartFarm.Core.Common.AppBusyIndicator.Begin("Đang phân tích ảnh cây trồng...");

            richTextBox1.Text =
                "Đang gửi ảnh đến GROK AI...\n" +
                "Vui lòng chờ kết quả phân tích.";

            try
            {
                // Sao chép ảnh đã chụp
                using var bitmap =
                    new Bitmap(pictureBox2.Image);

                using var stream = new MemoryStream();

                bitmap.Save(stream, ImageFormat.Jpeg);

                byte[] imageBytes = stream.ToArray();

                // Gọi GeminiService
                var aiClient = new SmartFarmAIClient();

                string tempPath = Path.Combine(
                    Path.GetTempPath(),
                    $"SmartFarm_{Guid.NewGuid():N}.jpg");

                try
                {
                    await File.WriteAllBytesAsync(tempPath, imageBytes);

                    string result =
                        await aiClient.AnalyzeImageAsync(tempPath);

                    await AiHistoryService.LogImageAnalysisAsync(imageBytes, result);

                    richTextBox1.Text =
                        "KẾT QUẢ PHÂN TÍCH GROK AI\n\n" + result;
                }
                finally
                {
                    if (File.Exists(tempPath))
                        File.Delete(tempPath);
                }

                if (IsDisposed || Disposing)
                    return;

                // Hiển thị kết quả

            }
            catch (Exception ex)
            {
                if (IsDisposed || Disposing)
                    return;

                richTextBox1.Text =
                    "Không thể phân tích ảnh.\n\n" +
                    "Chi tiết: " + ex.Message;
            }
            finally
            {
                if (!IsDisposed && !Disposing)
                    button3.Enabled = true;
            }
        }


        // =========================
        // 5. TẮT CAMERA
        // =========================
        private void button4_Click(
    object? sender, EventArgs e)
        {
            StopCamera();


        }


        private void StopCamera()
        {
            _timer.Stop();

            if (_camera != null)
            {
                _camera.Release();
                _camera.Dispose();
                _camera = null;
            }

            Image? oldImage =
                pictureBox1.Image;

            pictureBox1.Image =
                _cameraPlaceholder;

            if (oldImage != _cameraPlaceholder)
                oldImage?.Dispose();

            _lastFrame?.Dispose();
            _lastFrame = null;

            button1.Enabled = true;
            button2.Enabled = false;
            button4.Enabled = false;

            // Giữ ảnh chụp nếu đã có
            button3.Enabled =
                pictureBox2.Image != null &&
                pictureBox2.Image !=
                _capturedPlaceholder;
        }

        private void AiCameraView_Disposed(
            object? sender, EventArgs e)
        {
            StopCamera();
            _timer.Dispose();

            if (pictureBox2.Image !=
                _capturedPlaceholder)
            {
                pictureBox2.Image?.Dispose();
                pictureBox2.Image = null;
            }
        }

        // =========================
        // GIỮ CÁC HÀM CŨ DESIGNER
        // =========================

        private void label1_Click(
            object sender, EventArgs e)
        {
        }

        private void label2_Click(
            object sender, EventArgs e)
        {
        }

        private void label3_Click(
            object sender, EventArgs e)
        {
        }

        private void AiCameraView_Load(
            object sender, EventArgs e)
        {
        }

        private void pictureBox1_Click(
            object sender, EventArgs e)
        {
        }
        private void comboBox1_SelectedIndexChanged(
    object sender, EventArgs e)
        {
            // Khi thay đổi lựa chọn camera
        }

        private void pictureBox2_Click(
            object sender, EventArgs e)
        {
            // Khi nhấn vào ảnh đã chụp
        }

        private void richTextBox1_TextChanged(
            object sender, EventArgs e)
        {
            // Khi nội dung kết quả AI thay đổi
        }
    }
}
