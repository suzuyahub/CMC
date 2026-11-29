namespace CMC;

/// <summary>図鑑まわりの配色(黒基調)とダークモード適用。</summary>
internal static class DarkTheme
{
    public static readonly Color Window = Color.FromArgb(16, 16, 18);
    public static readonly Color Header = Color.FromArgb(28, 28, 32);
    public static readonly Color Text = Color.FromArgb(235, 235, 240);
    public static readonly Color TextDim = Color.FromArgb(135, 135, 145);

    public static readonly Color TileSeen = Color.FromArgb(34, 34, 38);
    public static readonly Color TileUnseen = Color.FromArgb(26, 26, 29);
    public static readonly Color TileBorderSeen = Color.FromArgb(90, 90, 102);
    public static readonly Color TileBorderUnseen = Color.FromArgb(52, 52, 58);
    public static readonly Color Question = Color.FromArgb(105, 105, 116);

    /// <summary>タイトルバーを黒くする(Windows 10 後期 / 11)。</summary>
    public static void UseDarkTitleBar(IntPtr handle)
    {
        try
        {
            int on = 1;
            if (NativeMethods.DwmSetWindowAttribute(handle, 20, ref on, sizeof(int)) != 0)
            {
                NativeMethods.DwmSetWindowAttribute(handle, 19, ref on, sizeof(int));
            }
        }
        catch
        {
            // 非対応環境では無視
        }
    }

    /// <summary>スクロールバーを黒くする。</summary>
    public static void UseDarkScrollBars(IntPtr handle)
    {
        try
        {
            NativeMethods.SetWindowTheme(handle, "DarkMode_Explorer", null);
        }
        catch
        {
            // 非対応環境では無視
        }
    }
}

/// <summary>図鑑ウィンドウ。取得済みは画像、未取得は「？」で表示します。</summary>
internal sealed class ZukanForm : Form
{
    private readonly CollectionStore _store;
    private readonly Label _header = new();
    private readonly FlowLayoutPanel _panel = new();
    private readonly List<Bitmap> _thumbs = new();
    private readonly float _scale;

    public ZukanForm(CollectionStore store)
    {
        _store = store;
        _scale = DeviceDpi / 96f;

        AutoScaleMode = AutoScaleMode.None;
        Text = "CMC 図鑑";
        Icon = TrayIconFactory.Create();
        Font = SystemFonts.MessageBoxFont ?? Font;
        StartPosition = FormStartPosition.CenterScreen;
        ClientSize = new Size(S(640), S(480));
        MinimumSize = new Size(S(380), S(320));
        BackColor = DarkTheme.Window;
        ForeColor = DarkTheme.Text;

        _header.Dock = DockStyle.Top;
        _header.Height = S(40);
        _header.TextAlign = ContentAlignment.MiddleLeft;
        _header.Padding = new Padding(S(12), 0, 0, 0);
        _header.Font = new Font(Font.FontFamily, Font.Size + 2f, FontStyle.Bold);
        _header.BackColor = DarkTheme.Header;
        _header.ForeColor = DarkTheme.Text;

        _panel.Dock = DockStyle.Fill;
        _panel.AutoScroll = true;
        _panel.WrapContents = true;
        _panel.FlowDirection = FlowDirection.LeftToRight;
        _panel.Padding = new Padding(S(8));
        _panel.BackColor = DarkTheme.Window;
        _panel.ForeColor = DarkTheme.Text;
        _panel.HandleCreated += (_, _) => DarkTheme.UseDarkScrollBars(_panel.Handle);

        // Dock の都合で Fill を先に追加する
        Controls.Add(_panel);
        Controls.Add(_header);

        Rebuild();
        _store.Changed += OnStoreChanged;
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        DarkTheme.UseDarkTitleBar(Handle);
    }

    private int S(int v) => (int)Math.Round(v * _scale);

    private void OnStoreChanged()
    {
        if (!IsDisposed)
        {
            Rebuild();
        }
    }

    private void Rebuild()
    {
        _panel.SuspendLayout();

        // Dispose すると Controls から外れるため、コピーしてから回す
        foreach (var c in _panel.Controls.Cast<Control>().ToList())
        {
            c.Dispose();
        }

        DisposeThumbs();

        int box = S(120);
        int height = box + S(24);
        var ids = CharacterLibrary.AllIds;
        int seenCount = 0;

        foreach (int id in ids)
        {
            bool seen = _store.IsSeen(id);
            Bitmap? thumb = null;
            if (seen)
            {
                seenCount++;
                thumb = CharacterLibrary.TryCreateThumbnail(id, box - S(8));
                if (thumb != null)
                {
                    _thumbs.Add(thumb);
                }
            }

            var tile = new ZukanTile(id, seen, thumb, box, height)
            {
                Margin = new Padding(S(6))
            };
            tile.Click += OnTileClick;
            _panel.Controls.Add(tile);
        }

        _header.Text = ids.Count == 0
            ? "character フォルダに GIF がありません"
            : $"取得済み {seenCount} / {ids.Count}";

        _panel.ResumeLayout();
    }

    private void OnTileClick(object? sender, EventArgs e)
    {
        if (sender is ZukanTile { IsSeen: true } tile)
        {
            var bytes = CharacterLibrary.TryReadBytes(tile.CharacterId);
            if (bytes == null)
            {
                return;
            }

            try
            {
                using var preview = new GifPreviewForm(tile.CharacterId, bytes);
                preview.ShowDialog(this);
            }
            catch
            {
                // 壊れた GIF は無視
            }
        }
    }

    private void DisposeThumbs()
    {
        foreach (var t in _thumbs)
        {
            t.Dispose();
        }

        _thumbs.Clear();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _store.Changed -= OnStoreChanged;
            DisposeThumbs();
            _header.Font?.Dispose();
        }

        base.Dispose(disposing);
    }
}

/// <summary>図鑑の1マス。</summary>
internal sealed class ZukanTile : Control
{
    private readonly bool _seen;
    private readonly Bitmap? _thumb;
    private readonly int _box;
    private readonly Font _bigFont;

    public int CharacterId { get; }

    public bool IsSeen => _seen;

    public ZukanTile(int id, bool seen, Bitmap? thumb, int box, int height)
    {
        CharacterId = id;
        _seen = seen;
        _thumb = thumb;
        _box = box;

        SetStyle(
            ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
            ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw,
            true);

        Size = new Size(box, height);
        BackColor = DarkTheme.Window;
        ForeColor = DarkTheme.Text;
        Cursor = seen ? Cursors.Hand : Cursors.Default;

        var family = SystemFonts.MessageBoxFont?.FontFamily ?? FontFamily.GenericSansSerif;
        _bigFont = new Font(family, 28f, FontStyle.Bold);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(BackColor);

        var rect = new Rectangle(0, 0, _box - 1, _box - 1);
        using (var fill = new SolidBrush(_seen ? DarkTheme.TileSeen : DarkTheme.TileUnseen))
        {
            g.FillRectangle(fill, rect);
        }

        using (var pen = new Pen(_seen ? DarkTheme.TileBorderSeen : DarkTheme.TileBorderUnseen))
        {
            g.DrawRectangle(pen, rect);
        }

        if (_seen && _thumb != null)
        {
            g.DrawImage(_thumb, (_box - _thumb.Width) / 2, (_box - _thumb.Height) / 2, _thumb.Width, _thumb.Height);
        }
        else
        {
            // 未取得は「？」
            TextRenderer.DrawText(
                g,
                _seen ? "NO IMAGE" : "？",
                _bigFont,
                rect,
                DarkTheme.Question,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
        }

        var caption = new Rectangle(0, _box + 2, _box, Height - _box - 2);
        TextRenderer.DrawText(
            g,
            $"No.{CharacterId}",
            Font,
            caption,
            _seen ? DarkTheme.Text : DarkTheme.TextDim,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _bigFont.Dispose();
        }

        base.Dispose(disposing);
    }
}

/// <summary>取得済みの GIF を動かして見るための小さなウィンドウ(黒基調)。</summary>
internal sealed class GifPreviewForm : Form
{
    private readonly MemoryStream _stream;
    private readonly Image _image;

    public GifPreviewForm(int id, byte[] bytes)
    {
        _stream = new MemoryStream(bytes);
        _image = Image.FromStream(_stream);

        float s = DeviceDpi / 96f;
        AutoScaleMode = AutoScaleMode.None;
        Text = $"No.{id}";
        Font = SystemFonts.MessageBoxFont ?? Font;
        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.SizableToolWindow;
        ShowInTaskbar = false;
        BackColor = DarkTheme.Window;
        ForeColor = DarkTheme.Text;

        double max = 480 * s;
        double min = 200 * s;
        double scale = Math.Min(1.0, Math.Min(max / _image.Width, max / _image.Height));
        int w = (int)Math.Max(min, _image.Width * scale);
        int h = (int)Math.Max(min, _image.Height * scale);
        ClientSize = new Size(w, h);

        Controls.Add(new PictureBox
        {
            Dock = DockStyle.Fill,
            SizeMode = PictureBoxSizeMode.Zoom,
            Image = _image,
            BackColor = DarkTheme.Window
        });
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        DarkTheme.UseDarkTitleBar(Handle);
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        if (disposing)
        {
            _image.Dispose();
            _stream.Dispose();
        }
    }
}
