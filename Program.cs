namespace CMC;

internal static class Program
{
    [STAThread]
    private static void Main()
    {
        // 多重起動防止
        using var mutex = new Mutex(true, @"Local\CMC_SingleInstance_6F1B2C", out bool createdNew);
        if (!createdNew)
        {
            return;
        }

        Application.SetHighDpiMode(HighDpiMode.PerMonitorV2);
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        Application.Run(new TrayApplicationContext());
    }
}
