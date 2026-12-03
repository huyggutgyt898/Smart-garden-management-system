using System;
using System.Collections.Generic;
using System.Security.Cryptography;
using System.Text;

namespace SmartFarm.Features.Auth.Services;

public enum OtpCheckResult { Valid, Invalid, Expired, TooManyAttempts }

/// <summary>
/// Lưu mã OTP đặt lại mật khẩu trong bộ nhớ của ứng dụng (chỉ lưu bản băm, hết hạn sau 10 phút,
/// tối đa 5 lần nhập sai, mỗi email chỉ xin mã mới sau 60 giây). Ứng dụng desktop chạy một tiến trình
/// nên không cần bảng riêng trong database; đóng ứng dụng thì mã hết hiệu lực.
/// </summary>
internal static class PasswordResetOtpStore
{
    public static readonly TimeSpan Lifetime = TimeSpan.FromMinutes(10);
    public static readonly TimeSpan Cooldown = TimeSpan.FromSeconds(60);
    public const int MaxAttempts = 5;

    private sealed class Entry
    {
        public byte[] Hash = Array.Empty<byte>();
        public DateTime ExpiresUtc;
        public DateTime IssuedUtc;
        public int Attempts;
    }

    private static readonly object Sync = new();
    private static readonly Dictionary<string, Entry> Entries = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>Tạo mã 6 chữ số mới. Trả về false (kèm thời gian phải chờ) nếu email vừa xin mã chưa đủ 60 giây.</summary>
    public static bool TryIssue(string email, out string code, out TimeSpan wait)
    {
        lock (Sync)
        {
            DateTime now = DateTime.UtcNow;
            if (Entries.TryGetValue(email, out Entry? old) && now - old.IssuedUtc < Cooldown)
            {
                code = string.Empty;
                wait = Cooldown - (now - old.IssuedUtc);
                return false;
            }

            code = RandomNumberGenerator.GetInt32(0, 1_000_000).ToString("D6");
            Entries[email] = new Entry { Hash = Hash(email, code), IssuedUtc = now, ExpiresUtc = now + Lifetime };
            wait = TimeSpan.Zero;
            return true;
        }
    }

    public static OtpCheckResult Verify(string email, string code)
    {
        lock (Sync)
        {
            if (!Entries.TryGetValue(email, out Entry? entry)) return OtpCheckResult.Expired;
            if (DateTime.UtcNow > entry.ExpiresUtc) { Entries.Remove(email); return OtpCheckResult.Expired; }
            if (entry.Attempts >= MaxAttempts) return OtpCheckResult.TooManyAttempts;

            if (CryptographicOperations.FixedTimeEquals(entry.Hash, Hash(email, code))) return OtpCheckResult.Valid;

            entry.Attempts++;
            return entry.Attempts >= MaxAttempts ? OtpCheckResult.TooManyAttempts : OtpCheckResult.Invalid;
        }
    }

    public static void Remove(string email)
    {
        lock (Sync) Entries.Remove(email);
    }

    private static byte[] Hash(string email, string code) =>
        SHA256.HashData(Encoding.UTF8.GetBytes(email.ToLowerInvariant() + "|" + code));
}