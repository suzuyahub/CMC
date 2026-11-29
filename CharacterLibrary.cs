using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Text.RegularExpressions;

namespace CMC;

/// <summary>
/// character フォルダの GIF を扱います。
/// 図鑑の一覧はビルド時に生成された CharacterManifest(ファイル名=番号)から取得します。
/// ファイル名は 1.gif, 2.gif, 3.gif ... の形式(先頭0なしの数字)にしてください。
/// </summary>
internal static class CharacterLibrary
{
    private static readonly Regex NumberName = new(@"^[1-9][0-9]{0,5}$", RegexOptions.Compiled);

    private static readonly string Dir =
        Path.Combine(AppContext.BaseDirectory, AppConfig.CharacterFolderName);

    /// <summary>ビルド時に確認された全番号(昇順)。</summary>
    public static IReadOnlyList<int> AllIds { get; } = CharacterManifest.Names
        .Where(n => NumberName.IsMatch(n))
        .Select(n => int.Parse(n))
        .Distinct()
        .OrderBy(i => i)
        .ToArray();

    /// <summary>現在ファイルが実在する番号(ポップアップ抽選の対象)。</summary>
    public static IReadOnlyList<int> AvailableIds => AllIds.Where(Exists).ToArray();

    public static string GetPath(int id) => Path.Combine(Dir, id + ".gif");

    public static bool Exists(int id) => File.Exists(GetPath(id));

    public static byte[]? TryReadBytes(int id)
    {
        try
        {
            var path = GetPath(id);
            return File.Exists(path) ? File.ReadAllBytes(path) : null;
        }
        catch
        {
            return null;
        }
    }

    /// <summary>図鑑用サムネイル(1フレーム目を正方形に収めたもの)。</summary>
    public static Bitmap? TryCreateThumbnail(int id, int size)
    {
        var bytes = TryReadBytes(id);
        if (bytes == null)
        {
            return null;
        }

        try
        {
            using var ms = new MemoryStream(bytes);
            using var img = Image.FromStream(ms);

            var bmp = new Bitmap(size, size, PixelFormat.Format32bppArgb);
            using var g = Graphics.FromImage(bmp);
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            g.SmoothingMode = SmoothingMode.HighQuality;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;

            float scale = Math.Min((float)size / img.Width, (float)size / img.Height);
            float w = img.Width * scale;
            float h = img.Height * scale;
            g.DrawImage(img, (size - w) / 2f, (size - h) / 2f, w, h);
            return bmp;
        }
        catch
        {
            return null;
        }
    }
}
