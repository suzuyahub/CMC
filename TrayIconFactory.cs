using System.Drawing.Drawing2D;
using System.Drawing.Imaging;

namespace CMC;

/// <summary>
/// アイコンの用意。実行ファイルと同じ場所に app.ico があればそれを使い、
/// なければ仮の猫アイコンをその場で描画します。
/// </summary>
internal static class TrayIconFactory
{
    public static Icon Create()
    {
        try
        {
            var path = Path.Combine(AppContext.BaseDirectory, "app.ico");
            if (File.Exists(path))
            {
                return new Icon(path, SystemInformation.SmallIconSize);
            }
        }
        catch
        {
            // 読めなければ仮アイコン
        }

        return CreatePlaceholder();
    }

    private static Icon CreatePlaceholder()
    {
        using var bmp = new Bitmap(32, 32, PixelFormat.Format32bppArgb);
        using (var g = Graphics.FromImage(bmp))
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(Color.Transparent);

            using var orange = new SolidBrush(Color.FromArgb(255, 245, 166, 35));
            using var dark = new SolidBrush(Color.FromArgb(255, 60, 40, 20));

            g.FillPolygon(orange, new[] { new Point(4, 14), new Point(6, 2), new Point(14, 8) });
            g.FillPolygon(orange, new[] { new Point(28, 14), new Point(26, 2), new Point(18, 8) });
            g.FillEllipse(orange, 3, 7, 26, 23);
            g.FillEllipse(dark, 10, 15, 4, 5);
            g.FillEllipse(dark, 18, 15, 4, 5);
            g.FillPolygon(dark, new[] { new Point(14, 22), new Point(18, 22), new Point(16, 24) });
        }

        // アイコンはプロセス存続中ずっと使うので、ハンドルは解放しない(1個のみ)
        return Icon.FromHandle(bmp.GetHicon());
    }
}
