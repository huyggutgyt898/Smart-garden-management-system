using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Xml;
using ClosedXML.Excel;
using SmartFarm.Features.Plants.Models;

namespace SmartFarm.Features.Plants.Services;

public static class PlantExcelService
{
    public static PlantImportFile Read(
        string filePath,
        Action<int, int>? reportProgress = null,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(filePath))
            throw new ArgumentException("Cần chọn tệp Excel.", nameof(filePath));

        bool workbookLoaded = false;
        try
        {
            using var stream = new FileStream(
                filePath,
                FileMode.Open,
                FileAccess.Read,
                FileShare.ReadWrite | FileShare.Delete);
            long fileLength = stream.Length;
            using var workbookStream = new MemoryStream();
            var buffer = new byte[64 * 1024];
            long bytesRead = 0;
            int lastReportedPercent = -1;
            reportProgress?.Invoke(0, 100);
            int read;
            while ((read = stream.Read(buffer, 0, buffer.Length)) > 0)
            {
                cancellationToken.ThrowIfCancellationRequested();
                workbookStream.Write(buffer, 0, read);
                bytesRead += read;

                int percent = fileLength == 0
                    ? 0
                    : Math.Min(99, (int)(bytesRead * 100d / fileLength));
                if (percent > lastReportedPercent)
                {
                    lastReportedPercent = percent;
                    reportProgress?.Invoke(percent, 100);
                }
            }

            workbookStream.Position = 0;
            using var workbook = new XLWorkbook(workbookStream);
            workbookLoaded = true;
            IXLWorksheet? worksheet = workbook.Worksheets.FirstOrDefault();
            if (worksheet is null)
                throw new InvalidDataException("Tệp Excel không có trang tính.");

            IXLRange? usedRange = worksheet.RangeUsed();
            if (usedRange is null)
                throw new InvalidDataException("Tệp Excel đang trống.");

            int firstUsedRow = usedRange.FirstRow().RowNumber();
            int firstColumn = usedRange.FirstColumn().ColumnNumber();
            int lastColumn = usedRange.LastColumn().ColumnNumber();
            int lastRow = usedRange.LastRow().RowNumber();
            int nameColumn = 0;
            int descriptionColumn = 0;

            int headerRow = 0;
            int lastHeaderCandidate = Math.Min(lastRow, firstUsedRow + 49);
            for (int candidateRow = firstUsedRow; candidateRow <= lastHeaderCandidate; candidateRow++)
            {
                int candidateNameColumn = 0;
                int candidateDescriptionColumn = 0;
                for (int column = firstColumn; column <= lastColumn; column++)
                {
                    string header = NormalizeHeader(worksheet.Cell(candidateRow, column).GetString());
                    if (header is "tencay" or "tencaytrong" or "tenloaicay" or "tenloaicaytrong"
                        or "name" or "cropname")
                        candidateNameColumn = column;
                    else if (header is "mota" or "description" or "cropdescription")
                        candidateDescriptionColumn = column;
                }

                if (candidateNameColumn == 0) continue;
                headerRow = candidateRow;
                nameColumn = candidateNameColumn;
                descriptionColumn = candidateDescriptionColumn;
                break;
            }

            if (nameColumn == 0)
                throw new InvalidDataException(
                    "Không tìm thấy cột “Tên cây” trong 50 dòng đầu. Hãy kiểm tra hàng tiêu đề của tệp Excel.");

            int totalRows = Math.Max(0, lastRow - headerRow);
            var rows = new List<PlantImportRow>();
            var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            int duplicateRows = 0;
            int invalidRows = 0;

            for (int row = headerRow + 1; row <= lastRow; row++)
            {
                cancellationToken.ThrowIfCancellationRequested();

                string name = worksheet.Cell(row, nameColumn).GetString().Trim();
                string? description = descriptionColumn == 0
                    ? null
                    : NullIfWhiteSpace(worksheet.Cell(row, descriptionColumn).GetString());
                bool hasContent = false;
                for (int column = firstColumn; column <= lastColumn; column++)
                {
                    if (!string.IsNullOrWhiteSpace(worksheet.Cell(row, column).GetString()))
                    {
                        hasContent = true;
                        break;
                    }
                }

                if (hasContent && string.IsNullOrWhiteSpace(name))
                {
                    invalidRows++;
                }
                else if (!string.IsNullOrWhiteSpace(name))
                {
                    if (names.Add(name))
                        rows.Add(new PlantImportRow(name, description));
                    else
                        duplicateRows++;
                }

            }

            reportProgress?.Invoke(100, 100);
            return new PlantImportFile(rows.AsReadOnly(), duplicateRows, invalidRows);
        }
        catch (InvalidDataException exception) when (!workbookLoaded)
        {
            throw new InvalidDataException(
                "Tệp không phải workbook Excel .xlsx hợp lệ hoặc đã bị hỏng.",
                exception);
        }
        catch (InvalidDataException)
        {
            throw;
        }
        catch (IOException exception)
        {
            throw new IOException(
                "Không thể đọc tệp Excel. Hãy lưu tệp, đóng Excel nếu đang mở rồi thử lại.",
                exception);
        }
        catch (Exception exception) when (
            exception is ArgumentException or FileFormatException or InvalidOperationException or XmlException)
        {
            throw new InvalidDataException(
                "Tệp không phải workbook Excel .xlsx hợp lệ hoặc đã bị hỏng.",
                exception);
        }
    }

    public static void Write(
        string filePath,
        IReadOnlyList<Plant> plants,
        Action<int, int>? reportProgress = null,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(filePath))
            throw new ArgumentException("Cần chọn nơi lưu tệp Excel.", nameof(filePath));

        using var workbook = new XLWorkbook();
        IXLWorksheet worksheet = workbook.Worksheets.Add("Cây trồng");
        string[] headers = { "Mã cây trồng", "Tên cây", "Mô tả" };
        for (int column = 0; column < headers.Length; column++)
            worksheet.Cell(1, column + 1).Value = headers[column];

        var headerRange = worksheet.Range(1, 1, 1, headers.Length);
        headerRange.Style.Font.Bold = true;
        headerRange.Style.Font.FontColor = XLColor.FromHtml("#145C4E");
        headerRange.Style.Fill.BackgroundColor = XLColor.FromHtml("#E7F7EC");
        headerRange.Style.Border.BottomBorder = XLBorderStyleValues.Thin;

        int totalRows = plants.Count;
        for (int index = 0; index < totalRows; index++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            Plant plant = plants[index];
            int row = index + 2;
            worksheet.Cell(row, 1).Value = plant.Id;
            worksheet.Cell(row, 2).Value = plant.Name;
            worksheet.Cell(row, 3).Value = plant.Description ?? string.Empty;
            int current = index + 1;
            if (ShouldReportProgress(current, totalRows))
                reportProgress?.Invoke(current, totalRows);
        }

        worksheet.SheetView.FreezeRows(1);
        worksheet.Range(1, 1, totalRows + 1, headers.Length).SetAutoFilter();
        worksheet.Columns(1, headers.Length).AdjustToContents();
        worksheet.Column(1).Width = Math.Min(18, Math.Max(14, worksheet.Column(1).Width));
        worksheet.Column(2).Width = Math.Min(38, Math.Max(18, worksheet.Column(2).Width));
        worksheet.Column(3).Width = Math.Min(60, Math.Max(24, worksheet.Column(3).Width));
        cancellationToken.ThrowIfCancellationRequested();
        workbook.SaveAs(filePath);
    }

    private static string NormalizeHeader(string value)
    {
        string decomposed = value.Trim().Normalize(NormalizationForm.FormD);
        var normalized = new StringBuilder(decomposed.Length);
        foreach (char character in decomposed)
        {
            if (CharUnicodeInfo.GetUnicodeCategory(character) == UnicodeCategory.NonSpacingMark)
                continue;

            if (char.IsLetterOrDigit(character))
                normalized.Append(char.ToLowerInvariant(character));
        }

        return normalized.ToString();
    }

    private static string? NullIfWhiteSpace(string value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private static bool ShouldReportProgress(int current, int total) =>
        current == 1 || current == total || current % Math.Max(1, total / 100) == 0;
}
