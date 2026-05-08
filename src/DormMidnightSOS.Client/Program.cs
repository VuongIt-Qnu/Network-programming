using DormMidnightSOS.Client.Forms;

namespace DormMidnightSOS.Client;

static class Program
{
    [STAThread]
    static void Main()
    {
        ApplicationConfiguration.Initialize();
        Application.Run(new StudentClientForm());
    }
}