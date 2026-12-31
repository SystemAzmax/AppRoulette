using AppRoulette.Models;
using AppRoulette.Services;
using AppRoulette.Sync;
using AppRoulette.Tests.Fakes;
using AppRoulette.ViewModels;

namespace AppRoulette.Tests.ViewModels;

/// <summary>
/// リストの削除、履歴の消去、バックアップからの復元の、確認の文について、
/// <see cref="MainViewModel"/> を確かめるテスト。
/// 同期を始めたあと（<c>shared/sync-format.md</c> 2.4・3.3）だけ、
/// 「すべての端末」から消えると知らせることを見ます。
/// </summary>
public sealed partial class MainViewModelSyncTests
{
    /// <summary>
    /// この端末で 1 回回し、履歴の消去の確認に出た文を返します。
    /// </summary>
    /// <param name="sut">操作する SUT。</param>
    /// <returns>確認の文。</returns>
    private async Task<string?> ReadClearHistoryMessageAsync(MainViewModel sut)
    {
        await SpinAndClearHistoryAsync(sut);
        return _dialog.LastConfirmMessage;
    }

    /// <summary>
    /// リスト 1 件（アイテム 2 件）のバックアップから復元し、確認に出た文を返します。
    /// </summary>
    /// <param name="sut">操作する SUT。</param>
    /// <returns>確認の文。</returns>
    private async Task<string?> ReadRestoreMessageAsync(MainViewModel sut)
    {
        var group = new RouletteGroup(1, "朝会");
        group.Items.Add(new RouletteItem("佐藤"));
        group.Items.Add(new RouletteItem("鈴木"));
        await sut.RestoreBackupAsync(
            BackupSerializer.Serialize([group], DateTime.UtcNow));
        return _dialog.LastConfirmMessage;
    }

    /// <summary>
    /// 同期を始める前は、この PC の履歴だけが消えるので、
    /// 履歴の消去の確認に「すべての端末」と出さないことを確かめます。
    /// </summary>
    /// <param name="withFolder">同期フォルダーを使えるかどうか。</param>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task ClearHistoryCommand_同期を始める前の場合_すべての端末から消えるとは知らせない(
        bool withFolder)
    {
        // Arrange
        var sut = await CreateSutAsync(withFolder);

        // Act
        var message = await ReadClearHistoryMessageAsync(sut);

        // Assert
        Assert.Equal(
            "すべてのリストの履歴を消去します。この操作は元に戻せません。",
            message);
    }

    /// <summary>
    /// 同期を始めたあとは、履歴の消去の確認で、
    /// 同期しているすべての端末から消えることを知らせることを確かめます。
    /// </summary>
    [Fact]
    public async Task ClearHistoryCommand_同期を始めたあとの場合_すべての端末から消えると知らせる()
    {
        // Arrange
        var sut = await CreateSutAsync();
        await sut.SyncAllCommand.ExecuteAsync(null);

        // Act
        var message = await ReadClearHistoryMessageAsync(sut);

        // Assert
        Assert.Equal(
            "すべてのリストの履歴を、同期しているすべての端末から消去します。この操作は元に戻せません。",
            message);
    }

    /// <summary>
    /// 始め方を「あとで」にしている間は、まだ同期を始めていないので、
    /// 履歴の消去の確認に「すべての端末」と出さないことを確かめます。
    /// </summary>
    [Fact]
    public async Task ClearHistoryCommand_始め方をあとでにした場合_すべての端末から消えるとは知らせない()
    {
        // Arrange
        var sut = await CreateSutAsync();
        await PutRemoteRouletteAsync("じゃんけん");
        _dialog.ChooseResults.Enqueue(null);
        await sut.SyncAllCommand.ExecuteAsync(null);

        // Act
        var message = await ReadClearHistoryMessageAsync(sut);

        // Assert
        Assert.Equal(1, _dialog.ChooseCallCount);
        Assert.DoesNotContain("すべての端末", message);
    }

    /// <summary>
    /// 同期先を替えて、新しい同期先とまだ合わせていない間は、
    /// 履歴の消去の確認に「すべての端末」と出さないことを確かめます。
    /// </summary>
    [Fact]
    public async Task ClearHistoryCommand_替えた同期先とまだ同期していない場合_すべての端末から消えるとは知らせない()
    {
        // Arrange：OneDrive と同期してから、まだフォルダーが無い iCloud Drive に替える
        var resolver = new FakeSyncLocationResolver();
        resolver.Set(
            SyncTarget.OneDrive,
            new SyncLocation(new SyncFolder(_folderPath), SyncLocationIssue.None));
        resolver.Set(
            SyncTarget.ICloudDrive,
            new SyncLocation(null, SyncLocationIssue.ICloudContainerNotFound));
        var sut = await CreateSelectableSutAsync(resolver);
        await sut.SyncAllCommand.ExecuteAsync(null);
        await sut.ChangeSyncTargetAsync(SyncTarget.ICloudDrive);

        // Act
        var message = await ReadClearHistoryMessageAsync(sut);

        // Assert
        Assert.DoesNotContain("すべての端末", message);
    }

    /// <summary>
    /// 前に同期していれば、起動し直したあとの最初の同期の前でも、
    /// 履歴の消去の確認で、すべての端末から消えることを知らせることを確かめます。
    /// </summary>
    [Fact]
    public async Task ClearHistoryCommand_同期してから起動し直した場合_すべての端末から消えると知らせる()
    {
        // Arrange
        var before = await CreateSutAsync();
        await before.SyncAllCommand.ExecuteAsync(null);
        var sut = await CreateSutAsync();

        // Act
        var message = await ReadClearHistoryMessageAsync(sut);

        // Assert
        Assert.Contains("同期しているすべての端末から", message);
    }

    /// <summary>
    /// 同期を始める前は、バックアップからの復元の確認が、今までの文のままなことを確かめます。
    /// </summary>
    [Fact]
    public async Task RestoreBackupAsync_同期を始める前の場合_すべての端末から消えるとは知らせない()
    {
        // Arrange
        var sut = await CreateSutAsync();

        // Act
        var message = await ReadRestoreMessageAsync(sut);

        // Assert
        Assert.Equal(
            "今のリスト 9 件とそのアイテムをすべて削除し、"
            + "バックアップのリスト 1 件（アイテム 2 件）に置き換えます。この操作は元に戻せません。",
            message);
    }

    /// <summary>
    /// 同期を始めたあとは、バックアップからの復元の確認で、
    /// リストと履歴が、同期しているすべての端末から消えることを知らせることを確かめます。
    /// </summary>
    [Fact]
    public async Task RestoreBackupAsync_同期を始めたあとの場合_すべての端末から消えると知らせる()
    {
        // Arrange
        var sut = await CreateSutAsync();
        await sut.SyncAllCommand.ExecuteAsync(null);

        // Act
        var message = await ReadRestoreMessageAsync(sut);

        // Assert
        Assert.Equal(
            "今のリスト 9 件とそのアイテム、履歴を、同期しているすべての端末から削除し、"
            + "バックアップのリスト 1 件（アイテム 2 件）に置き換えます。この操作は元に戻せません。",
            message);
    }

    /// <summary>
    /// リストを選んで削除し、確認に出た文を返します。
    /// </summary>
    /// <param name="sut">操作する SUT。</param>
    /// <param name="index">削除するリストの位置（0：アイテムが 1 つある Roulette1、1：空の Roulette2）。</param>
    /// <returns>確認の文。</returns>
    private async Task<string?> ReadDeleteGroupMessageAsync(
        MainViewModel sut,
        int index)
    {
        sut.SelectedGroup = sut.GroupList[index];
        await sut.DeleteGroupCommand.ExecuteAsync(null);
        return _dialog.LastConfirmMessage;
    }

    /// <summary>
    /// 同期を始める前は、リストの削除の確認が、今までの文のままなことを確かめます。
    /// </summary>
    /// <param name="index">削除するリストの位置。</param>
    /// <param name="expected">確認の文。</param>
    [Theory]
    [InlineData(0, "「Roulette1」と、そのアイテム 1 件を削除します。この操作は元に戻せません。")]
    [InlineData(1, "「Roulette2」を削除します。この操作は元に戻せません。")]
    public async Task DeleteGroupCommand_同期を始める前の場合_すべての端末から消えるとは知らせない(
        int index,
        string expected)
    {
        // Arrange
        var sut = await CreateSutAsync();

        // Act
        var message = await ReadDeleteGroupMessageAsync(sut, index);

        // Assert
        Assert.Equal(expected, message);
    }

    /// <summary>
    /// 同期を始めたあとは、リストの削除の確認で、
    /// 同期しているすべての端末から消えることを知らせることを確かめます。
    /// </summary>
    /// <param name="index">削除するリストの位置。</param>
    /// <param name="expected">確認の文。</param>
    [Theory]
    [InlineData(0, "「Roulette1」と、そのアイテム 1 件を、同期しているすべての端末から削除します。この操作は元に戻せません。")]
    [InlineData(1, "「Roulette2」を、同期しているすべての端末から削除します。この操作は元に戻せません。")]
    public async Task DeleteGroupCommand_同期を始めたあとの場合_すべての端末から消えると知らせる(
        int index,
        string expected)
    {
        // Arrange
        var sut = await CreateSutAsync();
        await sut.SyncAllCommand.ExecuteAsync(null);

        // Act
        var message = await ReadDeleteGroupMessageAsync(sut, index);

        // Assert
        Assert.Equal(expected, message);
    }

    /// <summary>
    /// 英語の表示でも、同期を始めたあとは、リストの削除の確認で、
    /// すべての端末から消えることを知らせることを確かめます。
    /// </summary>
    /// <param name="index">削除するリストの位置。</param>
    /// <param name="expected">確認の文。</param>
    [Theory]
    [InlineData(0, "“Roulette1” and its 1 items will be deleted from all your synced devices. This can't be undone.")]
    [InlineData(1, "“Roulette2” will be deleted from all your synced devices. This can't be undone.")]
    public async Task DeleteGroupCommand_英語で同期を始めたあとの場合_すべての端末から消えると知らせる(
        int index,
        string expected)
    {
        // Arrange
        using var culture = TestCulture.Use(TestCulture.ENGLISH_CULTURE);
        var sut = await CreateSutAsync();
        await sut.SyncAllCommand.ExecuteAsync(null);

        // Act
        var message = await ReadDeleteGroupMessageAsync(sut, index);

        // Assert
        Assert.Equal(expected, message);
    }

    /// <summary>
    /// 英語の表示でも、同期を始めたあとは、すべての端末から消えることを知らせることを確かめます。
    /// </summary>
    [Fact]
    public async Task ConfirmMessage_英語で同期を始めたあとの場合_すべての端末から消えると知らせる()
    {
        // Arrange
        using var culture = TestCulture.Use(TestCulture.ENGLISH_CULTURE);
        var sut = await CreateSutAsync();
        await sut.SyncAllCommand.ExecuteAsync(null);

        // Act
        var clearMessage = await ReadClearHistoryMessageAsync(sut);
        var restoreMessage = await ReadRestoreMessageAsync(sut);

        // Assert
        Assert.Equal(
            "The history of all lists will be cleared on all your synced devices. "
            + "This can't be undone.",
            clearMessage);
        Assert.Equal(
            "Your 9 current lists, their items, and your history will be deleted "
            + "on all your synced devices and replaced with the 1 lists (2 items) "
            + "in the backup. This can't be undone.",
            restoreMessage);
    }
}
