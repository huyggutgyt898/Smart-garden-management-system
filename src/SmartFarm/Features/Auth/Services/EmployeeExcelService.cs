using System;
using System.Collections.Generic;
using System.Threading;
using ClosedXML.Excel;
using SmartFarm.Core.Enums;
using SmartFarm.Features.Auth.Models;

namespace SmartFarm.Features.Auth.Services;

public static class EmployeeExcelService
{
    public static void Write(
        string filePath,
        IReadOnlyList<EmployeeListItem> employees,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(filePath))
            throw new ArgumentException("Cần chọn nơi lưu tệp Excel.", nameof(filePath));
        ArgumentNullException.ThrowIfNull(employees);

        using var workbook = new XLWorkbook();
        IXLWorksheet worksheet = workbook.Worksheets.Add("Nhân viên");
        string[] headers =
        {
            "Họ và tên", "Tên đăng nhập", "Email", "Số điện thoại",
            "Vai trò", "Trạng thái", "Nhà kính"
        };
        for (int column = 0; column < headers.Length; column++)
            worksheet.Cell(1, column + 1).Value = headers[column];

        IXLRange header = worksheet.Range(1, 1, 1, headers.Length);
        header.Style.Font.Bold = true;
        header.Style.Font.FontColor = XLColor.FromHtml("#145C4E");
        header.Style.Fill.BackgroundColor = XLColor.FromHtml("#E7F7EC");
        header.Style.Border.BottomBorder = XLBorderStyleValues.Thin;

        for (int index = 0; index < employees.Count; index++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            EmployeeListItem employee = employees[index];
            int row = index + 2;
            worksheet.Cell(row, 1).Value = employee.HoTen;
            worksheet.Cell(row, 2).Value = employee.TenDangNhap;
            worksheet.Cell(row, 3).Value = employee.Email;
            worksheet.Cell(row, 4).Value = employee.SoDienThoai ?? string.Empty;
            worksheet.Cell(row, 5).Value = employee.VaiTro.ToDisplayName();
            worksheet.Cell(row, 6).Value = employee.TrangThai ? "Hoạt động" : "Đã khóa";
            worksheet.Cell(row, 7).Value = GreenhouseLabel(employee);
        }

        worksheet.SheetView.FreezeRows(1);
        worksheet.Range(1, 1, employees.Count + 1, headers.Length).SetAutoFilter();
        worksheet.Columns(1, headers.Length).AdjustToContents();
        worksheet.Column(1).Width = Math.Min(38, Math.Max(18, worksheet.Column(1).Width));
        worksheet.Column(2).Width = Math.Min(28, Math.Max(18, worksheet.Column(2).Width));
        worksheet.Column(3).Width = Math.Min(42, Math.Max(22, worksheet.Column(3).Width));
        worksheet.Column(4).Width = Math.Min(20, Math.Max(16, worksheet.Column(4).Width));
        worksheet.Column(5).Width = Math.Max(18, worksheet.Column(5).Width);
        worksheet.Column(6).Width = Math.Max(16, worksheet.Column(6).Width);
        worksheet.Column(7).Width = Math.Min(45, Math.Max(20, worksheet.Column(7).Width));

        cancellationToken.ThrowIfCancellationRequested();
        workbook.SaveAs(filePath);
    }

    private static string GreenhouseLabel(EmployeeListItem employee)
    {
        if (employee.VaiTro == RoleEnum.Admin)
        {
            if (employee.NhaKinhID is not int greenhouseId) return "Tất cả nhà kính";
            return string.IsNullOrWhiteSpace(employee.TenNhaKinh)
                ? "Nhà kính #" + greenhouseId
                : employee.TenNhaKinh;
        }

        return employee.TenNhaKinh ?? "Chưa phân công";
    }
}
