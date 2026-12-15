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
    private AppDataGridView dgvReports = null!;
    private AppDataGridView dgvApprovals = null!;

    private AppButton btnAddTask = null!;
    private AppButton btnEditTask = null!;
    private AppButton btnDeleteTask = null!;
    private AppButton btnProposeTask = null!;
    private AppButton btnStartTask = null!;
    private AppButton btnReportResult = null!;
    private AppButton btnReportIncident = null!;
    private AppButton btnApprove = null!;
    private AppButton btnReject = null!;

    public TasksView()
    {
        FeaturePage.Demand(Permission.ViewTasks);
        InitializeComponent();

        var sections = new List<FeatureTab>
        {
            new(AppSession.IsTechnician ? "Việc của tôi" : "Danh sách công việc", BuildTasksTab()),
            new("Báo cáo kết quả", BuildReportsTab())
        };

        if (AuthorizationService.HasPermission(Permission.ApproveTasks))
        {
            sections.Add(new FeatureTab("Phê duyệt", BuildApprovalTab()));
        }

        FeaturePage.Attach(this, "Công việc", "Theo dõi thực hiện, báo cáo kết quả và phê duyệt theo quyền.", sections.ToArray());
        Load += async (_, _) => await RefreshAllAsync();
    }

    private Control BuildTasksTab()
    {
        var card = new CardPanel { Dock = DockStyle.Fill, Padding = new Padding(16) };
        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 3, BackColor = AppColors.Card };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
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

        dgvTasks = ViewLayout.Grid(new[]
        {
            "Mã CV", "Tiêu đề", "Phân loại", "Nhà kính", "Người giao", "Người thực hiện", "Ngày giao", "Hạn hoàn thành", "Trạng thái", "Trạng thái duyệt"
        });
        dgvTasks.ReadOnly = true;
        dgvTasks.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
        dgvTasks.MultiSelect = false;
        dgvTasks.SelectionChanged += (_, _) => UpdateButtonStates();
        layout.Controls.Add(dgvTasks, 0, 1);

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

        btnProposeTask = new AppButton { Text = "Đề xuất công việc", AutoSize = true, Kind = ButtonKind.Primary };
        btnStartTask = new AppButton { Text = "Bắt đầu làm", Width = 130, Kind = ButtonKind.Secondary };
        btnReportIncident = new AppButton { Text = "Báo cáo sự cố", Width = 140, Kind = ButtonKind.Danger };

        btnAddTask.Click += async (_, _) => await OnAddTaskAsync();
        btnEditTask.Click += async (_, _) => await OnEditTaskAsync();
        btnDeleteTask.Click += async (_, _) => await OnDeleteTaskAsync();
        btnProposeTask.Click += async (_, _) => await OnProposeTaskAsync();
        btnStartTask.Click += async (_, _) => await OnStartTaskAsync();
        btnReportIncident.Click += async (_, _) => await OnOpenReportDialogAsync(isIncident: true);

        toolbar.Controls.AddRange(new Control[]
        {
            btnAddTask, btnEditTask, btnDeleteTask,
            btnProposeTask, btnStartTask, btnReportIncident
        });

        layout.Controls.Add(toolbar, 0, 2);
        card.Controls.Add(layout);
        return card;
    }

    private Control BuildReportsTab()
    {
        var card = new CardPanel { Dock = DockStyle.Fill, Padding = new Padding(16) };
        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 3, BackColor = AppColors.Card };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 56));

        var banner = new Label
        {
            Text = "Ghi nhận nội dung đã thực hiện, kết quả hoàn thành hoặc báo cáo sự cố phát sinh kèm tài liệu đính kèm.",
            AutoSize = true,
            Dock = DockStyle.Fill,
            Font = AppFonts.Body,
            ForeColor = AppColors.TextSecondary,
            BackColor = AppColors.Highlight,
            Padding = new Padding(12),
            Margin = new Padding(0, 0, 0, 12)
        };
        layout.Controls.Add(banner, 0, 0);

        dgvReports = ViewLayout.Grid(new[]
        {
            "Mã CV", "Công việc", "Loại báo cáo", "Người thực hiện", "Nội dung kết quả / sự cố", "Thời gian nộp", "Tài liệu đính kèm", "Trạng thái duyệt"
        });
        dgvReports.ReadOnly = true;
        dgvReports.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
        layout.Controls.Add(dgvReports, 0, 1);

        var toolbar = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.LeftToRight, Padding = new Padding(0, 10, 0, 0) };
        btnReportResult = new AppButton { Text = "Nộp kết quả", Width = 140, Kind = ButtonKind.Primary };
        var btnIncidentTab2 = new AppButton { Text = "Báo cáo sự cố", Width = 140, Kind = ButtonKind.Danger };

        btnReportResult.Click += async (_, _) => await OnOpenReportDialogAsync(isIncident: false);
        btnIncidentTab2.Click += async (_, _) => await OnOpenReportDialogAsync(isIncident: true);

        btnReportResult.Visible = AppSession.IsTechnician;
        btnIncidentTab2.Visible = AppSession.IsTechnician;

        toolbar.Controls.Add(btnReportResult);
        toolbar.Controls.Add(btnIncidentTab2);

        layout.Controls.Add(toolbar, 0, 2);
        card.Controls.Add(layout);
        return card;
    }

    private Control BuildApprovalTab()
    {
        var card = new CardPanel { Dock = DockStyle.Fill, Padding = new Padding(16) };
        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 3, BackColor = AppColors.Card };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 56));

        var banner = new Label
        {
            Text = "Quản trị viên xem xét và phê duyệt kết quả công việc hoặc đề xuất công việc mới của kỹ thuật viên.",
            AutoSize = true,
            Dock = DockStyle.Fill,
            Font = AppFonts.Body,
            ForeColor = AppColors.TextSecondary,
            BackColor = AppColors.Highlight,
            Padding = new Padding(12),
            Margin = new Padding(0, 0, 0, 12)
        };
        layout.Controls.Add(banner, 0, 0);

        dgvApprovals = ViewLayout.Grid(new[]
        {
            "Mã CV", "Công việc / Đề xuất", "Phân loại", "Nhà kính", "Người thực hiện", "Trạng thái", "Trạng thái duyệt"
        });
        dgvApprovals.ReadOnly = true;
        dgvApprovals.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
        dgvApprovals.SelectionChanged += (_, _) => UpdateButtonStates();
        layout.Controls.Add(dgvApprovals, 0, 1);

        var toolbar = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.LeftToRight, Padding = new Padding(0, 10, 0, 0) };
        btnApprove = new AppButton
        {
            Text = "Duyệt kết quả / Đề xuất",
            AutoSize = true,
            MinimumSize = new System.Drawing.Size(220, 40),
            Padding = new Padding(12, 0, 12, 0),
            Kind = ButtonKind.Primary
        };
        btnReject = new AppButton { Text = "Từ chối", Width = 110, Kind = ButtonKind.Danger };

        btnApprove.Click += async (_, _) => await OnProcessApprovalAsync("da_duyet");
        btnReject.Click += async (_, _) => await OnProcessApprovalAsync("tu_choi");

        toolbar.Controls.AddRange(new Control[] { btnApprove, btnReject });
        layout.Controls.Add(toolbar, 0, 2);
        card.Controls.Add(layout);
        return card;
    }

    private async Task RefreshAllAsync()
    {
        try
        {
            _tasks = await _repo.GetTasksAsync();
            BindTasksGrid();
            BindReportsGrid();
            if (dgvApprovals != null) BindApprovalGrid();
            UpdateButtonStates();
        }
        catch (Exception ex)
        {
            MessageBox.Show($"Không thể tải dữ liệu công việc:\n{ex.Message}", "Lỗi kết nối", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private void BindTasksGrid()
    {
        dgvTasks.Rows.Clear();
        foreach (var t in _tasks)
        {
            dgvTasks.Rows.Add(
                t.MaCongViec,
                t.TieuDe,
                t.LoaiCongViec == "de_xuat" ? "KTV Đề xuất" : "Admin Giao",
                t.TenNhaKinh,
                t.TenNguoiTao,
                t.TenNguoiThucHien,
                t.NgayGiao.ToString("dd/MM/yyyy"),
                t.HanHoanThanh.ToString("dd/MM/yyyy"),
                MapTaskStatus(t.TrangThai, t.LoaiCongViec, t.TrangThaiPheDuyet),
                MapApprovalStatus(t.TrangThaiPheDuyet)
            );
        }
    }

    private void BindReportsGrid()
    {
        dgvReports.Rows.Clear();
        foreach (var t in _tasks.Where(x => !string.IsNullOrWhiteSpace(x.KetQuaBaoCao) || x.TrangThai == "hoan_thanh"))
        {
            dgvReports.Rows.Add(
                t.MaCongViec,
                t.TieuDe,
                t.LoaiBaoCao == "su_co" ? "Báo cáo sự cố" : "Kết quả hoàn thành",
                t.TenNguoiThucHien,
                string.IsNullOrWhiteSpace(t.KetQuaBaoCao) ? (t.MoTa ?? "Đã hoàn thành công việc") : t.KetQuaBaoCao,
                t.ThoiGianNop?.ToString("dd/MM/yyyy HH:mm") ?? t.HanHoanThanh.ToString("dd/MM/yyyy"),
                string.IsNullOrEmpty(t.TaiLieuDinhKem) ? "Không" : t.TaiLieuDinhKem,
                MapApprovalStatus(t.TrangThaiPheDuyet)
            );
        }
    }

    private void BindApprovalGrid()
    {
        dgvApprovals.Rows.Clear();
        foreach (var t in _tasks)
        {
            dgvApprovals.Rows.Add(
                t.MaCongViec,
                t.TieuDe,
                t.LoaiCongViec == "de_xuat" ? "Đề xuất mới" : "Kết quả công việc",
                t.TenNhaKinh,
                t.TenNguoiThucHien,
                MapTaskStatus(t.TrangThai, t.LoaiCongViec, t.TrangThaiPheDuyet),
                MapApprovalStatus(t.TrangThaiPheDuyet)
            );
        }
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
        btnReportIncident.Visible = isTech;

        // 2. Bật/tắt nút theo trạng thái bản ghi được chọn
        if (canManage)
        {
            btnEditTask.Enabled = selected != null && selected.TrangThaiPheDuyet != "da_duyet";
            btnDeleteTask.Enabled = selected != null;
        }

        if (isTech)
        {
            // Đề xuất chưa được duyệt thì KTV chưa bấm "Bắt đầu làm"
            bool isUnapprovedProposal = selected?.LoaiCongViec == "de_xuat" && selected.TrangThaiPheDuyet != "da_duyet";
            btnStartTask.Enabled = selected != null && selected.TrangThai == "moi_tao" && !isUnapprovedProposal;
            btnReportIncident.Enabled = selected != null && !isUnapprovedProposal && selected.TrangThai is "moi_tao" or "dang_thuc_hien";
        }

        if (dgvApprovals != null && btnApprove != null)
        {
            FarmTask? selApp = GetSelectedTask(dgvApprovals);
            bool canApproveRow = selApp != null && selApp.TrangThaiPheDuyet != "da_duyet";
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
        var greenhouses = await _repo.GetGreenhousesAsync();
        var techs = await _repo.GetTechniciansAsync();
        using var dlg = new TaskDialog(greenhouses, techs);
        if (dlg.ShowDialog() == DialogResult.OK)
        {
            await _repo.CreateTaskAsync(dlg.ResultTask);
            MessageBox.Show("Giao công việc thành công!", "Thông báo", MessageBoxButtons.OK, MessageBoxIcon.Information);
            await RefreshAllAsync();
        }
    }

    private async Task OnEditTaskAsync()
    {
        var selected = GetSelectedTask(dgvTasks);
        if (selected == null) return;

        var greenhouses = await _repo.GetGreenhousesAsync();
        var techs = await _repo.GetTechniciansAsync();
        using var dlg = new TaskDialog(greenhouses, techs, selected);
        if (dlg.ShowDialog() == DialogResult.OK)
        {
            await _repo.UpdateTaskAsync(dlg.ResultTask);
            MessageBox.Show("Cập nhật công việc thành công!", "Thông báo", MessageBoxButtons.OK, MessageBoxIcon.Information);
            await RefreshAllAsync();
        }
    }

    private async Task OnDeleteTaskAsync()
    {
        var selected = GetSelectedTask(dgvTasks);
        if (selected == null) return;

        if (MessageBox.Show($"Bạn có chắc chắn muốn xóa công việc \"{selected.TieuDe}\"?",
            "Xác nhận xóa", MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes)
        {
            await _repo.DeleteTaskAsync(selected.MaCongViec);
            await RefreshAllAsync();
        }
    }

    private async Task OnProposeTaskAsync()
    {
        var greenhouses = await _repo.GetGreenhousesAsync();
        var techs = await _repo.GetTechniciansAsync();
        using var dlg = new TaskDialog(greenhouses, techs, existing: null, isProposalMode: true);
        if (dlg.ShowDialog() == DialogResult.OK)
        {
            await _repo.CreateTaskAsync(dlg.ResultTask);
            MessageBox.Show("Đã gửi đề xuất công việc cho Quản trị viên chờ phê duyệt!", "Thông báo", MessageBoxButtons.OK, MessageBoxIcon.Information);
            await RefreshAllAsync();
        }
    }

    private async Task OnStartTaskAsync()
    {
        var selected = GetSelectedTask(dgvTasks);
        if (selected == null) return;

        await _repo.UpdateStatusAsync(selected.MaCongViec, "dang_thuc_hien");
        await RefreshAllAsync();
    }

    private async Task OnOpenReportDialogAsync(bool isIncident)
    {
        var availableTasks = _tasks
            .Where(t => !(t.LoaiCongViec == "de_xuat" && t.TrangThaiPheDuyet != "da_duyet"))
            .ToList();

        if (availableTasks.Count == 0)
        {
            MessageBox.Show("Bạn chưa có công việc hợp lệ nào để báo cáo.", "Thông báo", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        int? selectedId = GetSelectedTask(dgvTasks)?.MaCongViec;
        using var dlg = new TaskAssignDialog(availableTasks, selectedId, isIncident);
        if (dlg.ShowDialog() == DialogResult.OK)
        {
            var target = _tasks.First(x => x.MaCongViec == dlg.SelectedTaskId);
            await _repo.SubmitReportAsync(target, dlg.ReportTypeCode, dlg.ReportContent, dlg.AttachmentPath);
            MessageBox.Show(isIncident ? "Đã gửi báo cáo sự cố!" : "Đã nộp báo cáo kết quả công việc!",
                "Thành công", MessageBoxButtons.OK, MessageBoxIcon.Information);
            await RefreshAllAsync();
        }
    }

    private async Task OnProcessApprovalAsync(string approvalCode)
    {
        var selected = GetSelectedTask(dgvApprovals);
        if (selected == null) return;

        string? nextTaskStatus = selected.LoaiCongViec == "de_xuat" && approvalCode == "tu_choi"
            ? "moi_tao"
            : null;

        await _repo.ApproveAsync(selected.MaCongViec, approvalCode, nextTaskStatus);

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