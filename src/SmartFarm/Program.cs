using System;
using System.Windows.Forms;
using SmartFarm.Data;
using SmartFarm.Features.Auth.Forms;
namespace SmartFarm;
internal static class Program
{
    [STAThread]
    static void Main()
    {
        ApplicationConfiguration.Initialize();
        try
        {
            // Luôn bắt đầu từ màn hình đăng nhập; không có đường tắt vào Dashboard.
            Application.Run(new LoginForm());
        }
        finally
        {
            DbConnection.Shutdown();
        }
    }
}
