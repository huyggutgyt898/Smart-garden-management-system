namespace SmartFarm.Features.IoT.Services;

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO.Ports;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using SmartFarm.Data.Repositories;
using SmartFarm.Features.IoT.Models;

public sealed class IoTService : IDisposable
{
    private readonly SensorDataRepository repository = new();
    private readonly SerialPort? serialPort;
    private readonly object sync = new();
    private readonly StringBuilder receiveBuffer = new();
    private bool disposed;

    public event EventHandler<IoTReading>? ReadingReceived;
    public event EventHandler<string>? CommunicationError;

    public bool IsConnected => serialPort?.IsOpen == true;
    public string? ConnectionError { get; }

    public IoTService()
    {
        string? configuredPort = Environment.GetEnvironmentVariable("SMARTFARM_COM_PORT");
        string[] candidates = string.IsNullOrWhiteSpace(configuredPort)
            ? SerialPort.GetPortNames()
            : new[] { configuredPort.Trim() };

        SerialPort? connectedPort = null;
        string? connectionError = null;
        foreach (string portName in candidates)
        {
            var candidate = new SerialPort(portName, 9600)
            {
                Encoding = Encoding.UTF8,
                NewLine = "\n",
                WriteTimeout = 1000
            };
            try
            {
                candidate.Open();
                candidate.DataReceived += OnDataReceived;
                connectedPort = candidate;
                break;
            }
            catch (Exception ex)
            {
                connectionError = ex.Message;
                candidate.Dispose();
            }
        }

        serialPort = connectedPort;
        ConnectionError = connectedPort is null
            ? candidates.Length == 0
                ? "Không tìm thấy cổng COM. Hãy kết nối Arduino bằng USB."
                : connectionError
            : null;
    }

    public async Task<IReadOnlyList<SensorData>> LoadAsync(
        long greenhouseId,
        CancellationToken cancellationToken = default) =>
        await repository.GetSensorDataAsync(greenhouseId, cancellationToken).ConfigureAwait(false);

    public async Task StoreReadingAsync(
        long sensorId,
        decimal value,
        CancellationToken cancellationToken = default) =>
        await repository.InsertReadingAsync(sensorId, value, cancellationToken).ConfigureAwait(false);

    public async Task UpdateSensorThresholdAsync(
        long greenhouseId,
        long sensorId,
        decimal minimum,
        decimal maximum,
        CancellationToken cancellationToken = default) =>
        await repository.UpdateSensorThresholdAsync(
            greenhouseId,
            sensorId,
            minimum,
            maximum,
            cancellationToken).ConfigureAwait(false);

    public async Task UpdateDevicePowerStatusAsync(
        long greenhouseId,
        long[] deviceIds,
        bool isOn,
        CancellationToken cancellationToken = default) =>
        await repository.UpdateDevicePowerStatusAsync(
            greenhouseId,
            deviceIds,
            isOn,
            cancellationToken).ConfigureAwait(false);

    public async Task UpdateDeviceStatusAsync(
        long greenhouseId,
        string deviceType,
        string deviceNameFragment,
        bool isOn,
        bool isConnected,
        CancellationToken cancellationToken = default) =>
        await repository.UpdateDeviceStatusAsync(
            greenhouseId,
            deviceType,
            deviceNameFragment,
            isOn,
            isConnected,
            cancellationToken).ConfigureAwait(false);

    public void SendCommand(string command)
    {
        SerialPort? port;
        lock (sync) port = serialPort;
        if (port?.IsOpen != true)
            throw new InvalidOperationException("Chưa kết nối cổng COM Arduino.");
        port.WriteLine(command);
    }

    public void Dispose()
    {
        if (disposed) return;
        disposed = true;
        if (serialPort is not null)
        {
            serialPort.DataReceived -= OnDataReceived;
            if (serialPort.IsOpen) serialPort.Close();
            serialPort.Dispose();
        }
    }

    private void OnDataReceived(object sender, SerialDataReceivedEventArgs args)
    {
        if (sender is not SerialPort port || disposed) return;

        try
        {
            var lines = new List<string>();
            lock (sync)
            {
                receiveBuffer.Append(port.ReadExisting());
                int newline;
                while ((newline = FindNewline(receiveBuffer)) >= 0)
                {
                    string line = receiveBuffer.ToString(0, newline).Trim();
                    receiveBuffer.Remove(0, newline + 1);
                    if (line.Length > 0) lines.Add(line);
                }

                if (receiveBuffer.Length > 4096)
                {
                    receiveBuffer.Clear();
                    throw new FormatException("Khung Serial vượt quá 4096 ký tự; đã bỏ dữ liệu lỗi.");
                }
            }

            foreach (string line in lines)
                ProcessLine(line);
        }
        catch (Exception ex)
        {
            CommunicationError?.Invoke(this, ex.Message);
        }
    }

    private void ProcessLine(string line)
    {
        try
        {
            IoTReading? reading;
            if (line.StartsWith("{", StringComparison.Ordinal))
            {
                reading = JsonSerializer.Deserialize<IoTReading>(line,
                    new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
            }
            else if (line.StartsWith("DATA,", StringComparison.OrdinalIgnoreCase))
            {
                reading = ParseLegacyData(line);
            }
            else if (line.StartsWith("OK,", StringComparison.OrdinalIgnoreCase))
            {
                return;
            }
            else if (line.StartsWith("ERR,", StringComparison.OrdinalIgnoreCase))
            {
                throw new FormatException("Arduino từ chối lệnh: " + line.Substring(4));
            }
            else
            {
                throw new FormatException("Arduino gửi khung dữ liệu không được hỗ trợ: " + line);
            }

            if (reading is null)
                throw new FormatException("Arduino gửi JSON rỗng hoặc không hợp lệ.");

            ReadingReceived?.Invoke(this, reading);
        }
        catch (Exception ex) when (ex is JsonException or FormatException or OverflowException)
        {
            CommunicationError?.Invoke(this, ex.Message);
        }
    }

    private static IoTReading ParseLegacyData(string line)
    {
        string[] fields = line.Split(',');
        if (fields.Length < 10)
            throw new FormatException("Khung DATA cần đủ 10 trường, nhận được " + fields.Length + ".");

        return new IoTReading(
            ParseNumber(fields[3]),
            ParseNumber(fields[1]),
            ParseNumber(fields[2]),
            ParseNumber(fields[4]),
            ParseBoolean(fields[5]),
            null,
            null,
            ParseBoolean(fields[7]),
            ParseBoolean(fields[6]),
            ParseBoolean(fields[8]),
            ParseBoolean(fields[9]));
    }

    private static decimal? ParseNumber(string value) =>
        string.Equals(value, "NA", StringComparison.OrdinalIgnoreCase)
            ? null
            : decimal.Parse(value, NumberStyles.Float, CultureInfo.InvariantCulture);

    private static bool ParseBoolean(string value) => value switch
    {
        "1" or "true" or "TRUE" => true,
        "0" or "false" or "FALSE" => false,
        _ => throw new FormatException("Giá trị trạng thái không hợp lệ: " + value)
    };

    private static int FindNewline(StringBuilder buffer)
    {
        for (int i = 0; i < buffer.Length; i++)
            if (buffer[i] == '\n') return i;
        return -1;
    }
}

public sealed record IoTReading(
    decimal? Soil,
    decimal? Temperature,
    decimal? Humidity,
    decimal? Light,
    bool? Pump,
    bool? LedGreen,
    bool? LedRed,
    bool? Buzzer,
    bool? Lamp = null,
    bool? Auto = null,
    bool? Error = null,
    bool? LampSupported = null,
    bool? BuzzerMuted = null);
