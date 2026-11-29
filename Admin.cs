// =====================================================================
//  Admin.cs  ―  テスト用の管理者機能(出現確率 1/n の変更)
//
//  ・CMC_ADMIN が定義されたビルド(build-test.bat)でのみ有効になります。
//  ・通常ビルド(build-release.bat)では下の #else 側(何もしない空実装)が使われ、
//    確率変更のコードは実行ファイルに一切含まれません。
//  ・使い方: Ctrl + Shift + C を押しながらタスクトレイのアイコンをクリック
//            → メニューに「確率変更」が追加されます。
//  ・変更した確率は保存されません(再起動すると 1/100 に戻ります)。
//
//  完全に消したい場合: このファイルの #if CMC_ADMIN ～ #else の間を削除し、
//  #else 側の実装だけを残してください。
// =====================================================================
#if CMC_ADMIN
using static CMC.NativeMethods;

namespace CMC;

internal static class Admin
{
    /// <summary>トレイのツールチップに付く、テストビルドの目印。</summary>
    public const string BuildLabel = " [ADMIN BUILD]";

    private static int _denominator = AppConfig.DefaultDenominator;
    private static ToolStripMenuItem? _item;

    /// <summary>現在の出現確率の分母(1/n の n)。</summary>
    public static int Denominator => _denominator;

    /// <summary>
    /// メニューを開くタイミングで呼ばれる。
    /// Ctrl+Shift+C が押されていれば「確率変更」を anchor の直前に追加する。
    /// </summary>
    public static void PrepareMenu(ContextMenuStrip menu, ToolStripItem anchor)
    {
        if (_item != null)
        {
            menu.Items.Remove(_item);
            _item.Dispose();
            _item = null;
        }

        if (!IsHotkeyHeld())
        {
            return;
        }

        _item = new ToolStripMenuItem($"確率変更 (現在 1/{_denominator})");
        _item.Click += (_, _) => ShowDialog();
        menu.Items.Insert(menu.Items.IndexOf(anchor), _item);
    }

    private static bool IsHotkeyHeld() =>
        IsDown(VK_CONTROL) && IsDown(VK_SHIFT) && IsDown(VK_C);

    private static bool IsDown(int vk) => (GetAsyncKeyState(vk) & 0x8000) != 0;

    private static void ShowDialog()
    {
        using var form = new Form
        {
            Text = "確率変更 (ADMIN)",
            FormBorderStyle = FormBorderStyle.FixedDialog,
            StartPosition = FormStartPosition.CenterScreen,
            MaximizeBox = false,
            MinimizeBox = false,
            ShowInTaskbar = false,
            TopMost = true,
            AutoScaleDimensions = new SizeF(96F, 96F),
            AutoScaleMode = AutoScaleMode.Dpi,
            ClientSize = new Size(320, 120),
            Font = SystemFonts.MessageBoxFont ?? Control.DefaultFont
        };

        var label = new Label { Text = "出現確率  1 /", AutoSize = true, Location = new Point(16, 24) };
        var number = new NumericUpDown
        {
            Minimum = 1,
            Maximum = 100000,
            Value = Math.Clamp(_denominator, 1, 100000),
            Location = new Point(110, 20),
            Width = 110
        };
        var hint = new Label
        {
            Text = "1 にすると毎回出現します(再起動で 1/100 に戻ります)",
            AutoSize = true,
            Location = new Point(16, 54)
        };
        var ok = new Button { Text = "OK", DialogResult = DialogResult.OK, Location = new Point(140, 82), Width = 80 };
        var cancel = new Button { Text = "キャンセル", DialogResult = DialogResult.Cancel, Location = new Point(228, 82), Width = 80 };

        form.Controls.AddRange(new Control[] { label, number, hint, ok, cancel });
        form.AcceptButton = ok;
        form.CancelButton = cancel;

        if (form.ShowDialog() == DialogResult.OK)
        {
            _denominator = (int)number.Value;
        }
    }
}
#else
namespace CMC;

// 本番ビルド用の空実装(確率は常に AppConfig.DefaultDenominator)
internal static class Admin
{
    public const string BuildLabel = "";

    public static int Denominator => AppConfig.DefaultDenominator;

    public static void PrepareMenu(ContextMenuStrip menu, ToolStripItem anchor)
    {
    }
}
#endif
