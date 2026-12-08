using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;

namespace SmartFarm.Features.IoT.Models;

public sealed record IoTLayoutItem(string Kind, string Title, int X, int Y, int Width, int Height);

public static class IoTLayoutStore
{
    private const int DefaultWidgetWidth = 460;
    private static readonly JsonSerializerOptions SerializerOptions = new() { WriteIndented = true };

    public static IReadOnlyList<IoTLayoutItem> Load(string path)
    {
        if (!File.Exists(path)) return CreateDefaultLayout();

        IoTLayoutItem?[]? items = JsonSerializer.Deserialize<IoTLayoutItem?[]>(File.ReadAllText(path));
        if (items is null || items.Length == 0)
            throw new JsonException("Tệp bố cục không có control nào.");

        var validated = new List<IoTLayoutItem>(items.Length);
        foreach (IoTLayoutItem? item in items)
        {
            Validate(item);
            validated.Add(item!);
        }
        return validated.AsReadOnly();
    }

    public static IReadOnlyList<IoTLayoutItem> CreateDefaultLayout() =>
        Array.AsReadOnly(DefaultLayout());

    public static void Save(string path, IReadOnlyCollection<IoTLayoutItem> items)
    {
        if (items.Count == 0) throw new JsonException("Không thể lưu bố cục rỗng.");
        foreach (IoTLayoutItem item in items) Validate(item);

        string? directory = Path.GetDirectoryName(path);
        if (!string.IsNullOrEmpty(directory)) Directory.CreateDirectory(directory);
        File.WriteAllText(path, JsonSerializer.Serialize(items, SerializerOptions));
    }

    public static IoTLayoutItem CreateEntry(string kind, int x = 20, int y = 20)
    {
        string title = kind switch
        {
            "LedGreen" => "Đèn LED xanh",
            "LedRed" => "Đèn LED đỏ",
            "Pump" => "Máy bơm nước",
            "Sensor" => "Cảm biến độ ẩm",
            _ => throw new ArgumentOutOfRangeException(nameof(kind), "Loại control không hợp lệ.")
        };
        return new IoTLayoutItem(kind, title, x, y, DefaultWidgetWidth, kind == "Sensor" ? 112 : 140);
    }

    private static IoTLayoutItem[] DefaultLayout() => new[]
    {
        CreateEntry("LedGreen", 20, 20),
        CreateEntry("LedRed", 20, 176),
        CreateEntry("Pump", 20, 332)
    };

    private static void Validate(IoTLayoutItem? item)
    {
        if (item is null ||
            item.Kind is not ("LedGreen" or "LedRed" or "Pump" or "Sensor") ||
            string.IsNullOrWhiteSpace(item.Title) ||
            item.Title.Length > 80 ||
            item.X < 0 || item.X > 10000 ||
            item.Y < 0 || item.Y > 10000 ||
            item.Width < 220 || item.Width > 2000 ||
            item.Height < 96 || item.Height > 2000)
            throw new JsonException("Tệp chứa thuộc tính control không hợp lệ.");
    }
}
