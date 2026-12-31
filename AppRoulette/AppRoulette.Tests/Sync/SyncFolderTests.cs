using AppRoulette.Sync;

namespace AppRoulette.Tests.Sync;

/// <summary>
/// 同期フォルダーの読み書き（<see cref="SyncFolder"/>、<see cref="PlainSyncFileSystem"/>）のテスト。
/// 一時フォルダーを同期フォルダーとして使います。
/// </summary>
public sealed class SyncFolderTests : IDisposable
{
    private static readonly Guid ROULETTE_ID =
        Guid.Parse("5f0c3b8e-2a41-4c7e-9a43-0e1f7f6d2b10");

    private static readonly Guid DEVICE_ID =
        Guid.Parse("9d3e0a52-71b4-4f1e-8c55-2c6f0b9a1e37");

    private static readonly Guid OTHER_DEVICE_ID =
        Guid.Parse("bbbbbbbb-0000-4000-8000-00000000000b");

    private static readonly DateTimeOffset UPDATED_AT =
        DateTimeOffset.Parse("2026-12-16T03:10:00.000Z");

    private readonly string _folderPath = Path.Combine(
        Path.GetTempPath(),
        "AppRouletteTests",
        Guid.NewGuid().ToString("N"));

    /// <summary>
    /// テストで使った一時フォルダーを消します。
    /// </summary>
    public void Dispose()
    {
        if (Directory.Exists(_folderPath))
        {
            Directory.Delete(_folderPath, recursive: true);
        }
    }

    /// <summary>
    /// <c>format.json</c> が無ければ作ることを検証します。
    /// </summary>
    [Fact]
    public async Task PrepareAsync_formatが無い_作る()
    {
        // Act
        await new SyncFolder(_folderPath).PrepareAsync();

        // Assert
        var data = await File.ReadAllBytesAsync(
            Path.Combine(_folderPath, SyncFormat.FORMAT_FILE_NAME));
        Assert.Equal(SyncFormat.FORMAT_VERSION, SyncFormat.DecodeFolderInfo(data));
    }

    /// <summary>
    /// ほかのアプリの <c>format.json</c> があれば断り、上書きしないことを検証します。
    /// </summary>
    [Fact]
    public async Task PrepareAsync_ほかのアプリのフォルダー_断って上書きしない()
    {
        // Arrange
        const string OTHER = "{ \"app\": \"Other\", \"formatVersion\": 1 }";
        Directory.CreateDirectory(_folderPath);
        var formatPath = Path.Combine(_folderPath, SyncFormat.FORMAT_FILE_NAME);
        await File.WriteAllTextAsync(formatPath, OTHER);

        // Act
        var ex = await Assert.ThrowsAsync<SyncFormatException>(
            () => new SyncFolder(_folderPath).PrepareAsync());

        // Assert
        Assert.Equal(SyncReadErrorKind.NotAppRouletteFolder, ex.Kind);
        Assert.Equal(OTHER, await File.ReadAllTextAsync(formatPath));
    }

    /// <summary>
    /// 書いたルーレットを読み直せて、一時ファイルが残らないことを検証します。
    /// </summary>
    [Fact]
    public async Task WriteRouletteAsync_書いて読む_同じ内容で一時ファイルが残らない()
    {
        // Arrange
        var folder = new SyncFolder(_folderPath);
        var roulette = NewRoulette("今日のランチ");

        // Act
        await folder.WriteRouletteAsync(roulette);
        await folder.WriteRouletteAsync(roulette with { Name = "書き換えた" });
        var remote = await new SyncFolder(_folderPath).ReadRoulettesAsync();

        // Assert
        var read = Assert.IsType<SyncRoulette>(Assert.Single(remote.Records).Value);
        Assert.Equal("書き換えた", read.Name);
        Assert.Equal(
            [SyncFormat.FileName(ROULETTE_ID)],
            RouletteFileNames());
    }

    /// <summary>
    /// 大文字の名前のファイルを読んだあとに書くと、同じファイルを書き換え、
    /// 小文字の名前のファイルを増やさないことを検証します。
    /// </summary>
    [Fact]
    public async Task WriteRouletteAsync_大文字の名前のファイル_同じファイルを書き換える()
    {
        // Arrange
        var upperName = ROULETTE_ID.ToString().ToUpperInvariant() + ".json";
        var roulettesPath = Path.Combine(_folderPath, SyncFormat.ROULETTES_DIRECTORY_NAME);
        Directory.CreateDirectory(roulettesPath);
        await File.WriteAllBytesAsync(
            Path.Combine(roulettesPath, upperName),
            SyncFormat.EncodeRoulette(NewRoulette("元")));
        var folder = new SyncFolder(_folderPath);
        await folder.ReadRoulettesAsync();

        // Act
        await folder.WriteRouletteAsync(NewRoulette("書き換えた"));

        // Assert
        Assert.Equal([upperName], RouletteFileNames());
    }

    /// <summary>
    /// 読めないファイルは読めなかった ID に入れ、
    /// 名前に合わないファイルは飛ばすことを検証します。
    /// </summary>
    [Fact]
    public async Task ReadRoulettesAsync_読めないファイルと名前に合わないファイル_分けて扱う()
    {
        // Arrange
        var roulettesPath = Path.Combine(_folderPath, SyncFormat.ROULETTES_DIRECTORY_NAME);
        Directory.CreateDirectory(roulettesPath);
        await File.WriteAllTextAsync(
            Path.Combine(roulettesPath, SyncFormat.FileName(ROULETTE_ID)),
            "{ 壊れている");
        await File.WriteAllTextAsync(
            Path.Combine(roulettesPath, ROULETTE_ID + "-DESKTOP-PC.json"),
            "{");

        // Act
        var remote = await new SyncFolder(_folderPath).ReadRoulettesAsync();

        // Assert
        Assert.Empty(remote.Records);
        Assert.Equal([ROULETTE_ID], remote.UnreadableIds);
    }

    /// <summary>
    /// 履歴ファイルを読み書きでき、ファイル名と中の端末の ID が違うファイルは
    /// 飛ばすことを検証します。
    /// </summary>
    [Fact]
    public async Task ReadHistoryFilesAsync_名前と端末のIDが違う_飛ばす()
    {
        // Arrange
        var folder = new SyncFolder(_folderPath);
        var result = new SyncSpinResult(
            Guid.NewGuid(), ROULETTE_ID, Guid.NewGuid(), "カレー", UPDATED_AT);
        await folder.WriteHistoryAsync(
            new SyncHistoryFile(
                DEVICE_ID,
                SyncDeviceKind.Windows,
                new[] { result }));
        File.Copy(
            Path.Combine(
                _folderPath,
                SyncFormat.HISTORY_DIRECTORY_NAME,
                SyncFormat.FileName(DEVICE_ID)),
            Path.Combine(
                _folderPath,
                SyncFormat.HISTORY_DIRECTORY_NAME,
                SyncFormat.FileName(OTHER_DEVICE_ID)));

        // Act
        var history = await folder.ReadHistoryFilesAsync();

        // Assert
        var file = Assert.Single(history.Files);
        Assert.Empty(history.UnreadableIds);
        Assert.Equal(DEVICE_ID, file.DeviceId);
        Assert.Equal(SyncDeviceKind.Windows, file.DeviceKind);
        Assert.Equal(new[] { result }, file.Results);
    }

    /// <summary>
    /// 履歴を消した日時を読み書きでき、無いときは <c>null</c> になることを検証します。
    /// </summary>
    [Fact]
    public async Task ReadHistoryClearedAsync_書く前と後_無ければnullで書けば読める()
    {
        // Arrange
        var folder = new SyncFolder(_folderPath);
        var before = await folder.ReadHistoryClearedAsync();

        // Act
        await folder.WriteHistoryClearedAsync(UPDATED_AT);

        // Assert
        Assert.Equal(new SyncHistoryCleared(null, IsReadable: true), before);
        Assert.Equal(
            new SyncHistoryCleared(UPDATED_AT, IsReadable: true),
            await folder.ReadHistoryClearedAsync());
    }

    /// <summary>
    /// ほかのアプリが使っていて開けない履歴のファイルを、
    /// 「無い」ではなく「開けない」と知らせることを検証します。
    /// </summary>
    [Fact]
    public async Task ReadHistory_ほかのアプリが使っている_開けないと知らせる()
    {
        // Arrange
        var folder = new SyncFolder(_folderPath);
        await folder.WriteHistoryAsync(
            new SyncHistoryFile(DEVICE_ID, SyncDeviceKind.Windows, []));
        await folder.WriteHistoryAsync(
            new SyncHistoryFile(OTHER_DEVICE_ID, SyncDeviceKind.Phone, []));
        await folder.WriteHistoryClearedAsync(UPDATED_AT);
        using var lockedHistory = OpenExclusively(
            SyncFormat.HISTORY_DIRECTORY_NAME,
            SyncFormat.FileName(OTHER_DEVICE_ID));
        using var lockedCleared = OpenExclusively(
            SyncFormat.HISTORY_CLEARED_FILE_NAME);

        // Act
        var history = await folder.ReadHistoryFilesAsync();
        var cleared = await folder.ReadHistoryClearedAsync();

        // Assert
        Assert.Equal(DEVICE_ID, Assert.Single(history.Files).DeviceId);
        Assert.Equal(OTHER_DEVICE_ID, Assert.Single(history.UnreadableIds));
        Assert.Equal(new SyncHistoryCleared(null, IsReadable: false), cleared);
    }

    /// <summary>
    /// 中身が壊れている履歴のファイルは、開けないものとは扱わず、
    /// 飛ばすことを検証します。
    /// </summary>
    [Fact]
    public async Task ReadHistory_中身が壊れている_開けないとは扱わない()
    {
        // Arrange
        var historyDirectory = Path.Combine(
            _folderPath, SyncFormat.HISTORY_DIRECTORY_NAME);
        Directory.CreateDirectory(historyDirectory);
        await File.WriteAllTextAsync(
            Path.Combine(historyDirectory, SyncFormat.FileName(OTHER_DEVICE_ID)),
            "{");
        await File.WriteAllTextAsync(
            Path.Combine(_folderPath, SyncFormat.HISTORY_CLEARED_FILE_NAME),
            "{");
        var folder = new SyncFolder(_folderPath);

        // Act
        var history = await folder.ReadHistoryFilesAsync();
        var cleared = await folder.ReadHistoryClearedAsync();

        // Assert
        Assert.Empty(history.Files);
        Assert.Empty(history.UnreadableIds);
        Assert.Equal(new SyncHistoryCleared(null, IsReadable: true), cleared);
    }

    /// <summary>
    /// 同期フォルダーのファイルを、ほかから開けないように開きます。
    /// </summary>
    /// <param name="names">同期フォルダーからの、フォルダーとファイルの名前。</param>
    /// <returns>開いたファイル。閉じると、ほかから開けるようになります。</returns>
    private FileStream OpenExclusively(params string[] names) =>
        new(
            Path.Combine([_folderPath, .. names]),
            FileMode.Open,
            FileAccess.Read,
            FileShare.None);

    /// <summary>
    /// 90 日たった削除の記録のファイルを消せることを検証します。
    /// </summary>
    [Fact]
    public async Task RemoveRouletteAsync_ファイルがある_消す()
    {
        // Arrange
        var folder = new SyncFolder(_folderPath);
        await folder.WriteRouletteAsync(new SyncDeletedRoulette
        {
            Id = ROULETTE_ID,
            UpdatedAt = UPDATED_AT,
            UpdatedBy = DEVICE_ID,
        });

        // Act
        await folder.RemoveRouletteAsync(ROULETTE_ID);

        // Assert
        Assert.Empty(RouletteFileNames());
    }

    /// <summary>
    /// テスト用のルーレットを作ります。
    /// </summary>
    /// <param name="name">ルーレットの名前。</param>
    /// <returns>ルーレット。</returns>
    private static SyncRoulette NewRoulette(string name) => new()
    {
        Id = ROULETTE_ID,
        Name = name,
        Items = new[] { new SyncRouletteItem(Guid.NewGuid(), "カレー", 1, true) },
        CreatedAt = UPDATED_AT,
        UpdatedAt = UPDATED_AT,
        UpdatedBy = DEVICE_ID,
    };

    /// <summary>
    /// <c>roulettes/</c> にあるファイルの名前を取得します。
    /// </summary>
    /// <returns>ファイル名（名前の順）。</returns>
    private List<string> RouletteFileNames() =>
        Directory
            .EnumerateFiles(Path.Combine(_folderPath, SyncFormat.ROULETTES_DIRECTORY_NAME))
            .Select(path => Path.GetFileName(path))
            .Order(StringComparer.Ordinal)
            .ToList();
}
