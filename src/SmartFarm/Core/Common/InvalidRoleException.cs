using System;

namespace SmartFarm.Core.Common;

/// <summary>Dữ liệu vai_tro trong database không phải admin hoặc ktv.</summary>
public sealed class InvalidRoleException : Exception
{
    public InvalidRoleException(string? rawRole)
        : base("Giá trị vai trò không hợp lệ: '" + (rawRole ?? "<null>") + "'.")
    {
    }
}
