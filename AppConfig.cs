namespace CMC;

/// <summary>アプリ全体の定数。</summary>
internal static class AppConfig
{
    public const string AppName = "CMC";

    /// <summary>出現確率の分母(1/n)。本番は 100。</summary>
    public const int DefaultDenominator = 100;

    /// <summary>
    /// 1フレームだけの GIF(静止画)を表示する時間(ミリ秒)。
    /// アニメーション GIF は「1回再生し終わるまで」表示するので、この値は使いません。
    /// </summary>
    public const int PopupStillDurationMs = 1500;

    /// <summary>ポップアップの最大サイズ(96dpi換算のピクセル)。これを超える GIF のみ縮小。</summary>
    public const int PopupMaxSizeDip = 360;

    public const string CharacterFolderName = "character";

    /// <summary>メニュー「お問い合わせ」で開く製作者のページ。</summary>
    public const string ContactUrl = "https://x.com/suzuya_ex";
}
