using System;
using System.Security.Cryptography;

namespace SmartFarm.Core.Common;

/// <summary>
/// Băm mật khẩu bằng PBKDF2-HMAC-SHA256 (API tích hợp của .NET, không cần thư viện ngoài).
/// Định dạng lưu trong cột MatKhauHash:  PBKDF2$&lt;iterations&gt;$&lt;salt-base64&gt;$&lt;hash-base64&gt;
/// Cột không đúng định dạng hash => bị từ chối. Mật khẩu chỉ được lưu dưới dạng PBKDF2.
/// </summary>
public static class PasswordHasher
{
    private const string Marker = "PBKDF2";
    private const int SaltSize = 16;          // 128 bit
    private const int KeySize = 32;           // 256 bit
    private const int DefaultIterations = 600_000;
    private const int MinIterations = 10_000;      // chặn hash yếu bất thường
    private const int MaxIterations = 10_000_000;  // chặn giá trị quá lớn gây treo máy
    private static readonly HashAlgorithmName Algorithm = HashAlgorithmName.SHA256;

    public static string HashPassword(string password)
    {
        ArgumentNullException.ThrowIfNull(password);

        byte[] salt = RandomNumberGenerator.GetBytes(SaltSize);
        byte[] key = Rfc2898DeriveBytes.Pbkdf2(password, salt, DefaultIterations, Algorithm, KeySize);
        return string.Join('$', Marker, DefaultIterations.ToString(System.Globalization.CultureInfo.InvariantCulture),
            Convert.ToBase64String(salt), Convert.ToBase64String(key));
    }

    public static bool VerifyPassword(string password, string? storedHash)
    {
        if (password is null || string.IsNullOrEmpty(storedHash)) return false;
        if (!TryParse(storedHash, out int iterations, out byte[] salt, out byte[] expected))
            return false;

        byte[] actual = Rfc2898DeriveBytes.Pbkdf2(password, salt, iterations, Algorithm, expected.Length);
        return CryptographicOperations.FixedTimeEquals(actual, expected);
    }

    private static bool TryParse(string stored, out int iterations, out byte[] salt, out byte[] hash)
    {
        iterations = 0;
        salt = Array.Empty<byte>();
        hash = Array.Empty<byte>();

        string[] parts = stored.Split('$');
        if (parts.Length != 4 || parts[0] != Marker) return false;
        if (!int.TryParse(parts[1], System.Globalization.NumberStyles.None,
                System.Globalization.CultureInfo.InvariantCulture, out iterations)) return false;
        if (iterations < MinIterations || iterations > MaxIterations) return false;

        try
        {
            salt = Convert.FromBase64String(parts[2]);
            hash = Convert.FromBase64String(parts[3]);
        }
        catch (FormatException)
        {
            return false;
        }

        return salt.Length >= 8 && hash.Length >= 16 && hash.Length <= 128;
    }
}