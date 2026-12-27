using System.Diagnostics;
using System.Text.Json;
using System.Text.Json.Serialization;
using AppRoulette.Services;

namespace AppRoulette.Sync;

/// <summary>
/// 端末の中に覚えておく、同期のための値を JSON のファイルに読み書きします。
/// ファイルには、この PC を見分けるための値（<see cref="MachineKey"/>）も書き、
/// 読むときに今の PC と違えば、別の PC から移ってきたものとして端末の ID を作り直します
/// （2 台が同じ履歴ファイルを書かないようにするため。2.5）。
/// </summary>
public sealed class SyncDeviceStateStore : ISyncDeviceStateStore
{
    /// <summary>ファイルの名前。</summary>
    public const string FILE_NAME = "sync-device.json";

    /// <summary>このファイルの形式の版。</summary>
    private const int FILE_VERSION = 1;

    /// <summary>ファイルに書く、同期先 iCloud Drive の値。</summary>
    private const string ICLOUD_DRIVE_TARGET_TEXT = "iCloudDrive";

    /// <summary>ファイルに書く、同期先 OneDrive の値。</summary>
    private const string ONEDRIVE_TARGET_TEXT = "oneDrive";

    private static readonly JsonSerializerOptions JSON_OPTIONS = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true,
    };

    private readonly string _filePath;

    private readonly Func<string?> _machineKeyProvider;

    /// <summary>
    /// アプリのデータのフォルダー（データベースと同じ場所）を使って初期化します。
    /// </summary>
    public SyncDeviceStateStore()
        : this(
            Path.Combine(
                Path.GetDirectoryName(DatabaseInitializer.GetDatabasePath())!,
                FILE_NAME),
            MachineKey.GetCurrent)
    {
    }

    /// <summary>
    /// ファイルの場所と、PC を見分ける値の取得方法を指定して初期化します。
    /// </summary>
    /// <param name="filePath">ファイルのパス。</param>
    /// <param name="machineKeyProvider">
    /// この PC を見分けるための値を返す処理（取得できなければ <c>null</c>）。
    /// </param>
    public SyncDeviceStateStore(
        string filePath,
        Func<string?> machineKeyProvider)
    {
        _filePath = filePath;
        _machineKeyProvider = machineKeyProvider;
    }

    /// <inheritdoc />
    public async Task<SyncDeviceState> LoadAsync()
    {
        var machineKey = _machineKeyProvider();
        var file = await ReadFileAsync().ConfigureAwait(false);
        if (file is not null
            && SyncFormat.TryParseGuid(
                file.DeviceId ?? string.Empty,
                out var deviceId)
            && (file.MachineKey is null
                || machineKey is null
                || file.MachineKey == machineKey))
        {
            var state = new SyncDeviceState
            {
                DeviceId = deviceId,
                Bookkeeping = new SyncBookkeeping
                {
                    SeenIds = ParseGuids(file.SeenIds),
                    PendingIds = ParseGuids(file.PendingIds),
                },
                Target = string.Equals(
                        file.SyncTarget,
                        ICLOUD_DRIVE_TARGET_TEXT,
                        StringComparison.OrdinalIgnoreCase)
                    ? SyncTarget.ICloudDrive
                    : SyncTarget.OneDrive,
                OneDriveFolderName = string.IsNullOrEmpty(file.OneDriveFolder)
                    ? OneDriveSyncLocation.DEFAULT_PARENT_NAME
                    : file.OneDriveFolder,
                LastSyncedAt =
                    SyncTimestamp.TryParse(file.LastSyncedAt, out var last)
                    ? last
                    : null,
            };
            if (file.MachineKey is null && machineKey is not null)
            {
                await SaveAsync(state).ConfigureAwait(false);
            }

            return state;
        }

        if (file is not null)
        {
            Trace.TraceInformation(
                "別の PC から移ってきたため、端末の ID を作り直します。");
        }

        var created = SyncDeviceState.CreateNew();
        await SaveAsync(created).ConfigureAwait(false);
        return created;
    }

    /// <inheritdoc />
    public async Task SaveAsync(SyncDeviceState state)
    {
        var file = new StateFile
        {
            FormatVersion = FILE_VERSION,
            DeviceId = SyncFormat.IdText(state.DeviceId),
            MachineKey = _machineKeyProvider(),
            SeenIds = SortedTexts(state.Bookkeeping.SeenIds),
            PendingIds = SortedTexts(state.Bookkeeping.PendingIds),
            SyncTarget = state.Target == SyncTarget.ICloudDrive
                ? ICLOUD_DRIVE_TARGET_TEXT
                : ONEDRIVE_TARGET_TEXT,
            OneDriveFolder = state.OneDriveFolderName,
            LastSyncedAt = state.LastSyncedAt is { } last
                ? SyncTimestamp.Format(last)
                : null,
        };

        var directory = Path.GetDirectoryName(_filePath)!;
        Directory.CreateDirectory(directory);
        var temporary = _filePath + ".tmp";
        await File.WriteAllTextAsync(
                temporary,
                JsonSerializer.Serialize(file, JSON_OPTIONS))
            .ConfigureAwait(false);
        File.Move(temporary, _filePath, overwrite: true);
    }

    /// <summary>
    /// ファイルを読みます。
    /// </summary>
    /// <returns>ファイルの中身。無い・読めなければ <c>null</c>。</returns>
    private async Task<StateFile?> ReadFileAsync()
    {
        if (!File.Exists(_filePath))
        {
            return null;
        }

        try
        {
            var json = await File.ReadAllTextAsync(_filePath)
                .ConfigureAwait(false);
            var file =
                JsonSerializer.Deserialize<StateFile>(json, JSON_OPTIONS);
            return file?.FormatVersion == FILE_VERSION ? file : null;
        }
        catch (Exception ex) when (ex is JsonException or IOException)
        {
            ApplicationLogger.LogError("端末の ID の読み込み", ex);
            return null;
        }
    }

    /// <summary>
    /// UUID の文字列の一覧を読みます。読めないものは飛ばします。
    /// </summary>
    /// <param name="texts">UUID の文字列の一覧。</param>
    /// <returns>UUID の集まり。</returns>
    private static HashSet<Guid> ParseGuids(IEnumerable<string>? texts)
    {
        var ids = new HashSet<Guid>();
        foreach (var text in texts ?? [])
        {
            if (SyncFormat.TryParseGuid(text, out var id))
            {
                ids.Add(id);
            }
        }

        return ids;
    }

    /// <summary>
    /// UUID の集まりを、小文字の文字列の順に並べた一覧にします。
    /// </summary>
    /// <param name="ids">UUID の集まり。</param>
    /// <returns>小文字の文字列の一覧。</returns>
    private static List<string> SortedTexts(IEnumerable<Guid> ids) =>
        ids.Select(SyncFormat.IdText).Order(StringComparer.Ordinal).ToList();

    /// <summary>
    /// ファイルの中身。
    /// </summary>
    private sealed class StateFile
    {
        [JsonPropertyName("formatVersion")]
        public int FormatVersion { get; set; }

        [JsonPropertyName("deviceID")]
        public string? DeviceId { get; set; }

        [JsonPropertyName("machineKey")]
        public string? MachineKey { get; set; }

        [JsonPropertyName("seenIDs")]
        public List<string>? SeenIds { get; set; }

        [JsonPropertyName("pendingIDs")]
        public List<string>? PendingIds { get; set; }

        [JsonPropertyName("syncTarget")]
        public string? SyncTarget { get; set; }

        [JsonPropertyName("oneDriveFolder")]
        public string? OneDriveFolder { get; set; }

        [JsonPropertyName("lastSyncedAt")]
        public string? LastSyncedAt { get; set; }
    }
}
