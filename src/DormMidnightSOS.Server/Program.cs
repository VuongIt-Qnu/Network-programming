using DormMidnightSOS.Server.Forms;

namespace DormMidnightSOS.Server;

internal static class Program
{
    [STAThread]
    static void Main()
    {
        ApplicationConfiguration.Initialize();
        Application.SetHighDpiMode(HighDpiMode.SystemAware);
        
        var form = new ServerDashboardForm();
        Application.Run(form);
    }
}