using AppRoulette.Models;
using AppRoulette.Resources;
using AppRoulette.Services;
using AppRoulette.Sync;
using AppRoulette.Tests.Fakes;
using AppRoulette.ViewModels;

namespace AppRoulette.Tests.ViewModels;

/// <summary>
/// 履歴（回した結果の記録、リストの削除・復元・消去との関係）について、
/// <see cref="MainViewModel"/> を確かめるテスト。
/// </summary>
public class MainViewModelHistoryTests
{
    /// <summary>テストで使う端末の ID。</summary>
    private static readonly Guid DEVICE_ID =
        Guid.Parse("11111111-2222-4333-8444-555555555555");

    /// <summary>テストの「今」の日時。</summary>
    private static readonly DateTimeOffset NOW =
        new(2026, 12, 16, 10, 0, 0, 0, TimeSpan.Zero);

    private readonly FakeGroupRepository _groups;
    private readonly FakeItemRepository _items = new();
    private readonly FakeHistoryRepository _history = new();
    private readonly FakeTimeProvider _time = new(NOW);

    /// <summary>
    /// 空のリスト Roulette1〜9 で始め、Roulette1 にアイテムを 1 つ入れます。
    /// </summary>
    public MainViewModelHistoryTests()
    {
        _groups = new FakeGroupRepository { ItemRepository = _items };
        _items.InitializeWithItems(new List<Item>
        {
            new("カレー", weight: 1, groupId: 1),
        });
    }

    /// <summary>
    /// SUT を作り、初期化します。
    /// </summary>
    /// <param name="dialog">
    /// ダイアログのフェイク。省略すると「はい」を選ぶもの。
    /// </param>
    /// <returns>初期化した SUT。</returns>
    private async Task<MainViewModel> CreateSutAsync(
        FakeDialogService? dialog = null)
    {
        var sut = new MainViewModel(
            new FakeRandomService(0),
            _items,
            _groups,
            new FakeAppSettingsRepository(),
            dialogService: dialog ?? new FakeDialogService(confirmResult: true),
            backupRepository: new FakeBackupRepository(_groups, _items),
            deviceStateStore: new FakeSyncDeviceStateStore(DEVICE_ID),
            timeProvider: _time,
            historyRepository: _history);
        await sut.InitializeCommand.ExecuteAsync(null);
        return sut;
    }

    /// <summary>
    /// 回して結果を記録します（画面でアニメーションが止まったときと同じ順）。
    /// </summary>
    /// <param name="sut">SUT。</param>
    private static async Task SpinAndRecordAsync(MainViewModel sut)
    {
        sut.SpinCommand.Execute(null);
        await sut.RecordSpinResultAsync();
    }

    /// <summary>
    /// 回した結果を、リストと項目の ID・項目名・今の日時で記録し、
    /// 選択中のリストの履歴に出すことを確かめます。
    /// </summary>
    [Fact]
    public async Task RecordSpinResultAsync_回した場合_結果を記録して履歴に出す()
    {
        // Arrange
        var sut = await CreateSutAsync();
        var group = sut.SelectedGroup!;
        var item = group.Items[0];

        // Act
        await SpinAndRecordAsync(sut);

        // Assert
        var stored = Assert.Single(_history.StoredResults);
        Assert.Equal(group.Uuid, stored.RouletteId);
        Assert.Equal(item.Uuid, stored.ItemId);
        Assert.Equal("カレー", stored.Label);
        Assert.Equal(NOW, stored.SpunAt);
        Assert.Equal("カレー", Assert.Single(sut.History.Entries).Label);
    }

    /// <summary>
    /// 回していなければ、何も記録しないことを確かめます。
    /// 1 回のスピンを 2 回記録しないことも確かめます。
    /// </summary>
    [Fact]
    public async Task RecordSpinResultAsync_回していないか記録済みの場合_記録しない()
    {
        // Arrange
        var sut = await CreateSutAsync();

        // Act
        await sut.RecordSpinResultAsync();
        await SpinAndRecordAsync(sut);
        await sut.RecordSpinResultAsync();

        // Assert
        Assert.Single(_history.StoredResults);
    }

    /// <summary>
    /// 保存できなかった場合は、利用者に知らせることを確かめます。
    /// </summary>
    [Fact]
    public async Task RecordSpinResultAsync_保存に失敗した場合_利用者に知らせる()
    {
        // Arrange
        var sut = await CreateSutAsync();
        _history.ShouldFailOnSave = true;

        // Act
        await SpinAndRecordAsync(sut);

        // Assert
        Assert.True(sut.IsErrorOpen);
        Assert.Contains(CoreStrings.Error_SaveHistoryFailed, sut.ErrorMessage);
    }

    /// <summary>
    /// 選択したリストの履歴だけを出すことを確かめます。
    /// </summary>
    [Fact]
    public async Task SelectedGroup_切り替えた場合_そのリストの履歴を出す()
    {
        // Arrange
        var sut = await CreateSutAsync();
        var first = sut.SelectedGroup!;
        await SpinAndRecordAsync(sut);

        // Act
        sut.SelectedGroup = sut.GroupList[1];
        var otherEntries = sut.History.Entries.Count;
        sut.SelectedGroup = first;

        // Assert
        Assert.Equal(0, otherEntries);
        Assert.Single(sut.History.Entries);
    }

    /// <summary>
    /// 起動したときに、保存している履歴を読んで出すことを確かめます。
    /// </summary>
    [Fact]
    public async Task InitializeAsync_保存している履歴を読んで出す()
    {
        // Arrange
        var group = _groups.StoredGroups[0];
        _history.StoredResults.Add(new SyncSpinResult(
            Guid.NewGuid(),
            group.Uuid,
            Guid.NewGuid(),
            "前回の結果",
            NOW.AddDays(-1)));

        // Act
        var sut = await CreateSutAsync();

        // Assert
        Assert.Equal("前回の結果", Assert.Single(sut.History.Entries).Label);
    }

    /// <summary>
    /// 履歴を読めない場合は、利用者に知らせて、空の履歴で続けることを確かめます。
    /// </summary>
    [Fact]
    public async Task InitializeAsync_履歴を読めない場合_知らせてリストは読む()
    {
        // Arrange
        _history.ShouldFailOnLoad = true;

        // Act
        var sut = await CreateSutAsync();

        // Assert
        Assert.True(sut.IsErrorOpen);
        Assert.Contains(CoreStrings.Error_LoadHistoryFailed, sut.ErrorMessage);
        Assert.Equal(
            FakeGroupRepository.DEFAULT_GROUP_COUNT,
            sut.GroupList.Count);
        Assert.Empty(sut.History.Entries);
    }

    /// <summary>
    /// リストを削除したら、そのリストのこの端末の履歴も消すことを確かめます
    /// （3.2 の 3）。
    /// </summary>
    [Fact]
    public async Task DeleteGroupCommand_削除した場合_そのリストの履歴を消す()
    {
        // Arrange
        var sut = await CreateSutAsync();
        await SpinAndRecordAsync(sut);

        // Act
        await sut.DeleteGroupCommand.ExecuteAsync(null);

        // Assert
        Assert.Empty(_history.StoredResults);
        Assert.False(sut.History.HasAnyResults);
    }

    /// <summary>
    /// 消去の確認で「キャンセル」を選んだ場合は、履歴を残すことを確かめます。
    /// </summary>
    [Fact]
    public async Task ClearHistoryCommand_キャンセルした場合_履歴を残す()
    {
        // Arrange
        var dialog = new FakeDialogService(confirmResult: false);
        var sut = await CreateSutAsync(dialog);
        await SpinAndRecordAsync(sut);

        // Act
        await sut.ClearHistoryCommand.ExecuteAsync(null);

        // Assert
        Assert.Equal(1, dialog.ConfirmCallCount);
        Assert.Single(_history.StoredResults);
        Assert.Null(_history.StoredClearedAt);
    }

    /// <summary>
    /// 消去を選んだ場合は、すべてのリストの履歴を消し、
    /// 消した日時を覚えることを確かめます（2.4）。
    /// </summary>
    [Fact]
    public async Task ClearHistoryCommand_消去した場合_履歴を消して日時を覚える()
    {
        // Arrange
        var sut = await CreateSutAsync();
        await SpinAndRecordAsync(sut);
        _time.Advance(TimeSpan.FromMinutes(1));

        // Act
        await sut.ClearHistoryCommand.ExecuteAsync(null);

        // Assert
        Assert.Empty(_history.StoredResults);
        Assert.Equal(NOW.AddMinutes(1), _history.StoredClearedAt);
        Assert.Empty(sut.History.Entries);
        Assert.False(sut.History.HasAnyResults);
    }

    /// <summary>
    /// 履歴が無いときは、確認を出さずに何もしないことを確かめます。
    /// </summary>
    [Fact]
    public async Task ClearHistoryCommand_履歴が無い場合_何もしない()
    {
        // Arrange
        var dialog = new FakeDialogService(confirmResult: true);
        var sut = await CreateSutAsync(dialog);

        // Act
        await sut.ClearHistoryCommand.ExecuteAsync(null);

        // Assert
        Assert.Equal(0, dialog.ConfirmCallCount);
        Assert.Null(_history.StoredClearedAt);
    }

    /// <summary>
    /// バックアップから復元したら、履歴も消すことを確かめます（2.4）。
    /// </summary>
    [Fact]
    public async Task RestoreBackupAsync_復元した場合_履歴を消す()
    {
        // Arrange
        var sut = await CreateSutAsync();
        await SpinAndRecordAsync(sut);
        var json = BackupSerializer.Serialize(
            new[] { new RouletteGroup(1, "朝会") },
            DateTime.UtcNow);

        // Act
        await sut.RestoreBackupAsync(json);

        // Assert
        Assert.Empty(_history.StoredResults);
        Assert.Equal(NOW, _history.StoredClearedAt);
        Assert.False(sut.History.HasAnyResults);
    }
}
