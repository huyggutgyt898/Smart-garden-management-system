using System;
using System.Text;
using SmartFarm.Core.Common;

namespace SmartFarm.Tools;

internal static class Program
{
    private static int Main(string[] args)
    {
        // Mật khẩu có thể truyền qua tham số (tiện cho script) hoặc nhập ẩn khi chạy.
        string? password = args.Length > 0 ? args[0] : ReadHidden("Nhập mật khẩu: ");
        if (string.IsNullOrEmpty(password))
        {
            Console.Error.WriteLine("Mật khẩu không được để trống.");
            return 1;
        }

        if (args.Length == 0)
        {
            string? confirm = ReadHidden("Nhập lại mật khẩu: ");
            if (confirm != password)
            {
                Console.Error.WriteLine("Hai lần nhập không khớp.");
                return 1;
            }
        }

        Console.WriteLine(PasswordHasher.HashPassword(password));
        return 0;
    }

    private static string? ReadHidden(string prompt)
    {
        if (Console.IsInputRedirected) return Console.ReadLine();

        Console.Write(prompt);
        var builder = new StringBuilder();
        while (true)
        {
            ConsoleKeyInfo key = Console.ReadKey(intercept: true);
            if (key.Key == ConsoleKey.Enter)
            {
                Console.WriteLine();
                return builder.ToString();
            }
            if (key.Key == ConsoleKey.Backspace)
            {
                if (builder.Length > 0) builder.Length--;
            }
            else if (!char.IsControl(key.KeyChar))
            {
                builder.Append(key.KeyChar);
            }
        }
    }
}
