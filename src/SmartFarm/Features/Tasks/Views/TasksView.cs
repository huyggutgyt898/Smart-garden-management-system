using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;
using SmartFarm.Core.Common;
using SmartFarm.Data.Repositories;
using SmartFarm.Features.Tasks.Models;
using SmartFarm.UI.Controls;
using SmartFarm.UI.Theme;

namespace SmartFarm.Features.Tasks.Views;

public partial class TasksView : UserControl
{
    private readonly TaskRepository _repo = new();
    private List<FarmTask> _tasks = new();

    private AppDataGridView dgvTasks = null!;
    private AppButton btnAddTask = null!;
    private AppButton btnEditTask = null!;
    private AppButton btnDeleteTask = null!;
    private AppButton btnReloadTasks = null!;
    private AppButton btnProposeTask = null!;
    private AppButton btnStartTask = null!;
    private AppButton btnReportResult = null!;
    private AppButton btnReportIncident = null!;
    private AppButton btnApprove = null!;
    private AppButton btnReject = null!;
    private ComboBox approvalStatusFilter = null!;
    private ComboBox reportTypeFilter = null!;
    private bool _isRefreshing;

    public TasksView()
    {
        FeaturePage.Demand(Permission.ViewTasks);
        InitializeComponent();

        var sections = new List<FeatureTab>
        {
            new(AppSession.IsTechnician ? "Việc của tôi" : "Danh sách công việc", BuildTasksTab())
        };

        FeaturePage.Attach(this, "Công việc", "Theo dõi thực hiện, báo cáo kết quả và phê duyệt theo quyền.", sections.ToArray());
        UpdateButtonStates();
        Load += async (_, _) => await RefreshAllAsync();
    }

    private Control BuildTasksTab()
    {
        var card = new CardPanel { Dock = DockStyle.Fill, Padding = new Padding(16) };
        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 4, BackColor = AppColors.Card };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 48));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 56));

        var banner = new Label
        {
            Text = AppSession.IsAdmin
                ? "Quản trị viên: Quản lý danh sách công việc (Thêm, Sửa, Xóa) và theo dõi đề xuất từ kỹ thuật viên."
                : "Kỹ thuật viên: Theo dõi công việc được giao, công việc đề xuất với Admin và cập nhật tiến độ.",
            AutoSize = true,
            Dock = DockStyle.Fill,
            Font = AppFonts.Body,
            ForeColor = AppColors.TextSecondary,
            BackColor = AppColors.Highlight,
            Padding = new Padding(12),
            Margin = new Padding(0, 0, 0, 12)
        };
        layout.Controls.Add(banner, 0, 0);

        var filterToolbar = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.LeftToRight,
            Margin = Padding.Empty
        };
        filterToolbar.Controls.Add(new Label
        {
            Text = "Trạng thái duyệt:",
            AutoSize = true,
            Padding = new Padding(16, 8, 4, 0)
        });
        approvalStatusFilter = new ComboBox
        {
            DropDownStyle = ComboBoxStyle.DropDownList,
            Width = 180
        };
        approvalStatusFilter.Items.AddRange(new object[]
        {
            "Tất cả",
            "Chờ duyệt",
            "Đã duyệt",
            "Từ chối"
        });
        approvalStatusFilter.SelectedIndex = 0;
        approvalStatusFilter.SelectedIndexChanged += (_, _) => BindTasksGrid();
        filterToolbar.Controls.Add(approvalStatusFilter);

        filterToolbar.Controls.Add(new Label
        {
            Text = "Loại báo cáo:",
            AutoSize = true,
            Padding = new Padding(16, 8, 4, 0)
        });
        reportTypeFilter = new ComboBox
        {
            DropDownStyle = ComboBoxStyle.DropDownList,
            Width = 180
        };
        reportTypeFilter.Items.AddRange(new object[]
        {
            "Tất cả",
            "Chưa nộp",
            "Sự cố",
            "Kết quả"
        });
        reportTypeFilter.SelectedIndex = 0;
        reportTypeFilter.SelectedIndexChanged += (_, _) => BindTasksGrid();
        filterToolbar.Controls.Add(reportTypeFilter);
        layout.Controls.Add(filterToolbar, 0, 1);

        dgvTasks = ViewLayout.Grid(AppSession.IsAdmin
            ? new[]
            {
                "Mã CV", "Tiêu đề", "Phân loại", "Nhà kính", "Người giao", "Người thực hiện", "Ngày giao", "Hạn hoàn thành",
                "Trạng thái", "Trạng thái duyệt", "Loại báo cáo", "Nội dung kết quả / sự cố", "Thời gian nộp", "Tài liệu đính kèm"
            }
            : new[]
            {
                "Mã CV", "Tiêu đề", "Phân loại", "Nhà kính", "Người giao", "Ngày giao", "Hạn hoàn thành",
                "Trạng thái", "Trạng thái duyệt", "Loại báo cáo", "Nội dung kết quả / sự cố", "Thời gian nộp", "Tài liệu đính kèm"
            });
        dgvTasks.ReadOnly = true;
        dgvTasks.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
        dgvTasks.MultiSelect = false;
        dgvTasks.ToggleSelectionOnClick = true;
        dgvTasks.SelectionChanged += (_, _) => UpdateButtonStates();
        dgvTasks.CellDoubleClick += OnTaskCellDoubleClick;

        layout.Controls.Add(dgvTasks, 0, 2);

        var toolbar = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = false,
            Padding = new Padding(0, 10, 0, 0)
        };

        btnAddTask = new AppButton { Text = "Giao công việc", Width = 145, Kind = ButtonKind.Primary };
        btnEditTask = new AppButton { Text = "Sửa công việc", Width = 135, Kind = ButtonKind.Secondary };
        btnDeleteTask = new AppButton { Text = "Xóa công việc", Width = 135, Kind = ButtonKind.Danger };
        btnReloadTasks = new AppButton { Text = "Tải lại (F5)", Width = 120, Kind = ButtonKind.Secondary };

        btnProposeTask = new AppButton { Text = "Đề xuất công việc", AutoSize = true, Kind = ButtonKind.Primary };
        btnStartTask = new AppButton { Text = "Bắt đầu làm", Width = 130, Kind = ButtonKind.Secondary };
        btnReportResult = new AppButton { Text = "Nộp kết quả", Width = 140, Kind = ButtonKind.Primary };
        btnReportIncident = new AppButton { Text = "Báo cáo sự cố", Width = 140, Kind = ButtonKind.Danger };
        btnApprove = new AppButton { Text = "Duyệt", Width = 100, Kind = ButtonKind.Primary };
        btnReject = new AppButton { Text = "Từ chối", Width = 100, Kind = ButtonKind.Danger };

        btnAddTask.Click += async (_, _) => await OnAddTaskAsync();
        btnEditTask.Click += async (_, _) => await OnEditTaskAsync();
        btnDeleteTask.Click += async (_, _) => await OnDeleteTaskAsync();
        btnReloadTasks.Click += async (_, _) => await RefreshAllAsync();
        btnProposeTask.Click += async (_, _) => await OnProposeTaskAsync();
        btnStartTask.Click += async (_, _) => await OnStartTaskAsync();
        btnReportResult.Click += async (_, _) => await OnOpenReportDialogAsync(isIncident: false);
        btnReportIncident.Click += async (_, _) => await OnOpenReportDialogAsync(isIncident: true);
        btnApprove.Click += async (_, _) => await OnProcessApprovalAsync("da_duyet");
        btnReject.Click += async (_, _) => await OnProcessApprovalAsync("tu_choi");

        toolbar.Controls.AddRange(new Control[]
        {
            btnAddTask, btnEditTask, btnDeleteTask, btnReloadTasks,
            btnProposeTask, btnStartTask, btnReportResult, btnReportIncident,
            btnApprove, btnReject
        });

        layout.Controls.Add(toolbar, 0, 3);
        card.Controls.Add(layout);
        return card;
    }

    private async Task RefreshAllAsync()
    {
        if (_isRefreshing) return;
        _isRefreshing = true;
        try
        {
            using BusyOperation busy = AppBusyIndicator.Begin("Đang tải công việc...");
            _tasks = await _repo.GetTasksAsync();
            BindTasksGrid();
            UpdateButtonStates();
        }
        catch (Exception ex)
        {
            MessageBox.Show($"Không thể tải dữ liệu công việc:\n{ex.Message}", "Lỗi kết nối", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
        finally
        {
            _isRefreshing = false;
        }
    }

    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        if (keyData == Keys.F5)
        {
            _ = RefreshAllAsync();
            return true;
        }

        return base.ProcessCmdKey(ref msg, keyData);
    }

    private async void OnTaskCellDoubleClick(object? sender, DataGridViewCellEventArgs e)
    {
        if (e.RowIndex < 0 || !int.TryParse(dgvTasks.Rows[e.RowIndex].Cells[0].Value?.ToString(), out int taskId))
            return;

        while (true)
        {
            var task = _tasks.FirstOrDefault(item => item.MaCongViec == taskId);
            if (task is null) return;

            using var dialog = new TaskDetailsDialog(task);
            if (dialog.ShowDialog(FindForm()) != DialogResult.Retry)
                return;

            await RefreshAllAsync();
        }
    }

    private void BindTasksGrid()
    {
        dgvTasks.Rows.Clear();
        string approvalStatus = approvalStatusFilter?.SelectedItem?.ToString() ?? "Tất cả";
        string reportType = reportTypeFilter?.SelectedItem?.ToString() ?? "Tất cả";
        foreach (var t in _tasks)
        {
            if (!MatchesApprovalStatusFilter(t, approvalStatus) || !MatchesReportTypeFilter(t, reportType))
                continue;
            object[] cells = AppSession.IsAdmin
                ? new object[]
                {
                    t.MaCongViec, t.TieuDe, t.LoaiCongViec == "de_xuat" ? "KTV Đề xuất" : "Admin Giao",
                    t.TenNhaKinh, t.TenNguoiTao, t.TenNguoiThucHien,
                    t.NgayGiao.ToString("dd/MM/yyyy"), t.HanHoanThanh.ToString("dd/MM/yyyy"),
                    MapTaskStatus(t.TrangThai, t.LoaiCongViec, t.TrangThaiPheDuyet),
                    MapApprovalStatus(t.TrangThaiPheDuyet),
                    t.LoaiBaoCao switch { "ket_qua" => "Kết quả", "su_co" => "Sự cố", _ => "Chưa nộp" },
                    string.IsNullOrWhiteSpace(t.KetQuaBaoCao) ? "—" : t.KetQuaBaoCao,
                    t.ThoiGianNop?.ToString("dd/MM/yyyy HH:mm") ?? "—",
                    string.IsNullOrWhiteSpace(t.TaiLieuDinhKem) ? "—" : t.TaiLieuDinhKem
                }
                : new object[]
                {
                    t.MaCongViec, t.TieuDe, t.LoaiCongViec == "de_xuat" ? "KTV Đề xuất" : "Admin Giao",
                    t.TenNhaKinh, t.TenNguoiTao,
                    t.NgayGiao.ToString("dd/MM/yyyy"), t.HanHoanThanh.ToString("dd/MM/yyyy"),
                    MapTaskStatus(t.TrangThai, t.LoaiCongViec, t.TrangThaiPheDuyet),
                    MapApprovalStatus(t.TrangThaiPheDuyet),
                    t.LoaiBaoCao switch { "ket_qua" => "Kết quả", "su_co" => "Sự cố", _ => "Chưa nộp" },
                    string.IsNullOrWhiteSpace(t.KetQuaBaoCao) ? "—" : t.KetQuaBaoCao,
                    t.ThoiGianNop?.ToString("dd/MM/yyyy HH:mm") ?? "—",
                    string.IsNullOrWhiteSpace(t.TaiLieuDinhKem) ? "—" : t.TaiLieuDinhKem
                };
            dgvTasks.Rows.Add(cells);
        }
        dgvTasks.ClearSelection();
        dgvTasks.CurrentCell = null;
    }

    private static bool MatchesApprovalStatusFilter(FarmTask task, string filter)
    {
        if (filter == "Tất cả") return true;
        return filter switch
        {
            "Chờ duyệt" => task.TrangThaiPheDuyet == "chua_duyet",
            "Đã duyệt" => task.TrangThaiPheDuyet == "da_duyet",
            "Yêu cầu bổ sung" => task.TrangThaiPheDuyet == "yeu_cau_bo_sung",
            "Từ chối" => task.TrangThaiPheDuyet == "tu_choi",
            _ => true
        };
    }

    private static bool MatchesReportTypeFilter(FarmTask task, string filter)
    {
        if (filter == "Tất cả") return true;
        return filter switch
        {
            "Chưa nộp" => string.IsNullOrWhiteSpace(task.LoaiBaoCao),
            "Sự cố" => task.LoaiBaoCao == "su_co",
            "Kết quả" => task.LoaiBaoCao == "ket_qua",
            _ => true
        };
    }

    /// <summary>Ẩn/hiện và bật/tắt các nút bấm tự động theo quyền và dòng đang chọn.</summary>
    private void UpdateButtonStates()
    {
        bool canManage = AuthorizationService.HasPermission(Permission.CreateTasks);
        bool isTech = AppSession.IsTechnician;
        FarmTask? selected = GetSelectedTask(dgvTasks);

        // 1. Ẩn/hiện nút theo vai trò (Admin vs KTV)
        btnAddTask.Visible = canManage;
        btnEditTask.Visible = canManage;
        btnDeleteTask.Visible = canManage;

        btnProposeTask.Visible = isTech;
        btnStartTask.Visible = isTech;
        btnReportResult.Visible = isTech;
        btnReportIncident.Visible = isTech;
        bool canApprove = AppSession.IsAdmin && AuthorizationService.HasPermission(Permission.ApproveTasks);
        btnApprove.Visible = canApprove;
        btnReject.Visible = canApprove;

        // 2. Bật/tắt nút theo trạng thái bản ghi được chọn
        if (canManage)
        {
            btnAddTask.Enabled = selected is null;
            btnEditTask.Enabled = selected != null && selected.TrangThaiPheDuyet != "da_duyet";
            btnDeleteTask.Enabled = selected != null
                && selected.TrangThaiPheDuyet is "chua_duyet" or "tu_choi";
        }

        if (isTech)
        {
            // Đề xuất chưa được duyệt thì KTV chưa bấm "Bắt đầu làm"
            bool isUnapprovedProposal = selected?.LoaiCongViec == "de_xuat" && selected.TrangThaiPheDuyet != "da_duyet";
            btnStartTask.Enabled = selected != null && selected.TrangThai == "moi_tao" && !isUnapprovedProposal;
            bool canReport = selected != null && IsReadyToReportResult(selected);
            btnReportResult.Enabled = canReport;
            btnReportIncident.Enabled = canReport;
        }

        if (canApprove)
        {
            bool canApproveRow = selected != null
                && selected.TrangThaiPheDuyet is "chua_duyet";
            btnApprove.Enabled = canApproveRow;
            btnReject.Enabled = canApproveRow;
        }
    }

    private FarmTask? GetSelectedTask(AppDataGridView grid)
    {
        if (grid.SelectedRows.Count == 0) return null;
        if (int.TryParse(grid.SelectedRows[0].Cells[0].Value?.ToString(), out int id))
            return _tasks.FirstOrDefault(x => x.MaCongViec == id);
        return null;
    }

    private async Task OnAddTaskAsync()
    {
        using var loadOptions = AppBusyIndicator.Begin("Đang chuẩn bị biểu mẫu công việc...");
        var greenhouses = await _repo.GetGreenhousesAsync();
        var techs = await _repo.GetTechniciansAsync();
        loadOptions.Dispose();
        using var dlg = new TaskDialog(greenhouses, techs);
        if (dlg.ShowDialog() == DialogResult.OK)
        {
            using var busy = AppBusyIndicator.Begin("Đang giao công việc...");
            try
            {
                await _repo.CreateTaskAsync(dlg.ResultTask);
            }
            catch (InvalidOperationException ex)
            {
                MessageBox.Show(ex.Message, "Không thể giao công việc", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            MessageBox.Show("Giao công việc thành công!", "Thông báo", MessageBoxButtons.OK, MessageBoxIcon.Information);
            await RefreshAllAsync();
        }
    }

    private async Task OnEditTaskAsync()
    {
        var selected = GetSelectedTask(dgvTasks);
        if (selected == null) return;

        using var loadOptions = AppBusyIndicator.Begin("Đang chuẩn bị biểu mẫu công việc...");
        var greenhouses = await _repo.GetGreenhousesAsync();
        var techs = await _repo.GetTechniciansAsync();
        loadOptions.Dispose();
        using var dlg = new TaskDialog(greenhouses, techs, selected);
        if (dlg.ShowDialog() == DialogResult.OK)
        {
            using var busy = AppBusyIndicator.Begin("Đang cập nhật công việc...");
            await _repo.UpdateTaskAsync(dlg.ResultTask);
            MessageBox.Show("Cập nhật công việc thành công!", "Thông báo", MessageBoxButtons.OK, MessageBoxIcon.Information);
            await RefreshAllAsync();
        }
    }

    private async Task OnDeleteTaskAsync()
    {
        var selected = GetSelectedTask(dgvTasks);
        if (selected == null) return;
        if (selected.TrangThaiPheDuyet is not ("chua_duyet" or "tu_choi"))
        {
            MessageBox.Show("Chỉ có thể xóa công việc khi chưa duyệt hoặc đã từ chối.", "Không thể xóa",
                MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        if (MessageBox.Show($"Bạn có chắc chắn muốn xóa công việc \"{selected.TieuDe}\"?",
            "Xác nhận xóa", MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes)
        {
            using var busy = AppBusyIndicator.Begin("Đang xóa công việc...");
            try
            {
                await _repo.DeleteTaskAsync(selected.MaCongViec);
            }
            catch (InvalidOperationException ex)
            {
                MessageBox.Show(ex.Message, "Không thể xóa", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            await RefreshAllAsync();
        }
    }

    private async Task OnProposeTaskAsync()
    {
        using var loadOptions = AppBusyIndicator.Begin("Đang chuẩn bị biểu mẫu đề xuất...");
        var greenhouses = await _repo.GetGreenhousesAsync();
        loadOptions.Dispose();
        using var dlg = new TaskDialog(greenhouses, new List<LookupItem>(), existing: null, isProposalMode: true);
        if (dlg.ShowDialog() == DialogResult.OK)
        {
            using var busy = AppBusyIndicator.Begin("Đang gửi đề xuất công việc...");
            await _repo.CreateTaskAsync(dlg.ResultTask);
            MessageBox.Show("Đã gửi đề xuất công việc cho Quản trị viên chờ phê duyệt!", "Thông báo", MessageBoxButtons.OK, MessageBoxIcon.Information);
            await RefreshAllAsync();
        }
    }

    private async Task OnStartTaskAsync()
    {
        var selected = GetSelectedTask(dgvTasks);
        if (selected == null) return;

        using var busy = AppBusyIndicator.Begin("Đang cập nhật trạng thái công việc...");
        await _repo.UpdateStatusAsync(selected.MaCongViec, "dang_thuc_hien");
        await RefreshAllAsync();
    }

    private async Task OnOpenReportDialogAsync(bool isIncident)
    {
        var availableTasks = _tasks
            .Where(IsReadyToReportResult)
            .ToList();

        if (availableTasks.Count == 0)
        {
            string message = isIncident
                ? "Bạn chưa có công việc hợp lệ nào để báo cáo sự cố."
                : "Chỉ có thể nộp kết quả cho công việc đã được duyệt và đang thực hiện.";
            MessageBox.Show(message, "Thông báo", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        int? selectedId = GetSelectedTask(dgvTasks)?.MaCongViec;
        if (selectedId.HasValue && !availableTasks.Any(t => t.MaCongViec == selectedId.Value))
            selectedId = null;
        using var dlg = new TaskAssignDialog(availableTasks, selectedId, isIncident);
        if (dlg.ShowDialog() == DialogResult.OK)
        {
            using var busy = AppBusyIndicator.Begin("Đang gửi báo cáo công việc...");
            var target = _tasks.First(x => x.MaCongViec == dlg.SelectedTaskId);
            await _repo.SubmitReportAsync(target, dlg.ReportTypeCode, dlg.ReportContent, dlg.AttachmentPath);
            MessageBox.Show(isIncident ? "Đã gửi báo cáo sự cố!" : "Đã nộp báo cáo kết quả công việc!",
                "Thành công", MessageBoxButtons.OK, MessageBoxIcon.Information);
            await RefreshAllAsync();
        }
    }

    private static bool IsReadyToReportResult(FarmTask task) =>
        task.TrangThaiPheDuyet == "da_duyet" && task.TrangThai == "dang_thuc_hien";

    private async Task OnProcessApprovalAsync(string approvalCode)
    {
        var selected = GetSelectedTask(dgvTasks);
        if (selected == null) return;

        string? nextTaskStatus = selected.LoaiCongViec == "de_xuat" && approvalCode == "tu_choi"
            ? "moi_tao"
            : null;

        using var busy = AppBusyIndicator.Begin("Đang cập nhật phê duyệt công việc...");
        try
        {
            await _repo.ApproveAsync(selected.MaCongViec, approvalCode, nextTaskStatus);
        }
        catch (InvalidOperationException ex)
        {
            MessageBox.Show(ex.Message, "Không thể phê duyệt", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        string msg = approvalCode == "da_duyet" ? "Đã phê duyệt thành công!" : "Đã từ chối!";
        MessageBox.Show(msg, "Phê duyệt", MessageBoxButtons.OK, MessageBoxIcon.Information);
        await RefreshAllAsync();
    }

    private static string MapTaskStatus(string code, string loaiCongViec, string trangThaiDuyet)
    {
        if (loaiCongViec == "de_xuat" && trangThaiDuyet == "chua_duyet")
            return "Chờ duyệt đề xuất";

        return code switch
        {
            "moi_tao" => "Mới tạo",
            "dang_thuc_hien" => "Đang thực hiện",
            "hoan_thanh" => "Hoàn thành",
            _ => code
        };
    }

    private static string MapApprovalStatus(string code) => code switch
    {
        "chua_duyet" => "Chưa duyệt",
        "da_duyet" => "Đã duyệt",
        "tu_choi" => "Từ chối",
        _ => code
    };
}