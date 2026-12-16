using System.Globalization;
using System.Text.RegularExpressions;

namespace AppRoulette.Sync;

/// <summary>
/// 同期形式 v1 の日時の読み書き（<c>shared/sync-format.md</c> 2.7、2.8）。
/// 書くときは UTC でミリ秒まで（<c>yyyy-MM-ddTHH:mm:ss.fffZ</c>）。
/// 読むときは、小数の秒が 3 桁より多くても、無くても、時差が付いていても読み、
/// ミリ秒より細かい値は切り捨てる。
/// </summary>
public static class SyncTimestamp
{
    /// <summary>書くときの日時の書式。</summary>
    private const string FORMAT = "yyyy-MM-dd'T'HH:mm:ss.fff'Z'";

    /// <summary>小数の秒のうち、使う桁数（ミリ秒まで）。</summary>
    private const int FRACTION_DIGITS = 3;

    /// <summary>読める日時の形。</summary>
    private static readonly Regex TIME_PATTERN = new(
        "^([0-9]{4})-([0-9]{2})-([0-9]{2})T([0-9]{2}):([0-9]{2}):([0-9]{2})"
        + "(?:\\.([0-9]+))?(Z|[+-][0-9]{2}:[0-9]{2})$",
        RegexOptions.CultureInvariant);

    /// <summary>
    /// 日時の文字列を読みます。
    /// </summary>
    /// <param name="text">日時の文字列。</param>
    /// <param name="value">読んだ日時（UTC、ミリ秒まで）。</param>
    /// <returns>読めた場合は <c>true</c>。</returns>
    public static bool TryParse(string? text, out DateTimeOffset value)
    {
        value = default;
        if (text is null)
        {
            return false;
        }

        var match = TIME_PATTERN.Match(text.Trim());
        if (!match.Success)
        {
            return false;
        }

        try
        {
            var time = new DateTimeOffset(
                Number(match, 1),
                Number(match, 2),
                Number(match, 3),
                Number(match, 4),
                Number(match, 5),
                Number(match, 6),
                TimeSpan.Zero);

            var zone = match.Groups[8].Value;
            if (zone != "Z")
            {
                var offset = new TimeSpan(
                    int.Parse(zone.AsSpan(1, 2), CultureInfo.InvariantCulture),
                    int.Parse(zone.AsSpan(4, 2), CultureInfo.InvariantCulture),
                    0);
                time = zone[0] == '+' ? time - offset : time + offset;
            }

            var fraction = match.Groups[7].Value;
            if (fraction.Length > 0)
            {
                var millis = (fraction + "00")[..FRACTION_DIGITS];
                time = time.AddMilliseconds(
                    int.Parse(millis, CultureInfo.InvariantCulture));
            }

            value = time;
            return true;
        }
        catch (ArgumentOutOfRangeException)
        {
            // 13 月や 60 秒など、日時として正しくない値
            return false;
        }
    }

    /// <summary>
    /// 日時を同期形式の文字列にします（UTC、ミリ秒まで）。
    /// </summary>
    /// <param name="value">日時。</param>
    /// <returns>日時の文字列。</returns>
    public static string Format(DateTimeOffset value) =>
        Truncate(value).UtcDateTime.ToString(
            FORMAT,
            CultureInfo.InvariantCulture);

    /// <summary>
    /// 日時のミリ秒より細かい値を切り捨て、UTC にします。
    /// </summary>
    /// <param name="value">日時。</param>
    /// <returns>ミリ秒までの UTC の日時。</returns>
    public static DateTimeOffset Truncate(DateTimeOffset value) =>
        DateTimeOffset.FromUnixTimeMilliseconds(ToMilliseconds(value));

    /// <summary>
    /// 日時を、比べるためのミリ秒（1970 年 1 月 1 日からの経過）にします。
    /// </summary>
    /// <param name="value">日時。</param>
    /// <returns>ミリ秒。</returns>
    public static long ToMilliseconds(DateTimeOffset value) =>
        value.ToUnixTimeMilliseconds();

    /// <summary>
    /// 今の日時を、ミリ秒までの UTC で取得します。
    /// </summary>
    /// <returns>今の日時。</returns>
    public static DateTimeOffset Now() => Truncate(DateTimeOffset.UtcNow);

    /// <summary>
    /// 一致した日時の、指定した部分を整数で取得します。
    /// </summary>
    /// <param name="match">一致した結果。</param>
    /// <param name="group">部分の番号。</param>
    /// <returns>整数。</returns>
    private static int Number(Match match, int group) =>
        int.Parse(match.Groups[group].Value, CultureInfo.InvariantCulture);
}
