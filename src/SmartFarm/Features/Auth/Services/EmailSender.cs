using System;
using System.Net;
using System.Net.Mail;
using System.Threading;
using System.Threading.Tasks;

namespace SmartFarm.Features.Auth.Services;

/// <summary>
/// Gửi email qua SMTP. Cấu hình bằng biến môi trường (Process/User/Machine):
///   SMARTFARM_SMTP_HOST (vd smtp.gmail.com), SMARTFARM_SMTP_PORT (mặc định 587, STARTTLS),
///   SMARTFARM_SMTP_USER, SMARTFARM_SMTP_PASSWORD (Gmail: dùng "Mật khẩu ứng dụng"), SMARTFARM_SMTP_FROM (tùy chọn).
/// </summary>
internal static class EmailSender
{
    // ===== CẤU HÌNH MẶC ĐỊNH NHÚNG TRONG CODE (dùng khi máy không có biến môi trường) =====
    // Điền Gmail người gửi và Mật khẩu ứng dụng 16 ký tự (https://myaccount.google.com/apppasswords).
    // CHÚ Ý: mật khẩu nằm trong source/exe, ai có file đều đọc được -> dùng Gmail riêng chỉ để gửi thư,
    // KHÔNG đưa file này lên Git công khai. Để trống ("") nếu muốn chỉ dùng biến môi trường.
    private const string DefaultHost = "smtp.gmail.com";
    private const string DefaultPort = "587";
    private const string DefaultUser = "thanhnhayvn@gmail.com";      // ví dụ: "smartfarm.demo@gmail.com"
    private const string DefaultPassword = "xtnsayvtazqcmvlj";  // ví dụ: "abcdefghijklmnop" (không có dấu cách)

    public static bool IsConfigured =>
        Read("SMARTFARM_SMTP_HOST") is not null && Read("SMARTFARM_SMTP_USER") is not null && Read("SMARTFARM_SMTP_PASSWORD") is not null;

    public static async Task SendAsync(string to, string subject, string body, CancellationToken cancellationToken)
    {
        string host = Read("SMARTFARM_SMTP_HOST") ?? throw new InvalidOperationException("Thiếu SMARTFARM_SMTP_HOST.");
        string user = Read("SMARTFARM_SMTP_USER") ?? throw new InvalidOperationException("Thiếu SMARTFARM_SMTP_USER.");
        string password = Read("SMARTFARM_SMTP_PASSWORD") ?? throw new InvalidOperationException("Thiếu SMARTFARM_SMTP_PASSWORD.");
        string from = Read("SMARTFARM_SMTP_FROM") ?? user;
        int port = int.TryParse(Read("SMARTFARM_SMTP_PORT"), out int p) ? p : 587;

        using var client = new SmtpClient(host, port)
        {
            EnableSsl = true,
            Credentials = new NetworkCredential(user, password),
            Timeout = 20_000
        };
        using var message = new MailMessage(new MailAddress(from, "SmartFarm"), new MailAddress(to))
        {
            Subject = subject,
            Body = body,
            IsBodyHtml = false
        };
        await client.SendMailAsync(message, cancellationToken).ConfigureAwait(false);
    }

    private static string? Read(string name)
    {
        foreach (EnvironmentVariableTarget target in new[]
                 { EnvironmentVariableTarget.Process, EnvironmentVariableTarget.User, EnvironmentVariableTarget.Machine })
        {
            string? value = Environment.GetEnvironmentVariable(name, target);
            if (!string.IsNullOrWhiteSpace(value)) return value.Trim();
        }

        // Không có biến môi trường: dùng giá trị mặc định nhúng trong code.
        string fallback = name switch
        {
            "SMARTFARM_SMTP_HOST" => DefaultHost,
            "SMARTFARM_SMTP_PORT" => DefaultPort,
            "SMARTFARM_SMTP_USER" => DefaultUser,
            "SMARTFARM_SMTP_PASSWORD" => DefaultPassword,
            _ => string.Empty
        };
        return string.IsNullOrWhiteSpace(fallback) ? null : fallback.Trim();
    } 
}