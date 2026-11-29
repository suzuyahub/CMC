using System.ComponentModel;
using System.Runtime.InteropServices;

namespace CMC;

/// <summary>
/// グローバル(Windows全体)の左クリック検知。WH_MOUSE_LL を使用。
/// 他アプリ(Chrome, FL Studio など)上のクリックも検知します。
/// ※ 管理者権限で動くアプリ上のクリックは、CMC も管理者権限でないと検知できません。
/// </summary>
internal sealed class MouseHook : IDisposable
{
    private readonly NativeMethods.LowLevelMouseProc _proc;   // GC されないよう保持
    private IntPtr _hook = IntPtr.Zero;

    /// <summary>左ボタンが押された(画面座標)。フックのコールバック内で呼ばれるので処理は軽く。</summary>
    public event Action<Point>? LeftButtonDown;

    public MouseHook()
    {
        _proc = HookCallback;
    }

    public void Start()
    {
        if (_hook != IntPtr.Zero)
        {
            return;
        }

        _hook = NativeMethods.SetWindowsHookEx(
            NativeMethods.WH_MOUSE_LL,
            _proc,
            NativeMethods.GetModuleHandle(null),
            0);

        if (_hook == IntPtr.Zero)
        {
            throw new Win32Exception(Marshal.GetLastWin32Error());
        }
    }

    private IntPtr HookCallback(int nCode, IntPtr wParam, IntPtr lParam)
    {
        if (nCode >= 0 && wParam == (IntPtr)NativeMethods.WM_LBUTTONDOWN)
        {
            try
            {
                var info = Marshal.PtrToStructure<NativeMethods.MSLLHOOKSTRUCT>(lParam);
                LeftButtonDown?.Invoke(new Point(info.pt.X, info.pt.Y));
            }
            catch
            {
                // フック内で例外を出すと入力が不安定になるため握りつぶす
            }
        }

        return NativeMethods.CallNextHookEx(_hook, nCode, wParam, lParam);
    }

    public void Dispose()
    {
        if (_hook != IntPtr.Zero)
        {
            NativeMethods.UnhookWindowsHookEx(_hook);
            _hook = IntPtr.Zero;
        }
    }
}
