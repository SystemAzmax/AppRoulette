using AppRoulette.Sync;
using AppRoulette.ViewModels;

namespace AppRoulette.Tests.ViewModels;

/// <summary>
/// 履歴のファイルを一時的に開けないとき（ほかのアプリが使っている、クラウドから取り込めないなど）の同期について、
/// <see cref="MainViewModel"/> を確かめるテスト。
/// 「開けない」を「無い」とみなして、同期フォルダーや画面の履歴を変えないことを見ます。
/// </summary>
public sealed partial class MainViewModelSyncTests
{
    /// <summary>
    /// 指定した名前のファイルだけを、読むときに開けないようにします。
    /// </summary>
    /// <param name="fileName">開けなくするファイルの名前。</param>
    private void FailToRead(string fileName) =>
        _fileSystem.Reading = path =>
        {
            if (Path.GetFileName(path) == fileName)
            {
                throw new IOException("テスト用の失敗");
            }
        };

    /// <summary>
    /// 消した日時を開けない間は、同期フォルダーの新しい日時を、
    /// この端末の古い日時で上書きしないことを確かめます。
    /// </summary>
    [Fact]
    public async Task SyncAllCommand_消した日時を開けない場合_古い日時で上書きしない()
    {
        // Arrange：この端末で消したあとに、ほかの端末でも消した
        var sut = await CreateSutAsync();
        await sut.SyncAllCommand.ExecuteAsync(null);
        await SpinAndClearHistoryAsync(sut);
        await sut.SyncAllCommand.ExecuteAsync(null);
        var folder = OtherDevice();
        await folder.WriteHistoryClearedAsync(LATER);
        FailToRead(SyncFormat.HISTORY_CLEARED_FILE_NAME);

        // Act
        await sut.SyncAllCommand.ExecuteAsync(null);

        // Assert
        Assert.Equal("同期済み", sut.SyncStatusText);
        Assert.Equal(LATER, (await folder.ReadHistoryClearedAsync()).ClearedAt);

        // Act：開けるようになったら取り込む
        _fileSystem.Reading = null;
        await sut.SyncAllCommand.ExecuteAsync(null);

        // Assert
        Assert.Equal(LATER, _history.StoredClearedAt);
    }

    /// <summary>
    /// 消した日時を開けない間にこの端末で履歴を消したら、
    /// 開けるようになったあとの同期で、消した日時を書くことを確かめます。
    /// </summary>
    [Fact]
    public async Task SyncAllCommand_消した日時を開けない間に履歴を消した場合_開けてから書く()
    {
        // Arrange
        var sut = await CreateSutAsync();
        await sut.SyncAllCommand.ExecuteAsync(null);
        var folder = OtherDevice();
        await folder.WriteHistoryClearedAsync(EARLIER);
        await SpinAndClearHistoryAsync(sut);
        FailToRead(SyncFormat.HISTORY_CLEARED_FILE_NAME);

        // Act
        await sut.SyncAllCommand.ExecuteAsync(null);
        var whileUnreadable = (await folder.ReadHistoryClearedAsync()).ClearedAt;
        _fileSystem.Reading = null;
        await sut.SyncAllCommand.ExecuteAsync(null);

        // Assert
        Assert.Equal(EARLIER, whileUnreadable);
        Assert.Equal(NOW, (await folder.ReadHistoryClearedAsync()).ClearedAt);
    }

    /// <summary>
    /// ほかの端末の履歴ファイルを開けない間は、前に読んだ結果を出し続け、
    /// 開けるようになったら、今の中身に置き換えることを確かめます。
    /// </summary>
    [Fact]
    public async Task SyncAllCommand_ほかの端末の履歴を開けない場合_前に読んだ結果を出し続ける()
    {
        // Arrange
        var sut = await CreateSutAsync();
        var folder = OtherDevice();
        await PutRemoteHistoryAsync(folder, sut.SelectedGroup!.Uuid);
        await sut.SyncAllCommand.ExecuteAsync(null);
        FailToRead(SyncFormat.FileName(OTHER_DEVICE_ID));

        // Act
        await sut.SyncAllCommand.ExecuteAsync(null);

        // Assert
        Assert.Equal(
            ["iPhone のカレー"],
            sut.History.Entries.Select(e => e.Label));

        // Act：その端末の結果が無くなってから、開けるようになった
        await folder.WriteHistoryAsync(new SyncHistoryFile(
            OTHER_DEVICE_ID, SyncDeviceKind.Phone, []));
        _fileSystem.Reading = null;
        await sut.SyncAllCommand.ExecuteAsync(null);

        // Assert
        Assert.Empty(sut.History.Entries);
    }
}
