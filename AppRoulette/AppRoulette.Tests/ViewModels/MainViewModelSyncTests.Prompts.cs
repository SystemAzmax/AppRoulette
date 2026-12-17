using AppRoulette.Sync;
using AppRoulette.Tests.Fakes;
using AppRoulette.ViewModels;

namespace AppRoulette.Tests.ViewModels;

/// <summary>
/// 消された可能性があるリスト（<c>shared/sync-format.md</c> 3.5）と、
/// 古い版の同期フォルダーのお知らせ（6 章）を確かめるテスト。
/// </summary>
public sealed partial class MainViewModelSyncTests
{
    /// <summary>「すべて削除する」の選択肢の番号。</summary>
    private const int DELETE_ALL = 0;

    /// <summary>「すべて戻す」の選択肢の番号。</summary>
    private const int RESTORE_ALL = 1;

    /// <summary>「1 件ずつ選ぶ」の選択肢の番号。</summary>
    private const int CHOOSE_EACH = 2;

    /// <summary>1 件ずつ選ぶときの「戻す」の番号。</summary>
    private const int EACH_RESTORE = 0;

    /// <summary>1 件ずつ選ぶときの「削除する」の番号。</summary>
    private const int EACH_DELETE = 1;

    /// <summary>
    /// 2 回同期して、すべてのリストを「見たことがある ID」にした SUT を作ります。
    /// 時計は、同期のあとに進めておきます。
    /// </summary>
    /// <param name="dialog">ダイアログのフェイク。省略すると共通のもの。</param>
    /// <returns>同期済みの SUT。</returns>
    private async Task<MainViewModel> CreateSyncedSutAsync(
        FakeDialogService? dialog = null)
    {
        var sut = await CreateSutAsync(dialog: dialog);
        await sut.SyncAllCommand.ExecuteAsync(null);
        await sut.SyncAllCommand.ExecuteAsync(null);
        _time.Advance(TimeSpan.FromMinutes(1));
        return sut;
    }

    /// <summary>
    /// 同期フォルダーから、ルーレットのファイルを消します
    /// （ほかの端末で消されたあと、削除の記録も 90 日で消えたときと同じ）。
    /// </summary>
    /// <param name="id">ルーレットの ID。</param>
    private void RemoveRemoteFile(Guid id) => File.Delete(Path.Combine(
        _folderPath,
        SyncFormat.ROULETTES_DIRECTORY_NAME,
        SyncFormat.FileName(id)));

    /// <summary>
    /// 同期フォルダーに、ルーレットのファイルがあるかを調べます。
    /// </summary>
    /// <param name="id">ルーレットの ID。</param>
    /// <returns>あれば <c>true</c>。</returns>
    private async Task<bool> RemoteHasAsync(Guid id) =>
        (await ReadRemoteAsync()).Records.ContainsKey(id);

    // ---------------------------------------------------------------
    // 消された可能性があるリスト（3.5）
    // ---------------------------------------------------------------

    /// <summary>
    /// 見たことがあるのに同期フォルダーから無くなったリストを、名前を添えて聞き、
    /// 「すべて削除する」を確かめて選んだら、削除の記録を残さずにこの PC から消すことを確かめます。
    /// </summary>
    [Fact]
    public async Task SyncAllCommand_消された可能性があるリストですべて削除する場合_記録を残さず消す()
    {
        // Arrange
        var sut = await CreateSyncedSutAsync();
        var target = sut.GroupList[1];
        RemoveRemoteFile(target.Uuid);
        _dialog.ChooseResults.Enqueue(DELETE_ALL);

        // Act
        await sut.SyncAllCommand.ExecuteAsync(null);

        // Assert
        Assert.Equal(1, _dialog.ChooseCallCount);
        Assert.Equal(
            ["すべて削除する", "すべて戻す", "1 件ずつ選ぶ"],
            _dialog.LastChoices);
        Assert.Contains("1 件あります", _dialog.LastChooseMessage);
        Assert.Contains("・Roulette2", _dialog.LastChooseMessage);
        Assert.DoesNotContain("変更あり", _dialog.LastChooseMessage);
        Assert.Contains("リスト（1 件）と履歴", _dialog.LastConfirmMessage);
        Assert.DoesNotContain(target, sut.GroupList);
        Assert.Empty(_groups.DeletedGroups);
        Assert.False(await RemoteHasAsync(target.Uuid));
        Assert.Empty(_state.State.Bookkeeping.PendingIds);
        Assert.Equal("同期済み", sut.SyncStatusText);
    }

    /// <summary>
    /// 「すべて削除する」の確認でやめたら、選び直せることを確かめます。
    /// </summary>
    [Fact]
    public async Task SyncAllCommand_すべて削除するの確認をやめた場合_選び直す()
    {
        // Arrange
        var dialog = new FakeDialogService(confirmResult: false);
        var sut = await CreateSyncedSutAsync(dialog);
        var target = sut.GroupList[1];
        RemoveRemoteFile(target.Uuid);
        dialog.ChooseResults.Enqueue(DELETE_ALL);
        dialog.ChooseResults.Enqueue(null);

        // Act
        await sut.SyncAllCommand.ExecuteAsync(null);

        // Assert
        Assert.Equal(2, dialog.ChooseCallCount);
        Assert.Contains(target, sut.GroupList);
        Assert.Contains(target.Uuid, _state.State.Bookkeeping.PendingIds);
    }

    /// <summary>
    /// 「すべて戻す」を選んだら、今の日時とこの PC で同期フォルダーに書き戻すことを確かめます。
    /// </summary>
    [Fact]
    public async Task SyncAllCommand_消された可能性があるリストですべて戻す場合_書き戻す()
    {
        // Arrange
        var sut = await CreateSyncedSutAsync();
        var target = sut.GroupList[1];
        RemoveRemoteFile(target.Uuid);
        _dialog.ChooseResults.Enqueue(RESTORE_ALL);

        // Act
        await sut.SyncAllCommand.ExecuteAsync(null);

        // Assert
        var record = (await ReadRemoteAsync()).Records[target.Uuid];
        Assert.False(record.IsDeleted);
        Assert.Equal(LATER, record.UpdatedAt);
        Assert.Equal(DEVICE_ID, record.UpdatedBy);
        Assert.Equal(LATER, target.UpdatedAt);
        Assert.Contains(target, sut.GroupList);
        Assert.Empty(_state.State.Bookkeeping.PendingIds);
    }

    /// <summary>
    /// 「あとで」を選んだら保留にし、決まった間隔の同期では聞かず、
    /// 前面に戻ったときにまた聞くことを確かめます。
    /// </summary>
    [Fact]
    public async Task SyncAllCommand_消された可能性があるリストであとでを選んだ場合_保留にする()
    {
        // Arrange
        var sut = await CreateSyncedSutAsync();
        var target = sut.GroupList[1];
        RemoveRemoteFile(target.Uuid);
        _dialog.ChooseResults.Enqueue(null);

        // Act
        await sut.SyncAllCommand.ExecuteAsync(null);
        await sut.SyncInBackgroundAsync();

        // Assert
        Assert.Equal(1, _dialog.ChooseCallCount);
        Assert.Contains(target, sut.GroupList);
        Assert.False(await RemoteHasAsync(target.Uuid));
        Assert.Contains(target.Uuid, _state.State.Bookkeeping.PendingIds);
        Assert.Equal("同期済み", sut.SyncStatusText);

        // Act（前面に戻ったときは、また聞く）
        await sut.SyncOnActivatedAsync();

        // Assert
        Assert.Equal(2, _dialog.ChooseCallCount);
    }

    /// <summary>
    /// 1 件ずつ選んだら、リストごとに「戻す」「削除する」を反映することを確かめます。
    /// </summary>
    [Fact]
    public async Task SyncAllCommand_消された可能性があるリストを1件ずつ選ぶ場合_それぞれ反映する()
    {
        // Arrange
        var sut = await CreateSyncedSutAsync();
        var restored = sut.GroupList[1];
        var deleted = sut.GroupList[2];
        RemoveRemoteFile(restored.Uuid);
        RemoveRemoteFile(deleted.Uuid);
        _dialog.ChooseResults.Enqueue(CHOOSE_EACH);
        _dialog.ChooseResults.Enqueue(EACH_RESTORE);
        _dialog.ChooseResults.Enqueue(EACH_DELETE);

        // Act
        await sut.SyncAllCommand.ExecuteAsync(null);

        // Assert
        Assert.Equal(3, _dialog.ChooseCallCount);
        Assert.Equal(["戻す", "削除する"], _dialog.LastChoices);
        Assert.Contains("Roulette3", _dialog.LastChooseMessage);
        Assert.Contains(restored, sut.GroupList);
        Assert.DoesNotContain(deleted, sut.GroupList);
        var records = (await ReadRemoteAsync()).Records;
        Assert.True(records.ContainsKey(restored.Uuid));
        Assert.False(records.ContainsKey(deleted.Uuid));
        Assert.Empty(_state.State.Bookkeeping.PendingIds);
    }

    /// <summary>
    /// 1 件ずつ選ぶ途中で「残りはあとで」を押したら、そこから先は保留にすることを確かめます。
    /// </summary>
    [Fact]
    public async Task SyncAllCommand_1件ずつ選ぶ途中で残りはあとでを押した場合_残りを保留にする()
    {
        // Arrange
        var sut = await CreateSyncedSutAsync();
        var restored = sut.GroupList[1];
        var postponed = sut.GroupList[2];
        RemoveRemoteFile(restored.Uuid);
        RemoveRemoteFile(postponed.Uuid);
        _dialog.ChooseResults.Enqueue(CHOOSE_EACH);
        _dialog.ChooseResults.Enqueue(EACH_RESTORE);
        _dialog.ChooseResults.Enqueue(null);

        // Act
        await sut.SyncAllCommand.ExecuteAsync(null);

        // Assert
        Assert.Contains(postponed, sut.GroupList);
        Assert.Equal(
            [postponed.Uuid],
            _state.State.Bookkeeping.PendingIds);
        Assert.True(await RemoteHasAsync(restored.Uuid));
    }

    /// <summary>
    /// 前の同期のあとにこの PC で変えたリストには「この PC で変更あり」と出すことを確かめます。
    /// </summary>
    [Fact]
    public async Task SyncAllCommand_前の同期のあとに変えたリストの場合_変更ありと出す()
    {
        // Arrange
        var sut = await CreateSyncedSutAsync();
        var target = sut.SelectedGroup!;
        sut.IsExcludeOnWinEnabled = true;
        RemoveRemoteFile(target.Uuid);
        _dialog.ChooseResults.Enqueue(null);

        // Act
        await sut.SyncAllCommand.ExecuteAsync(null);

        // Assert
        Assert.Contains(
            $"・{target.DisplayName}（この PC で変更あり）",
            _dialog.LastChooseMessage);
    }

    // ---------------------------------------------------------------
    // 古い版の同期フォルダーのお知らせ（6 章）
    // ---------------------------------------------------------------

    /// <summary>
    /// 古い版の同期フォルダー（groups）があれば、起動したときに一度だけ知らせることを確かめます。
    /// </summary>
    [Fact]
    public async Task SyncOnLaunchAsync_古い同期フォルダーがある場合_一度だけ知らせる()
    {
        // Arrange
        Directory.CreateDirectory(Path.Combine(
            Path.GetDirectoryName(_folderPath)!,
            OneDriveSyncLocation.LEGACY_GROUPS_FOLDER_NAME));
        var sut = await CreateSutAsync();

        // Act
        await sut.SyncOnLaunchAsync();
        await sut.SyncOnLaunchAsync();

        // Assert
        var message = Assert.Single(_dialog.ShownMessages);
        Assert.Contains("すべての PC", message);
        Assert.True(_settings.LegacySyncNoticeShown);
        Assert.Equal("同期済み", sut.SyncStatusText);
    }

    /// <summary>
    /// 古い版の同期フォルダーが無ければ、知らせないことを確かめます。
    /// </summary>
    [Fact]
    public async Task SyncOnLaunchAsync_古い同期フォルダーが無い場合_知らせない()
    {
        // Arrange
        var sut = await CreateSutAsync();

        // Act
        await sut.SyncOnLaunchAsync();

        // Assert
        Assert.Empty(_dialog.ShownMessages);
        Assert.False(_settings.LegacySyncNoticeShown);
    }
}
