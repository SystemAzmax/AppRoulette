using AppRoulette.Sync;

namespace AppRoulette.Tests.ViewModels;

/// <summary>
/// ルーレットが回っている間の同期について、
/// <see cref="MainViewModel"/> を確かめるテスト。
/// </summary>
public sealed partial class MainViewModelSyncTests
{
    /// <summary>
    /// 回っている間に同期が始まっても、止まるまではリストを変えず、
    /// 止まったら反映することを確かめます。
    /// </summary>
    [Fact]
    public async Task SyncInBackgroundAsync_回転中の場合_止まってから反映する()
    {
        // Arrange
        var sut = await CreateSyncedSutAsync();
        await PutRemoteRouletteAsync("じゃんけん");
        sut.SpinCommand.Execute(null);
        sut.IsSpinning = true;

        // Act
        var sync = sut.SyncInBackgroundAsync();
        await Task.Delay(SETTLE_DELAY);
        var countWhileSpinning = sut.GroupList.Count;
        sut.IsSpinning = false;
        await sync;

        // Assert
        Assert.Equal(LOCAL_COUNT, countWhileSpinning);
        Assert.Equal(LOCAL_COUNT + 1, sut.GroupList.Count);
    }

    /// <summary>
    /// 回っている間は、消された可能性があるリストを聞くダイアログを出さず、
    /// 止まったら聞くことを確かめます。
    /// </summary>
    [Fact]
    public async Task SyncOnActivatedAsync_回転中の場合_止まってから聞く()
    {
        // Arrange
        var sut = await CreateSyncedSutAsync();
        await OtherDevice().RemoveRouletteAsync(sut.GroupList[2].Uuid);
        sut.SpinCommand.Execute(null);
        sut.IsSpinning = true;

        // Act
        var sync = sut.SyncOnActivatedAsync();
        await Task.Delay(SETTLE_DELAY);
        var countWhileSpinning = _dialog.ChooseCallCount;
        sut.IsSpinning = false;
        await sync;

        // Assert
        Assert.Equal(0, countWhileSpinning);
        Assert.Equal(1, _dialog.ChooseCallCount);
    }

    /// <summary>
    /// 同期のファイルを書いている間に回し始めたときも、
    /// 止まるまでは、消された可能性があるリストを聞かないことを確かめます。
    /// </summary>
    [Fact]
    public async Task SyncOnActivatedAsync_書いている間に回し始めた場合_止まってから聞く()
    {
        // Arrange
        var sut = await CreateSyncedSutAsync();
        await OtherDevice().RemoveRouletteAsync(sut.GroupList[2].Uuid);
        sut.EditableItems[0].Name = "カツカレー";
        _fileSystem.Writing = _ =>
        {
            _fileSystem.Writing = null;
            sut.SpinCommand.Execute(null);
            sut.IsSpinning = true;
        };

        // Act
        var sync = sut.SyncOnActivatedAsync();
        await Task.Delay(SETTLE_DELAY);
        var isSpinning = sut.IsSpinning;
        var countWhileSpinning = _dialog.ChooseCallCount;
        sut.IsSpinning = false;
        await sync;

        // Assert
        Assert.True(isSpinning);
        Assert.Equal(0, countWhileSpinning);
        Assert.Equal(1, _dialog.ChooseCallCount);
    }

    /// <summary>
    /// 止まったあとの同期で、回したリストの内容が新しくなっても、
    /// 「当たったら除外」で当たったアイテムを除外することを確かめます。
    /// </summary>
    [Fact]
    public async Task ExcludeWinnerIfNeeded_同期でリストが新しくなった場合_当たった項目を除外する()
    {
        // Arrange
        var sut = await CreateSyncedSutAsync();
        sut.ItemsText = "カレー\nうどん";
        sut.IsExcludeOnWinEnabled = true;
        await sut.SyncAllCommand.ExecuteAsync(null);
        var remote = Assert.IsType<SyncRoulette>(
            (await ReadRemoteAsync()).Records[sut.SelectedGroup!.Uuid]);
        await OtherDevice().WriteRouletteAsync(remote with
        {
            Name = "今日のランチ",
            UpdatedAt = LATER,
            UpdatedBy = OTHER_DEVICE_ID,
        });
        sut.SpinCommand.Execute(null);

        // Act
        await sut.SyncInBackgroundAsync();
        sut.ExcludeWinnerIfNeeded();

        // Assert
        Assert.Equal("今日のランチ", sut.SelectedGroup.DisplayName);
        Assert.Equal("うどん", Assert.Single(sut.WheelItems).Name);
    }
}
