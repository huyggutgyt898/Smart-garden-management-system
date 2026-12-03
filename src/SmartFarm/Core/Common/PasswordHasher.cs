using System;
using System.Security.Cryptography;
using System.Text;
using BC = BCrypt.Net.BCrypt;

namespace SmartFarm.Core.Common;

/// <summary>
/// Băm mật khẩu mới bằng PBKDF2-HMAC-SHA256; xác thực thêm BCrypt và mật khẩu rõ cũ để hỗ trợ nâng cấp dữ liệu.
/// </summary>
public static class PasswordHasher
{
    private const string Marker = "PBKDF2";
    private const int SaltSize = 16;          // 128 bit
    private const int KeySize = 32;           // 256 bit
    private const int DefaultIterations = 600_000;
    private const int MinIterations = 10_000;      // chặn hash yếu bất thường
    private const int MaxIterations = 10_000_000;  // chặn giá trị quá lớn gây treo máy
    private const int MaxLegacyPlainTextLength = 128;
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

        if (TryParse(storedHash, out int iterations, out byte[] salt, out byte[] expected))
        {
            byte[] actual = Rfc2898DeriveBytes.Pbkdf2(password, salt, iterations, Algorithm, expected.Length);
            return CryptographicOperations.FixedTimeEquals(actual, expected);
        }

        if (IsBcryptHash(storedHash))
            return BC.Verify(password, storedHash);

        return IsLegacyPlainText(storedHash)
            && CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(password), Encoding.UTF8.GetBytes(storedHash));
    }

    public static bool NeedsRehash(string? storedHash) => IsLegacyPlainText(storedHash);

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

    private static bool IsBcryptHash(string value)
    {
        if (value.Length != 60
            || !(value.StartsWith("$2a$", StringComparison.Ordinal)
                || value.StartsWith("$2b$", StringComparison.Ordinal)
                || value.StartsWith("$2y$", StringComparison.Ordinal))
            || value[6] != '$'
            || !char.IsAsciiDigit(value[4])
            || !char.IsAsciiDigit(value[5]))
            return false;

        int workFactor = (value[4] - '0') * 10 + value[5] - '0';
        if (workFactor < 4 || workFactor > 31) return false;

        for (int i = 7; i < value.Length; i++)
        {
            char character = value[i];
            if (!(char.IsAsciiLetterOrDigit(character) || character is '.' or '/'))
                return false;
        }

        return true;
    }

    private static bool IsLegacyPlainText(string? value) =>
        !string.IsNullOrEmpty(value)
        && value.Length <= MaxLegacyPlainTextLength
        && !value.Contains('$')
        && !value.StartsWith(Marker, StringComparison.Ordinal);
}