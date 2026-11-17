using System;

namespace SmartFarm.Data;

/// <summary>Thiếu hoặc sai cấu hình kết nối. Thông điệp KHÔNG bao giờ chứa connection string.</summary>
public sealed class DatabaseConfigurationException : Exception
{
    public DatabaseConfigurationException(string message) : base(message)
    {
    }

    public DatabaseConfigurationException(string message, Exception innerException) : base(message, innerException)
    {
    }
}
