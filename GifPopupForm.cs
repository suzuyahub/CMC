using System.Diagnostics;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using static CMC.NativeMethods;

namespace CMC;

/// <summary>
/// クリック位置に出す GIF のポップアップ。
///  - 枠なし / 最前面 / フォーカスを奪わない / クリック透過
///  - UpdateLayeredWindow によるピクセル単位の透過(GIFの透明部分は透ける)
///  - フェード等の演出なし。GIF が1回再生し終わったら閉じる
/// </summary>
internal sealed class GifPopupForm : Form
{
    private MemoryStream? _stream;
    private Image? _gif;
    private FrameDimension? _dimension;
    private int _frameCount = 1;
    private int[] _delaysMs = Array.Empty<int>();
    private int _totalMs = 1;
    private int _durationMs = 1;   // 表示時間 = GIF 1回分の再生時間

    private int _width;
    private int _height;
    private Point _location;

    // GDI リソース(32bit 上下反転なし DIB を直接 Bitmap として描画する)
    private IntPtr _memDc = IntPtr.Zero;
    private IntPtr _dib = IntPtr.Zero;
    private IntPtr _oldBitmap = IntPtr.Zero;
    private Bitmap? _canvas;
    private Graphics? _graphics;
    private ImageAttributes? _attributes;

    private readonly System.Windows.Forms.Timer _timer = new() { Interval = 16 };
    private readonly Stopwatch _clock = new();
    private int _lastFrame = -1;

    private GifPopupForm()
    {
        AutoScaleMode = AutoScaleMode.None;
        FormBorderStyle = FormBorderStyle.None;
        StartPosition = FormStartPosition.Manual;
        ShowInTaskbar = false;
        TopMost = true;
        _timer.Tick += OnTick;
    }

    /// <summary>失敗時は null を返す(壊れた GIF など)。</summary>
    public static GifPopupForm? TryCreate(byte[] gifBytes, Point clickPoint)
    {
        var form = new GifPopupForm();
        try
        {
            form.Initialize(gifBytes, clickPoint);
            return form;
        }
        catch
        {
            form.Dispose();
            return null;
        }
    }

    protected override bool ShowWithoutActivation => true;

    protected override CreateParams CreateParams
    {
        get
        {
            var cp = base.CreateParams;
            cp.ExStyle |= WS_EX_LAYERED | WS_EX_TRANSPARENT | WS_EX_TOOLWINDOW | WS_EX_NOACTIVATE | WS_EX_TOPMOST;
            return cp;
        }
    }

    private void Initialize(byte[] gifBytes, Point clickPoint)
    {
        _stream = new MemoryStream(gifBytes);
        _gif = Image.FromStream(_stream);

        _dimension = new FrameDimension(_gif.FrameDimensionsList[0]);
        _frameCount = Math.Max(1, _gif.GetFrameCount(_dimension));
        _delaysMs = ReadDelays(_gif, _frameCount);
        _totalMs = Math.Max(1, _delaysMs.Sum());
        _durationMs = _frameCount > 1 ? _totalMs : AppConfig.PopupStillDurationMs;

        // 最大サイズを超える場合のみ縮小(拡大はしない)
        double dpiScale = GetDpiScale(clickPoint);
        double max = AppConfig.PopupMaxSizeDip * dpiScale;
        double scale = Math.Min(1.0, Math.Min(max / _gif.Width, max / _gif.Height));
        _width = Math.Max(1, (int)Math.Round(_gif.Width * scale));
        _height = Math.Max(1, (int)Math.Round(_gif.Height * scale));

        // クリック位置が中心になるように配置し、モニター内に収める
        var bounds = Screen.FromPoint(clickPoint).Bounds;
        int x = clickPoint.X - _width / 2;
        int y = clickPoint.Y - _height / 2;
        x = Math.Clamp(x, bounds.Left, Math.Max(bounds.Left, bounds.Right - _width));
        y = Math.Clamp(y, bounds.Top, Math.Max(bounds.Top, bounds.Bottom - _height));
        _location = new Point(x, y);
        Bounds = new Rectangle(_location, new Size(_width, _height));

        CreateCanvas();
    }

    private void CreateCanvas()
    {
        var bmi = new BITMAPINFO
        {
            bmiHeader = new BITMAPINFOHEADER
            {
                biSize = (uint)Marshal.SizeOf<BITMAPINFOHEADER>(),
                biWidth = _width,
                biHeight = -_height,   // 上から下
                biPlanes = 1,
                biBitCount = 32,
                biCompression = 0      // BI_RGB
            }
        };

        IntPtr bits;
        IntPtr screenDc = GetDC(IntPtr.Zero);
        try
        {
            _memDc = CreateCompatibleDC(screenDc);
            _dib = CreateDIBSection(screenDc, ref bmi, 0, out bits, IntPtr.Zero, 0);
            if (_dib == IntPtr.Zero || bits == IntPtr.Zero)
            {
                throw new InvalidOperationException("CreateDIBSection failed");
            }

            _oldBitmap = SelectObject(_memDc, _dib);
        }
        finally
        {
            ReleaseDC(IntPtr.Zero, screenDc);
        }

        // 乗算済みアルファ(PArgb)で DIB のメモリに直接描画する
        _canvas = new Bitmap(_width, _height, _width * 4, PixelFormat.Format32bppPArgb, bits);
        _graphics = Graphics.FromImage(_canvas);
        _graphics.InterpolationMode = InterpolationMode.HighQualityBilinear;
        _graphics.PixelOffsetMode = PixelOffsetMode.Half;
        _graphics.SmoothingMode = SmoothingMode.HighQuality;

        _attributes = new ImageAttributes();
        _attributes.SetWrapMode(WrapMode.TileFlipXY);
    }

    /// <summary>表示を開始する(フォーカスは奪わない)。</summary>
    public void Popup()
    {
        Show();
        _clock.Restart();
        _lastFrame = -1;
        Render(0);
        _timer.Start();
    }

    private void OnTick(object? sender, EventArgs e)
    {
        long t = _clock.ElapsedMilliseconds;
        if (t >= _durationMs)
        {
            // GIF が1回再生し終わった
            _timer.Stop();
            Close();
            return;
        }

        int frame = _frameCount > 1 ? FrameAt(t) : 0;
        if (frame != _lastFrame)
        {
            Render(frame);
        }
    }

    private int FrameAt(long elapsedMs)
    {
        long acc = 0;
        for (int i = 0; i < _frameCount; i++)
        {
            acc += _delaysMs[i];
            if (elapsedMs < acc)
            {
                return i;
            }
        }

        return _frameCount - 1;
    }

    private void Render(int frame)
    {
        if (!IsHandleCreated || _graphics == null || _gif == null || _dimension == null)
        {
            return;
        }

        if (_frameCount > 1)
        {
            _gif.SelectActiveFrame(_dimension, frame);
        }

        _graphics.Clear(Color.Transparent);
        _graphics.DrawImage(
            _gif,
            new Rectangle(0, 0, _width, _height),
            0, 0, _gif.Width, _gif.Height,
            GraphicsUnit.Pixel,
            _attributes);

        var dst = new POINT { X = _location.X, Y = _location.Y };
        var size = new SIZE { cx = _width, cy = _height };
        var src = new POINT { X = 0, Y = 0 };
        var blend = new BLENDFUNCTION
        {
            BlendOp = AC_SRC_OVER,
            BlendFlags = 0,
            SourceConstantAlpha = 255,
            AlphaFormat = AC_SRC_ALPHA
        };

        IntPtr screenDc = GetDC(IntPtr.Zero);
        try
        {
            UpdateLayeredWindow(Handle, screenDc, ref dst, ref size, _memDc, ref src, 0, ref blend, ULW_ALPHA);
        }
        finally
        {
            ReleaseDC(IntPtr.Zero, screenDc);
        }

        _lastFrame = frame;
    }

    private static int[] ReadDelays(Image img, int frameCount)
    {
        var delays = new int[frameCount];
        Array.Fill(delays, 100);
        try
        {
            // 0x5100 = PropertyTagFrameDelay (1/100秒 x フレーム数, 各4バイト)
            var item = img.GetPropertyItem(0x5100);
            var value = item?.Value;
            if (value != null)
            {
                for (int i = 0; i < frameCount && (i * 4 + 3) < value.Length; i++)
                {
                    int ms = BitConverter.ToInt32(value, i * 4) * 10;
                    delays[i] = ms <= 10 ? 100 : ms;   // ブラウザと同様、極端に短い値は 100ms 扱い
                }
            }
        }
        catch
        {
            // 取得できなければ 100ms 固定
        }

        return delays;
    }

    private static double GetDpiScale(Point p)
    {
        try
        {
            var monitor = MonitorFromPoint(new POINT { X = p.X, Y = p.Y }, 2 /* MONITOR_DEFAULTTONEAREST */);
            if (GetDpiForMonitor(monitor, 0 /* MDT_EFFECTIVE_DPI */, out uint dx, out _) == 0 && dx > 0)
            {
                return dx / 96.0;
            }
        }
        catch
        {
            // 取得できなければ等倍
        }

        return 1.0;
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _timer.Stop();
            _timer.Dispose();
            _graphics?.Dispose();
            _canvas?.Dispose();
            _attributes?.Dispose();
            _gif?.Dispose();
            _stream?.Dispose();
        }

        if (_memDc != IntPtr.Zero)
        {
            if (_oldBitmap != IntPtr.Zero)
            {
                SelectObject(_memDc, _oldBitmap);
            }

            DeleteDC(_memDc);
            _memDc = IntPtr.Zero;
        }

        if (_dib != IntPtr.Zero)
        {
            DeleteObject(_dib);
            _dib = IntPtr.Zero;
        }

        base.Dispose(disposing);
    }
}
