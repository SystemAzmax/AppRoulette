using AppRoulette.Sync;

namespace AppRoulette.Tests.Sync;

/// <summary>
/// <see cref="SyncDeviceStateStore"/> のテスト。
/// 一時フォルダーのファイルを使い、アプリのデータには触れません。
/// </summary>
public class SyncDeviceStateStoreTests : IDisposable
{
    /// <summary>この PC を見分ける値（テスト用）。</summary>
    private const string THIS_MACHINE = "machine-a";

    /// <summary>別の PC を見分ける値（テスト用）。</summary>
    private const string OTHER_MACHINE = "machine-b";

    private readonly string _directory = Path.Combine(
        Path.GetTempPath(),
        "AppRouletteTests",
        Guid.NewGuid().ToString("N"));

    private string FilePath => Path.Combine(_directory, SyncDeviceStateStore.FILE_NAME);

    /// <summary>
    /// 一時フォルダーを削除します。
    /// </summary>
    public void Dispose()
    {
        if (Directory.Exists(_directory))
        {
            Directory.Delete(_directory, recursive: true);
        }
    }

    /// <summary>
    /// 指定した PC の値を返すストアを作ります。
    /// </summary>
    private SyncDeviceStateStore CreateStore(string? machineKey) =>
        new(FilePath, () => machineKey);

    /// <summary>
    /// ファイルが無いときは新しい ID を作って保存し、次からは同じ ID を読むことを確かめます。
    /// </summary>
    [Fact]
    public async Task LoadAsync_ファイルが無い場合_新しいIDを作って次から同じIDを読む()
    {
        // Act
        var first = await CreateStore(THIS_MACHINE).LoadAsync();
        var second = await CreateStore(THIS_MACHINE).LoadAsync();

        // Assert
        Assert.True(File.Exists(FilePath));
        Assert.NotEqual(Guid.Empty, first.DeviceId);
        Assert.Equal(first.DeviceId, second.DeviceId);
        Assert.Contains(
            SyncFormat.IdText(first.DeviceId),
            await File.ReadAllTextAsync(FilePath));
    }

    /// <summary>
    /// 前の同期で覚えた ID と同期した日時を、保存して読み直せることを確かめます。
    /// </summary>
    [Fact]
    public async Task SaveAsync_保存した場合_覚えたIDと日時を読み直せる()
    {
        // Arrange
        var store = CreateStore(THIS_MACHINE);
        var state = await store.LoadAsync();
        var seen = Guid.NewGuid();
        var pending = Guid.NewGuid();
        var syncedAt = new DateTimeOffset(2026, 12, 16, 1, 2, 3, 456, TimeSpan.Zero);
        state.Bookkeeping = new SyncBookkeeping
        {
            SeenIds = new HashSet<Guid> { seen, pending },
            PendingIds = new HashSet<Guid> { pending },
        };
        state.LastSyncedAt = syncedAt;

        // Act
        await store.SaveAsync(state);
        var loaded = await CreateStore(THIS_MACHINE).LoadAsync();

        // Assert
        Assert.Equal(state.DeviceId, loaded.DeviceId);
        Assert.Equal(new HashSet<Guid> { seen, pending }, loaded.Bookkeeping.SeenIds);
        Assert.Equal(new HashSet<Guid> { pending }, loaded.Bookkeeping.PendingIds);
        Assert.Equal(syncedAt, loaded.LastSyncedAt);
    }

    /// <summary>
    /// 同期先を保存して読み直せること、覚えていなければ OneDrive になることを確かめます。
    /// </summary>
    [Fact]
    public async Task SaveAsync_同期先を保存した場合_読み直せる()
    {
        // Arrange
        var store = CreateStore(THIS_MACHINE);
        var state = await store.LoadAsync();
        Assert.Equal(SyncTarget.OneDrive, state.Target);
        state.Target = SyncTarget.ICloudDrive;

        // Act
        await store.SaveAsync(state);
        var loaded = await CreateStore(THIS_MACHINE).LoadAsync();

        // Assert
        Assert.Equal(SyncTarget.ICloudDrive, loaded.Target);
        Assert.Contains("\"iCloudDrive\"", await File.ReadAllTextAsync(FilePath));
    }

    /// <summary>
    /// 同期した OneDrive のフォルダーの名前を保存して読み直せること、
    /// 覚えていないファイル（1.4.0 まで）では「Apps」になることを確かめます。
    /// </summary>
    [Fact]
    public async Task SaveAsync_OneDriveのフォルダーの名前を保存した場合_読み直せる()
    {
        // Arrange
        var store = CreateStore(THIS_MACHINE);
        var state = await store.LoadAsync();
        state.OneDriveFolderName = "アプリ";

        // Act
        await store.SaveAsync(state);
        var loaded = await CreateStore(THIS_MACHINE).LoadAsync();
        var json = System.Text.Json.Nodes.JsonNode.Parse(
            await File.ReadAllTextAsync(FilePath))!.AsObject();
        Assert.True(json.Remove("oneDriveFolder"));
        await File.WriteAllTextAsync(FilePath, json.ToJsonString());
        var old = await CreateStore(THIS_MACHINE).LoadAsync();

        // Assert
        Assert.Equal("アプリ", loaded.OneDriveFolderName);
        Assert.Equal("Apps", old.OneDriveFolderName);
        Assert.Equal(state.DeviceId, old.DeviceId);
    }

    /// <summary>
    /// 別の PC から移ってきたファイルでは、新しい ID を作り、覚えた ID も捨てることを確かめます。
    /// 2 台が同じ履歴ファイルを書かないようにするためです。
    /// </summary>
    [Fact]
    public async Task LoadAsync_別のPCのファイルの場合_IDを作り直して同期の記録を捨てる()
    {
        // Arrange
        var otherStore = CreateStore(OTHER_MACHINE);
        var other = await otherStore.LoadAsync();
        other.Bookkeeping = new SyncBookkeeping
        {
            SeenIds = new HashSet<Guid> { Guid.NewGuid() },
        };
        other.LastSyncedAt = DateTimeOffset.UnixEpoch;
        await otherStore.SaveAsync(other);

        // Act
        var loaded = await CreateStore(THIS_MACHINE).LoadAsync();
        var reloaded = await CreateStore(THIS_MACHINE).LoadAsync();

        // Assert
        Assert.NotEqual(other.DeviceId, loaded.DeviceId);
        Assert.Empty(loaded.Bookkeeping.SeenIds);
        Assert.Null(loaded.LastSyncedAt);
        Assert.Equal(loaded.DeviceId, reloaded.DeviceId);
    }

    /// <summary>
    /// PC を見分ける値を取得できないときは、覚えている ID をそのまま使うことを確かめます。
    /// </summary>
    [Fact]
    public async Task LoadAsync_PCの値を取得できない場合_覚えているIDを使う()
    {
        // Arrange
        var saved = await CreateStore(THIS_MACHINE).LoadAsync();

        // Act
        var loaded = await CreateStore(null).LoadAsync();

        // Assert
        Assert.Equal(saved.DeviceId, loaded.DeviceId);
    }

    /// <summary>
    /// 壊れたファイルのときは、新しい ID を作り直すことを確かめます。
    /// </summary>
    [Fact]
    public async Task LoadAsync_壊れたファイルの場合_新しいIDを作る()
    {
        // Arrange
        Directory.CreateDirectory(_directory);
        await File.WriteAllTextAsync(FilePath, "{ 壊れた");

        // Act
        var loaded = await CreateStore(THIS_MACHINE).LoadAsync();

        // Assert
        Assert.NotEqual(Guid.Empty, loaded.DeviceId);
        Assert.Equal(loaded.DeviceId, (await CreateStore(THIS_MACHINE).LoadAsync()).DeviceId);
    }

    /// <summary>
    /// この PC を見分ける値は、取得できれば毎回同じで、元の値そのものではないことを確かめます。
    /// </summary>
    [Fact]
    public void MachineKey_取得した場合_毎回同じハッシュを返す()
    {
        // Act
        var first = MachineKey.GetCurrent();
        var second = MachineKey.GetCurrent();

        // Assert
        Assert.Equal(first, second);
        if (first is not null)
        {
            // SHA-256 の 16 進数（64 文字）
            Assert.Matches("^[0-9a-f]{64}$", first);
        }
    }
}
