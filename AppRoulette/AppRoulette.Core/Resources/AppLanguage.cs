using System.Globalization;

namespace AppRoulette.Resources;

/// <summary>
/// 画面の言語を決めます。
/// 表示言語が日本語なら日本語、それ以外の言語では英語を使います。
/// </summary>
/// <remarks>
/// Core の文字（<see cref="CoreStrings"/>）は
/// <see cref="CultureInfo.CurrentUICulture"/> で選ばれます。
/// 画面の文字（アプリの Strings フォルダーの Resources.resw）も同じ言語になるよう、
/// アプリの起動時に、選んだ表示の言語（<see cref="AppAppearance"/>）を
/// 両方に指定します。
/// </remarks>
public static class AppLanguage
{
    /// <summary>日本語の言語コード。</summary>
    public const string JAPANESE = "ja";

    /// <summary>日本語のリソースの言語タグ。</summary>
    public const string JAPANESE_TAG = "ja-JP";

    /// <summary>日本語以外で使う、英語のリソースの言語タグ。</summary>
    public const string ENGLISH_TAG = "en-US";

    /// <summary>
    /// 今の表示言語が日本語かどうかを返します。
    /// </summary>
    /// <returns>日本語なら <c>true</c>。</returns>
    public static bool IsJapanese() => IsJapanese(CultureInfo.CurrentUICulture);

    /// <summary>
    /// 指定した言語が日本語かどうかを返します。
    /// </summary>
    /// <param name="culture">表示言語。</param>
    /// <returns>日本語なら <c>true</c>。</returns>
    public static bool IsJapanese(CultureInfo culture) =>
        culture.TwoLetterISOLanguageName == JAPANESE;

    /// <summary>
    /// 今の表示言語で使うリソースの言語タグを返します。
    /// </summary>
    /// <returns>日本語なら <c>ja-JP</c>、それ以外は <c>en-US</c>。</returns>
    public static string ResourceLanguageTag() =>
        ResourceLanguageTag(CultureInfo.CurrentUICulture);

    /// <summary>
    /// 指定した言語で使うリソースの言語タグを返します。
    /// </summary>
    /// <param name="culture">表示言語。</param>
    /// <returns>日本語なら <c>ja-JP</c>、それ以外は <c>en-US</c>。</returns>
    public static string ResourceLanguageTag(CultureInfo culture) =>
        IsJapanese(culture) ? JAPANESE_TAG : ENGLISH_TAG;
}

/// <summary>
/// リソースの文字（<c>{0}</c> などの埋め込み先を含む）に値を埋め込みます。
/// 数値や日時の書式は <see cref="CultureInfo.CurrentCulture"/> に従います。
/// </summary>
public static class Text
{
    /// <summary>
    /// 文字に値を埋め込みます。
    /// </summary>
    /// <param name="format">埋め込み先を含む文字。</param>
    /// <param name="args">埋め込む値。</param>
    /// <returns>値を埋め込んだ文字。</returns>
    public static string Format(string format, params object?[] args) =>
        string.Format(CultureInfo.CurrentCulture, format, args);
}
