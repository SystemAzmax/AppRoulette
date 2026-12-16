using System.Text.Json;

namespace AppRoulette.Sync;

/// <summary>
/// JSON のオブジェクトを、キーの大文字・小文字を区別せずに読みます
/// （<c>shared/sync-format.md</c> 2.7、2.8）。
/// 値が <c>null</c> のキーは、無いものとして扱います。
/// 元の <see cref="JsonDocument"/> を破棄する前に読み終えてください。
/// </summary>
internal sealed class SyncJsonObject
{
    private readonly Dictionary<string, JsonElement> _values;

    /// <summary>
    /// 読み取り済みのキーと値で初期化します。
    /// </summary>
    /// <param name="values">小文字にしたキーと値。</param>
    private SyncJsonObject(Dictionary<string, JsonElement> values)
    {
        _values = values;
    }

    /// <summary>
    /// JSON の値がオブジェクトなら、読み取り用のオブジェクトを作ります。
    /// 大文字・小文字だけが違うキーが 2 つあれば、先のものを使います。
    /// </summary>
    /// <param name="element">JSON の値。</param>
    /// <returns>オブジェクトでなければ <c>null</c>。</returns>
    public static SyncJsonObject? From(JsonElement element)
    {
        if (element.ValueKind != JsonValueKind.Object)
        {
            return null;
        }

        var values = new Dictionary<string, JsonElement>(
            StringComparer.Ordinal);
        foreach (var property in element.EnumerateObject())
        {
            values.TryAdd(property.Name.ToLowerInvariant(), property.Value);
        }

        return new SyncJsonObject(values);
    }

    /// <summary>
    /// 文字列の値を取得します。
    /// </summary>
    /// <param name="key">キー。</param>
    /// <returns>文字列でなければ <c>null</c>。</returns>
    public string? GetString(string key) =>
        TryGetValue(key, out var value)
        && value.ValueKind == JsonValueKind.String
            ? value.GetString()
            : null;

    /// <summary>
    /// 数の値を、小さいほうの整数に丸めて取得します。
    /// 真偽値は数として読みません。
    /// </summary>
    /// <param name="key">キー。</param>
    /// <returns>数でなければ <c>null</c>。</returns>
    public double? GetFlooredNumber(string key)
    {
        if (!TryGetValue(key, out var value)
            || value.ValueKind != JsonValueKind.Number
            || !value.TryGetDouble(out var number)
            || !double.IsFinite(number))
        {
            return null;
        }

        return Math.Floor(number);
    }

    /// <summary>
    /// 真偽値を取得します。数（<c>1</c> など）は真偽値として読みません。
    /// </summary>
    /// <param name="key">キー。</param>
    /// <returns>真偽値でなければ <c>null</c>。</returns>
    public bool? GetBoolean(string key)
    {
        if (!TryGetValue(key, out var value))
        {
            return null;
        }

        return value.ValueKind switch
        {
            JsonValueKind.True => true,
            JsonValueKind.False => false,
            _ => null,
        };
    }

    /// <summary>
    /// 配列の要素を取得します。
    /// </summary>
    /// <param name="key">キー。</param>
    /// <returns>配列でなければ空。</returns>
    public IEnumerable<JsonElement> GetArray(string key) =>
        TryGetValue(key, out var value)
        && value.ValueKind == JsonValueKind.Array
            ? value.EnumerateArray()
            : [];

    /// <summary>
    /// UUID の値を取得します。
    /// </summary>
    /// <param name="key">キー。</param>
    /// <returns>UUID。無い・<c>null</c> なら <c>null</c>。</returns>
    /// <exception cref="SyncFormatException">
    /// 文字列だが UUID として読めない場合。
    /// </exception>
    public Guid? GetOptionalGuid(string key)
    {
        var text = GetString(key);
        if (text is null)
        {
            return null;
        }

        if (!SyncFormat.TryParseGuid(text.Trim(), out var id))
        {
            throw Invalid($"{key} が UUID として読めない");
        }

        return id;
    }

    /// <summary>
    /// 必ずある UUID の値を取得します。
    /// </summary>
    /// <param name="key">キー。</param>
    /// <returns>UUID。</returns>
    /// <exception cref="SyncFormatException">無い、または読めない場合。</exception>
    public Guid GetRequiredGuid(string key) =>
        GetOptionalGuid(key) ?? throw Invalid($"{key} が無い");

    /// <summary>
    /// 日時の値を取得します。
    /// </summary>
    /// <param name="key">キー。</param>
    /// <returns>日時。無い・<c>null</c> なら <c>null</c>。</returns>
    /// <exception cref="SyncFormatException">
    /// 文字列だが日時として読めない場合。
    /// </exception>
    public DateTimeOffset? GetOptionalTime(string key)
    {
        var text = GetString(key);
        if (text is null)
        {
            return null;
        }

        if (!SyncTimestamp.TryParse(text, out var time))
        {
            throw Invalid($"{key} が日時として読めない");
        }

        return time;
    }

    /// <summary>
    /// 必ずある日時の値を取得します。
    /// </summary>
    /// <param name="key">キー。</param>
    /// <returns>日時。</returns>
    /// <exception cref="SyncFormatException">無い、または読めない場合。</exception>
    public DateTimeOffset GetRequiredTime(string key) =>
        GetOptionalTime(key) ?? throw Invalid($"{key} が無い");

    /// <summary>
    /// 決まりに合わないことを表す例外を作ります。
    /// </summary>
    /// <param name="message">理由の説明。</param>
    /// <returns>例外。</returns>
    private static SyncFormatException Invalid(string message) =>
        new(SyncReadErrorKind.InvalidFormat, message);

    /// <summary>
    /// <c>null</c> でない値を取得します。
    /// </summary>
    /// <param name="key">キー（大文字・小文字は区別しない）。</param>
    /// <param name="value">値。</param>
    /// <returns>値があれば <c>true</c>。</returns>
    private bool TryGetValue(string key, out JsonElement value) =>
        _values.TryGetValue(key.ToLowerInvariant(), out value)
        && value.ValueKind != JsonValueKind.Null;
}
