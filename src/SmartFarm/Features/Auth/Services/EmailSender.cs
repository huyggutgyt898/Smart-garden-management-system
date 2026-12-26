using System;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Threading;
using System.Threading.Tasks;
using MailKit;
using MailKit.Net.Smtp;
using MailKit.Security;
using MimeKit;

namespace SmartFarm.Features.Auth.Services;

/// <summary>
/// Gửi email qua SMTP. Cấu hình bằng biến môi trường (Process/User/Machine):
///   SMARTFARM_SMTP_HOST, SMARTFARM_SMTP_PORT (mặc định 587),
///   SMARTFARM_SMTP_USER, SMARTFARM_SMTP_PASSWORD (Gmail: dùng "Mật khẩu ứng dụng"),
///   SMARTFARM_SMTP_FROM (tùy chọn).
/// </summary>
internal static class EmailSender
{
    public static bool IsConfigured =>
        Read("SMARTFARM_SMTP_HOST") is not null && Read("SMARTFARM_SMTP_USER") is not null && Read("SMARTFARM_SMTP_PASSWORD") is not null;

    public static async Task SendAsync(string to, string subject, string body, CancellationToken cancellationToken)
    {
        string host = Read("SMARTFARM_SMTP_HOST") ?? throw new InvalidOperationException("Thiếu SMARTFARM_SMTP_HOST.");
        string user = Read("SMARTFARM_SMTP_USER") ?? throw new InvalidOperationException("Thiếu SMARTFARM_SMTP_USER.");
        string password = Read("SMARTFARM_SMTP_PASSWORD")?.Replace(" ", string.Empty)
            .Replace("\t", string.Empty)
            .Replace("\r", string.Empty)
            .Replace("\n", string.Empty)
            ?? throw new InvalidOperationException("Thiếu SMARTFARM_SMTP_PASSWORD.");
        string from = Read("SMARTFARM_SMTP_FROM") ?? user;
        int port = int.TryParse(Read("SMARTFARM_SMTP_PORT"), out int p) ? p : 587;

        try
        {
            IPAddress[] addresses = await Dns.GetHostAddressesAsync(host, cancellationToken).ConfigureAwait(false);
            IPAddress? address = addresses.FirstOrDefault(a => a.AddressFamily == AddressFamily.InterNetwork)
                ?? addresses.FirstOrDefault(a => a.AddressFamily == AddressFamily.InterNetworkV6);
            if (address is null)
                throw new InvalidOperationException("Không thể phân giải địa chỉ của máy chủ SMTP.");

            using var socket = new Socket(address.AddressFamily, SocketType.Stream, ProtocolType.Tcp);
            await socket.ConnectAsync(address, port, cancellationToken).ConfigureAwait(false);

            using var client = new SmtpClient();
            SecureSocketOptions socketOptions = port == 465
                ? SecureSocketOptions.SslOnConnect
                : SecureSocketOptions.StartTls;
            await client.ConnectAsync(socket, host, port, socketOptions, cancellationToken).ConfigureAwait(false);
            await client.AuthenticateAsync(user, password, cancellationToken).ConfigureAwait(false);

            var message = new MimeMessage();
            message.From.Add(new MailboxAddress("SmartFarm", from));
            message.To.Add(MailboxAddress.Parse(to));
            message.Subject = subject;
            message.Body = new TextPart("plain") { Text = body };

            await ((IMailTransport)client).SendAsync(message, cancellationToken).ConfigureAwait(false);
            await client.DisconnectAsync(true, cancellationToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            throw new InvalidOperationException("Lỗi kết nối SMTP: " + ex.Message, ex);
        }
    }

    private static string? Read(string name)
    {
        foreach (EnvironmentVariableTarget target in new[]
                 { EnvironmentVariableTarget.Process, EnvironmentVariableTarget.User, EnvironmentVariableTarget.Machine })
        {
            string? value = Environment.GetEnvironmentVariable(name, target);
            if (!string.IsNullOrWhiteSpace(value)) return value.Trim();
        }

        return null;
    }
}
