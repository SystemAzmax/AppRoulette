using AppRoulette.Sync;
using AppRoulette.ViewModels;

namespace AppRoulette.Tests.ViewModels;

/// <summary>
/// 確認を出している間に同期でリストが消えた場合について、
/// <see cref="MainViewModel"/> を確かめるテスト。
/// </summary>
public sealed partial class MainViewModelSyncTests
{
    /// <summary>
    /// 2 つ目のリストにアイテムを入れて同期し、1 つ目を選びます。
    /// 次の確認を出している間に、1 つ目がほかの端末で削除されて、
    /// 選択が 2 つ目に移るようにします。
    /// </summary>
    /// <returns>準備した SUT。</returns>
    private async Task<MainViewModel> CreateSutRemovedWhileConfirmingAsync()
    {
        var sut = await CreateSutAsync();
        sut.SelectedGroup = sut.GroupList[1];
        sut.ItemsText = "うどん\nそば";
        sut.SelectedGroup = sut.GroupList[0];
        await sut.SyncAllCommand.ExecuteAsync(null);
        _time.Advance(TimeSpan.FromMinutes(1));

        var removedId = sut.GroupList[0].Uuid;
        _dialog.Confirming = async () =>
        {
            _dialog.Confirming = null;
            await OtherDevice().WriteRouletteAsync(new SyncDeletedRoulette
            {
                Id = removedId,
                UpdatedAt = LATER,
                UpdatedBy = OTHER_DEVICE_ID,
            });
            await sut.SyncInBackgroundAsync();
        };
        return sut;
    }

    /// <summary>
    /// 1 つ目のリストが消え、2 つ目のリストが元のままなことを確かめます。
    /// </summary>
    /// <param name="sut">SUT。</param>
    private async Task AssertSecondListIsKeptAsync(MainViewModel sut)
    {
        Assert.Null(_dialog.Confirming);
        Assert.Equal(LOCAL_COUNT - 1, sut.GroupList.Count);
        Assert.Equal("Roulette2", sut.SelectedGroup!.DisplayName);
        Assert.Equal("うどん,1\nそば,1", sut.ItemsText);

        await sut.SyncAllCommand.ExecuteAsync(null);
        Assert.Equal(
            new[] { "うどん", "そば" },
            await ReadRemoteLabelsAsync(sut));
    }

    /// <summary>
    /// 「クリア」の確認の間にリストが消えたら、
    /// 代わりに選ばれたリストを空にしないことを確かめます。
    /// </summary>
    [Fact]
    public async Task ClearItemsCommand_確認の間にリストが消えた場合_別のリストを変えない()
    {
        var sut = await CreateSutRemovedWhileConfirmingAsync();

        await sut.ClearItemsCommand.ExecuteAsync(null);

        await AssertSecondListIsKeptAsync(sut);
    }

    /// <summary>
    /// CSV の読み込みの確認の間にリストが消えたら、
    /// 代わりに選ばれたリストを置き換えないことを確かめます。
    /// </summary>
    [Fact]
    public async Task ImportItemsFromCsvAsync_確認の間にリストが消えた場合_別のリストを変えない()
    {
        var sut = await CreateSutRemovedWhileConfirmingAsync();

        await sut.ImportItemsFromCsvAsync("りんご,1\nみかん,2");

        await AssertSecondListIsKeptAsync(sut);
    }

    /// <summary>
    /// CSV のファイルを選んでいる間にリストが消えて、選択が移ったら、
    /// 移った先のリストが空でも、そこに読み込まないことを確かめます
    /// （空のリストには、確認を出さずに読み込むため）。
    /// </summary>
    [Fact]
    public async Task ImportItemsFromCsvAsync_ファイルを選ぶ間に選択が移った場合_読み込まない()
    {
        // Arrange
        var sut = await CreateSutAsync();
        var group = sut.SelectedGroup!;
        await sut.SyncAllCommand.ExecuteAsync(null);
        _time.Advance(TimeSpan.FromMinutes(1));
        await OtherDevice().WriteRouletteAsync(new SyncDeletedRoulette
        {
            Id = group.Uuid,
            UpdatedAt = LATER,
            UpdatedBy = OTHER_DEVICE_ID,
        });
        await sut.SyncInBackgroundAsync();

        // Act
        await sut.ImportItemsFromCsvAsync("りんご,1\nみかん,2", group);

        // Assert
        Assert.NotSame(group, sut.SelectedGroup);
        Assert.Empty(sut.SelectedGroup!.Items);
        Assert.Empty(sut.ItemsText);
    }

    /// <summary>
    /// リストの削除の確認の間にそのリストが消えたら、
    /// 失敗と知らせずに、そのまま終わることを確かめます。
    /// </summary>
    [Fact]
    public async Task DeleteGroupCommand_確認の間にリストが消えた場合_失敗にしない()
    {
        var sut = await CreateSutRemovedWhileConfirmingAsync();

        await sut.DeleteGroupCommand.ExecuteAsync(null);

        Assert.False(sut.IsErrorOpen);
        await AssertSecondListIsKeptAsync(sut);
    }
}
