using AppRoulette.Sync;
using AppRoulette.ViewModels;

namespace AppRoulette.Tests.ViewModels;

/// <summary>
/// 端末の中に保存できないときの同期について、
/// <see cref="MainViewModel"/> を確かめるテスト。
/// </summary>
public sealed partial class MainViewModelSyncTests
{
    /// <summary>
    /// 一度同期したあとに編集して、その自動保存に失敗した状態の SUT を作ります。
    /// 保存は、戻ったあとも失敗し続けます。
    /// </summary>
    /// <returns>準備した SUT。</returns>
    private async Task<MainViewModel> CreateSutWithFailedSaveAsync()
    {
        var sut = await CreateSyncedSutAsync();
        _items.ShouldFailOnSave = true;
        sut.EditableItems[0].Name = "カツカレー";
        await Task.Delay(SETTLE_DELAY);
        Assert.Equal("保存失敗", sut.SaveStatusText);
        return sut;
    }

    /// <summary>
    /// 保存に失敗し続けていても同期は続け、編集を同期フォルダーに書くことを
    /// 確かめます（起動し直しても、同期フォルダーから編集を取り戻せるように）。
    /// </summary>
    [Fact]
    public async Task SyncAllCommand_保存に失敗し続ける場合_編集を同期フォルダーに書く()
    {
        var sut = await CreateSutWithFailedSaveAsync();

        await sut.SyncAllCommand.ExecuteAsync(null);

        Assert.Equal("同期済み", sut.SyncStatusText);
        Assert.Equal("保存失敗", sut.SaveStatusText);
        Assert.Equal(
            "カツカレー",
            Assert.Single(await ReadRemoteLabelsAsync(sut)));
    }

    /// <summary>
    /// 保存に失敗し続けている間は、同期のたびに保存し直すだけで、
    /// 更新日時を進めず、次の同期も予約しないことを確かめます
    /// （予約すると、保存の失敗と同期をくり返し続けるため）。
    /// </summary>
    [Fact]
    public async Task SyncAllCommand_保存に失敗し続ける場合_更新日時を進めない()
    {
        // Arrange
        var sut = await CreateSutWithFailedSaveAsync();
        var editedAt = _time.GetUtcNow();
        var timerCount = _time.CreatedTimerCount;
        var saveCount = _items.SaveItemsCallCount;
        _time.Advance(TimeSpan.FromMinutes(1));

        // Act
        await sut.SyncAllCommand.ExecuteAsync(null);

        // Assert
        Assert.True(_items.SaveItemsCallCount > saveCount);
        Assert.Equal(editedAt, sut.SelectedGroup!.UpdatedAt);
        Assert.Equal(timerCount, _time.CreatedTimerCount);
    }

    /// <summary>
    /// 保存に失敗したあと、ほかの端末がもっと新しく変えていたら、
    /// 直ったあとの同期で、新しいほうに合わせることを確かめます。
    /// </summary>
    [Fact]
    public async Task SyncAllCommand_保存の失敗のあとにほかの端末が変えた場合_新しいほうに合わせる()
    {
        // Arrange
        var sut = await CreateSutWithFailedSaveAsync();
        var id = sut.SelectedGroup!.Uuid;
        var remote = Assert.IsType<SyncRoulette>(
            (await ReadRemoteAsync()).Records[id]);
        await OtherDevice().WriteRouletteAsync(remote with
        {
            Items = new[] { remote.Items[0] with { Label = "カレーうどん" } },
            UpdatedAt = _time.GetUtcNow().AddMinutes(1),
            UpdatedBy = OTHER_DEVICE_ID,
        });
        _time.Advance(TimeSpan.FromMinutes(2));
        _items.ShouldFailOnSave = false;

        // Act
        await sut.SyncAllCommand.ExecuteAsync(null);

        // Assert
        Assert.Equal("カレーうどん", Assert.Single(sut.EditableItems).Name);
        Assert.Equal(
            "カレーうどん",
            Assert.Single(await ReadRemoteLabelsAsync(sut)));
        Assert.Equal(
            "カレーうどん",
            Assert.Single(await _items.GetItemsByGroupAsync(1)).Label);
    }

    /// <summary>
    /// ほかの端末の変更を取り込んだあと、何も変えていなければ、次の同期でも
    /// 更新日時を進めないことを確かめます
    /// （進めると、そのあとに届いた、ほかの端末の編集が負けて消えるため）。
    /// </summary>
    /// <param name="hasFailedSave">
    /// 取り込む前に、この端末で保存に失敗した編集があるかどうか。
    /// </param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task SyncAllCommand_取り込んだあとに変えていない場合_更新日時を進めない(
        bool hasFailedSave)
    {
        // Arrange
        var sut = hasFailedSave
            ? await CreateSutWithFailedSaveAsync()
            : await CreateSyncedSutAsync();
        var id = sut.SelectedGroup!.Uuid;
        var remote = Assert.IsType<SyncRoulette>(
            (await ReadRemoteAsync()).Records[id]);
        var changedAt = _time.GetUtcNow().AddMinutes(1);
        await OtherDevice().WriteRouletteAsync(remote with
        {
            Items = new[] { remote.Items[0] with { Label = "カレーうどん" } },
            UpdatedAt = changedAt,
            UpdatedBy = OTHER_DEVICE_ID,
        });
        _time.Advance(TimeSpan.FromMinutes(2));
        _items.ShouldFailOnSave = false;
        await sut.SyncAllCommand.ExecuteAsync(null);
        _time.Advance(TimeSpan.FromMinutes(1));

        // Act
        await sut.SyncAllCommand.ExecuteAsync(null);

        // Assert
        Assert.Equal("カレーうどん", Assert.Single(sut.EditableItems).Name);
        Assert.Equal(changedAt, sut.SelectedGroup!.UpdatedAt);
        var synced = Assert.IsType<SyncRoulette>(
            (await ReadRemoteAsync()).Records[id]);
        Assert.Equal(changedAt, synced.UpdatedAt);
        Assert.Equal(OTHER_DEVICE_ID, synced.UpdatedBy);
    }

    /// <summary>
    /// 並べ替えを保存できなかったら、次の同期で保存し直すこと、
    /// そのときに、並べ替えた日時を進めないことを確かめます。
    /// </summary>
    [Fact]
    public async Task SyncAllCommand_並べ替えの保存に失敗したあとの場合_日時を進めずに保存し直す()
    {
        // Arrange
        var sut = await CreateSyncedSutAsync();
        var moved = sut.SelectedGroup!;
        var movedAt = _time.GetUtcNow();
        _groups.ShouldFailOnSaveOrder = true;
        await sut.MoveGroupDownCommand.ExecuteAsync(null);
        var saveStatus = sut.SaveStatusText;
        _time.Advance(TimeSpan.FromMinutes(1));

        // Act
        await sut.SyncAllCommand.ExecuteAsync(null);

        // Assert
        Assert.Equal("保存失敗", saveStatus);
        Assert.Equal("保存済み", sut.SaveStatusText);
        var stored = _groups.StoredGroups.Single(g => g.Uuid == moved.Uuid);
        Assert.Equal(1, stored.SortOrder);
        Assert.Equal(movedAt, stored.UpdatedAt);
    }

    /// <summary>
    /// アイテムを保存できていないリストを並べ替えたら、アイテムも一緒に
    /// 保存することを確かめます（並び順と更新日時だけを保存すると、
    /// 起動し直したときに、古いアイテムが新しい変更として勝つため）。
    /// </summary>
    [Fact]
    public async Task MoveGroupDownCommand_アイテムを保存できていない場合_アイテムも保存する()
    {
        // Arrange
        var sut = await CreateSutWithFailedSaveAsync();
        var moved = sut.SelectedGroup!;
        _items.ShouldFailOnSave = false;

        // Act
        await sut.MoveGroupDownCommand.ExecuteAsync(null);

        // Assert
        Assert.Equal(
            "カツカレー",
            Assert.Single(await _items.GetItemsByGroupAsync(moved.Id)).Label);
        Assert.Equal(
            1,
            _groups.StoredGroups.Single(g => g.Id == moved.Id).SortOrder);
        Assert.Equal("保存済み", sut.SaveStatusText);
    }

    /// <summary>
    /// 自動保存を待っている編集を、同期の前に保存できなかったら知らせること、
    /// 同じ失敗を、次の同期でもう一度は知らせないことを確かめます。
    /// </summary>
    [Fact]
    public async Task SyncAllCommand_同期の前の保存に失敗した場合_一度だけ知らせる()
    {
        // Arrange
        var sut = await CreateSyncedSutAsync();
        _items.ShouldFailOnSave = true;
        sut.EditableItems[0].Name = "カツカレー";

        // Act
        await sut.SyncAllCommand.ExecuteAsync(null);
        var isNotified = sut.IsErrorOpen;
        var saveStatus = sut.SaveStatusText;
        var syncStatus = sut.SyncStatusText;
        var labels = await ReadRemoteLabelsAsync(sut);
        sut.IsErrorOpen = false;
        await sut.SyncAllCommand.ExecuteAsync(null);

        // Assert
        Assert.True(isNotified);
        Assert.Equal("保存失敗", saveStatus);
        Assert.Equal("同期済み", syncStatus);
        Assert.Equal("カツカレー", Assert.Single(labels));
        Assert.False(sut.IsErrorOpen);
        Assert.Equal("同期済み", sut.SyncStatusText);
    }

    /// <summary>
    /// 名前の変更を保存できなくても、同期フォルダーに書き、
    /// 直ったあとの同期で端末の中にも保存することを確かめます。
    /// </summary>
    [Fact]
    public async Task SyncAllCommand_名前の保存に失敗したあとの場合_保存し直す()
    {
        // Arrange
        var sut = await CreateSyncedSutAsync();
        var id = sut.SelectedGroup!.Uuid;
        var renamedAt = _time.GetUtcNow();
        _items.ShouldFailOnSave = true;
        sut.GroupNameText = "今日のランチ";
        await sut.RenameGroupCommand.ExecuteAsync(null);
        await sut.SyncAllCommand.ExecuteAsync(null);
        var remote = Assert.IsType<SyncRoulette>(
            (await ReadRemoteAsync()).Records[id]);
        _items.ShouldFailOnSave = false;
        _time.Advance(TimeSpan.FromMinutes(1));

        // Act
        await sut.SyncAllCommand.ExecuteAsync(null);

        // Assert
        Assert.Equal("今日のランチ", remote.Name);
        var stored = _groups.StoredGroups.Single(g => g.Uuid == id);
        Assert.Equal("今日のランチ", stored.DisplayName);
        Assert.Equal(renamedAt, stored.UpdatedAt);
        Assert.False(sut.IsGroupNameUnsaved);
    }
}
