using Microsoft.Win32;

namespace CMC;

/// <summary>PC起動時の自動起動(HKCU の Run キー)。インストーラーと同じキーを使います。</summary>
internal static class AutoStart
{
    private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";

    public static bool IsEnabled
    {
        get
        {
            try
            {
                using var key = Registry.CurrentUser.OpenSubKey(RunKey);
                return key?.GetValue(AppConfig.AppName) is string;
            }
            catch
            {
                return false;
            }
        }
    }

    public static void SetEnabled(bool enabled)
    {
        using var key = Registry.CurrentUser.CreateSubKey(RunKey, true);
        if (enabled)
        {
            var exe = Environment.ProcessPath ?? Application.ExecutablePath;
            key.SetValue(AppConfig.AppName, "\"" + exe + "\"", RegistryValueKind.String);
        }
        else
        {
            key.DeleteValue(AppConfig.AppName, false);
        }
    }
}
