using System;
using System.Collections.Generic;
using System.Drawing;
using System.Threading.Tasks;
using System.Windows.Forms;
using ClosedXML.Excel;
using SmartFarm.Core.Common;
using SmartFarm.Data.Repositories;
using SmartFarm.UI.Controls;
using SmartFarm.UI.Theme;

namespace SmartFarm.Dashboard.Views;

public partial class StatisticsView : UserControl
{
    private sealed record SeasonFilterItem(long? MaMuaVu)
    {
        public override string ToString()
        {
            return MaMuaVu.HasValue ? $"Mùa vụ {MaMuaVu.Value}" : "Tất cả";
        }
    }

    public StatisticsView()
    {
        FeaturePage.Demand(Permission.ViewReports);
        InitializeComponent();
        FeaturePage.Attach(this, "Báo cáo & thống kê", "Tổng hợp dữ liệu trong phạm vi nhà kính được phân quyền.",
            new FeatureTab("Sản lượng & hiệu quả mùa vụ", CreateSeasonSummarySection()),
            new FeatureTab("Chi phí", CreateCostSection()),
            new FeatureTab("Cảnh báo", CreateAlertSection()));
    }

    private static Control CreateAlertSection()
    {
        var card = new CardPanel { Dock = DockStyle.Fill, Padding = new Padding(16), Margin = Padding.Empty };
        var layout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 3,
            BackColor = AppColors.Card,
            Margin = Padding.Empty
        };
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 50));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 48));

        var notice = new Label
        {
            Dock = DockStyle.Fill,
            Text = "Danh sách cảnh báo trong phạm vi nhà kính được phân quyền.",
            Font = AppFonts.Body,
            ForeColor = AppColors.TextSecondary,
            BackColor = AppColors.Highlight,
            TextAlign = ContentAlignment.MiddleLeft,
            Padding = new Padding(12, 0, 12, 0)
        };
        var grid = ViewLayout.Grid(
            "Cảm biến", "Thiết bị", "Giá trị", "Mức độ", "Trạng thái", "Người xử lý", "SĐT",
            "Thời gian tạo", "Thời gian xử lý");
        grid.ReadOnly = true;
        grid.AllowUserToAddRows = false;
        grid.AllowUserToDeleteRows = false;

        var toolbar = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.LeftToRight };
        var reload = new Button { Text = "Tải lại", Width = 90, Height = 32 };
        toolbar.Controls.Add(reload);

        layout.Controls.Add(notice, 0, 0);
        layout.Controls.Add(grid, 0, 1);
        layout.Controls.Add(toolbar, 0, 2);
        card.Controls.Add(layout);

        var currentRows = new List<AlertReportRow>();
        async Task LoadAlerts()
        {
            try
            {
                List<AlertReportRow> rows = await Task.Run(() => new AlertRepository().GetAlertReportRows());
                if (card.IsDisposed) return;
                currentRows.Clear();
                currentRows.AddRange(rows);
                ApplyStatusFilter();
            }
            catch (Exception ex)
            {
                if (!card.IsDisposed)
                    MessageBox.Show(card.FindForm(), $"Không thể tải dữ liệu cảnh báo:\n{ex.Message}",
                        "Lỗi dữ liệu", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        void ApplyStatusFilter()
        {
            grid.Rows.Clear();
            foreach (AlertReportRow alert in currentRows)
            {
                string displayStatus = MapAlertStatus(alert.Status);
                grid.Rows.Add(
                    string.IsNullOrWhiteSpace(alert.SensorType) ? "Cảm biến" : alert.SensorType,
                    alert.DeviceName ?? "",
                    $"{alert.MeasuredValue:#,##0.00}{(string.IsNullOrWhiteSpace(alert.Unit) ? "" : " " + alert.Unit)}",
                    alert.Severity,
                    displayStatus,
                    string.IsNullOrWhiteSpace(alert.ProcessorName) ? "Chưa xử lý" : alert.ProcessorName,
                    alert.ProcessorPhone,
                    alert.CreatedAt.ToLocalTime().ToString("dd/MM/yyyy HH:mm"),
                    alert.ProcessedAt?.ToLocalTime().ToString("dd/MM/yyyy HH:mm") ?? "");
            }
        }

        static string MapAlertStatus(string status) => status.Trim().ToLowerInvariant() switch
        {
            "chua_xu_ly" => "Chưa xử lý",
            "dang_xu_ly" => "Đang xử lý",
            "da_xu_ly" => "Đã xử lý",
            "bo_qua" => "Bỏ qua",
            _ => status
        };

        reload.Click += async (_, _) => await LoadAlerts();
        grid.CellDoubleClick += (_, e) =>
        {
            if (e.RowIndex < 0 || e.RowIndex >= grid.Rows.Count) return;
            AlertReportRow? row = FindVisibleRow(e.RowIndex);
            if (row is null) return;
            using var detail = new AlertReportDetailForm(row);
            detail.ShowDialog(card.FindForm());
        };

        AlertReportRow? FindVisibleRow(int gridRowIndex)
        {
            int visibleIndex = -1;
            foreach (AlertReportRow row in currentRows)
            {
                visibleIndex++;
                if (visibleIndex == gridRowIndex) return row;
            }
            return null;
        }

        bool loaded = false;
        card.HandleCreated += async (_, _) =>
        {
            if (loaded) return;
            loaded = true;
            await LoadAlerts();
        };
        return card;
    }

    private static Control CreateSeasonSummarySection()
    {
        var card = new CardPanel { Dock = DockStyle.Fill, Padding = new Padding(16), Margin = Padding.Empty };
        var layout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 3,
            BackColor = AppColors.Card,
            Margin = Padding.Empty
        };
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 50));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 48));

        var notice = new Label
        {
            Dock = DockStyle.Fill,
            Text = "Tổng hợp sản lượng và hiệu quả tài chính theo từng mùa vụ trong nhà kính được phân quyền.",
            Font = AppFonts.Body,
            ForeColor = AppColors.TextSecondary,
            BackColor = AppColors.Highlight,
            TextAlign = ContentAlignment.MiddleLeft,
            Padding = new Padding(12, 0, 12, 0)
        };
        var grid = ViewLayout.Grid(
            "Mùa vụ", "Cây trồng", "Tổng sản lượng", "Đơn vị",
            "Tổng chi phí", "Giá bán trung bình", "Doanh thu ước tính", "Lợi nhuận ước tính");
        grid.ReadOnly = true;
        grid.AllowUserToAddRows = false;
        grid.AllowUserToDeleteRows = false;

        layout.Controls.Add(notice, 0, 0);
        layout.Controls.Add(grid, 0, 1);

        var toolbar = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.LeftToRight };
        var reload = new Button { Text = "Tải lại", Width = 90, Height = 32 };
        var export = new Button { Text = "Xuất Excel", Width = 110, Height = 32 };
        toolbar.Controls.Add(reload);
        toolbar.Controls.Add(export);
        layout.Controls.Add(toolbar, 0, 2);
        card.Controls.Add(layout);

        var currentRows = new List<SeasonSummaryRow>();
        async Task LoadSummaries()
        {
            try
            {
                List<SeasonSummaryRow> rows = await Task.Run(() => new CostReportRepository().GetSeasonSummaries());
                if (card.IsDisposed) return;
                currentRows.Clear();
                currentRows.AddRange(rows);
                grid.Rows.Clear();
                foreach (SeasonSummaryRow row in rows)
                {
                    grid.Rows.Add(
                        row.MaMuaVu,
                        row.TenCay,
                        row.TongSanLuong.ToString("#,##0.00"),
                        "kg",
                        row.TongChiPhi.ToString("#,##0.00"),
                        row.GiaBanTrungBinh?.ToString("#,##0.00") ?? "",
                        row.DoanhThuUocTinh?.ToString("#,##0.00") ?? "",
                        row.LoiNhuanUocTinh?.ToString("#,##0.00") ?? "");
                }
            }
            catch (Exception ex)
            {
                if (!card.IsDisposed)
                    MessageBox.Show(card.FindForm(), $"Không thể tải dữ liệu tổng hợp:\n{ex.Message}",
                        "Lỗi dữ liệu", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        reload.Click += async (_, _) => await LoadSummaries();
        grid.CellDoubleClick += (_, e) =>
        {
            if (e.RowIndex < 0 || e.RowIndex >= currentRows.Count) return;
            using var detail = new HarvestDetailForm(currentRows[e.RowIndex].MaMuaVu);
            detail.FormClosed += async (_, _) => await LoadSummaries();
            detail.ShowDialog(card.FindForm());
        };
        export.Click += (_, _) =>
        {
            using var dialog = new SaveFileDialog
            {
                Filter = "Excel Workbook (*.xlsx)|*.xlsx",
                FileName = "BaoCaoSanLuongHieuQua_" + DateTime.Now.ToString("yyyyMMdd_HHmmss") + ".xlsx",
                DefaultExt = "xlsx",
                AddExtension = true
            };
            if (dialog.ShowDialog(card.FindForm()) != DialogResult.OK) return;
            using var workbook = new XLWorkbook();
            var sheet = workbook.AddWorksheet("Mua vu");
            sheet.Cell("A1").Value = "BÁO CÁO THEO DÕI MÙA VỤ NÔNG TRẠI";
            sheet.Range("A1:I1").Merge();
            sheet.Cell("A1").Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
            sheet.Cell("A1").Style.Font.Bold = true;
            sheet.Cell("A2").Value = "Ngày in: " + DateTime.Now.ToString("dd/MM/yyyy HH:mm");
            string[] headers =
            {
                "STT", "Mã vụ", "Nhà kính", "Cây trồng", "Ngày bắt đầu", "Ngày kết thúc",
                "Giá bán TB", "Trạng thái", "Lý do kết thúc"
            };
            for (int i = 0; i < headers.Length; i++)
                sheet.Cell(4, i + 1).Value = headers[i];
            var seasons = new PlantingRecordRepository().GetAll();
            for (int i = 0; i < seasons.Count; i++)
            {
                var season = seasons[i];
                object[] values =
                {
                    i + 1, season.MuaVuID, season.TenNhaKinh, season.TenCay,
                    season.NgayBatDau.ToString("dd/MM/yyyy"), season.NgayKetThuc?.ToString("dd/MM/yyyy") ?? "",
                    season.GiaBanTrungBinh?.ToString("#,##0.00") ?? "", season.TrangThai,
                    season.LyDoKetThuc ?? ""
                };
                for (int c = 0; c < values.Length; c++)
                    sheet.Cell(i + 5, c + 1).Value = values[c]?.ToString() ?? "";
            }
            sheet.Range(4, 1, 4, headers.Length).Style.Font.Bold = true;
            sheet.Columns().AdjustToContents();
            workbook.SaveAs(dialog.FileName);
            MessageBox.Show(card.FindForm(), "Đã xuất báo cáo ra Excel.", "Xuất Excel",
                MessageBoxButtons.OK, MessageBoxIcon.Information);
        };

        bool loaded = false;
        card.HandleCreated += async (_, _) =>
        {
            if (loaded) return;
            loaded = true;
            await LoadSummaries();
        };

        return card;
    }

    private static Control CreateCostSection()
    {
        var card = new CardPanel { Dock = DockStyle.Fill, Padding = new Padding(16), Margin = Padding.Empty };
        var layout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 3,
            BackColor = AppColors.Card,
            Margin = Padding.Empty
        };
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 50));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 48));

        var notice = new Label
        {
            Dock = DockStyle.Fill,
            Text = "Danh sách tất cả chi phí của nhà kính trong phạm vi được phân quyền.",
            Font = AppFonts.Body,
            ForeColor = AppColors.TextSecondary,
            BackColor = AppColors.Highlight,
            TextAlign = ContentAlignment.MiddleLeft,
            Padding = new Padding(12, 0, 12, 0)
        };
        var grid = ViewLayout.Grid("Mùa vụ", "Loại chi phí", "Số tiền", "Ngày phát sinh");
        grid.ReadOnly = true;
        grid.AllowUserToAddRows = false;
        grid.AllowUserToDeleteRows = false;
        grid.Columns[0].MinimumWidth = 100;
        grid.Columns[1].MinimumWidth = 180;
        grid.Columns[2].MinimumWidth = 150;
        grid.Columns[3].MinimumWidth = 120;

        layout.Controls.Add(notice, 0, 0);
        layout.Controls.Add(grid, 0, 1);

        var toolbar = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.LeftToRight,
            Margin = new Padding(0, 8, 0, 0)
        };
        toolbar.Controls.Add(new Label
        {
            Text = "Mùa vụ:",
            AutoSize = true,
            TextAlign = ContentAlignment.MiddleLeft,
            Padding = new Padding(0, 8, 4, 0)
        });
        var seasonFilter = new ComboBox
        {
            DropDownStyle = ComboBoxStyle.DropDownList,
            Width = 180
        };
        seasonFilter.Items.Add(new SeasonFilterItem(null));
        foreach (CostSeasonChoice choice in new CostReportRepository().GetSeasonChoices())
            seasonFilter.Items.Add(new SeasonFilterItem(choice.MaMuaVu));
        seasonFilter.SelectedIndex = 0;
        toolbar.Controls.Add(seasonFilter);
        var create = new Button { Text = "Tạo chi phí", Width = 110, Height = 32 };
        var edit = new Button { Text = "Sửa", Width = 80, Height = 32 };
        var reload = new Button { Text = "Tải lại", Width = 90, Height = 32 };
        toolbar.Controls.Add(create);
        toolbar.Controls.Add(edit);
        toolbar.Controls.Add(reload);
        layout.Controls.Add(toolbar, 0, 2);
        card.Controls.Add(layout);

        var currentRows = new List<CostReportRow>();
        var visibleRows = new List<CostReportRow>();
        void ApplySeasonFilter()
        {
            visibleRows.Clear();
            long? seasonId = (seasonFilter.SelectedItem as SeasonFilterItem)?.MaMuaVu;
            foreach (CostReportRow row in currentRows)
            {
                if (!seasonId.HasValue || row.MaMuaVu == seasonId.Value)
                    visibleRows.Add(row);
            }

            grid.Rows.Clear();
            foreach (CostReportRow row in visibleRows)
                grid.Rows.Add(row.MaMuaVu, row.LoaiChiPhi,
                    row.SoTien.ToString("#,##0.00"), row.NgayPhatSinh.ToString("dd/MM/yyyy"));
            grid.Visible = true;
            edit.Enabled = grid.SelectedRows.Count == 1;
        }

        async Task LoadCosts()
        {
            try
            {
                List<CostReportRow> rows = await Task.Run(() => new CostReportRepository().GetCosts());
                if (card.IsDisposed) return;
                currentRows.Clear();
                currentRows.AddRange(rows);
                ApplySeasonFilter();
            }
            catch (Exception ex)
            {
                if (!card.IsDisposed)
                    MessageBox.Show(card.FindForm(), $"Không thể tải dữ liệu chi phí:\n{ex.Message}",
                        "Lỗi dữ liệu", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        seasonFilter.SelectedIndexChanged += (_, _) => ApplySeasonFilter();
        grid.SelectionChanged += (_, _) => edit.Enabled = grid.SelectedRows.Count == 1;
        reload.Click += async (_, _) => await LoadCosts();
        create.Click += (_, _) =>
        {
            using var dialog = new CostEditDialog(null);
            if (dialog.ShowDialog(card.FindForm()) != DialogResult.OK || dialog.Result is not CostReportRow row) return;
            try
            {
                new CostReportRepository().Insert(row.MaMuaVu, row.MaNhaKinh, row.LoaiChiPhi, row.SoTien, row.NgayPhatSinh);
                MessageBox.Show(card.FindForm(), "Tạo chi phí thành công!", "Thông báo",
                    MessageBoxButtons.OK, MessageBoxIcon.Information);
                _ = LoadCosts();
            }
            catch (Exception ex)
            {
                MessageBox.Show(card.FindForm(), $"Không thể tạo chi phí:\n{ex.Message}",
                    "Lỗi dữ liệu", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        };
        edit.Click += (_, _) =>
        {
            if (grid.SelectedRows.Count != 1) return;
            int index = grid.SelectedRows[0].Index;
            if (index < 0 || index >= visibleRows.Count) return;
            using var dialog = new CostEditDialog(visibleRows[index]);
            if (dialog.ShowDialog(card.FindForm()) != DialogResult.OK || dialog.Result is not CostReportRow row) return;
            try
            {
                new CostReportRepository().Update(visibleRows[index].MaChiPhi, row.MaMuaVu, row.MaNhaKinh,
                    row.LoaiChiPhi, row.SoTien, row.NgayPhatSinh);
                MessageBox.Show(card.FindForm(), "Cập nhật chi phí thành công!", "Thông báo",
                    MessageBoxButtons.OK, MessageBoxIcon.Information);
                _ = LoadCosts();
            }
            catch (Exception ex)
            {
                MessageBox.Show(card.FindForm(), $"Không thể cập nhật chi phí:\n{ex.Message}",
                    "Lỗi dữ liệu", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        };

        bool loaded = false;
        card.HandleCreated += async (_, _) =>
        {
            if (loaded) return;
            loaded = true;
            await LoadCosts();
        };

        return card;
    }
}
