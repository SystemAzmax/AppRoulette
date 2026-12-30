using AppRoulette.Sync;
using AppRoulette.ViewModels;

namespace AppRoulette.Tests.ViewModels;

/// <summary>
/// 同期している間に編集した場合について、
/// <see cref="MainViewModel"/> を確かめるテスト。
/// </summary>
public sealed partial class MainViewModelSyncTests
{
    /// <summary>
    /// 選んでいるリストの、同期フォルダーにある項目の名前を読みます。
    /// </summary>
    /// <param name="sut">SUT。</param>
    /// <returns>項目の名前。</returns>
    private async Task<IEnumerable<string>> ReadRemoteLabelsAsync(
        MainViewModel sut)
    {
        var remote = await ReadRemoteAsync();
        return Assert.IsType<SyncRoulette>(
                remote.Records[sut.SelectedGroup!.Uuid])
            .Items.Select(i => i.Label);
    }

    /// <summary>
    /// 同期フォルダーを読んでいる間に編集し、その自動保存の前に合わせても、
    /// 編集が元に戻らないことを確かめます。
    /// 保存が間に合わないよう、合わせる前の最後のファイルを読むときに編集します。
    /// </summary>
    [Fact]
    public async Task SyncAllCommand_読み込んでいる間に編集した場合_編集を残す()
    {
        // Arrange
        var sut = await CreateSyncedSutAsync();
        var isEdited = false;
        _fileSystem.Reading = path =>
        {
            if (!isEdited
                && Path.GetFileName(path)
                    == SyncFormat.HISTORY_CLEARED_FILE_NAME)
            {
                isEdited = true;
                sut.EditableItems[0].Name = "カツカレー";
            }
        };

        // Act
        await sut.SyncAllCommand.ExecuteAsync(null);
        await Task.Delay(SETTLE_DELAY);

        // Assert
        Assert.True(isEdited);
        Assert.Equal("カツカレー", Assert.Single(sut.EditableItems).Name);
        Assert.Equal(
            "カツカレー",
            Assert.Single(await _items.GetItemsByGroupAsync(1)).Label);
        Assert.Equal(["カツカレー"], await ReadRemoteLabelsAsync(sut));
        Assert.Equal(_time.GetUtcNow(), sut.SelectedGroup!.UpdatedAt);
    }

    /// <summary>
    /// ほかの端末の変更を保存している間に、同じリストを編集した場合に、
    /// この端末の新しい変更として残り、次の同期で書くことを確かめます。
    /// </summary>
    [Fact]
    public async Task SyncAllCommand_取り込みを保存している間に編集した場合_編集を残す()
    {
        // Arrange
        var sut = await CreateSyncedSutAsync();
        var remote = Assert.IsType<SyncRoulette>(
            (await ReadRemoteAsync()).Records[sut.SelectedGroup!.Uuid]);
        await OtherDevice().WriteRouletteAsync(remote with
        {
            Name = "今日のランチ",
            UpdatedAt = LATER,
            UpdatedBy = OTHER_DEVICE_ID,
        });
        _time.Advance(TimeSpan.FromMinutes(1));
        _groups.ApplyingSyncChanges = () =>
        {
            _groups.ApplyingSyncChanges = null;
            sut.EditableItems[0].Name = "カツカレー";
        };

        // Act
        await sut.SyncAllCommand.ExecuteAsync(null);
        await Task.Delay(SETTLE_DELAY);
        await sut.SyncAllCommand.ExecuteAsync(null);

        // Assert
        Assert.Null(_groups.ApplyingSyncChanges);
        Assert.Equal("カツカレー", Assert.Single(sut.EditableItems).Name);
        Assert.Equal(DEVICE_ID, sut.SelectedGroup.UpdatedBy);
        Assert.Equal(["カツカレー"], await ReadRemoteLabelsAsync(sut));
    }

    /// <summary>
    /// ほかの端末の変更を保存している間に、同じリストの名前だけを変えた場合に、
    /// アイテムが変わっていなくても、画面の名前を保存し直すことを確かめます。
    /// </summary>
    [Fact]
    public async Task SyncAllCommand_取り込みを保存している間に名前を変えた場合_保存し直す()
    {
        // Arrange
        var sut = await CreateSyncedSutAsync();
        var remote = Assert.IsType<SyncRoulette>(
            (await ReadRemoteAsync()).Records[sut.SelectedGroup!.Uuid]);
        await OtherDevice().WriteRouletteAsync(remote with
        {
            Name = "今日のランチ",
            UpdatedAt = LATER,
            UpdatedBy = OTHER_DEVICE_ID,
        });
        _time.Advance(TimeSpan.FromMinutes(1));
        _groups.ApplyingSyncChanges = () =>
        {
            _groups.ApplyingSyncChanges = null;
            sut.GroupNameText = "あしたのランチ";
            sut.RenameGroupCommand.Execute(null);
        };

        // Act
        await sut.SyncAllCommand.ExecuteAsync(null);

        // Assert
        Assert.Null(_groups.ApplyingSyncChanges);
        Assert.Equal("あしたのランチ", sut.SelectedGroup.DisplayName);
        var stored = _groups.StoredGroups
            .Single(g => g.Id == sut.SelectedGroup.Id);
        Assert.Equal("あしたのランチ", stored.DisplayName);
        Assert.Equal(DEVICE_ID, stored.UpdatedBy);
    }
}
