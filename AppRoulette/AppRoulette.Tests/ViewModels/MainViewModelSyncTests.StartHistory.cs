using AppRoulette.Sync;
using AppRoulette.ViewModels;

namespace AppRoulette.Tests.ViewModels;

/// <summary>
/// 同期を始めるとき（<c>shared/sync-format.md</c> 3.3）の、履歴を消した日時の扱いについて、
/// <see cref="MainViewModel"/> を確かめるテスト。
/// 同期していない間や、前の同期先で消した日時で、ほかの端末の履歴を消さないことを見ます。
/// </summary>
public sealed partial class MainViewModelSyncTests
{
    /// <summary>ほかの端末で回した日時（この端末で履歴を消す「今」より前）。</summary>
    private static readonly DateTimeOffset EARLIER = NOW.AddHours(-1);

    /// <summary>同期フォルダーの、履歴を消した日時（<see cref="EARLIER"/> より前）。</summary>
    private static readonly DateTimeOffset REMOTE_CLEARED_AT = NOW.AddHours(-2);

    /// <summary>
    /// この端末で 1 回回してから、履歴を消します（消した日時は「今」）。
    /// </summary>
    /// <param name="sut">操作する SUT。</param>
    private static async Task SpinAndClearHistoryAsync(MainViewModel sut)
    {
        sut.SpinCommand.Execute(null);
        await sut.RecordSpinResultAsync();
        await sut.ClearHistoryCommand.ExecuteAsync(null);
    }

    /// <summary>
    /// ほかの端末（iPhone）が <see cref="EARLIER"/> に回した結果を、同期フォルダーに置きます。
    /// </summary>
    /// <param name="folder">同期フォルダー。</param>
    /// <param name="rouletteId">回したリストの ID。</param>
    private static async Task PutRemoteHistoryAsync(
        SyncFolder folder,
        Guid rouletteId)
    {
        await folder.PrepareAsync();
        await folder.WriteHistoryAsync(new SyncHistoryFile(
            OTHER_DEVICE_ID,
            SyncDeviceKind.Phone,
            [
                new SyncSpinResult(
                    Guid.NewGuid(),
                    rouletteId,
                    Guid.NewGuid(),
                    "iPhone のカレー",
                    EARLIER),
            ]));
    }

    /// <summary>
    /// 履歴を消してから初めて同期しても、どの始め方でも、消した日時を書かず、
    /// ほかの端末の履歴を残すことを確かめます。
    /// </summary>
    /// <param name="choice">
    /// 始め方（0：合わせる、1：同期先のデータを使う、2：この PC のデータを使う）。
    /// </param>
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public async Task SyncAllCommand_履歴を消してから初めて同期した場合_ほかの端末の履歴を残す(
        int choice)
    {
        // Arrange：両方に同じ ID のリストを置く（どの始め方でも、そのリストが残るように）
        var sut = await CreateSutAsync();
        var sharedId = sut.SelectedGroup!.Uuid;
        await SpinAndClearHistoryAsync(sut);
        var folder = OtherDevice();
        await PutRemoteHistoryAsync(folder, sharedId);
        await folder.WriteRouletteAsync(new SyncRoulette
        {
            Id = sharedId,
            Name = "iPhone と同じリスト",
            CreatedAt = EARLIER,
            UpdatedAt = LATER,
            UpdatedBy = OTHER_DEVICE_ID,
            Items = [new SyncRouletteItem(Guid.NewGuid(), "カレー", 1, true)],
        });
        _dialog.ChooseResults.Enqueue(choice);

        // Act
        await sut.SyncAllCommand.ExecuteAsync(null);

        // Assert
        Assert.Equal(1, _dialog.ChooseCallCount);
        Assert.Equal("同期済み", sut.SyncStatusText);
        Assert.Null((await folder.ReadHistoryClearedAsync()).ClearedAt);
        Assert.Null(_history.StoredClearedAt);
        Assert.Equal(sharedId, sut.SelectedGroup!.Uuid);
        Assert.Equal(
            ["iPhone のカレー"],
            sut.History.Entries.Select(e => e.Label));
    }

    /// <summary>
    /// 始め方を聞かずに始めたときも、前に消した日時ではなく、
    /// 同期フォルダーの日時を使うことを確かめます。
    /// </summary>
    [Fact]
    public async Task SyncAllCommand_聞かずに初めて同期した場合_同期フォルダーの消した日時を使う()
    {
        // Arrange
        var sut = await CreateSutAsync();
        await SpinAndClearHistoryAsync(sut);
        var folder = OtherDevice();
        await PutRemoteHistoryAsync(folder, sut.SelectedGroup!.Uuid);
        await folder.WriteHistoryClearedAsync(REMOTE_CLEARED_AT);

        // Act：始めるときの同期と、その次の同期
        await sut.SyncAllCommand.ExecuteAsync(null);
        await sut.SyncAllCommand.ExecuteAsync(null);

        // Assert
        Assert.Equal(0, _dialog.ChooseCallCount);
        Assert.Equal(REMOTE_CLEARED_AT, (await folder.ReadHistoryClearedAsync()).ClearedAt);
        Assert.Equal(REMOTE_CLEARED_AT, _history.StoredClearedAt);
        Assert.Equal(
            ["iPhone のカレー"],
            sut.History.Entries.Select(e => e.Label));
    }

    /// <summary>
    /// 始めるときに同期フォルダーの消した日時を開けなくても、
    /// 次の同期で、前に消した日時を書かないことを確かめます。
    /// </summary>
    [Fact]
    public async Task SyncAllCommand_始めるときに消した日時を開けない場合_次の同期でも前の日時を書かない()
    {
        // Arrange
        var sut = await CreateSutAsync();
        await SpinAndClearHistoryAsync(sut);
        var folder = OtherDevice();
        await PutRemoteHistoryAsync(folder, sut.SelectedGroup!.Uuid);
        await folder.WriteHistoryClearedAsync(REMOTE_CLEARED_AT);
        _fileSystem.Reading = path =>
        {
            if (Path.GetFileName(path) == SyncFormat.HISTORY_CLEARED_FILE_NAME)
            {
                throw new IOException("テスト用の失敗");
            }
        };

        // Act：開けない同期と、開けるようになったあとの同期
        await sut.SyncAllCommand.ExecuteAsync(null);
        _fileSystem.Reading = null;
        await sut.SyncAllCommand.ExecuteAsync(null);

        // Assert
        Assert.Equal(REMOTE_CLEARED_AT, (await folder.ReadHistoryClearedAsync()).ClearedAt);
        Assert.Equal(REMOTE_CLEARED_AT, _history.StoredClearedAt);
    }

    /// <summary>
    /// 始めるときの同期の途中に履歴を消したら、始めたあとに消したものとして、
    /// 消した日時を同期フォルダーに書くことを確かめます。
    /// </summary>
    [Fact]
    public async Task SyncAllCommand_始めるときの同期の途中で履歴を消した場合_消した日時を書く()
    {
        // Arrange
        var sut = await CreateSutAsync();
        _fileSystem.Writing = path =>
        {
            if (Path.GetFileName(Path.GetDirectoryName(path))
                == SyncFormat.ROULETTES_DIRECTORY_NAME)
            {
                _fileSystem.Writing = null;
                _ = sut.History.ClearAsync(NOW);
            }
        };

        // Act
        await sut.SyncAllCommand.ExecuteAsync(null);

        // Assert
        Assert.Null(_fileSystem.Writing);
        Assert.Equal(NOW, (await OtherDevice().ReadHistoryClearedAsync()).ClearedAt);
    }

    /// <summary>
    /// 前の同期先で履歴を消していても、替えた先の、ほかの端末の履歴を残すことを確かめます。
    /// </summary>
    [Fact]
    public async Task ChangeSyncTargetAsync_前の同期先で履歴を消していた場合_替えた先の履歴を残す()
    {
        // Arrange：OneDrive と同期してから履歴を消し、OneDrive に消した日時を書く
        var resolver = new FakeSyncLocationResolver();
        resolver.Set(
            SyncTarget.OneDrive,
            new SyncLocation(new SyncFolder(_folderPath), SyncLocationIssue.None));
        var icloud = new SyncFolder(ICloudFolderPath);
        resolver.Set(
            SyncTarget.ICloudDrive,
            new SyncLocation(new SyncFolder(ICloudFolderPath), SyncLocationIssue.None));
        var sut = await CreateSelectableSutAsync(resolver);
        await sut.SyncAllCommand.ExecuteAsync(null);
        await SpinAndClearHistoryAsync(sut);
        await sut.SyncAllCommand.ExecuteAsync(null);
        await PutRemoteHistoryAsync(icloud, sut.SelectedGroup!.Uuid);

        // Act
        await sut.ChangeSyncTargetAsync(SyncTarget.ICloudDrive);

        // Assert：前の同期先のファイルは変えない
        Assert.Equal("同期済み", sut.SyncStatusText);
        Assert.Null((await icloud.ReadHistoryClearedAsync()).ClearedAt);
        Assert.Equal(
            ["iPhone のカレー"],
            sut.History.Entries.Select(e => e.Label));
        Assert.Equal(NOW, (await OtherDevice().ReadHistoryClearedAsync()).ClearedAt);
    }
}
