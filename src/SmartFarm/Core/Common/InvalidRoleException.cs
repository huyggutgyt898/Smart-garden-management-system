using System;

namespace SmartFarm.Core.Common;

/// <summary>Dữ liệu VaiTro trong database không thuộc Admin/Technician.</summary>
public sealed class InvalidRoleException : Exception
{
    public InvalidRoleException(string? rawRole)
        : base("Giá trị vai trò không hợp lệ: '" + (rawRole ?? "<null>") + "'.")
    {
    }
}
