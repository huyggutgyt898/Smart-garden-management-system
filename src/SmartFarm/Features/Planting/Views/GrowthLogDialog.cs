using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using SmartFarm.Features.Planting.Models;
using SmartFarm.UI.Controls;
using SmartFarm.UI.Theme;

namespace SmartFarm.Features.Planting.Views;

public sealed class GrowthLogDialog : Form
{
    private const int MaxImageDimension = 1280;
    private const string DataUriPrefix = "data:image/";

    private readonly ComboBox cboSeason = new();
    private readonly Label lblSeasonHint = new();
    private readonly DateTimePicker dtpDate = new();
    private readonly TextBox txtContent = new();
    private readonly AppTextBox txtImageInfo = new();
    private readonly PictureBox picPreview = new();
    private readonly Label lblError = new();
    private readonly AppButton btnBrowse = new();
    private readonly AppButton btnClearImage = new();
    private readonly AppButton btnSave = new();
    private readonly AppButton btnCancel = new();

    private string? storedImageValue;

    public long SelectedSeasonId { get; private set; }
    public DateTime RecordDate { get; private set; }
    public string ContentText { get; private set; } = string.Empty;
    public string? ImagePath => storedImageValue;

    public GrowthLogDialog(
        IReadOnlyList<GrowthLogSeasonOption> seasons,
        GrowthLogRecord? existing = null,
        GrowthLogSeasonOption? defaultSeason = null)
    {
        bool isEdit = existing is not null;
        Text = isEdit ? $"Sửa nhật ký sinh trưởng #{existing!.MaNhatKy}" : "Thêm nhật ký sinh trưởng";
        Icon = UiAssets.CreateAppIcon();
        BackColor = Color.White;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        ShowInTaskbar = false;
        StartPosition = FormStartPosition.CenterParent;
        AutoScaleMode = AutoScaleMode.Dpi;
        AutoScaleDimensions = new SizeF(96F, 96F);
        ClientSize = new Size(600, 640);
        MinimumSize = new Size(560, 560);

        SuspendLayout();

        var root = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 11,
            Padding = new Padding(24, 18, 24, 18),
            BackColor = Color.White
        };
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize)); // 0: Title
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize)); // 1: Season label
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize)); // 2: Season combo
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize)); // 3: Season hint
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize)); // 4: Date label + picker
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize)); // 5: Content label
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 44)); // 6: Content box
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize)); // 7: Image label + picker row
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 56)); // 8: Preview box
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize)); // 9: Error
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 50)); // 10: Buttons

        root.Controls.Add(new Label
        {
            Text = isEdit ? "Cập nhật nhật ký sinh trưởng" : "Ghi nhận nhật ký sinh trưởng mới",
            Font = AppFonts.CardTitle,
            ForeColor = AppColors.TextPrimary,
            AutoSize = true,
            Margin = new Padding(0, 0, 0, 12)
        }, 0, 0);

        root.Controls.Add(FieldLabel("Mùa vụ * (mặc định mùa vụ hiện tại)"), 0, 1);

        cboSeason.Dock = DockStyle.Fill;
        cboSeason.DropDownStyle = ComboBoxStyle.DropDownList;
        cboSeason.Font = AppFonts.Body;
        cboSeason.Margin = new Padding(0, 2, 0, 4);
        foreach (GrowthLogSeasonOption season in seasons)
            cboSeason.Items.Add(season);
        root.Controls.Add(cboSeason, 0, 2);

        lblSeasonHint.AutoSize = true;
        lblSeasonHint.Font = AppFonts.Small;
        lblSeasonHint.ForeColor = AppColors.TextMuted;
        lblSeasonHint.Margin = new Padding(0, 0, 0, 10);
        root.Controls.Add(lblSeasonHint, 0, 3);

        var datePanel = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            AutoSize = true,
            ColumnCount = 2,
            RowCount = 1,
            BackColor = Color.White,
            Margin = new Padding(0, 0, 0, 10)
        };
        datePanel.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        datePanel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        datePanel.Controls.Add(new Label
        {
            Text = "Ngày ghi *",
            AutoSize = true,
            Font = AppFonts.Small,
            ForeColor = AppColors.TextSecondary,
            Anchor = AnchorStyles.Left,
            Margin = new Padding(0, 0, 14, 0)
        }, 0, 0);
        dtpDate.Width = 220;
        dtpDate.Format = DateTimePickerFormat.Custom;
        dtpDate.CustomFormat = "dd/MM/yyyy";
        dtpDate.Font = AppFonts.Body;
        dtpDate.Anchor = AnchorStyles.Left;
        datePanel.Controls.Add(dtpDate, 1, 0);
        root.Controls.Add(datePanel, 0, 4);

        root.Controls.Add(FieldLabel("Nội dung *"), 0, 5);

        txtContent.Dock = DockStyle.Fill;
        txtContent.Multiline = true;
        txtContent.ScrollBars = ScrollBars.Vertical;
        txtContent.Font = AppFonts.Body;
        txtContent.BorderStyle = BorderStyle.FixedSingle;
        txtContent.Margin = new Padding(0, 2, 0, 10);
        root.Controls.Add(txtContent, 0, 6);

        var imageSection = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            AutoSize = true,
            ColumnCount = 1,
            RowCount = 2,
            BackColor = Color.White,
            Margin = new Padding(0, 0, 0, 8)
        };
        imageSection.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        imageSection.Controls.Add(FieldLabel("Ảnh sinh trưởng (lưu trực tiếp trong Supabase, tùy chọn)"), 0, 0);

        var imageRow = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            AutoSize = true,
            ColumnCount = 3,
            RowCount = 1,
            BackColor = Color.White,
            Margin = new Padding(0, 2, 0, 0)
        };
        imageRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        imageRow.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        imageRow.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));

        txtImageInfo.Dock = DockStyle.Fill;
        txtImageInfo.ReadOnly = true;
        txtImageInfo.PlaceholderText = "Chưa chọn ảnh...";
        txtImageInfo.Margin = new Padding(0, 2, 8, 0);
        imageRow.Controls.Add(txtImageInfo, 0, 0);

        btnBrowse.Text = "Chọn ảnh...";
        btnBrowse.Kind = ButtonKind.Secondary;
        btnBrowse.Size = new Size(106, 34);
        btnBrowse.Margin = new Padding(0, 0, 8, 0);
        btnBrowse.Click += OnBrowseClick;
        imageRow.Controls.Add(btnBrowse, 1, 0);

        btnClearImage.Text = "Xóa ảnh";
        btnClearImage.Kind = ButtonKind.Secondary;
        btnClearImage.Size = new Size(88, 34);
        btnClearImage.Margin = Padding.Empty;
        btnClearImage.Click += (_, _) =>
        {
            storedImageValue = null;
            txtImageInfo.Text = string.Empty;
            UpdatePreview();
        };
        imageRow.Controls.Add(btnClearImage, 2, 0);
        imageSection.Controls.Add(imageRow, 0, 1);
        root.Controls.Add(imageSection, 0, 7);

        picPreview.Dock = DockStyle.Fill;
        picPreview.SizeMode = PictureBoxSizeMode.Zoom;
        picPreview.BackColor = AppColors.Background;
        picPreview.BorderStyle = BorderStyle.FixedSingle;
        picPreview.Margin = new Padding(0, 0, 0, 8);
        root.Controls.Add(picPreview, 0, 8);

        lblError.AutoSize = true;
        lblError.Font = AppFonts.Small;
        lblError.ForeColor = AppColors.Error;
        lblError.Margin = new Padding(0, 0, 0, 6);
        root.Controls.Add(lblError, 0, 9);

        var buttonBar = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.RightToLeft,
            WrapContents = false,
            BackColor = Color.White,
            Margin = Padding.Empty,
            Padding = new Padding(0, 6, 0, 0)
        };

        btnSave.Text = isEdit ? "Lưu thay đổi" : "Lưu nhật ký";
        btnSave.Kind = ButtonKind.Primary;
        btnSave.Size = new Size(132, 38);
        btnSave.Margin = new Padding(8, 0, 0, 0);
        btnSave.Click += OnSaveClick;

        btnCancel.Text = "Hủy";
        btnCancel.Kind = ButtonKind.Secondary;
        btnCancel.Size = new Size(100, 38);
        btnCancel.Margin = Padding.Empty;
        btnCancel.Click += (_, _) =>
        {
            DialogResult = DialogResult.Cancel;
            Close();
        };

        buttonBar.Controls.Add(btnSave);
        buttonBar.Controls.Add(btnCancel);
        root.Controls.Add(buttonBar, 0, 10);

        Controls.Add(root);
        CancelButton = btnCancel;
        FormClosed += (_, _) => DisposePreviewImage();

        GrowthLogSeasonOption? initialSeason = null;
        if (existing is not null)
        {
            initialSeason = SelectSeason(existing.MaMuaVu);
            ApplySeasonConstraints(initialSeason, existing.NgayGhi.Date);
            txtContent.Text = existing.NoiDung;
            storedImageValue = existing.DuongDanAnh;
            txtImageInfo.Text = DescribeImageValue(storedImageValue);
        }
        else
        {
            GrowthLogSeasonOption? target = defaultSeason ?? seasons.FirstOrDefault(s => s.IsActive) ?? seasons.FirstOrDefault();
            initialSeason = target is not null ? SelectSeason(target.MaMuaVu) : null;
            ApplySeasonConstraints(initialSeason, DateTime.Today);
        }

        // Mùa vụ luôn readonly để đảm bảo ghi nhận đúng mùa vụ hiện tại / mùa vụ gốc của bản ghi.
        cboSeason.Enabled = false;

        UpdatePreview();
        ResumeLayout(true);
    }

    private static Label FieldLabel(string text) => new()
    {
        Text = text,
        AutoSize = true,
        Font = AppFonts.Small,
        ForeColor = AppColors.TextSecondary,
        Margin = new Padding(0, 0, 0, 3)
    };

    private GrowthLogSeasonOption? SelectSeason(long seasonId)
    {
        for (int i = 0; i < cboSeason.Items.Count; i++)
        {
            if (cboSeason.Items[i] is GrowthLogSeasonOption option && option.MaMuaVu == seasonId)
            {
                cboSeason.SelectedIndex = i;
                return option;
            }
        }
        if (cboSeason.Items.Count > 0)
        {
            cboSeason.SelectedIndex = 0;
            return cboSeason.Items[0] as GrowthLogSeasonOption;
        }
        return null;
    }

    private void ApplySeasonConstraints(GrowthLogSeasonOption? season, DateTime desiredDate)
    {
        if (season is null)
        {
            lblSeasonHint.Text = "Chưa có mùa vụ khả dụng.";
            dtpDate.MaxDate = DateTime.Today;
            dtpDate.Value = desiredDate.Date > DateTime.Today ? DateTime.Today : desiredDate.Date;
            return;
        }

        DateTime minDate = season.NgayBatDau.Date;
        DateTime maxDate = DateTime.Today;
        string statusText = season.IsActive ? "Đang diễn ra" : season.TrangThai;
        lblSeasonHint.Text = $"Ngày bắt đầu mùa vụ: {minDate:dd/MM/yyyy}"
            + (string.IsNullOrWhiteSpace(statusText) ? string.Empty : $" · Trạng thái: {statusText}")
            + $" · Cho phép: {minDate:dd/MM/yyyy} – {maxDate:dd/MM/yyyy}";

        if (minDate > maxDate)
        {
            dtpDate.Enabled = false;
            btnSave.Enabled = false;
            lblError.Text = $"Mùa vụ chưa bắt đầu ({minDate:dd/MM/yyyy}). Chưa thể ghi nhật ký.";
            return;
        }

        dtpDate.Enabled = true;
        btnSave.Enabled = true;
        // Đặt về khoảng rộng trước khi gán Min/Max để tránh lỗi ArgumentOutOfRangeException khi thay đổi.
        dtpDate.MinDate = DateTimePicker.MinimumDateTime;
        dtpDate.MaxDate = DateTimePicker.MaximumDateTime;
        dtpDate.MinDate = minDate;
        dtpDate.MaxDate = maxDate;

        DateTime clamped = desiredDate.Date;
        if (clamped < minDate) clamped = minDate;
        if (clamped > maxDate) clamped = maxDate;
        dtpDate.Value = clamped;
    }

    private void OnBrowseClick(object? sender, EventArgs e)
    {
        lblError.Text = string.Empty;
        using var dialog = new OpenFileDialog
        {
            Title = "Chọn ảnh nhật ký sinh trưởng",
            Filter = "Tệp hình ảnh|*.jpg;*.jpeg;*.png;*.bmp;*.webp|Tất cả tệp|*.*"
        };
        if (dialog.ShowDialog(this) != DialogResult.OK) return;

        try
        {
            storedImageValue = EncodeImageAsDataUri(dialog.FileName);
            txtImageInfo.Text = $"Đã chọn: {Path.GetFileName(dialog.FileName)} (sẽ lưu vào Supabase)";
            UpdatePreview();
        }
        catch (Exception ex)
        {
            lblError.Text = "Không đọc được tệp ảnh: " + ex.Message;
        }
    }

    private static string EncodeImageAsDataUri(string filePath)
    {
        using var stream = new FileStream(filePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
        using var original = Image.FromStream(stream);

        int width = original.Width;
        int height = original.Height;
        if (width > MaxImageDimension || height > MaxImageDimension)
        {
            double scale = Math.Min((double)MaxImageDimension / width, (double)MaxImageDimension / height);
            width = Math.Max(1, (int)Math.Round(width * scale));
            height = Math.Max(1, (int)Math.Round(height * scale));
        }

        using var resized = new Bitmap(width, height);
        using (Graphics graphics = Graphics.FromImage(resized))
        {
            graphics.InterpolationMode = InterpolationMode.HighQualityBicubic;
            graphics.SmoothingMode = SmoothingMode.HighQuality;
            graphics.PixelOffsetMode = PixelOffsetMode.HighQuality;
            graphics.DrawImage(original, 0, 0, width, height);
        }

        ImageCodecInfo? jpegEncoder = ImageCodecInfo.GetImageEncoders()
            .FirstOrDefault(c => c.FormatID == ImageFormat.Jpeg.Guid);
        using var ms = new MemoryStream();
        if (jpegEncoder is not null)
        {
            using var encoderParams = new EncoderParameters(1);
            encoderParams.Param[0] = new EncoderParameter(Encoder.Quality, 80L);
            resized.Save(ms, jpegEncoder, encoderParams);
        }
        else
        {
            resized.Save(ms, ImageFormat.Jpeg);
        }

        return "data:image/jpeg;base64," + Convert.ToBase64String(ms.ToArray());
    }

    private static string DescribeImageValue(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return string.Empty;
        if (value.StartsWith(DataUriPrefix, StringComparison.OrdinalIgnoreCase))
            return "Ảnh đã lưu trong Supabase";
        return value;
    }

    private void UpdatePreview()
    {
        DisposePreviewImage();
        if (string.IsNullOrWhiteSpace(storedImageValue)) return;

        try
        {
            if (storedImageValue.StartsWith(DataUriPrefix, StringComparison.OrdinalIgnoreCase))
            {
                int commaIndex = storedImageValue.IndexOf(',');
                if (commaIndex < 0) return;
                byte[] bytes = Convert.FromBase64String(storedImageValue[(commaIndex + 1)..]);
                using var ms = new MemoryStream(bytes);
                using var temp = Image.FromStream(ms);
                picPreview.Image = new Bitmap(temp);
            }
            else if (File.Exists(storedImageValue))
            {
                using var stream = new FileStream(storedImageValue, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
                using var temp = Image.FromStream(stream);
                picPreview.Image = new Bitmap(temp);
            }
        }
        catch
        {
            // Keep preview empty if stored value is not a readable image.
        }
    }

    private void DisposePreviewImage()
    {
        Image? old = picPreview.Image;
        picPreview.Image = null;
        old?.Dispose();
    }

    private void OnSaveClick(object? sender, EventArgs e)
    {
        lblError.Text = string.Empty;

        if (cboSeason.SelectedItem is not GrowthLogSeasonOption season)
        {
            lblError.Text = "Không xác định được mùa vụ.";
            return;
        }

        DateTime recordDate = dtpDate.Value.Date;
        if (recordDate < season.NgayBatDau.Date)
        {
            lblError.Text = $"Ngày ghi phải từ ngày bắt đầu mùa vụ ({season.NgayBatDau:dd/MM/yyyy}) trở đi.";
            dtpDate.Focus();
            return;
        }
        if (recordDate > DateTime.Today)
        {
            lblError.Text = $"Ngày ghi không được vượt quá hôm nay ({DateTime.Today:dd/MM/yyyy}).";
            dtpDate.Focus();
            return;
        }

        string content = txtContent.Text.Trim();
        if (string.IsNullOrWhiteSpace(content))
        {
            lblError.Text = "Vui lòng nhập nội dung nhật ký sinh trưởng.";
            txtContent.Focus();
            return;
        }

        SelectedSeasonId = season.MaMuaVu;
        RecordDate = recordDate;
        ContentText = content;
        DialogResult = DialogResult.OK;
        Close();
    }
}
