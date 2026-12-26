using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using Npgsql;
using SmartFarm.Core.Common;
using SmartFarm.Data;
using SmartFarm.Data.Repositories;
using SmartFarm.Features.Plants.Models;
using SmartFarm.Features.Plants.Services;
using SmartFarm.UI.Controls;
using SmartFarm.UI.Theme;

namespace SmartFarm.Features.Plants.Views;

public partial class PlantsView : UserControl
{
    private readonly PlantService plantService = new(new PlantRepository());
    private readonly CancellationTokenSource lifetime = new();
    private readonly AppDataGridView grid = new() { ToggleSelectionOnClick = true };
    private readonly SearchBox searchBox = new();
    private readonly AppButton addButton = new()
    {
        Text = "Thêm",
        Kind = ButtonKind.Primary
    };
    private readonly AppButton editButton = new()
    {
        Text = "Sửa",
        Kind = ButtonKind.Secondary,
        Enabled = false
    };
    private readonly AppButton deleteButton = new()
    {
        Text = "Xóa",
        Kind = ButtonKind.Danger,
        Enabled = false
    };
    private readonly AppButton importButton = new()
    {
        Text = "Nhập Excel",
        Kind = ButtonKind.Primary
    };
    private readonly AppButton exportButton = new()
    {
        Text = "Xuất Excel",
        Kind = ButtonKind.Secondary
    };
    private readonly AppButton refreshButton = new()
    {
        Text = "Tải lại",
        Kind = ButtonKind.Secondary
    };
    private readonly Label statusLabel = new()
    {
        AutoEllipsis = true,
        Dock = DockStyle.Fill,
        Font = AppFonts.Small,
        ForeColor = AppColors.TextMuted,
        TextAlign = System.Drawing.ContentAlignment.MiddleLeft
    };
    private readonly ProgressRingControl progressRing = new() { Visible = false };
    private static readonly CompareInfo PlantNameComparer = CultureInfo.GetCultureInfo("vi-VN").CompareInfo;
    private IReadOnlyList<Plant> allPlants = Array.Empty<Plant>();
    private BusyOperation? busyOperation;
    private bool operationRunning;
    private bool hasDescriptionColumn;

    public PlantsView()
    {
        FeaturePage.Demand(Permission.ManageCrops);
        InitializeComponent();

        ConfigureGrid();
        searchBox.Input.PlaceholderText = "Tìm theo tên cây...";
        searchBox.SearchTextChanged += (_, _) => ApplySearch();
        addButton.Click += async (_, _) => await AddPlantAsync();
        editButton.Click += async (_, _) => await EditSelectedPlantAsync();
        deleteButton.Click += async (_, _) => await DeleteSelectedPlantAsync();
        importButton.Click += async (_, _) => await ImportExcelAsync();
        exportButton.Click += async (_, _) => await ExportExcelAsync();
        refreshButton.Click += async (_, _) => await RefreshCatalogAsync();
        grid.SelectionChanged += (_, _) => UpdateActionButtons();

        AttachPage(BuildCatalogSection());

        Load += async (_, _) => await LoadInitialCatalogAsync();
        Disposed += (_, _) =>
        {
            lifetime.Cancel();
            lifetime.Dispose();
        };
    }

    private void AttachPage(Control content)
    {
        SuspendLayout();
        BackColor = AppColors.Background;
        Dock = DockStyle.Fill;

        var layout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 2,
            Padding = new Padding(24, 18, 24, 24),
            BackColor = AppColors.Background
        };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        var header = new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            ColumnCount = 2,
            RowCount = 1,
            Margin = new Padding(0, 0, 0, 18)
        };
        header.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        header.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 290));
        header.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        header.Controls.Add(
            FeaturePage.Header("Cây trồng", "Danh mục loại cây. Các lần trồng được quản lý trong Mùa vụ."),
            0,
            0);

        searchBox.Width = 270;
        searchBox.Height = 38;
        searchBox.Anchor = AnchorStyles.Top | AnchorStyles.Right;
        searchBox.Margin = Padding.Empty;
        header.Controls.Add(searchBox, 1, 0);

        content.Dock = DockStyle.Fill;
        layout.Controls.Add(header, 0, 0);
        layout.Controls.Add(content, 0, 1);
        Controls.Add(layout);
        ResumeLayout(true);
    }

    private void ConfigureGrid()
    {
        grid.AccessibleName = "Danh mục cây trồng";
        grid.AutoSizeRowsMode = DataGridViewAutoSizeRowsMode.AllCells;
        grid.Columns.Add(new DataGridViewTextBoxColumn
        {
            Name = "Id",
            DataPropertyName = nameof(Plant.Id),
            HeaderText = "Mã cây trồng",
            FillWeight = 16,
            MinimumWidth = 120
        });
        grid.Columns.Add(new DataGridViewTextBoxColumn
        {
            Name = "Name",
            DataPropertyName = nameof(Plant.Name),
            HeaderText = "Tên cây",
            FillWeight = 28,
            MinimumWidth = 160
        });
        grid.Columns.Add(new DataGridViewTextBoxColumn
        {
            Name = "Description",
            DataPropertyName = nameof(Plant.Description),
            HeaderText = "Mô tả",
            FillWeight = 56,
            MinimumWidth = 220,
            DefaultCellStyle = { WrapMode = DataGridViewTriState.True }
        });
    }

    private Control BuildCatalogSection()
    {
        var card = new CardPanel
        {
            Dock = DockStyle.Fill,
            Padding = new Padding(12),
            Margin = Padding.Empty
        };
        var layout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 2,
            BackColor = AppColors.Card,
            Margin = Padding.Empty
        };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 92));

        var gridHost = new Panel
        {
            Dock = DockStyle.Fill,
            Margin = Padding.Empty,
            BackColor = AppColors.Card
        };
        grid.Dock = DockStyle.Fill;
        grid.Margin = Padding.Empty;
        gridHost.Controls.Add(grid);
        layout.Controls.Add(gridHost, 0, 0);

        var footer = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 2,
            BackColor = AppColors.Card,
            Margin = Padding.Empty,
            Padding = new Padding(0, 8, 0, 0)
        };
        footer.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        footer.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 74));
        footer.RowStyles.Add(new RowStyle(SizeType.Absolute, 27));
        footer.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        footer.Controls.Add(statusLabel, 0, 0);

        var actions = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 6,
            RowCount = 1,
            Margin = Padding.Empty
        };
        for (int index = 0; index < 6; index++)
            actions.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F / 6));
        actions.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        AppButton[] buttons =
        {
            addButton, editButton, deleteButton, importButton, exportButton, refreshButton
        };
        for (int index = 0; index < buttons.Length; index++)
        {
            buttons[index].Dock = DockStyle.Fill;
            buttons[index].Margin = new Padding(0, 2, index == buttons.Length - 1 ? 0 : 6, 2);
            actions.Controls.Add(buttons[index], index, 0);
        }
        footer.Controls.Add(actions, 0, 1);

        progressRing.Dock = DockStyle.Fill;
        progressRing.Margin = new Padding(2, 0, 0, 0);
        footer.Controls.Add(progressRing, 1, 0);
        footer.SetRowSpan(progressRing, 2);
        layout.Controls.Add(footer, 0, 1);

        card.Controls.Add(layout);
        return card;
    }

    private async Task<bool> LoadCatalogAsync(
        bool updateStatus = true,
        string reloadFailurePrefix = "Không tải lại được danh sách: ")
    {
        try
        {
            PlantCatalog catalog = await plantService.GetCatalogAsync(lifetime.Token);
            if (IsDisposed) return false;

            allPlants = catalog.Plants;
            ApplySearch();
            hasDescriptionColumn = catalog.HasDescriptionColumn;
            if (updateStatus)
            {
                statusLabel.Text = catalog.HasDescriptionColumn
                    ? $"Đã tải {catalog.Plants.Count} loại cây."
                    : $"Đã tải {catalog.Plants.Count} loại cây. CSDL chưa có cột mô tả.";
            }
            return true;
        }
        catch (OperationCanceledException) when (lifetime.IsCancellationRequested)
        {
            return false;
        }
        catch (Exception exception) when (IsDatabaseFailure(exception))
        {
            if (!IsDisposed)
            {
                statusLabel.Text = (updateStatus
                    ? "Không tải được danh mục cây trồng: "
                    : reloadFailurePrefix) + exception.Message;
            }
            return false;
        }
    }

    private async Task LoadInitialCatalogAsync()
    {
        BeginOperation("Đang tải danh mục cây trồng...", showProgress: false);
        try
        {
            await LoadCatalogAsync();
        }
        finally
        {
            EndOperation();
        }
    }

    private void ApplySearch()
    {
        string keyword = searchBox.SearchText.Trim();
        List<Plant> visiblePlants = string.IsNullOrEmpty(keyword)
            ? allPlants.ToList()
            : allPlants
                .Where(plant => PlantNameComparer.IndexOf(
                    plant.Name,
                    keyword,
                    CompareOptions.IgnoreCase | CompareOptions.IgnoreNonSpace) >= 0)
                .ToList();

        grid.DataSource = visiblePlants;
        grid.ClearSelection();
        grid.CurrentCell = null;
        UpdateActionButtons();
        if (!operationRunning)
        {
            statusLabel.Text = visiblePlants.Count == 0 && keyword.Length > 0
                ? "Không tìm thấy cây trồng khớp tên."
                : $"Đang hiển thị {visiblePlants.Count} / {allPlants.Count} loại cây.";
        }
    }

    private Plant? GetSelectedPlant() =>
        grid.SelectedRows.Count == 1 ? grid.SelectedRows[0].DataBoundItem as Plant : null;

    private void UpdateActionButtons()
    {
        bool canManage = !operationRunning && AuthorizationService.HasPermission(Permission.ManageCrops);
        Plant? selected = GetSelectedPlant();
        addButton.Enabled = canManage && selected is null;
        editButton.Enabled = canManage && selected is not null;
        deleteButton.Enabled = canManage && selected is not null;
        importButton.Enabled = canManage;
        exportButton.Enabled = canManage;
        refreshButton.Enabled = !operationRunning;
        searchBox.Enabled = !operationRunning;
    }

    private async Task RefreshCatalogAsync()
    {
        if (operationRunning) return;

        BeginOperation("Đang tải lại danh mục cây trồng...", showProgress: false);
        try
        {
            await LoadCatalogAsync();
        }
        finally
        {
            EndOperation();
        }
    }

    private async Task AddPlantAsync()
    {
        if (operationRunning) return;

        using var dialog = new PlantDialog();
        if (dialog.ShowDialog(FindForm()) != DialogResult.OK) return;

        await RunCatalogMutationAsync(
            "thêm cây trồng",
            () => plantService.CreateAsync(dialog.PlantName, dialog.PlantDescription, lifetime.Token),
            "Đã thêm cây trồng.");
    }

    private async Task EditSelectedPlantAsync()
    {
        if (operationRunning || GetSelectedPlant() is not Plant selected) return;

        using var dialog = new PlantDialog(selected);
        if (dialog.ShowDialog(FindForm()) != DialogResult.OK) return;

        await RunCatalogMutationAsync(
            "cập nhật cây trồng",
            async () => await plantService.UpdateAsync(
                selected.Id, dialog.PlantName, dialog.PlantDescription, lifetime.Token),
            "Đã cập nhật cây trồng.");
    }

    private async Task DeleteSelectedPlantAsync()
    {
        if (operationRunning || GetSelectedPlant() is not Plant selected) return;

        DialogResult confirmation = MessageBox.Show(
            this,
            $"Bạn có chắc muốn xóa cây trồng “{selected.Name}”?",
            "Xác nhận xóa",
            MessageBoxButtons.YesNo,
            MessageBoxIcon.Warning);
        if (confirmation != DialogResult.Yes) return;

        await RunCatalogMutationAsync(
            "xóa cây trồng",
            () => plantService.DeleteAsync(selected.Id, lifetime.Token),
            "Đã xóa cây trồng.");
    }

    private async Task RunCatalogMutationAsync(
        string action,
        Func<Task> mutation,
        string successMessage)
    {
        if (operationRunning) return;

        BeginOperation($"Đang {action}...", showProgress: false);
        try
        {
            await mutation();
            if (IsDisposed) return;

            bool catalogReloaded = await LoadCatalogAsync(
                updateStatus: false,
                reloadFailurePrefix: "Không tải lại được danh sách: ");
            if (IsDisposed) return;
            statusLabel.Text = catalogReloaded
                ? successMessage
                : successMessage + " " + statusLabel.Text;
        }
        catch (OperationCanceledException) when (lifetime.IsCancellationRequested)
        {
        }
        catch (Exception exception) when (IsOperationFailure(exception))
        {
            ShowError($"Không thể {action}: {exception.Message}");
        }
        finally
        {
            EndOperation();
        }
    }

    private async Task ImportExcelAsync()
    {
        if (operationRunning) return;

        using var dialog = new OpenFileDialog
        {
            Filter = "Excel Workbook (*.xlsx)|*.xlsx",
            Title = "Chọn tệp Excel để nhập loại cây",
            CheckFileExists = true,
            Multiselect = false
        };
        if (dialog.ShowDialog(this) != DialogResult.OK) return;

        BeginOperation("Đang chuẩn bị nhập Excel...", showProgress: true);
        try
        {
            PlantImportSummary result = await plantService.ImportAsync(
                dialog.FileName, CreateProgress(), lifetime.Token);

            bool catalogReloaded = await LoadCatalogAsync(
                updateStatus: false,
                reloadFailurePrefix: "Đã nhập nhưng không tải lại được danh sách: ");
            if (IsDisposed) return;

            string summary = $"Đã nhập {result.AddedRows}; bỏ qua {result.DuplicateRows} trùng, " +
                             $"{result.InvalidRows} dòng thiếu tên.";
            if (!catalogReloaded)
                summary += " " + statusLabel.Text;
            else if (!hasDescriptionColumn)
                summary += " CSDL chưa có cột mô tả.";
            statusLabel.Text = summary;
            MessageBox.Show(this, statusLabel.Text, "Nhập Excel hoàn tất",
                MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
        catch (OperationCanceledException) when (lifetime.IsCancellationRequested)
        {
        }
        catch (Exception exception) when (IsOperationFailure(exception))
        {
            ShowOperationError("nhập", exception);
        }
        finally
        {
            EndOperation();
        }
    }

    private async Task ExportExcelAsync()
    {
        if (operationRunning) return;

        using var dialog = new SaveFileDialog
        {
            Filter = "Excel Workbook (*.xlsx)|*.xlsx",
            DefaultExt = "xlsx",
            AddExtension = true,
            OverwritePrompt = true,
            FileName = "DanhMucCayTrong_" + DateTime.Now.ToString("yyyyMMdd_HHmmss") + ".xlsx",
            Title = "Xuất danh mục cây trồng"
        };
        if (dialog.ShowDialog(this) != DialogResult.OK) return;

        BeginOperation("Đang xuất danh mục cây trồng...", showProgress: true);
        try
        {
            await plantService.ExportAsync(dialog.FileName, CreateProgress(), lifetime.Token);
            if (IsDisposed) return;

            statusLabel.Text = "Đã xuất tệp Excel.";
            MessageBox.Show(this, "Đã xuất danh mục cây trồng ra Excel.", "Xuất Excel hoàn tất",
                MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
        catch (OperationCanceledException) when (lifetime.IsCancellationRequested)
        {
        }
        catch (Exception exception) when (IsOperationFailure(exception))
        {
            ShowOperationError("xuất", exception);
        }
        finally
        {
            EndOperation();
        }
    }

    private IProgress<PlantOperationProgress> CreateProgress() =>
        new Progress<PlantOperationProgress>(progress =>
        {
            if (IsDisposed) return;

            statusLabel.Text = progress.Message;
            busyOperation?.Report(progress.Message);
            progressRing.Value = progress.Total <= 0
                ? 0
                : Math.Max(0, Math.Min(100, (int)((long)progress.Current * 100 / progress.Total)));
        });

    private void BeginOperation(string message, bool showProgress)
    {
        busyOperation?.Dispose();
        busyOperation = AppBusyIndicator.Begin(message);
        operationRunning = true;
        progressRing.Value = 0;
        progressRing.Visible = showProgress;
        statusLabel.Text = message;
        UpdateActionButtons();
    }

    private void EndOperation()
    {
        operationRunning = false;
        BusyOperation? operation = busyOperation;
        busyOperation = null;
        operation?.Dispose();
        if (IsDisposed) return;

        progressRing.Visible = false;
        UpdateActionButtons();
    }

    private void ShowOperationError(string action, Exception exception)
    {
        ShowError($"Không thể {action} Excel: {exception.Message}");
    }

    private void ShowError(string message)
    {
        if (IsDisposed) return;
        statusLabel.Text = message;
        MessageBox.Show(this, message, "Lỗi", MessageBoxButtons.OK, MessageBoxIcon.Error);
    }

    private static bool IsDatabaseFailure(Exception exception) =>
        exception is DatabaseConfigurationException or NpgsqlException or InvalidOperationException;

    private static bool IsOperationFailure(Exception exception) =>
        exception is IOException or InvalidDataException or ArgumentException or InvalidOperationException
            or UnauthorizedAccessException or DatabaseConfigurationException or NpgsqlException
            or System.Xml.XmlException;

    private sealed class ProgressRingControl : Control
    {
        private int value;

        public int Value
        {
            get => value;
            set
            {
                int next = Math.Max(0, Math.Min(100, value));
                if (this.value == next) return;
                this.value = next;
                AccessibleDescription = $"Tiến độ {next}%";
                Invalidate();
            }
        }

        public ProgressRingControl()
        {
            AccessibleName = "Tiến độ xử lý tệp Excel";
            AccessibleRole = AccessibleRole.ProgressBar;
            BackColor = AppColors.Card;
            Font = AppFonts.Small;
            ForeColor = AppColors.TextMuted;
            SetStyle(
                ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer,
                true);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;

            int diameter = Math.Min(38, Math.Max(0, ClientSize.Width - 10));
            if (diameter <= 0) return;
            int left = (ClientSize.Width - diameter) / 2;
            var ringBounds = new Rectangle(left, 3, diameter, diameter);
            using var trackPen = new Pen(AppColors.Border, 4);
            using var progressPen = new Pen(AppColors.Primary, 4)
            {
                StartCap = LineCap.Round,
                EndCap = LineCap.Round
            };
            e.Graphics.DrawArc(trackPen, ringBounds, -90, 359);
            if (value >= 100)
                e.Graphics.DrawEllipse(progressPen, ringBounds);
            else if (value > 0)
                e.Graphics.DrawArc(progressPen, ringBounds, -90, value * 3.6F);

            var textBounds = new Rectangle(0, ringBounds.Bottom + 3, ClientSize.Width, 20);
            TextRenderer.DrawText(
                e.Graphics,
                $"{value}/100",
                Font,
                textBounds,
                ForeColor,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine);
        }
    }

}
