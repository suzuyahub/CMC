using System.Diagnostics;
using System.Reflection;

namespace CMC;

/// <summary>
/// タスクトレイ常駐の本体。
///  - アイコンをクリック(左/右どちらでも)でメニューを表示
///  - グローバルマウスフックで左クリックを監視し、1/n の確率で GIF をポップアップ
/// </summary>
internal sealed class TrayApplicationContext : ApplicationContext
{
    // NotifyIcon は左クリックではメニューを出さないため、内部メソッドを呼んで出す
    private static readonly MethodInfo? ShowContextMenuMethod =
        typeof(NotifyIcon).GetMethod("ShowContextMenu", BindingFlags.Instance | BindingFlags.NonPublic);

    private readonly NotifyIcon _notifyIcon;
    private readonly ContextMenuStrip _menu;
    private readonly ToolStripMenuItem _zukanItem;
    private readonly ToolStripMenuItem _resumeItem;
    private readonly ToolStripMenuItem _pauseItem;
    private readonly ToolStripMenuItem _autoStartItem;
    private readonly ToolStripMenuItem _contactItem;
    private readonly ToolStripMenuItem _exitItem;

    private readonly CollectionStore _store = new();
    private readonly MouseHook _hook = new();
    private readonly Control _marshal = new();   // フックの外(UIスレッド)で処理を行うための窓口

    private ZukanForm? _zukan;
    private bool _enabled = true;
    private bool _exiting;

    public TrayApplicationContext()
    {
        _ = _marshal.Handle;   // ハンドルを作っておく(BeginInvoke に必要)

        _zukanItem = new ToolStripMenuItem("図鑑");
        _zukanItem.Click += (_, _) => ShowZukan();

        _resumeItem = new ToolStripMenuItem("左クリックでの出現を再開");
        _resumeItem.Click += (_, _) => SetEnabled(true);

        _pauseItem = new ToolStripMenuItem("左クリックでの出現を停止");
        _pauseItem.Click += (_, _) => SetEnabled(false);

        _autoStartItem = new ToolStripMenuItem("起動時に自動起動");
        _autoStartItem.Click += (_, _) => ToggleAutoStart();

        _contactItem = new ToolStripMenuItem("お問い合わせ");
        _contactItem.Click += (_, _) => OpenContactPage();

        _exitItem = new ToolStripMenuItem("終了");
        _exitItem.Click += (_, _) => ExitApp();

        _menu = new ContextMenuStrip();
        _menu.Items.AddRange(new ToolStripItem[]
        {
            _zukanItem,
            new ToolStripSeparator(),
            _resumeItem,
            _pauseItem,
            new ToolStripSeparator(),
            _autoStartItem,
            _contactItem,     // 「起動時に自動起動」の下
            new ToolStripSeparator(),
            _exitItem
        });
        _menu.Opening += (_, _) =>
        {
            RefreshMenuState();
            Admin.PrepareMenu(_menu, _autoStartItem);   // Ctrl+Shift+C 押下中のみ項目追加(テストビルドのみ)
        };

        _notifyIcon = new NotifyIcon
        {
            Icon = TrayIconFactory.Create(),
            Text = AppConfig.AppName + Admin.BuildLabel,
            ContextMenuStrip = _menu,
            Visible = true
        };
        _notifyIcon.MouseUp += OnNotifyIconMouseUp;

        _hook.LeftButtonDown += OnLeftButtonDown;
        try
        {
            _hook.Start();
        }
        catch (Exception ex)
        {
            MessageBox.Show(
                "マウスの監視を開始できませんでした。\n" + ex.Message,
                AppConfig.AppName,
                MessageBoxButtons.OK,
                MessageBoxIcon.Error);
            _notifyIcon.Visible = false;
            _notifyIcon.Dispose();
            Environment.Exit(1);
        }
    }

    // ------------------------------------------------------------------
    //  トレイ
    // ------------------------------------------------------------------

    private void OnNotifyIconMouseUp(object? sender, MouseEventArgs e)
    {
        // 右クリックは NotifyIcon が自動でメニューを出す。左クリックは自前で出す。
        if (e.Button == MouseButtons.Left)
        {
            if (ShowContextMenuMethod != null)
            {
                ShowContextMenuMethod.Invoke(_notifyIcon, null);
            }
            else
            {
                _menu.Show(Cursor.Position);
            }
        }
    }

    private void RefreshMenuState()
    {
        _resumeItem.Enabled = !_enabled;
        _pauseItem.Enabled = _enabled;
        _autoStartItem.Checked = AutoStart.IsEnabled;
    }

    private void SetEnabled(bool enabled)
    {
        _enabled = enabled;
        _notifyIcon.Text = AppConfig.AppName + (enabled ? "" : " (停止中)") + Admin.BuildLabel;
    }

    private void ToggleAutoStart()
    {
        try
        {
            AutoStart.SetEnabled(!AutoStart.IsEnabled);
        }
        catch (Exception ex)
        {
            MessageBox.Show(
                "自動起動の設定を変更できませんでした。\n" + ex.Message,
                AppConfig.AppName,
                MessageBoxButtons.OK,
                MessageBoxIcon.Warning);
        }
    }

    private void OpenContactPage()
    {
        try
        {
            // 既定のブラウザで開く
            Process.Start(new ProcessStartInfo(AppConfig.ContactUrl) { UseShellExecute = true });
        }
        catch (Exception ex)
        {
            MessageBox.Show(
                "ページを開けませんでした。\n" + AppConfig.ContactUrl + "\n\n" + ex.Message,
                AppConfig.AppName,
                MessageBoxButtons.OK,
                MessageBoxIcon.Warning);
        }
    }

    private void ShowZukan()
    {
        if (_zukan != null && !_zukan.IsDisposed)
        {
            if (_zukan.WindowState == FormWindowState.Minimized)
            {
                _zukan.WindowState = FormWindowState.Normal;
            }

            _zukan.Activate();
            return;
        }

        _zukan = new ZukanForm(_store);
        _zukan.FormClosed += (_, _) => _zukan = null;
        _zukan.Show();
        _zukan.Activate();
    }

    private void ExitApp()
    {
        if (_exiting)
        {
            return;
        }

        _exiting = true;
        _hook.Dispose();
        _notifyIcon.Visible = false;
        _zukan?.Close();
        ExitThread();
    }

    // ------------------------------------------------------------------
    //  クリック → 抽選 → ポップアップ
    // ------------------------------------------------------------------

    /// <summary>フックのコールバック内(軽い処理のみ)。当選したら UI スレッドへ処理を渡す。</summary>
    private void OnLeftButtonDown(Point screenPoint)
    {
        if (!_enabled || _exiting)
        {
            return;
        }

        int n = Math.Max(1, Admin.Denominator);
        if (Random.Shared.Next(n) != 0)
        {
            return;
        }

        try
        {
            _marshal.BeginInvoke(new Action(() => SpawnPopup(screenPoint)));
        }
        catch
        {
            // 終了処理中など
        }
    }

    private void SpawnPopup(Point screenPoint)
    {
        try
        {
            var ids = CharacterLibrary.AvailableIds;
            if (ids.Count == 0)
            {
                return;
            }

            int id = ids[Random.Shared.Next(ids.Count)];
            var bytes = CharacterLibrary.TryReadBytes(id);
            if (bytes == null)
            {
                return;
            }

            var popup = GifPopupForm.TryCreate(bytes, screenPoint);
            if (popup == null)
            {
                return;
            }

            popup.Popup();
            _store.MarkSeen(id);   // 図鑑に登録
        }
        catch
        {
            // ポップアップの失敗でアプリを落とさない
        }
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _hook.Dispose();
            _notifyIcon.Dispose();
            _menu.Dispose();
            _marshal.Dispose();
        }

        base.Dispose(disposing);
    }
}
