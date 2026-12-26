using System.Text.Encodings.Web;
using System.Text.Json;

namespace AppRoulette.Sync;

/// <summary>
/// 同期形式 v1 のファイルの読み書き（<c>shared/sync-format.md</c> 2 章）。
/// 読むとき：キー名は大文字・小文字を区別しない。知らないキーは無視する。
/// UUID は大文字でも読む。BOM があっても読む（2.8 の表）。
/// 書くとき：キー名は小文字始まり、UUID は小文字、日時は UTC でミリ秒まで、
/// 文字は UTF-8（BOM なし）。同じ内容なら同じバイト列になるよう、キーを名前の順に書く。
/// </summary>
public static class SyncFormat
{
    /// <summary><c>format.json</c> の <c>app</c>。</summary>
    public const string APP_NAME = "AppRoulette";

    /// <summary>この版が読み書きできる形式の版。</summary>
    public const int FORMAT_VERSION = 1;

    /// <summary>1 つのルーレットの項目の上限。</summary>
    public const int MAX_ITEMS_PER_ROULETTE = 30;

    /// <summary>重みの最小値。</summary>
    public const int MIN_WEIGHT = 1;

    /// <summary>重みの最大値。</summary>
    public const int MAX_WEIGHT = 5;

    /// <summary>各端末の履歴ファイルに残す件数。</summary>
    public const int MAX_HISTORY_RESULTS_PER_DEVICE = 100;

    /// <summary>名前が空のルーレットに付ける名前。</summary>
    public const string DEFAULT_ROULETTE_NAME = "Roulette";

    /// <summary>形式の版を書くファイルの名前。</summary>
    public const string FORMAT_FILE_NAME = "format.json";

    /// <summary>履歴を消した日時を書くファイルの名前。</summary>
    public const string HISTORY_CLEARED_FILE_NAME = "history-cleared.json";

    /// <summary>ルーレットのファイルを置くフォルダーの名前。</summary>
    public const string ROULETTES_DIRECTORY_NAME = "roulettes";

    /// <summary>履歴のファイルを置くフォルダーの名前。</summary>
    public const string HISTORY_DIRECTORY_NAME = "history";

    /// <summary>ファイル名の拡張子。</summary>
    private const string FILE_EXTENSION = ".json";

    /// <summary>UUID の文字数（ハイフン付き）。</summary>
    private const int GUID_LENGTH = 36;

    /// <summary>UUID の書式（ハイフン付き、波かっこなし）。</summary>
    private const string GUID_FORMAT = "D";

    /// <summary>UTF-8 の BOM。</summary>
    private static readonly byte[] UTF8_BOM = [0xEF, 0xBB, 0xBF];

    private static readonly JsonWriterOptions WRITER_OPTIONS = new()
    {
        Indented = true,
        // 改行は端末によらず LF にする（同じ内容なら同じバイト列にするため）
        NewLine = "\n",
        // 日本語をエスケープせずに書き、人が読めるようにする
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    /// <summary>端末の種類と、ファイルに書く名前の対応。</summary>
    private static readonly IReadOnlyDictionary<SyncDeviceKind, string>
        DEVICE_KIND_NAMES = new Dictionary<SyncDeviceKind, string>
        {
            [SyncDeviceKind.Phone] = "phone",
            [SyncDeviceKind.Pad] = "pad",
            [SyncDeviceKind.Watch] = "watch",
            [SyncDeviceKind.Tv] = "tv",
            [SyncDeviceKind.Windows] = "windows",
            [SyncDeviceKind.Web] = "web",
            [SyncDeviceKind.Mac] = "mac",
        };

    // ---------------------------------------------------------------
    // UUID とファイル名
    // ---------------------------------------------------------------

    /// <summary>
    /// UUID を、書くときと比べるときの文字列（小文字）にします。
    /// </summary>
    /// <param name="id">UUID。</param>
    /// <returns>小文字の UUID。</returns>
    public static string IdText(Guid id) => id.ToString(GUID_FORMAT);

    /// <summary>
    /// UUID を小文字の文字列の順に比べます（両方の版で同じ順にするため）。
    /// </summary>
    /// <param name="x">比べる UUID。</param>
    /// <param name="y">比べる UUID。</param>
    /// <returns>x が先なら負、同じなら 0、あとなら正。</returns>
    public static int CompareIds(Guid x, Guid y) =>
        string.CompareOrdinal(IdText(x), IdText(y));

    /// <summary>
    /// ハイフン付きの UUID の文字列を読みます。大文字でも読みます。
    /// </summary>
    /// <param name="text">文字列。</param>
    /// <param name="id">読んだ UUID。</param>
    /// <returns>読めた場合は <c>true</c>。</returns>
    public static bool TryParseGuid(string text, out Guid id) =>
        Guid.TryParseExact(text, GUID_FORMAT, out id);

    /// <summary>
    /// ルーレットや履歴のファイル名（<c>&lt;小文字の UUID&gt;.json</c>）を作ります。
    /// </summary>
    /// <param name="id">ルーレットか端末の ID。</param>
    /// <returns>ファイル名。</returns>
    public static string FileName(Guid id) => IdText(id) + FILE_EXTENSION;

    /// <summary>
    /// 決まった名前（<c>&lt;UUID&gt;.json</c>）のファイルなら、その ID を返します。
    /// 一時ファイル（<c>.</c> で始まる）、競合のコピー（<c>&lt;UUID&gt;-PC名.json</c>）
    /// などは <c>null</c> です（読まずに飛ばす）。大文字の UUID の名前も読みます。
    /// </summary>
    /// <param name="name">ファイル名。</param>
    /// <returns>ID。決まった名前でなければ <c>null</c>。</returns>
    public static Guid? IdFromFileName(string name)
    {
        if (name.Length != GUID_LENGTH + FILE_EXTENSION.Length
            || !name.EndsWith(
                FILE_EXTENSION,
                StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        return TryParseGuid(name[..GUID_LENGTH], out var id) ? id : null;
    }

    // ---------------------------------------------------------------
    // format.json（2.1）
    // ---------------------------------------------------------------

    /// <summary>
    /// <c>format.json</c> の中身を作ります。
    /// </summary>
    /// <returns>ファイルの中身。</returns>
    public static byte[] EncodeFolderInfo() => Write(writer =>
    {
        writer.WriteString("app", APP_NAME);
        writer.WriteNumber("formatVersion", FORMAT_VERSION);
    });

    /// <summary>
    /// <c>format.json</c> を読み、形式の版を返します。
    /// </summary>
    /// <param name="data">ファイルの中身。</param>
    /// <returns>形式の版。</returns>
    /// <exception cref="SyncFormatException">
    /// ほかのアプリのフォルダー、新しい形式の版、または決まりに合わない場合。
    /// </exception>
    public static int DecodeFolderInfo(byte[] data) => Read(data, obj =>
    {
        if (obj.GetString("app") != APP_NAME)
        {
            throw new SyncFormatException(
                SyncReadErrorKind.NotAppRouletteFolder,
                "AppRoulette の同期フォルダーではない");
        }

        return CheckVersion(obj);
    });

    // ---------------------------------------------------------------
    // roulettes/<ID>.json（2.2）
    // ---------------------------------------------------------------

    /// <summary>
    /// ルーレットのファイルの中身を作ります。
    /// 削除の記録は、名前と項目を空にし、削除した日時を入れます。
    /// </summary>
    /// <param name="record">ルーレットか削除の記録。</param>
    /// <returns>ファイルの中身。</returns>
    public static byte[] EncodeRoulette(SyncRouletteRecord record) =>
        Write(writer => WriteRoulette(writer, record));

    /// <summary>
    /// ルーレットのファイルのキーと値を書きます。
    /// </summary>
    /// <param name="writer">書き込み先。</param>
    /// <param name="record">ルーレットか削除の記録。</param>
    private static void WriteRoulette(
        Utf8JsonWriter writer,
        SyncRouletteRecord record)
    {
        var updatedAt = SyncTimestamp.Format(record.UpdatedAt);
        if (record is SyncRoulette roulette)
        {
            writer.WriteString(
                "createdAt",
                SyncTimestamp.Format(roulette.CreatedAt));
            writer.WriteNull("deletedAt");
            writer.WriteBoolean("excludeWinners", roulette.ExcludeWinners);
            writer.WriteNumber("formatVersion", FORMAT_VERSION);
            writer.WriteString("id", IdText(record.Id));
            writer.WriteStartArray("items");
            foreach (var item in roulette.Items.Take(MAX_ITEMS_PER_ROULETTE))
            {
                writer.WriteStartObject();
                writer.WriteString("id", IdText(item.Id));
                writer.WriteBoolean("isEnabled", item.IsEnabled);
                writer.WriteString("label", item.Label);
                writer.WriteNumber("weight", item.Weight);
                writer.WriteEndObject();
            }

            writer.WriteEndArray();
            writer.WriteString("name", roulette.Name);
            writer.WriteNumber("sortOrder", roulette.SortOrder);
        }
        else
        {
            writer.WriteString("createdAt", updatedAt);
            writer.WriteString("deletedAt", updatedAt);
            writer.WriteBoolean("excludeWinners", false);
            writer.WriteNumber("formatVersion", FORMAT_VERSION);
            writer.WriteString("id", IdText(record.Id));
            writer.WriteStartArray("items");
            writer.WriteEndArray();
            writer.WriteString("name", string.Empty);
            writer.WriteNumber("sortOrder", 0);
        }

        writer.WriteString("updatedAt", updatedAt);
        if (record.UpdatedBy is { } updatedBy)
        {
            writer.WriteString("updatedBy", IdText(updatedBy));
        }
        else
        {
            writer.WriteNull("updatedBy");
        }
    }

    /// <summary>
    /// ルーレットのファイルを読みます（2.2、2.8）。
    /// 名前と項目名は前後の空白を取り、名前が空なら「Roulette」にします。
    /// 空の項目と 31 件目以降の項目は読みません。重みは 1〜5 に直します。
    /// 同じ ID の項目が 2 つ以上あれば、先のものだけ読みます。
    /// <c>deletedAt</c> があれば削除の記録として読みます。
    /// </summary>
    /// <param name="data">ファイルの中身。</param>
    /// <returns>ルーレットか削除の記録。</returns>
    /// <exception cref="SyncFormatException">読めないファイルの場合。</exception>
    public static SyncRouletteRecord DecodeRoulette(byte[] data) =>
        Read<SyncRouletteRecord>(data, obj =>
        {
            CheckVersion(obj);
            var id = obj.GetRequiredGuid("id");
            var updatedBy = obj.GetOptionalGuid("updatedBy");
            if (obj.GetOptionalTime("deletedAt") is { } deletedAt)
            {
                return new SyncDeletedRoulette
                {
                    Id = id,
                    UpdatedAt = deletedAt,
                    UpdatedBy = updatedBy,
                };
            }

            var updatedAt = obj.GetRequiredTime("updatedAt");
            var createdAt = obj.GetOptionalTime("createdAt") ?? updatedAt;
            var name = (obj.GetString("name") ?? string.Empty).Trim();
            return new SyncRoulette
            {
                Id = id,
                Name = name.Length > 0 ? name : DEFAULT_ROULETTE_NAME,
                ExcludeWinners = obj.GetBoolean("excludeWinners") ?? false,
                SortOrder = ToLong(obj.GetFlooredNumber("sortOrder") ?? 0),
                Items = DecodeItems(obj),
                CreatedAt = createdAt,
                UpdatedAt = updatedAt,
                UpdatedBy = updatedBy,
            };
        });

    // ---------------------------------------------------------------
    // history/<端末の ID>.json（2.3）
    // ---------------------------------------------------------------

    /// <summary>
    /// 端末の履歴ファイルの中身を作ります。
    /// </summary>
    /// <param name="file">履歴（結果は古い順）。</param>
    /// <returns>ファイルの中身。</returns>
    public static byte[] EncodeHistory(SyncHistoryFile file) => Write(writer =>
    {
        writer.WriteString("deviceID", IdText(file.DeviceId));
        writer.WriteString("deviceKind", DEVICE_KIND_NAMES[file.DeviceKind]);
        writer.WriteNumber("formatVersion", FORMAT_VERSION);
        writer.WriteStartArray("results");
        foreach (var result in file.Results)
        {
            writer.WriteStartObject();
            writer.WriteString("id", IdText(result.Id));
            writer.WriteString("itemID", IdText(result.ItemId));
            writer.WriteString("label", result.Label);
            writer.WriteString("rouletteID", IdText(result.RouletteId));
            writer.WriteString("spunAt", SyncTimestamp.Format(result.SpunAt));
            writer.WriteEndObject();
        }

        writer.WriteEndArray();
    });

    /// <summary>
    /// 端末の履歴ファイルを読みます。
    /// 読めない結果（ID や日時が無いなど）は、その結果だけ飛ばします。
    /// 知らない <c>deviceKind</c> は <c>phone</c> として読みます。
    /// </summary>
    /// <param name="data">ファイルの中身。</param>
    /// <returns>履歴。</returns>
    /// <exception cref="SyncFormatException">読めないファイルの場合。</exception>
    public static SyncHistoryFile DecodeHistory(byte[] data) =>
        Read(data, DecodeHistoryObject);

    /// <summary>
    /// 端末の履歴ファイルのオブジェクトを読みます。
    /// </summary>
    /// <param name="obj">履歴ファイルのオブジェクト。</param>
    /// <returns>履歴。</returns>
    /// <exception cref="SyncFormatException">読めないファイルの場合。</exception>
    private static SyncHistoryFile DecodeHistoryObject(SyncJsonObject obj)
    {
        CheckVersion(obj);
        var deviceId = obj.GetRequiredGuid("deviceID");
        var kindName = (obj.GetString("deviceKind") ?? string.Empty)
            .ToLowerInvariant();
        var kind = DEVICE_KIND_NAMES
            .Where(pair => pair.Value == kindName)
            .Select(pair => (SyncDeviceKind?)pair.Key)
            .FirstOrDefault() ?? SyncDeviceKind.Phone;

        var results = new List<SyncSpinResult>();
        foreach (var element in obj.GetArray("results"))
        {
            if (DecodeSpinResult(element) is { } result)
            {
                results.Add(result);
            }
        }

        return new SyncHistoryFile(deviceId, kind, results);
    }

    // ---------------------------------------------------------------
    // history-cleared.json（2.4）
    // ---------------------------------------------------------------

    /// <summary>
    /// <c>history-cleared.json</c> の中身を作ります。
    /// </summary>
    /// <param name="clearedAt">履歴を消した日時。</param>
    /// <returns>ファイルの中身。</returns>
    public static byte[] EncodeHistoryCleared(DateTimeOffset clearedAt) =>
        Write(writer =>
        {
            writer.WriteString("clearedAt", SyncTimestamp.Format(clearedAt));
            writer.WriteNumber("formatVersion", FORMAT_VERSION);
        });

    /// <summary>
    /// <c>history-cleared.json</c> を読みます。
    /// </summary>
    /// <param name="data">ファイルの中身。</param>
    /// <returns>履歴を消した日時。</returns>
    /// <exception cref="SyncFormatException">読めないファイルの場合。</exception>
    public static DateTimeOffset DecodeHistoryCleared(byte[] data) =>
        Read(data, obj =>
        {
            CheckVersion(obj);
            return obj.GetRequiredTime("clearedAt");
        });

    // ---------------------------------------------------------------
    // 内部
    // ---------------------------------------------------------------

    /// <summary>
    /// ルーレットの項目を読みます。
    /// </summary>
    /// <param name="obj">ルーレットのオブジェクト。</param>
    /// <returns>項目（盤面の順）。</returns>
    /// <exception cref="SyncFormatException">
    /// 項目の ID が無い、または読めない場合。
    /// </exception>
    private static List<SyncRouletteItem> DecodeItems(SyncJsonObject obj)
    {
        var items = new List<SyncRouletteItem>();
        var itemIds = new HashSet<Guid>();
        foreach (var element in obj.GetArray("items"))
        {
            if (items.Count >= MAX_ITEMS_PER_ROULETTE)
            {
                break;
            }

            if (SyncJsonObject.From(element) is not { } item)
            {
                continue;
            }

            var label = (item.GetString("label") ?? string.Empty).Trim();
            if (label.Length == 0)
            {
                continue;
            }

            var itemId = item.GetRequiredGuid("id");
            if (!itemIds.Add(itemId))
            {
                continue;
            }

            var weight = item.GetFlooredNumber("weight") ?? MIN_WEIGHT;
            items.Add(new SyncRouletteItem(
                itemId,
                label,
                (int)Math.Clamp(weight, MIN_WEIGHT, MAX_WEIGHT),
                item.GetBoolean("isEnabled") ?? true));
        }

        return items;
    }

    /// <summary>
    /// 回した結果を 1 件読みます。
    /// </summary>
    /// <param name="element">結果の JSON。</param>
    /// <returns>結果。読めなければ <c>null</c>。</returns>
    private static SyncSpinResult? DecodeSpinResult(JsonElement element)
    {
        if (SyncJsonObject.From(element) is not { } result)
        {
            return null;
        }

        try
        {
            return new SyncSpinResult(
                result.GetRequiredGuid("id"),
                result.GetRequiredGuid("rouletteID"),
                result.GetRequiredGuid("itemID"),
                result.GetString("label") ?? string.Empty,
                result.GetRequiredTime("spunAt"));
        }
        catch (SyncFormatException)
        {
            return null;
        }
    }

    /// <summary>
    /// 形式の版を確かめます。
    /// </summary>
    /// <param name="obj">ファイルのオブジェクト。</param>
    /// <returns>形式の版。</returns>
    /// <exception cref="SyncFormatException">
    /// 版が無い・1 未満（決まりに合わない）、または新しい場合。
    /// </exception>
    private static int CheckVersion(SyncJsonObject obj)
    {
        var version = obj.GetFlooredNumber("formatVersion");
        if (version is null || version < 1)
        {
            throw new SyncFormatException(
                SyncReadErrorKind.InvalidFormat,
                "formatVersion が無い");
        }

        if (version > FORMAT_VERSION)
        {
            throw new SyncFormatException(
                SyncReadErrorKind.NewerFormatVersion,
                $"formatVersion {version} は新しい版");
        }

        return FORMAT_VERSION;
    }

    /// <summary>
    /// 小数を丸めた数を、<see cref="long"/> の範囲に収めて変換します。
    /// </summary>
    /// <param name="number">丸めた数。</param>
    /// <returns>整数。</returns>
    private static long ToLong(double number) =>
        (long)Math.Clamp(number, long.MinValue, long.MaxValue);

    /// <summary>
    /// ファイルの中身を JSON のオブジェクトとして読みます。
    /// </summary>
    /// <typeparam name="T">読んだ結果の型。</typeparam>
    /// <param name="data">ファイルの中身。</param>
    /// <param name="read">オブジェクトから結果を読む処理。</param>
    /// <returns>読んだ結果。</returns>
    /// <exception cref="SyncFormatException">読めない場合。</exception>
    private static T Read<T>(byte[] data, Func<SyncJsonObject, T> read)
    {
        // 先頭に BOM があっても読む（Windows のツールで保存し直された場合など）
        var body = data.AsMemory();
        if (body.Span.StartsWith(UTF8_BOM))
        {
            body = body[UTF8_BOM.Length..];
        }

        JsonDocument document;
        try
        {
            document = JsonDocument.Parse(body);
        }
        catch (JsonException ex)
        {
            throw new SyncFormatException(
                SyncReadErrorKind.InvalidFormat,
                $"JSON として読めない: {ex.Message}");
        }

        using (document)
        {
            var obj = SyncJsonObject.From(document.RootElement)
                ?? throw new SyncFormatException(
                    SyncReadErrorKind.InvalidFormat,
                    "JSON のオブジェクトでない");
            return read(obj);
        }
    }

    /// <summary>
    /// JSON のオブジェクトを 1 つ書き、最後に改行を付けます。
    /// </summary>
    /// <param name="writeProperties">オブジェクトのキーと値を書く処理。</param>
    /// <returns>ファイルの中身（UTF-8、BOM なし）。</returns>
    private static byte[] Write(Action<Utf8JsonWriter> writeProperties)
    {
        using var stream = new MemoryStream();
        using (var writer = new Utf8JsonWriter(stream, WRITER_OPTIONS))
        {
            writer.WriteStartObject();
            writeProperties(writer);
            writer.WriteEndObject();
        }

        stream.WriteByte((byte)'\n');
        return stream.ToArray();
    }
}
