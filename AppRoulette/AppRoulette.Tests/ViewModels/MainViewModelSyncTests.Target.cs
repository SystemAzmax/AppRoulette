using AppRoulette.Sync;
using AppRoulette.Tests.Fakes;
using AppRoulette.ViewModels;

namespace AppRoulette.Tests.ViewModels;

/// <summary>
/// 同期先（OneDrive・iCloud Drive）の切り替えについて、
/// <see cref="MainViewModel"/> を確かめるテスト（<c>shared/sync-format.md</c> 2.6、7 章）。
/// </summary>
public sealed partial class MainViewModelSyncTests
{
    /// <summary>iCloud Drive の同期フォルダーに見立てた、2 つ目の一時フォルダー。</summary>
    private string ICloudFolderPath => Path.Combine(
        Path.GetDirectoryName(_folderPath)!,
        ICloudDriveSyncLocation.CONTAINER_FOLDER_NAME,
        OneDriveSyncLocation.SYNC_FOLDER_NAME);

    /// <summary>
    /// 同期先を選べる SUT を作り、初期化します。
    /// </summary>
    /// <param name="resolver">同期先から同期フォルダーを求めるフェイク。</param>
    /// <returns>初期化した SUT。</returns>
    private async Task<MainViewModel> CreateSelectableSutAsync(
        FakeSyncLocationResolver resolver)
    {
        var sut = new MainViewModel(
            new FakeRandomService(0),
            _items,
            _groups,
            _settings,
            syncFolder: null,
            _dialog,
            new FakeBackupRepository(_groups, _items),
            _state,
            _time,
            historyRepository: _history,
            syncLocationResolver: resolver);
        await sut.InitializeCommand.ExecuteAsync(null);
        return sut;
    }

    /// <summary>
    /// iCloud Drive にアプリのフォルダーがまだ無いときは、同期せず、
    /// 先に iPhone で同期をオンにするよう知らせることを確かめます。
    /// </summary>
    [Fact]
    public async Task SyncAllCommand_iCloudのフォルダーが無い場合_同期せずに知らせる()
    {
        // Arrange
        _state.State.Target = SyncTarget.ICloudDrive;
        var resolver = new FakeSyncLocationResolver();
        resolver.Set(
            SyncTarget.ICloudDrive,
            new SyncLocation(null, SyncLocationIssue.ICloudContainerNotFound));
        var sut = await CreateSelectableSutAsync(resolver);

        // Act
        await sut.SyncAllCommand.ExecuteAsync(null);

        // Assert
        Assert.True(sut.IsSyncAvailable);
        Assert.Equal(SyncTarget.ICloudDrive, sut.SyncTarget);
        Assert.Contains("iPhone", sut.SyncStatusText);
        Assert.Null(_state.State.LastSyncedAt);
        Assert.Equal(0, _dialog.ChooseCallCount);
    }

    /// <summary>
    /// 同期先を変えると、覚えていた ID を空にして初めての同期の始め方（3.3）から同期し直し、
    /// 端末の中のリストは消えないことを確かめます。
    /// </summary>
    [Fact]
    public async Task ChangeSyncTargetAsync_同期先を変えた場合_始め方から同期し直してデータを残す()
    {
        // Arrange：OneDrive と一度同期する
        var resolver = new FakeSyncLocationResolver();
        resolver.Set(
            SyncTarget.OneDrive,
            new SyncLocation(new SyncFolder(_folderPath), SyncLocationIssue.None));
        var sut = await CreateSelectableSutAsync(resolver);
        await sut.SyncAllCommand.ExecuteAsync(null);
        Assert.NotNull(_state.State.LastSyncedAt);

        // iCloud Drive には、ほかの端末（iPhone）のルーレットが 1 件ある
        var icloud = new SyncFolder(ICloudFolderPath);
        await icloud.PrepareAsync();
        var remote = new SyncRoulette
        {
            Id = Guid.NewGuid(),
            Name = "iPhone のリスト",
            SortOrder = LOCAL_COUNT,
            CreatedAt = LATER,
            UpdatedAt = LATER,
            UpdatedBy = OTHER_DEVICE_ID,
            Items = [new SyncRouletteItem(Guid.NewGuid(), "グー", 1, true)],
        };
        await icloud.WriteRouletteAsync(remote);
        resolver.Set(
            SyncTarget.ICloudDrive,
            new SyncLocation(new SyncFolder(ICloudFolderPath), SyncLocationIssue.None));
        _dialog.ChooseResults.Enqueue(0); // 合わせる

        // Act
        await sut.ChangeSyncTargetAsync(SyncTarget.ICloudDrive);

        // Assert
        Assert.Equal(1, _dialog.ChooseCallCount);
        Assert.Equal(SyncTarget.ICloudDrive, _state.State.Target);
        Assert.Equal(LOCAL_COUNT + 1, sut.GroupList.Count);
        Assert.Contains(sut.GroupList, g => g.Uuid == remote.Id);
        var written = await icloud.ReadRoulettesAsync();
        Assert.Equal(LOCAL_COUNT + 1, written.Records.Count);
        // 見たことがある ID は空から始め、同期先にあったものだけを覚える（2.6）
        Assert.Equal(
            new HashSet<Guid> { remote.Id },
            _state.State.Bookkeeping.SeenIds);
        Assert.Equal("同期済み", sut.SyncStatusText);
    }

    /// <summary>
    /// OneDrive のアプリのフォルダーが「Apps」から「アプリ」に替わると、始め方（3.3）から同期し直し、
    /// 「Apps」と同期していたリストを「ほかの端末で消された」と扱わないことを確かめます。
    /// </summary>
    [Fact]
    public async Task SyncAllCommand_OneDriveのフォルダーが替わった場合_始め方から同期し直してデータを残す()
    {
        // Arrange：1.4.0 と同じく「Apps」と 2 回同期し、見たことがある ID を覚える
        var resolver = new FakeSyncLocationResolver();
        resolver.Set(
            SyncTarget.OneDrive,
            new SyncLocation(new SyncFolder(_folderPath), SyncLocationIssue.None, "Apps"));
        var sut = await CreateSelectableSutAsync(resolver);
        await sut.SyncAllCommand.ExecuteAsync(null);
        await sut.SyncAllCommand.ExecuteAsync(null);
        Assert.Equal(LOCAL_COUNT, _state.State.Bookkeeping.SeenIds.Count);
        Assert.Equal(0, _dialog.ChooseCallCount);

        // 「アプリ」には、Web 版のルーレットが 1 件ある
        var localizedPath = Path.Combine(
            Path.GetDirectoryName(_folderPath)!, "アプリ", "AppRoulette", "sync");
        var localized = new SyncFolder(localizedPath);
        await localized.PrepareAsync();
        var remote = new SyncRoulette
        {
            Id = Guid.NewGuid(),
            Name = "Web のリスト",
            SortOrder = LOCAL_COUNT,
            CreatedAt = LATER,
            UpdatedAt = LATER,
            UpdatedBy = OTHER_DEVICE_ID,
            Items = [new SyncRouletteItem(Guid.NewGuid(), "グー", 1, true)],
        };
        await localized.WriteRouletteAsync(remote);
        resolver.Set(
            SyncTarget.OneDrive,
            new SyncLocation(new SyncFolder(localizedPath), SyncLocationIssue.None, "アプリ"));
        _dialog.ChooseResults.Enqueue(0); // 合わせる

        // Act：替わったあとの同期と、その次の同期
        await sut.SyncAllCommand.ExecuteAsync(null);
        await sut.SyncAllCommand.ExecuteAsync(null);

        // Assert：始め方を聞くのは一度だけで、どちらのリストも残る
        Assert.Equal(1, _dialog.ChooseCallCount);
        Assert.Equal("アプリ", _state.State.OneDriveFolderName);
        Assert.Empty(_state.State.Bookkeeping.PendingIds);
        Assert.Equal(LOCAL_COUNT + 1, sut.GroupList.Count);
        Assert.Contains(sut.GroupList, g => g.Uuid == remote.Id);
        var written = await localized.ReadRoulettesAsync();
        Assert.Equal(LOCAL_COUNT + 1, written.Records.Count);
        Assert.Equal("同期済み", sut.SyncStatusText);
    }

    /// <summary>
    /// 同期先から同期フォルダーを求めるフェイク。決めておいた結果を返します。
    /// </summary>
    private sealed class FakeSyncLocationResolver : ISyncLocationResolver
    {
        private readonly Dictionary<SyncTarget, SyncLocation> _locations = new();

        /// <summary>同期先ごとの結果を決めます。</summary>
        public void Set(SyncTarget target, SyncLocation location) =>
            _locations[target] = location;

        /// <inheritdoc />
        public SyncLocation Resolve(SyncTarget target) =>
            _locations.TryGetValue(target, out var location)
                ? location
                : new SyncLocation(null, SyncLocationIssue.OneDriveNotFound);
    }
}
