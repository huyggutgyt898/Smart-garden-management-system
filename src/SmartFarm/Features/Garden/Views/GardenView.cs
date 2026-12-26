using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Drawing;
using System.Net.Mail;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using SmartFarm.Core.Common;
using SmartFarm.Core.Enums;
using SmartFarm.Features.Auth.Models;
using SmartFarm.Features.Garden.Models;
using SmartFarm.Features.Garden.Services;
using SmartFarm.UI.Controls;
using SmartFarm.UI.Theme;

namespace SmartFarm.Features.Garden.Views;

/// <summary>
/// Admin xem danh sách và thông tin liên quan; KTV chỉ thấy nhà kính được giao cùng danh sách đồng nghiệp.
/// Thêm/sửa nhà kính qua <see cref="GardenDialog"/>. Chỉ gọi <see cref="GardenService"/>;
/// Service tự kiểm tra quyền/phạm vi từ database.
/// Mọi yêu cầu tải đều có token hủy + số phiên bản: kết quả của yêu cầu cũ bị bỏ, không ghi đè nhà kính mới.
/// </summary>
public partial class GardenView : UserControl
{
    private const int RelatedPageSize = 200;

    private enum RelatedKind { Staff, Seasons, Devices, Tasks }

    private readonly GardenService service;
    private readonly bool canManage;
    private readonly bool isGlobalAdmin;
    private readonly bool isScopedAdmin;
    private bool disposed;

    // ---- tab danh sách
    private readonly SearchBox searchBox = new() { Dock = DockStyle.Fill, Margin = new Padding(0, 5, 8, 5) };
    private readonly AppButton btnRefresh = new() { Text = "Làm mới", Kind = ButtonKind.Secondary, Width = 110 };
    private readonly AppButton btnAdd = new() { Text = "Thêm nhà kính", Width = 150 };
    private readonly AppButton btnEdit = new() { Text = "Cập nhật thông tin", Kind = ButtonKind.Secondary, Width = 170, Enabled = false };
    private readonly Label lblListNotice = CreateNoticeLabel();
    private readonly DataPane listPane = new(new[] { "Mã nhà kính", "Tên nhà kính", "Vị trí", "Người quản lý", "Nhân viên được phân công" }) { Dock = DockStyle.Fill };
    private readonly System.Windows.Forms.Timer searchTimer = new() { Interval = 350 };
    private CancellationTokenSource? listCts;
    private int listVersion;
    private bool listLoading;
    private bool suppressSelection;
    private GardenDto? selected;

    // ---- tab thông tin liên quan
    private readonly Label lblRelatedName = new()
    {
        Dock = DockStyle.Top,
        Height = 34,
        Font = new Font("Segoe UI", 13F, FontStyle.Bold),
        ForeColor = AppColors.TextPrimary,
        TextAlign = ContentAlignment.MiddleLeft,
        AutoEllipsis = true
    };
    private readonly Label lblRelatedMeta = new()
    {
        Dock = DockStyle.Fill,
        Font = AppFonts.Body,
        ForeColor = AppColors.TextMuted,
        TextAlign = ContentAlignment.TopLeft,
        AutoEllipsis = true
    };
    private readonly Label lblRelatedNotice = CreateNoticeLabel();
    private readonly AppButton btnRelatedRefresh = new() { Text = "Làm mới", Kind = ButtonKind.Secondary, Width = 110, Enabled = false };
    private readonly AppButton btnAssign = new() { Text = "Phân kỹ thuật viên", Enabled = false };
    private readonly AppButton btnUnassign = new() { Text = "Gỡ phân công", Kind = ButtonKind.Danger, Enabled = false };
    private readonly RelatedGroup staffGroup = new("Nhân viên",
        new[] { "Họ và tên", "Vai trò", "Email", "Số điện thoại", "Trạng thái" });
    private readonly RelatedGroup seasonGroup = new("Mùa vụ",
        new[] { "Cây trồng", "Ngày bắt đầu", "Ngày kết thúc", "Trạng thái" });
    private readonly RelatedGroup deviceGroup = new("Thiết bị",
        new[] { "Tên thiết bị", "Loại", "Vị trí lắp đặt", "Mã Arduino", "Kết nối" });
    private readonly RelatedGroup taskGroup = new("Công việc",
        new[] { "Tiêu đề", "Người giao", "Người nhận", "Hạn hoàn thành", "Trạng thái", "Duyệt" });
    private readonly System.Windows.Forms.Timer relatedTimer = new() { Interval = 250 };
    private TabControl? tabs;
    private CancellationTokenSource? relatedCts;
    private CancellationTokenSource? assignCts;
    private int relatedVersion;
    private int? relatedGardenId;
    private bool assignBusy;

    // ---- trang KTV: thông tin nhà kính và danh sách đồng nghiệp
    private Label technicianGardenName = null!;
    private Label technicianGardenLocation = null!;
    private Label technicianManagerName = null!;
    private Panel technicianManagerEmailHost = null!;
    private Panel technicianManagerPhoneHost = null!;
    private Label technicianColleagueCount = null!;
    private Panel technicianGardenCard = null!;
    private Panel technicianRosterCard = null!;
    private TableLayoutPanel technicianLayout = null!;
    private FlowLayoutPanel technicianRows = null!;
    private Panel technicianStatePanel = null!;
    private Label technicianStateLabel = null!;
    private AppButton btnTechnicianRetry = null!;
    private CancellationTokenSource? technicianCts;
    private int technicianVersion;
    private bool? technicianStacked;

    public GardenView() : this(new GardenService()) { }

    public GardenView(GardenService service)
    {
        FeaturePage.Demand(Permission.ViewGreenhouses);
        this.service = service ?? throw new ArgumentNullException(nameof(service));
        InitializeComponent();
        User? currentUser = AppSession.CurrentUser;
        isGlobalAdmin = currentUser is { VaiTro: RoleEnum.Admin, NhaKinhID: null };
        isScopedAdmin = currentUser is { VaiTro: RoleEnum.Admin, NhaKinhID: not null };
        if (AppSession.IsTechnician)
        {
            canManage = false;
            Control technicianTab = BuildTechnicianTab();
            FeaturePage.Attach(this, "Đồng nghiệp tại nhà kính",
                "Thông tin nhà kính được giao và danh sách đồng nghiệp cùng làm việc.",
                new FeatureTab("Nhà kính", technicianTab));
            btnTechnicianRetry.Click += OnTechnicianRetryClick;
            Load += OnTechnicianViewLoad;
            return;
        }

        canManage = AuthorizationService.HasPermission(Permission.ManageGreenhouses);
        string description = isScopedAdmin
            ? "Xem tất cả nhà kính; chỉ cập nhật được nhà kính được giao cho bạn."
            : "Quản lý danh sách nhà kính, tên, vị trí và người quản lý.";
        FeaturePage.Attach(this, "Nhà kính", description,
            new FeatureTab("Danh sách nhà kính", BuildListTab()));

        tabs = FindTabControl(this);
        searchBox.Input.PlaceholderText = "Tìm theo tên hoặc vị trí nhà kính...";
        if (isGlobalAdmin)
        {
            ResetRelatedGroups();
            UpdateRelatedHeader();
        }
        UpdateListButtons();

        searchBox.SearchTextChanged += OnSearchTextChanged;
        searchTimer.Tick += OnSearchTimerTick;
        btnRefresh.Click += OnRefreshClick;
        if (isGlobalAdmin) btnAdd.Click += OnAddClick;
        btnEdit.Click += OnEditClick;
        listPane.Grid.SelectionChanged += OnListSelectionChanged;
        if (isScopedAdmin) listPane.Grid.CellDoubleClick += OnListCellDoubleClick;
        listPane.RetryClicked += OnListRetry;
        relatedTimer.Tick += OnRelatedTimerTick;
        btnRelatedRefresh.Click += OnRelatedRefreshClick;
        btnAssign.Click += OnAssignClick;
        btnUnassign.Click += OnUnassignClick;
        staffGroup.Pane.Grid.SelectionChanged += OnStaffSelectionChanged;
        foreach (RelatedGroup group in AllGroups()) group.Pane.RetryClicked += OnGroupRetry;
        if (tabs is not null) tabs.SelectedIndexChanged += OnTabChanged;
        Load += OnViewLoad;
    }

    // ================================================================ dựng giao diện

    private Control BuildListTab()
    {
        var card = new CardPanel { Padding = new Padding(16), Margin = Padding.Empty };
        var layout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 3,
            BackColor = AppColors.Card,
            Margin = Padding.Empty
        };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 52));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        var toolbar = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2 + (isGlobalAdmin ? 1 : 0) + (canManage ? 1 : 0),
            RowCount = 1,
            BackColor = AppColors.Card,
            Margin = Padding.Empty
        };
        toolbar.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        toolbar.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        toolbar.Controls.Add(searchBox, 0, 0);
        AddToolbarButton(toolbar, btnRefresh, 1);
        int nextButtonColumn = 2;
        if (isGlobalAdmin) AddToolbarButton(toolbar, btnAdd, nextButtonColumn++);
        if (canManage)
            AddToolbarButton(toolbar, btnEdit, nextButtonColumn);

        lblListNotice.Margin = new Padding(0, 0, 0, 8);
        listPane.Grid.Columns[0].FillWeight = 45;
        listPane.Grid.Columns[4].FillWeight = 150;
        listPane.Margin = Padding.Empty;

        layout.Controls.Add(toolbar, 0, 0);
        layout.Controls.Add(lblListNotice, 0, 1);
        layout.Controls.Add(listPane, 0, 2);
        card.Controls.Add(layout);
        return card;
    }

    private static void AddToolbarButton(TableLayoutPanel toolbar, AppButton button, int column)
    {
        toolbar.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        button.Margin = new Padding(0, 6, 8, 6);
        toolbar.Controls.Add(button, column, 0);
    }

    private Control BuildRelatedTab()
    {
        var root = new Panel { Dock = DockStyle.Fill, BackColor = AppColors.Background };

        // Thẻ tên nhà kính đang chọn (hoặc hướng dẫn chọn).
        var info = new CardPanel { Dock = DockStyle.Top, Height = 92, Padding = new Padding(16, 10, 16, 10), Margin = Padding.Empty };
        var infoText = new Panel { Dock = DockStyle.Fill, BackColor = AppColors.Card };
        infoText.Controls.Add(lblRelatedMeta);
        infoText.Controls.Add(lblRelatedName);
        var infoButtons = new Panel { Dock = DockStyle.Right, Width = 126, BackColor = AppColors.Card };
        btnRelatedRefresh.Location = new Point(8, 14);
        infoButtons.Controls.Add(btnRelatedRefresh);
        info.Controls.Add(infoText);
        info.Controls.Add(infoButtons);

        lblRelatedNotice.Margin = Padding.Empty;

        // 4 nhóm dữ liệu xếp 2x2; cửa sổ nhỏ thì cuộn thay vì cắt nội dung.
        var body = new Panel
        {
            Dock = DockStyle.Fill,
            AutoScroll = true,
            BackColor = AppColors.Background,
            AutoScrollMinSize = new Size(940, 700),
            Padding = new Padding(0, 12, 0, 0)
        };
        var grid = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 2,
            BackColor = AppColors.Background
        };
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        grid.RowStyles.Add(new RowStyle(SizeType.Percent, 50));
        grid.RowStyles.Add(new RowStyle(SizeType.Percent, 50));
        if (canManage)
        {
            staffGroup.AddButton(btnAssign, 160);
            staffGroup.AddButton(btnUnassign, 130);
        }
        grid.Controls.Add(staffGroup.Card, 0, 0);
        grid.Controls.Add(seasonGroup.Card, 1, 0);
        grid.Controls.Add(deviceGroup.Card, 0, 1);
        grid.Controls.Add(taskGroup.Card, 1, 1);
        body.Controls.Add(grid);

        root.Controls.Add(body);
        root.Controls.Add(lblRelatedNotice);
        root.Controls.Add(info);
        return root;
    }

    private Control BuildTechnicianTab()
    {
        technicianGardenCard = new CardPanel
        {
            Dock = DockStyle.Fill,
            Padding = new Padding(18),
            Margin = new Padding(0, 0, 12, 0)
        };
        var gardenDetails = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 9,
            BackColor = AppColors.Card,
            Margin = Padding.Empty
        };
        int smallLineHeight = MeasureLineHeight(AppFonts.Small);
        gardenDetails.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        gardenDetails.RowStyles.Add(new RowStyle(SizeType.Absolute, 24));
        gardenDetails.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        gardenDetails.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        gardenDetails.RowStyles.Add(new RowStyle(SizeType.Absolute, 14));
        gardenDetails.RowStyles.Add(new RowStyle(SizeType.Absolute, 24));
        gardenDetails.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        gardenDetails.RowStyles.Add(new RowStyle(SizeType.Absolute, smallLineHeight + 4));
        gardenDetails.RowStyles.Add(new RowStyle(SizeType.Absolute, smallLineHeight + 4));
        gardenDetails.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        technicianGardenName = new Label
        {
            Text = "Đang tải nhà kính...",
            AutoSize = false,
            Dock = DockStyle.Fill,
            AutoEllipsis = true,
            Font = AppFonts.CardTitle,
            ForeColor = AppColors.TextPrimary,
            Margin = new Padding(0, 4, 0, 4)
        };
        technicianGardenLocation = new Label
        {
            AutoSize = false,
            Dock = DockStyle.Fill,
            AutoEllipsis = true,
            Font = AppFonts.Body,
            ForeColor = AppColors.TextMuted,
            Margin = new Padding(0, 2, 0, 2)
        };
        technicianManagerName = new Label
        {
            AutoSize = false,
            Dock = DockStyle.Fill,
            AutoEllipsis = true,
            Font = AppFonts.Body,
            ForeColor = AppColors.TextPrimary,
            Margin = new Padding(0, 2, 0, 0)
        };
        technicianManagerEmailHost = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = AppColors.Card,
            Margin = Padding.Empty
        };
        technicianManagerPhoneHost = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = AppColors.Card,
            Margin = Padding.Empty
        };
        gardenDetails.Controls.Add(new Label
        {
            Text = "NHÀ KÍNH ĐƯỢC GIAO",
            AutoSize = true,
            Font = AppFonts.Small,
            ForeColor = AppColors.TextMuted,
            TextAlign = ContentAlignment.MiddleLeft,
            Margin = Padding.Empty
        }, 0, 0);
        gardenDetails.Controls.Add(technicianGardenName, 0, 1);
        gardenDetails.Controls.Add(technicianGardenLocation, 0, 2);
        gardenDetails.Controls.Add(new Label
        {
            Text = "Người quản lý",
            AutoSize = true,
            Font = AppFonts.Small,
            ForeColor = AppColors.TextMuted,
            TextAlign = ContentAlignment.MiddleLeft,
            Margin = Padding.Empty
        }, 0, 4);
        gardenDetails.Controls.Add(technicianManagerName, 0, 5);
        gardenDetails.Controls.Add(technicianManagerEmailHost, 0, 6);
        gardenDetails.Controls.Add(technicianManagerPhoneHost, 0, 7);
        technicianGardenCard.Controls.Add(gardenDetails);

        technicianRosterCard = new CardPanel
        {
            Dock = DockStyle.Fill,
            Padding = new Padding(16),
            Margin = Padding.Empty
        };
        var rosterLayout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 2,
            BackColor = AppColors.Card,
            Margin = Padding.Empty
        };
        rosterLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        rosterLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 42));
        rosterLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        var rosterHeader = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 1,
            BackColor = AppColors.Card,
            Margin = Padding.Empty
        };
        rosterHeader.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        rosterHeader.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        rosterHeader.Controls.Add(new Label
        {
            Text = "Đồng nghiệp",
            Dock = DockStyle.Fill,
            Font = AppFonts.CardTitle,
            ForeColor = AppColors.TextPrimary,
            TextAlign = ContentAlignment.MiddleLeft,
            Margin = Padding.Empty
        }, 0, 0);
        technicianColleagueCount = new Label
        {
            Text = "0 người",
            Dock = DockStyle.Fill,
            Font = AppFonts.Small,
            ForeColor = AppColors.TextMuted,
            TextAlign = ContentAlignment.MiddleRight,
            Margin = new Padding(8, 0, 0, 0)
        };
        rosterHeader.Controls.Add(technicianColleagueCount, 1, 0);
        rosterLayout.Controls.Add(rosterHeader, 0, 0);

        var rosterBody = new Panel { Dock = DockStyle.Fill, BackColor = AppColors.Card };
        technicianRows = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            AutoScroll = true,
            BackColor = AppColors.Card,
            FlowDirection = FlowDirection.TopDown,
            WrapContents = false,
            Padding = new Padding(0, 4, 0, 4),
            Margin = Padding.Empty,
            Visible = false
        };
        technicianRows.SizeChanged += OnTechnicianRowsResize;
        technicianStatePanel = new Panel { Dock = DockStyle.Fill, BackColor = AppColors.Card };
        var stateLayout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 2,
            BackColor = AppColors.Card,
            Margin = Padding.Empty
        };
        stateLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        stateLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        stateLayout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        technicianStateLabel = new Label
        {
            Text = "Đang tải đồng nghiệp...",
            Dock = DockStyle.Fill,
            Font = AppFonts.Body,
            ForeColor = AppColors.TextMuted,
            TextAlign = ContentAlignment.MiddleCenter,
            Padding = new Padding(12),
            Margin = Padding.Empty
        };
        btnTechnicianRetry = new AppButton
        {
            Text = "Thử lại",
            Kind = ButtonKind.Secondary,
            Width = 110,
            Anchor = AnchorStyles.None,
            Margin = new Padding(0, 0, 0, 12),
            Visible = false
        };
        var retryHost = new Panel
        {
            Dock = DockStyle.Fill,
            Height = 48,
            BackColor = AppColors.Card,
            Margin = Padding.Empty
        };
        retryHost.Controls.Add(btnTechnicianRetry);
        retryHost.Resize += (_, _) =>
            btnTechnicianRetry.Location = new Point((retryHost.ClientSize.Width - btnTechnicianRetry.Width) / 2, 0);
        stateLayout.Controls.Add(technicianStateLabel, 0, 0);
        stateLayout.Controls.Add(retryHost, 0, 1);
        technicianStatePanel.Controls.Add(stateLayout);
        rosterBody.Controls.Add(technicianRows);
        rosterBody.Controls.Add(technicianStatePanel);
        rosterLayout.Controls.Add(rosterBody, 0, 1);
        technicianRosterCard.Controls.Add(rosterLayout);

        technicianLayout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 1,
            BackColor = AppColors.Background,
            Margin = Padding.Empty
        };
        technicianLayout.Resize += OnTechnicianLayoutResize;
        ApplyTechnicianLayout();
        return technicianLayout;
    }

    private void OnTechnicianLayoutResize(object? sender, EventArgs e) => ApplyTechnicianLayout();

    private void ApplyTechnicianLayout()
    {
        bool stacked = technicianLayout.ClientSize.Width < 900;
        if (technicianStacked == stacked) return;
        technicianStacked = stacked;
        technicianLayout.SuspendLayout();
        technicianLayout.Controls.Clear();
        technicianLayout.ColumnStyles.Clear();
        technicianLayout.RowStyles.Clear();
        if (stacked)
        {
            technicianLayout.ColumnCount = 1;
            technicianLayout.RowCount = 2;
            technicianLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            technicianLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 232));
            technicianLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            technicianGardenCard.Margin = new Padding(0, 0, 0, 12);
            technicianLayout.Controls.Add(technicianGardenCard, 0, 0);
            technicianLayout.Controls.Add(technicianRosterCard, 0, 1);
        }
        else
        {
            technicianLayout.ColumnCount = 2;
            technicianLayout.RowCount = 1;
            technicianLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 35));
            technicianLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 65));
            technicianLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            technicianGardenCard.Margin = new Padding(0, 0, 12, 0);
            technicianLayout.Controls.Add(technicianGardenCard, 0, 0);
            technicianLayout.Controls.Add(technicianRosterCard, 1, 0);
        }
        technicianLayout.ResumeLayout(true);
    }

    private static Label CreateTechnicianLabel(string text, Font font, Color color) => new()
    {
        Text = text,
        AutoSize = true,
        Font = font,
        ForeColor = color,
        Margin = new Padding(0, 2, 0, 2)
    };

    private static int MeasureLineHeight(Font font) =>
        Math.Max(18, TextRenderer.MeasureText("Ag", font, Size.Empty, TextFormatFlags.SingleLine).Height + 4);

    private Control BuildTechnicianRow(GardenStaffItem person)
    {
        var nameFont = new Font(AppFonts.Body, FontStyle.Bold);
        int nameRowHeight = MeasureLineHeight(nameFont) + 2;
        int roleRowHeight = MeasureLineHeight(AppFonts.Small) + 2;
        int emailRowHeight = MeasureLineHeight(AppFonts.Small) + 4;
        int rowHeight = nameRowHeight + roleRowHeight + emailRowHeight + 16 + 1;

        var rowHost = new Panel
        {
            Height = rowHeight,
            Width = Math.Max(0, technicianRows.ClientSize.Width - 12),
            BackColor = AppColors.Border,
            Padding = new Padding(0, 0, 0, 1),
            Margin = new Padding(0, 0, 0, 1)
        };
        var row = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 3,
            RowCount = 1,
            BackColor = AppColors.Card,
            Padding = new Padding(4, 8, 4, 8),
            Margin = Padding.Empty
        };
        row.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 46));
        row.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        row.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 138));
        var avatarHost = new Panel { Dock = DockStyle.Fill, BackColor = AppColors.Card };
        var initials = GetInitials(person.HoTen);
        var avatar = new Panel
        {
            Size = new Size(36, 36),
            BackColor = AppColors.Highlight
        };
        avatar.Paint += (_, e) =>
        {
            e.Graphics.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            using var brush = new SolidBrush(AppColors.Highlight);
            e.Graphics.FillEllipse(brush, 0, 0, avatar.Width - 1, avatar.Height - 1);
            TextRenderer.DrawText(e.Graphics, initials, AppFonts.Small, avatar.ClientRectangle,
                AppColors.PrimaryHover, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
        };
        avatarHost.Controls.Add(avatar);
        avatarHost.Resize += (_, _) =>
            avatar.Location = new Point((avatarHost.ClientSize.Width - avatar.Width) / 2,
                (avatarHost.ClientSize.Height - avatar.Height) / 2);

        var details = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 3,
            BackColor = AppColors.Card,
            Margin = new Padding(4, 0, 4, 0)
        };
        details.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        details.RowStyles.Add(new RowStyle(SizeType.Absolute, nameRowHeight));
        details.RowStyles.Add(new RowStyle(SizeType.Absolute, roleRowHeight));
        details.RowStyles.Add(new RowStyle(SizeType.Absolute, emailRowHeight));
        var name = CreateTechnicianLabel(person.HoTen, nameFont, AppColors.TextPrimary);
        name.AutoSize = false;
        name.AutoEllipsis = true;
        name.Dock = DockStyle.Fill;
        name.TextAlign = ContentAlignment.MiddleLeft;
        name.Margin = new Padding(0, 1, 0, 1);
        var role = CreateTechnicianLabel(person.VaiTro.ToDisplayName(), AppFonts.Small, AppColors.TextMuted);
        role.AutoSize = false;
        role.AutoEllipsis = true;
        role.Dock = DockStyle.Fill;
        role.TextAlign = ContentAlignment.MiddleLeft;
        role.Margin = new Padding(0, 1, 0, 1);
        Control email = CreateContactControl(person.Email, BuildEmailUri(person.Email), "Chưa có email");
        email.Dock = DockStyle.Fill;
        details.Controls.Add(name, 0, 0);
        details.Controls.Add(role, 0, 1);
        details.Controls.Add(email, 0, 2);

        Control phone = CreateContactControl(person.SoDienThoai, BuildPhoneUri(person.SoDienThoai), "Chưa có SĐT");
        phone.Dock = DockStyle.Fill;
        if (phone is LinkLabel phoneLink) phoneLink.TextAlign = ContentAlignment.MiddleRight;
        else if (phone is Label phoneLabel) phoneLabel.TextAlign = ContentAlignment.MiddleRight;

        row.Controls.Add(avatarHost, 0, 0);
        row.Controls.Add(details, 1, 0);
        row.Controls.Add(phone, 2, 0);
        rowHost.Controls.Add(row);
        return rowHost;
    }

    private Control CreateContactControl(string? value, string? uri, string missingText)
    {
        string text = string.IsNullOrWhiteSpace(value) ? missingText : value.Trim();
        if (uri is null)
            return new Label
            {
                Text = text,
                AutoEllipsis = true,
                AutoSize = false,
                TextAlign = ContentAlignment.MiddleLeft,
                Font = AppFonts.Small,
                ForeColor = AppColors.TextMuted,
                Margin = new Padding(0, 1, 0, 1)
            };

        var link = new LinkLabel
        {
            Text = text,
            Tag = uri,
            AutoEllipsis = true,
            AutoSize = false,
            TextAlign = ContentAlignment.MiddleLeft,
            Font = AppFonts.Small,
            ForeColor = AppColors.TextSecondary,
            LinkColor = AppColors.TextSecondary,
            ActiveLinkColor = AppColors.PrimaryHover,
            VisitedLinkColor = AppColors.TextSecondary,
            LinkBehavior = LinkBehavior.HoverUnderline,
            Margin = new Padding(0, 1, 0, 1)
        };
        link.LinkClicked += OnTechnicianContactClick;
        return link;
    }

    private void ClearContactHost(Panel host)
    {
        while (host.Controls.Count > 0)
        {
            Control control = host.Controls[0];
            host.Controls.RemoveAt(0);
            control.Dispose();
        }
    }

    private void SetContactHost(Panel host, string? value, string? uri, string missingText)
    {
        ClearContactHost(host);
        Control contact = CreateContactControl(value, uri, missingText);
        contact.Dock = DockStyle.Fill;
        host.Controls.Add(contact);
    }

    private static string GetInitials(string name)
    {
        string[] parts = name.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length == 0) return "?";
        return parts.Length == 1
            ? parts[0][0].ToString().ToUpperInvariant()
            : string.Concat(char.ToUpperInvariant(parts[0][0]), char.ToUpperInvariant(parts[^1][0]));
    }

    private static string? BuildEmailUri(string? email)
    {
        if (string.IsNullOrWhiteSpace(email)) return null;
        string value = email.Trim();
        try
        {
            var address = new MailAddress(value);
            return string.Equals(address.Address, value, StringComparison.OrdinalIgnoreCase)
                && Uri.TryCreate("mailto:" + address.Address, UriKind.Absolute, out Uri? uri)
                ? uri.AbsoluteUri
                : null;
        }
        catch (FormatException)
        {
            return null;
        }
    }

    private static string? BuildPhoneUri(string? phone)
    {
        if (string.IsNullOrWhiteSpace(phone)) return null;
        var normalized = new StringBuilder(phone.Length);
        foreach (char character in phone)
        {
            if (char.IsDigit(character)) normalized.Append(character);
            else if (character == '+' && normalized.Length == 0) normalized.Append(character);
        }
        int digitCount = normalized.Length - (normalized.Length > 0 && normalized[0] == '+' ? 1 : 0);
        return digitCount is >= 7 and <= 15 ? "tel:" + normalized : null;
    }

    private void OnTechnicianContactClick(object? sender, LinkLabelLinkClickedEventArgs e)
    {
        if (sender is not LinkLabel { Tag: string value }
            || !Uri.TryCreate(value, UriKind.Absolute, out Uri? uri)
            || uri.Scheme is not ("mailto" or "tel"))
        {
            MessageBox.Show(FindForm(), "Thông tin liên hệ không hợp lệ.", Constants.AppName,
                MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }
        try
        {
            Process.Start(new ProcessStartInfo(uri.AbsoluteUri) { UseShellExecute = true });
        }
        catch (Exception ex) when (ex is Win32Exception or InvalidOperationException)
        {
            MessageBox.Show(FindForm(), "Windows không tìm thấy ứng dụng để mở liên hệ này."
                + Environment.NewLine + ex.Message,
                Constants.AppName, MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
    }

    private async void OnTechnicianViewLoad(object? sender, EventArgs e)
    {
        if (LicenseManager.UsageMode == LicenseUsageMode.Designtime) return;
        await LoadTechnicianPageAsync();
    }

    private async void OnTechnicianRetryClick(object? sender, EventArgs e) =>
        await LoadTechnicianPageAsync();

    private async Task LoadTechnicianPageAsync()
    {
        if (disposed) return;
        technicianCts?.Cancel();
        var cts = new CancellationTokenSource();
        technicianCts = cts;
        int version = ++technicianVersion;
        technicianGardenName.Text = "Đang tải nhà kính...";
        technicianGardenLocation.Text = string.Empty;
        technicianManagerName.Text = string.Empty;
        ClearContactHost(technicianManagerEmailHost);
        ClearContactHost(technicianManagerPhoneHost);
        technicianColleagueCount.Text = "—";
        SetTechnicianRosterState("Đang tải đồng nghiệp...", AppColors.TextMuted, false);

        using BusyOperation busy = AppBusyIndicator.Begin("Đang tải nhà kính và đồng nghiệp...");
        try
        {
            Result<IReadOnlyList<GardenDto>> gardenResult =
                await service.GetGardensAsync(cancellationToken: cts.Token);
            if (!IsTechnicianRequestCurrent(version)) return;
            if (gardenResult.IsFailure)
            {
                bool unassigned = gardenResult.ErrorKind == ResultErrorKind.GreenhouseNotAssigned;
                technicianGardenName.Text = unassigned ? "Chưa được phân công nhà kính" : "Không tải được nhà kính";
                technicianGardenLocation.Text = string.Empty;
                technicianManagerName.Text = string.Empty;
                ClearContactHost(technicianManagerEmailHost);
                ClearContactHost(technicianManagerPhoneHost);
                string message = unassigned
                    ? "Bạn chưa được phân công nhà kính. Liên hệ quản trị viên để được phân công."
                    : gardenResult.Message;
                SetTechnicianRosterState(message, unassigned ? AppColors.TextMuted : AppColors.Error, true);
                return;
            }

            IReadOnlyList<GardenDto> gardens = gardenResult.Data ?? Array.Empty<GardenDto>();
            if (gardens.Count != 1)
            {
                technicianGardenName.Text = "Không xác định được nhà kính";
                technicianGardenLocation.Text = string.Empty;
                technicianManagerName.Text = string.Empty;
                ClearContactHost(technicianManagerEmailHost);
                ClearContactHost(technicianManagerPhoneHost);
                SetTechnicianRosterState(gardens.Count == 0
                    ? "Không tìm thấy nhà kính được phân công. Hãy làm mới hoặc liên hệ quản trị viên."
                    : "Không thể xác định duy nhất nhà kính được phân công. Hãy liên hệ quản trị viên.",
                    AppColors.Error, true);
                return;
            }

            GardenDto garden = gardens[0];
            technicianGardenName.Text = garden.TenNhaKinh;
            technicianGardenLocation.Text = string.IsNullOrWhiteSpace(garden.ViTri)
                ? "Nhà kính #" + garden.NhaKinhID
                : garden.ViTri + "  ·  Nhà kính #" + garden.NhaKinhID;
            if (string.IsNullOrWhiteSpace(garden.TenNguoiQuanLy))
            {
                technicianManagerName.Text = "Chưa chỉ định";
                ClearContactHost(technicianManagerEmailHost);
                ClearContactHost(technicianManagerPhoneHost);
            }
            else
            {
                technicianManagerName.Text = garden.TenNguoiQuanLy;
                SetContactHost(technicianManagerEmailHost, garden.EmailNguoiQuanLy,
                    BuildEmailUri(garden.EmailNguoiQuanLy), "Chưa có email");
                SetContactHost(technicianManagerPhoneHost, garden.SoDienThoaiNguoiQuanLy,
                    BuildPhoneUri(garden.SoDienThoaiNguoiQuanLy), "Chưa có SĐT");
            }

            Result<IReadOnlyList<GardenStaffItem>> colleagueResult =
                await service.GetTechnicianColleaguesAsync(
                    garden.NhaKinhID, 1, RelatedPageSize, cts.Token);
            if (!IsTechnicianRequestCurrent(version)) return;
            if (colleagueResult.IsFailure)
            {
                SetTechnicianRosterState(colleagueResult.Message, AppColors.Error, true);
                return;
            }

            ShowTechnicianColleagues(colleagueResult.Data ?? Array.Empty<GardenStaffItem>());
        }
        catch (OperationCanceledException)
        {
            // A newer refresh or disposal superseded this request.
        }
        finally
        {
            if (ReferenceEquals(technicianCts, cts)) technicianCts = null;
            cts.Dispose();
        }
    }

    private bool IsTechnicianRequestCurrent(int version) =>
        !disposed && version == technicianVersion;

    private void SetTechnicianRosterState(string text, Color color, bool showRetry)
    {
        technicianStateLabel.Text = text;
        technicianStateLabel.ForeColor = color;
        technicianColleagueCount.Text = "—";
        btnTechnicianRetry.Visible = showRetry;
        technicianRows.Visible = false;
        technicianStatePanel.Visible = true;
    }

    private void ShowTechnicianColleagues(IReadOnlyList<GardenStaffItem> colleagues)
    {
        while (technicianRows.Controls.Count > 0)
        {
            Control row = technicianRows.Controls[0];
            technicianRows.Controls.RemoveAt(0);
            row.Dispose();
        }

        technicianColleagueCount.Text = colleagues.Count + " người";
        if (colleagues.Count == 0)
        {
            SetTechnicianRosterState("Chưa có đồng nghiệp kỹ thuật viên khác được phân công nhà kính này.",
                AppColors.TextMuted, false);
            technicianColleagueCount.Text = "0 người";
            return;
        }

        foreach (GardenStaffItem colleague in colleagues)
            technicianRows.Controls.Add(BuildTechnicianRow(colleague));
        OnTechnicianRowsResize(technicianRows, EventArgs.Empty);
        technicianStatePanel.Visible = false;
        technicianRows.Visible = true;
    }

    private void OnTechnicianRowsResize(object? sender, EventArgs e)
    {
        if (technicianRows is null) return;
        int width = Math.Max(220, technicianRows.ClientSize.Width - 12);
        foreach (Control row in technicianRows.Controls) row.Width = width;
    }

    private static Label CreateNoticeLabel() => new()
    {
        Dock = DockStyle.Top,
        AutoSize = true,
        Visible = false,
        Font = AppFonts.Body,
        ForeColor = AppColors.TextSecondary,
        BackColor = AppColors.Highlight,
        Padding = new Padding(12, 8, 12, 8)
    };

    private static void ShowNotice(Label label, string text, bool success)
    {
        if (string.IsNullOrWhiteSpace(text)) { label.Visible = false; label.Text = string.Empty; return; }
        label.Text = text;
        label.ForeColor = success ? AppColors.TextSecondary : AppColors.Error;
        label.BackColor = success ? AppColors.Highlight : Color.FromArgb(253, 236, 236);
        label.Visible = true;
    }

    private static TabControl? FindTabControl(Control parent)
    {
        foreach (Control child in parent.Controls)
        {
            if (child is TabControl found) return found;
            TabControl? nested = FindTabControl(child);
            if (nested is not null) return nested;
        }
        return null;
    }

    private IEnumerable<RelatedGroup> AllGroups()
    {
        yield return staffGroup;
        yield return seasonGroup;
        yield return deviceGroup;
        yield return taskGroup;
    }

    private bool IsRelatedTabActive => tabs is not null && tabs.SelectedIndex == 1;

    // ================================================================ danh sách nhà kính

    /// <summary>Được Dashboard gọi khi quay lại trang sau thay đổi từ Nhân viên.</summary>
    public async Task RefreshAsync()
    {
        if (AppSession.IsTechnician)
        {
            await LoadTechnicianPageAsync();
            return;
        }

        await LoadGardensAsync();
        if (disposed || !isGlobalAdmin) return;
        // LoadGardensAsync giữ nhóm liên quan nếu ID không đổi; phân công có thể đã đổi ở Nhân viên.
        CancelRelated();
        relatedGardenId = null;
        ResetRelatedGroups();
        if (selected is not null && IsRelatedTabActive) StartRelatedLoad();
    }

    private async void OnViewLoad(object? sender, EventArgs e)
    {
        if (LicenseManager.UsageMode == LicenseUsageMode.Designtime) return;
        await LoadGardensAsync();
    }

    private void OnSearchTextChanged(object? sender, EventArgs e)
    {
        searchTimer.Stop();
        searchTimer.Start(); // chờ người dùng ngừng gõ rồi mới tải
    }

    private async void OnSearchTimerTick(object? sender, EventArgs e)
    {
        searchTimer.Stop();
        ShowNotice(lblListNotice, string.Empty, true);
        await LoadGardensAsync();
    }

    private async void OnRefreshClick(object? sender, EventArgs e)
    {
        ShowNotice(lblListNotice, string.Empty, true);
        await LoadGardensAsync();
    }

    private async void OnListRetry(object? sender, EventArgs e) => await LoadGardensAsync();

    /// <summary>
    /// Tải lại danh sách. <paramref name="preferId"/> là nhà kính cần chọn sau khi tải (ví dụ bản ghi vừa thêm);
    /// nếu không có thì giữ lựa chọn hiện tại. Yêu cầu cũ bị hủy khi có yêu cầu mới.
    /// </summary>
    private async Task LoadGardensAsync(int? preferId = null)
    {
        if (disposed) return;
        using BusyOperation busy = AppBusyIndicator.Begin("Đang tải danh sách nhà kính...");
        listCts?.Cancel();
        var cts = new CancellationTokenSource();
        listCts = cts;
        int version = ++listVersion;
        int? keepId = preferId ?? selected?.NhaKinhID;
        string keyword = searchBox.SearchText.Trim();

        SetListLoading(true);
        listPane.ShowLoading("Đang tải danh sách nhà kính...");
        try
        {
            Result<IReadOnlyList<GardenDto>> result = await service.GetGardensAsync(
                keyword.Length == 0 ? null : keyword, cts.Token);
            if (disposed || version != listVersion) return;

            suppressSelection = true;
            try
            {
                if (result.IsFailure)
                {
                    listPane.Clear();
                    listPane.ShowError(result.Message);
                }
                else
                {
                    IReadOnlyList<GardenDto> data = result.Data ?? Array.Empty<GardenDto>();
                    var rows = new List<DataRowItem>(data.Count);
                    foreach (GardenDto garden in data)
                        rows.Add(new DataRowItem(new[]
                        {
                            "#" + garden.NhaKinhID, // schema chỉ có ID: hiển thị ID, không tạo mã giả
                            garden.TenNhaKinh,
                            string.IsNullOrWhiteSpace(garden.ViTri) ? "—" : garden.ViTri!,
                            string.IsNullOrWhiteSpace(garden.TenNguoiQuanLy) ? "Chưa chỉ định" : garden.TenNguoiQuanLy!,
                            string.IsNullOrWhiteSpace(garden.TenNhanVienDuocPhanCong)
                                ? "Chưa phân công"
                                : garden.TenNhanVienDuocPhanCong!
                        }, garden));
                    listPane.SetRows(rows, EmptyListMessage(keyword));
                    bool found = keepId.HasValue &&
                        listPane.SelectWhere(tag => tag is GardenDto g && g.NhaKinhID == keepId.Value);
                    if (!found) listPane.ClearSelection();
                }
            }
            finally
            {
                suppressSelection = false;
            }
            HandleSelectionChange();
        }
        catch (OperationCanceledException)
        {
            // Có yêu cầu mới hơn hoặc màn hình đang đóng.
        }
        catch (Exception)
        {
            if (!disposed && version == listVersion)
            {
                suppressSelection = true;
                try { listPane.Clear(); }
                finally { suppressSelection = false; }
                listPane.ShowError("Không thể tải danh sách nhà kính. Vui lòng thử lại.");
                HandleSelectionChange();
            }
        }
        finally
        {
            if (ReferenceEquals(listCts, cts)) listCts = null;
            cts.Dispose();
            if (!disposed && version == listVersion) SetListLoading(false);
        }
    }

    private string EmptyListMessage(string keyword)
    {
        if (keyword.Length > 0) return "Không tìm thấy nhà kính phù hợp với từ khóa.";
        return isGlobalAdmin
            ? "Chưa có nhà kính nào. Chọn \"Thêm nhà kính\" để tạo mới."
            : "Chưa có nhà kính nào.";
    }

    private void SetListLoading(bool loading)
    {
        listLoading = loading;
        btnRefresh.Enabled = !loading;
        UpdateListButtons();
    }

    private void UpdateListButtons()
    {
        btnAdd.Enabled = isGlobalAdmin && !listLoading && selected is null;
        bool canEditSelected = selected is not null
            && (isGlobalAdmin || (isScopedAdmin && selected.NhaKinhID == AppSession.CurrentUser?.NhaKinhID));
        btnEdit.Enabled = canManage && !listLoading && canEditSelected;
    }

    private void OnListSelectionChanged(object? sender, EventArgs e)
    {
        if (suppressSelection || disposed) return;
        HandleSelectionChange();
    }

    private void HandleSelectionChange()
    {
        GardenDto? next = listPane.SelectedTag as GardenDto;
        bool sameGarden = next is not null && selected is not null && next.NhaKinhID == selected.NhaKinhID;
        selected = next;
        UpdateListButtons();
        if (!isGlobalAdmin) return;
        UpdateRelatedHeader();
        if (sameGarden) return; // cùng nhà kính (ví dụ sau khi làm mới/sửa tên): giữ dữ liệu liên quan

        CancelRelated();
        relatedGardenId = null;
        ShowNotice(lblRelatedNotice, string.Empty, true);
        ResetRelatedGroups();
        if (selected is not null && IsRelatedTabActive)
        {
            relatedTimer.Stop();
            relatedTimer.Start(); // đổi lựa chọn nhanh: chỉ tải khi dừng lại
        }
    }

    private async void OnListCellDoubleClick(object? sender, DataGridViewCellEventArgs e)
    {
        if (disposed || listLoading || e.RowIndex < 0
            || listPane.Grid.Rows[e.RowIndex].Tag is not GardenDto garden)
            return;

        using BusyOperation busy = AppBusyIndicator.Begin("Đang tải chi tiết nhà kính...");
        Result<GardenDto> result = await service.GetGardenAsync(garden.NhaKinhID);
        if (disposed) return;
        GardenDto? detail = result.Data;
        if (result.IsFailure || detail is null)
        {
            Warn(string.IsNullOrWhiteSpace(result.Message)
                ? "Không thể tải chi tiết nhà kính. Vui lòng thử lại."
                : result.Message);
            return;
        }

        using var dialog = new GardenDetailsDialog(detail);
        dialog.ShowDialog(FindForm());
    }

    private void OnAddClick(object? sender, EventArgs e)
    {
        if (listLoading || !isGlobalAdmin) return;
        OpenGardenDialog(null);
    }

    private void OnEditClick(object? sender, EventArgs e)
    {
        if (listLoading || selected is null) return;
        OpenGardenDialog(selected.NhaKinhID);
    }

    private async void OpenGardenDialog(int? greenhouseId)
    {
        if (!AuthorizationService.HasPermission(Permission.ManageGreenhouses)
            || (greenhouseId is null && !isGlobalAdmin)
            || (greenhouseId is int id && !AuthorizationService.CanAccessGreenhouse(id)))
        {
            Warn("Bạn không có quyền thực hiện thao tác này.");
            return;
        }
        int? savedId = null;
        string message = string.Empty;
        try
        {
            using GardenDialog dialog = greenhouseId.HasValue
                ? new GardenDialog(greenhouseId.Value)
                : new GardenDialog();
            if (dialog.ShowDialog(FindForm()) != DialogResult.OK) return; // Hủy: không đổi gì
            savedId = dialog.SavedGardenId;
            message = dialog.SuccessMessage;
        }
        catch (UnauthorizedAccessException)
        {
            Warn("Bạn không có quyền thực hiện thao tác này.");
            return;
        }
        if (disposed) return;
        ShowNotice(lblListNotice, string.IsNullOrWhiteSpace(message)
            ? (greenhouseId.HasValue ? "Đã cập nhật nhà kính." : "Đã thêm nhà kính.") : message, true);
        // Thêm: chọn bản ghi mới; sửa: giữ bản ghi đang sửa.
        await LoadGardensAsync(savedId ?? greenhouseId);
    }

    // ================================================================ thông tin liên quan

    private void UpdateRelatedHeader()
    {
        if (selected is null)
        {
            lblRelatedName.Text = "Chưa chọn nhà kính";
            lblRelatedMeta.Text = "Chọn một nhà kính ở tab \"Danh sách nhà kính\" để xem nhân viên, mùa vụ, thiết bị và công việc liên quan.";
        }
        else
        {
            lblRelatedName.Text = "Nhà kính: " + selected.TenNhaKinh + "  (#" + selected.NhaKinhID + ")";
            lblRelatedMeta.Text = "Vị trí: " + (string.IsNullOrWhiteSpace(selected.ViTri) ? "—" : selected.ViTri)
                + "     Người quản lý: " + (string.IsNullOrWhiteSpace(selected.TenNguoiQuanLy) ? "Chưa chỉ định" : selected.TenNguoiQuanLy);
        }
        btnRelatedRefresh.Enabled = selected is not null;
        UpdateAssignButtons();
    }

    private void ResetRelatedGroups()
    {
        foreach (RelatedGroup group in AllGroups())
        {
            group.Pane.Clear();
            group.SetCount(null, RelatedPageSize);
            if (selected is null) group.Pane.ShowMessage("Chọn một nhà kính để xem dữ liệu.");
            else group.Pane.ShowLoading("Đang tải...");
        }
        UpdateAssignButtons();
    }

    private void CancelRelated()
    {
        relatedVersion++;           // kết quả đang bay sẽ bị bỏ
        relatedCts?.Cancel();
        relatedCts = null;
    }

    private void OnTabChanged(object? sender, EventArgs e)
    {
        if (disposed || !IsRelatedTabActive || selected is null) return;
        if (relatedGardenId != selected.NhaKinhID)
        {
            relatedTimer.Stop();
            StartRelatedLoad();
        }
    }

    private void OnRelatedTimerTick(object? sender, EventArgs e)
    {
        relatedTimer.Stop();
        if (disposed || !IsRelatedTabActive || selected is null) return;
        if (relatedGardenId != selected.NhaKinhID) StartRelatedLoad();
    }

    private void OnRelatedRefreshClick(object? sender, EventArgs e) => StartRelatedLoad();

    private void OnGroupRetry(object? sender, EventArgs e)
    {
        if (relatedGardenId is null || relatedCts is null) { StartRelatedLoad(); return; }
        foreach (RelatedKind kind in Enum.GetValues<RelatedKind>())
            if (ReferenceEquals(sender, GroupFor(kind).Pane)) { _ = LoadGroupAsync(kind); return; }
    }

    private RelatedGroup GroupFor(RelatedKind kind) => kind switch
    {
        RelatedKind.Staff => staffGroup,
        RelatedKind.Seasons => seasonGroup,
        RelatedKind.Devices => deviceGroup,
        _ => taskGroup
    };

    /// <summary>Bắt đầu tải cả bốn nhóm cho nhà kính đang chọn; hủy mọi yêu cầu của lần tải trước.</summary>
    private void StartRelatedLoad()
    {
        if (disposed || selected is null) return;
        CancelRelated();
        relatedCts = new CancellationTokenSource();
        relatedGardenId = selected.NhaKinhID;
        UpdateRelatedHeader();
        foreach (RelatedKind kind in Enum.GetValues<RelatedKind>())
            _ = LoadGroupAsync(kind); // LoadGroupAsync tự xử lý mọi lỗi
    }

    private bool IsRelatedCurrent(int version, int gardenId) =>
        !disposed && version == relatedVersion && relatedGardenId == gardenId;

    private async Task LoadGroupAsync(RelatedKind kind)
    {
        if (relatedGardenId is not int gardenId || relatedCts is null) return;
        using BusyOperation busy = AppBusyIndicator.Begin("Đang tải thông tin liên quan...");
        CancellationToken ct = relatedCts.Token;
        int version = relatedVersion;
        RelatedGroup group = GroupFor(kind);
        group.Pane.Clear();
        group.SetCount(null, RelatedPageSize);
        group.Pane.ShowLoading("Đang tải...");
        UpdateAssignButtons();

        switch (kind)
        {
            case RelatedKind.Staff:
                await ApplyGroupAsync<GardenStaffItem>(kind, gardenId, version,
                    () => service.GetEmployeesAsync(gardenId, 1, RelatedPageSize, ct), ToStaffRow,
                    "Nhà kính này chưa có nhân viên.");
                break;
            case RelatedKind.Seasons:
                await ApplyGroupAsync<GardenSeasonItem>(kind, gardenId, version,
                    () => service.GetSeasonsAsync(gardenId, 1, RelatedPageSize, ct), ToSeasonRow,
                    "Nhà kính này chưa có mùa vụ.");
                break;
            case RelatedKind.Devices:
                await ApplyGroupAsync<GardenDeviceItem>(kind, gardenId, version,
                    () => service.GetDevicesAsync(gardenId, 1, RelatedPageSize, ct), ToDeviceRow,
                    "Nhà kính này chưa có thiết bị.");
                break;
            default:
                await ApplyGroupAsync<GardenTaskItem>(kind, gardenId, version,
                    () => service.GetTasksAsync(gardenId, 1, RelatedPageSize, ct), ToTaskRow,
                    "Nhà kính này chưa có công việc.");
                break;
        }
    }

    private async Task ApplyGroupAsync<T>(RelatedKind kind, int gardenId, int version,
        Func<Task<Result<IReadOnlyList<T>>>> request, Func<T, DataRowItem> toRow, string emptyText)
    {
        RelatedGroup group = GroupFor(kind);
        try
        {
            Result<IReadOnlyList<T>> result = await request();
            if (!IsRelatedCurrent(version, gardenId)) return; // nhà kính khác đã được chọn: bỏ kết quả
            if (result.IsFailure)
            {
                group.Pane.Clear();
                group.SetCount(null, RelatedPageSize);
                group.Pane.ShowError(result.Message);
                return;
            }
            IReadOnlyList<T> items = result.Data ?? Array.Empty<T>();
            var rows = new List<DataRowItem>(items.Count);
            foreach (T item in items) rows.Add(toRow(item));
            group.Pane.SetRows(rows, emptyText);
            group.SetCount(items.Count, RelatedPageSize);
        }
        catch (OperationCanceledException)
        {
            // Bị hủy vì đổi nhà kính hoặc đóng màn hình.
        }
        catch (Exception)
        {
            if (IsRelatedCurrent(version, gardenId))
            {
                group.Pane.Clear();
                group.Pane.ShowError("Không thể tải dữ liệu. Vui lòng thử lại.");
            }
        }
        finally
        {
            if (!disposed) UpdateAssignButtons();
        }
    }

    private static DataRowItem ToStaffRow(GardenStaffItem item) => new(new[]
    {
        item.HoTen,
        item.VaiTro.ToDisplayName(),
        string.IsNullOrWhiteSpace(item.Email) ? "—" : item.Email!,
        string.IsNullOrWhiteSpace(item.SoDienThoai) ? "—" : item.SoDienThoai!,
        item.TrangThai ? "Hoạt động" : "Đã khóa"
    }, item);

    private static DataRowItem ToSeasonRow(GardenSeasonItem item) => new(new[]
    {
        item.TenCay,
        item.NgayBatDau.ToString("dd/MM/yyyy"),
        item.NgayKetThuc?.ToString("dd/MM/yyyy") ?? "—",
        item.TrangThai
    }, item);

    private static DataRowItem ToDeviceRow(GardenDeviceItem item) => new(new[]
    {
        item.TenThietBi,
        item.LoaiThietBi,
        string.IsNullOrWhiteSpace(item.ViTriLapDat) ? "—" : item.ViTriLapDat!,
        item.MaArduino,
        item.TrangThaiKetNoi
    }, item);

    private static DataRowItem ToTaskRow(GardenTaskItem item) => new(new[]
    {
        item.TieuDe,
        item.TenNguoiTao,
        item.TenNguoiNhan,
        FormatTime(item.HanHoanThanh),
        item.TrangThai,
        item.TrangThaiDuyet
    }, item);

    /// <summary>Thời điểm lưu theo UTC trong database; hiển thị theo giờ máy người dùng.</summary>
    private static string FormatTime(object? value) => value switch
    {
        DateTime dt => (dt.Kind == DateTimeKind.Utc ? dt.ToLocalTime() : dt).ToString("dd/MM/yyyy HH:mm"),
        DateTimeOffset offset => offset.LocalDateTime.ToString("dd/MM/yyyy HH:mm"),
        _ => "—"
    };

    // ================================================================ phân công nhân viên

    private void OnStaffSelectionChanged(object? sender, EventArgs e)
    {
        if (!disposed) UpdateAssignButtons();
    }

    private void UpdateAssignButtons()
    {
        bool manage = canManage && !assignBusy;
        btnAssign.Enabled = manage && selected is not null;
        var technician = staffGroup.Pane.SelectedTag as GardenStaffItem;
        btnUnassign.Enabled = manage && selected is not null && relatedGardenId == selected.NhaKinhID
            && technician is { VaiTro: RoleEnum.Technician };
    }

    private void OnAssignClick(object? sender, EventArgs e)
    {
        if (assignBusy || selected is null) return;
        if (!AuthorizationService.HasPermission(Permission.ManageGreenhouses))
        {
            Warn("Bạn không có quyền thực hiện thao tác này.");
            return;
        }
        GardenDto garden = selected;
        string message;
        assignBusy = true;
        UpdateAssignButtons();
        try
        {
            using var dialog = new PlotAssignDialog(garden.NhaKinhID, garden.TenNhaKinh);
            if (dialog.ShowDialog(FindForm()) != DialogResult.OK) return;
            message = dialog.ResultMessage;
        }
        catch (UnauthorizedAccessException)
        {
            Warn("Bạn không có quyền thực hiện thao tác này.");
            return;
        }
        finally
        {
            assignBusy = false;
            if (!disposed) UpdateAssignButtons();
        }
        if (disposed) return;
        ReloadRelatedAfterChange(garden.NhaKinhID, message, "Đã cập nhật phân công kỹ thuật viên.");
    }

    private async void OnUnassignClick(object? sender, EventArgs e)
    {
        if (assignBusy || selected is null) return;
        if (!AuthorizationService.HasPermission(Permission.ManageGreenhouses))
        {
            Warn("Bạn không có quyền thực hiện thao tác này.");
            return;
        }
        if (staffGroup.Pane.SelectedTag is not GardenStaffItem technician || technician.VaiTro != RoleEnum.Technician)
        {
            Warn("Hãy chọn một kỹ thuật viên trong danh sách nhân viên.");
            return;
        }
        GardenDto garden = selected;
        DialogResult confirm = MessageBox.Show(FindForm(),
            "Gỡ phân công kỹ thuật viên \"" + technician.HoTen + "\" khỏi nhà kính \"" + garden.TenNhaKinh + "\"?\n\n"
            + "Kỹ thuật viên sẽ không còn thuộc nhà kính này.",
            Constants.AppName, MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2);
        if (confirm != DialogResult.Yes) return;

        using BusyOperation busy = AppBusyIndicator.Begin("Đang gỡ phân công kỹ thuật viên...");
        assignBusy = true;
        UpdateAssignButtons();
        ShowNotice(lblRelatedNotice, "Đang gỡ phân công...", true);
        var cts = new CancellationTokenSource();
        assignCts = cts;
        try
        {
            Result<AssignmentOutcome> result = await service.UnassignTechnicianAsync(
                garden.NhaKinhID, technician.NguoiDungID, cts.Token);
            if (disposed) return;
            if (result.IsFailure)
            {
                ShowNotice(lblRelatedNotice, result.Message, false);
                Warn(result.Message);
                return;
            }
            ReloadRelatedAfterChange(garden.NhaKinhID, result.Message, "Đã gỡ phân công kỹ thuật viên.");
        }
        catch (OperationCanceledException)
        {
            // Màn hình đang đóng.
        }
        catch (Exception)
        {
            if (!disposed)
            {
                const string failure = "Không thể gỡ phân công. Hãy làm mới để kiểm tra kết quả.";
                ShowNotice(lblRelatedNotice, failure, false);
                Warn(failure);
            }
        }
        finally
        {
            if (ReferenceEquals(assignCts, cts)) assignCts = null;
            cts.Dispose();
            assignBusy = false;
            if (!disposed) UpdateAssignButtons();
        }
    }

    /// <summary>Sau khi phân công/gỡ thành công: báo thành công và tải lại bốn nhóm nếu vẫn đang xem nhà kính đó.</summary>
    private void ReloadRelatedAfterChange(int gardenId, string message, string fallbackMessage)
    {
        ShowNotice(lblRelatedNotice, string.IsNullOrWhiteSpace(message) ? fallbackMessage : message, true);
        if (selected?.NhaKinhID == gardenId) StartRelatedLoad();
    }

    private void Warn(string message) =>
        MessageBox.Show(FindForm(), message, Constants.AppName, MessageBoxButtons.OK, MessageBoxIcon.Warning);

    // ================================================================ giải phóng

    /// <summary>Được Dispose() gọi: hủy tác vụ đang chạy, dừng timer và gỡ event.</summary>
    private void ReleaseResources()
    {
        if (disposed) return;
        disposed = true;

        searchTimer.Stop();
        relatedTimer.Stop();
        listCts?.Cancel();
        relatedCts?.Cancel();
        assignCts?.Cancel();
        technicianCts?.Cancel();

        searchBox.SearchTextChanged -= OnSearchTextChanged;
        searchTimer.Tick -= OnSearchTimerTick;
        btnRefresh.Click -= OnRefreshClick;
        btnAdd.Click -= OnAddClick;
        btnEdit.Click -= OnEditClick;
        listPane.Grid.SelectionChanged -= OnListSelectionChanged;
        if (isScopedAdmin) listPane.Grid.CellDoubleClick -= OnListCellDoubleClick;
        listPane.RetryClicked -= OnListRetry;
        relatedTimer.Tick -= OnRelatedTimerTick;
        btnRelatedRefresh.Click -= OnRelatedRefreshClick;
        btnAssign.Click -= OnAssignClick;
        btnUnassign.Click -= OnUnassignClick;
        staffGroup.Pane.Grid.SelectionChanged -= OnStaffSelectionChanged;
        foreach (RelatedGroup group in AllGroups()) group.Pane.RetryClicked -= OnGroupRetry;
        if (tabs is not null) tabs.SelectedIndexChanged -= OnTabChanged;
        Load -= OnViewLoad;
        Load -= OnTechnicianViewLoad;
        if (btnTechnicianRetry is not null) btnTechnicianRetry.Click -= OnTechnicianRetryClick;

        searchTimer.Dispose();
        relatedTimer.Dispose();
        listCts = null;
        relatedCts = null;
        assignCts = null;
        technicianCts = null;
    }

    // ================================================================ nhóm dữ liệu liên quan

    private sealed class RelatedGroup
    {
        private readonly Label title;
        private readonly FlowLayoutPanel buttons;
        private readonly string baseTitle;

        public CardPanel Card { get; }
        public DataPane Pane { get; }

        public RelatedGroup(string baseTitle, string[] columns)
        {
            this.baseTitle = baseTitle;
            Card = new CardPanel { Dock = DockStyle.Fill, Padding = new Padding(14), Margin = new Padding(0, 0, 12, 12) };
            Pane = new DataPane(columns) { Dock = DockStyle.Fill };
            title = new Label
            {
                Text = baseTitle,
                Dock = DockStyle.Fill,
                Font = AppFonts.CardTitle,
                ForeColor = AppColors.TextPrimary,
                TextAlign = ContentAlignment.MiddleLeft,
                AutoEllipsis = true
            };
            buttons = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                WrapContents = false,
                FlowDirection = FlowDirection.LeftToRight,
                Margin = Padding.Empty,
                BackColor = AppColors.Card
            };
            var header = new TableLayoutPanel
            {
                Dock = DockStyle.Top,
                Height = 48,
                ColumnCount = 2,
                RowCount = 1,
                BackColor = AppColors.Card
            };
            header.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            header.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            header.Controls.Add(title, 0, 0);
            header.Controls.Add(buttons, 1, 0);
            Card.Controls.Add(Pane);   // Fill trước, rồi Top
            Card.Controls.Add(header);
        }

        public void AddButton(AppButton button, int width)
        {
            button.Width = width;
            button.Height = 36;
            button.Margin = new Padding(8, 4, 0, 4);
            buttons.Controls.Add(button);
        }

        public void SetCount(int? count, int limit) =>
            title.Text = count is null ? baseTitle
                : baseTitle + " (" + count + (count >= limit ? "+" : string.Empty) + ")";
    }
}

/// <summary>Một dòng của <see cref="DataPane"/>: các ô hiển thị và đối tượng dữ liệu gốc (Tag).</summary>
internal readonly record struct DataRowItem(string[] Cells, object? Tag);

/// <summary>
/// Bảng chỉ đọc kèm lớp trạng thái phủ lên: đang tải, chưa có dữ liệu, lỗi tải (có nút Thử lại).
/// Dùng chung cho màn hình Nhà kính và hộp thoại phân công.
/// </summary>
internal sealed class DataPane : Panel
{
    private readonly Panel overlay = new() { Dock = DockStyle.Fill, BackColor = AppColors.Card };
    private readonly Label message = new()
    {
        Dock = DockStyle.Fill,
        Font = AppFonts.Body,
        TextAlign = ContentAlignment.MiddleCenter,
        BackColor = AppColors.Card,
        Padding = new Padding(16)
    };
    private readonly Panel retryHost = new() { Dock = DockStyle.Bottom, Height = 64, BackColor = AppColors.Card, Visible = false };
    private readonly AppButton retry = new() { Text = "Thử lại", Kind = ButtonKind.Secondary, Width = 120 };

    public AppDataGridView Grid { get; }

    /// <summary>Người dùng bấm "Thử lại" sau lỗi tải.</summary>
    public event EventHandler? RetryClicked;

    public DataPane(string[] columns)
    {
        Grid = ViewLayout.Grid(columns);
        Grid.Dock = DockStyle.Fill;
        Grid.ToggleSelectionOnClick = true;
        retryHost.Controls.Add(retry);
        retryHost.Resize += OnRetryHostResize;
        retry.Click += OnRetryClick;
        overlay.Controls.Add(message);   // Fill trước, rồi Bottom
        overlay.Controls.Add(retryHost);
        Controls.Add(Grid);
        Controls.Add(overlay);
        overlay.BringToFront();
        OnRetryHostResize(retryHost, EventArgs.Empty);
    }

    /// <summary>Dòng đang chọn (Tag) hoặc null nếu chưa chọn.</summary>
    public object? SelectedTag => Grid.SelectedRows.Count == 1 ? Grid.SelectedRows[0].Tag : null;

    public void ShowLoading(string text) => ShowOverlay(text, AppColors.TextSecondary, false);
    public void ShowMessage(string text) => ShowOverlay(text, AppColors.TextMuted, false);
    public void ShowError(string text) => ShowOverlay(text, AppColors.Error, true);

    public void Clear() => Grid.Rows.Clear();

    public void SetRows(IReadOnlyList<DataRowItem> rows, string emptyText)
    {
        Grid.Rows.Clear();
        foreach (DataRowItem row in rows)
        {
            int index = Grid.Rows.Add((object[])row.Cells);
            Grid.Rows[index].Tag = row.Tag;
        }
        if (rows.Count == 0)
        {
            ShowMessage(emptyText);
            return;
        }
        overlay.Visible = false;
    }

    public bool SelectWhere(Func<object?, bool> predicate)
    {
        foreach (DataGridViewRow row in Grid.Rows)
        {
            if (!predicate(row.Tag)) continue;
            Grid.ClearSelection();
            row.Selected = true;
            Grid.CurrentCell = row.Cells[0];
            try { Grid.FirstDisplayedScrollingRowIndex = row.Index; }
            catch (InvalidOperationException) { /* bảng chưa hiển thị: bỏ qua việc cuộn */ }
            return true;
        }
        return false;
    }

    public void ClearSelection()
    {
        Grid.CurrentCell = null;
        Grid.ClearSelection();
    }

    private void ShowOverlay(string text, Color color, bool canRetry)
    {
        message.Text = text;
        message.ForeColor = color;
        retryHost.Visible = canRetry;
        overlay.Visible = true;
        overlay.BringToFront();
    }

    private void OnRetryClick(object? sender, EventArgs e) => RetryClicked?.Invoke(this, EventArgs.Empty);

    private void OnRetryHostResize(object? sender, EventArgs e)
    {
        retry.Left = Math.Max(0, (retryHost.ClientSize.Width - retry.Width) / 2);
        retry.Top = 12;
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            retryHost.Resize -= OnRetryHostResize;
            retry.Click -= OnRetryClick;
        }
        base.Dispose(disposing);
    }
}
