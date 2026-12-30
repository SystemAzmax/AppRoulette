using AppRoulette.Services;
using AppRoulette.Sync;
using AppRoulette.Tests.Fakes;
using AppRoulette.ViewModels;

namespace AppRoulette.Tests.ViewModels;

/// <summary>
/// 実際の SQLite のデータベースを使った同期について、
/// <see cref="MainViewModel"/> を確かめるテスト。
/// SQLite は、消したリストの番号を、次に足すリストで使い回します。
/// </summary>
public sealed partial class MainViewModelSyncTests
{
    /// <summary>「同期先のデータを使う」の番号。</summary>
    private const int USE_REMOTE = 1;

    /// <summary>
    /// 一時フォルダーの SQLite のデータベースを使う SUT を作り、初期化します。
    /// </summary>
    /// <returns>初期化した SUT。</returns>
    private async Task<MainViewModel> CreateSqliteSutAsync()
    {
        var root = Path.GetDirectoryName(_folderPath)!;
        Directory.CreateDirectory(root);
        var path = Path.Combine(root, "roulette.db");

        // テストのあとにファイルを消せるよう、接続をプールしない
        var connection = $"Data Source={path};Pooling=False";
        DatabaseInitializer.InitializeDatabase(connection);
        var sut = new MainViewModel(
            new FakeRandomService(0),
            new SqliteItemRepository(connection),
            new SqliteGroupRepository(connection),
            _settings,
            new SyncFolder(_folderPath, _fileSystem),
            _dialog,
            new SqliteBackupRepository(connection),
            _state,
            _time,
            historyRepository: _history);
        await sut.InitializeCommand.ExecuteAsync(null);
        return sut;
    }

    /// <summary>
    /// 「同期先のデータを使う」で入れ替えたリストを変えていなければ、
    /// 次の同期でも、閉じる前の保存でも更新日時を進めず、
    /// その間に、ほかの端末で変えた内容を取り込むことを確かめます。
    /// </summary>
    /// <param name="savesBeforeClosing">
    /// 次の同期の前に、閉じる前の保存を行うかどうか。
    /// </param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task SyncInBackgroundAsync_同期先のデータに入れ替えたあとの場合_ほかの端末の編集を取り込む(
        bool savesBeforeClosing)
    {
        // Arrange
        var edited = await PutRemoteRouletteAsync("じゃんけん");
        var other = await PutRemoteRouletteAsync("サイコロ");
        _time.Advance(TimeSpan.FromMinutes(2));
        var sut = await CreateSqliteSutAsync();
        var oldIds = sut.GroupList.Select(g => g.Id).ToList();
        _dialog.ChooseResults.Enqueue(USE_REMOTE);
        await sut.SyncAllCommand.ExecuteAsync(null);
        var newIds = sut.GroupList.Select(g => g.Id).ToList();

        var editedAt = _time.GetUtcNow().AddSeconds(30);
        await OtherDevice().WriteRouletteAsync(edited with
        {
            Items = new[] { edited.Items[0] with { Label = "チョキ" } },
            UpdatedAt = editedAt,
        });
        _time.Advance(TimeSpan.FromMinutes(1));

        // Act
        if (savesBeforeClosing)
        {
            await sut.SavePendingChangesAsync();
        }

        await sut.SyncInBackgroundAsync();

        // Assert
        Assert.NotEmpty(oldIds.Intersect(newIds)); // 番号を使い回している
        var records = (await ReadRemoteAsync()).Records;
        var synced = Assert.IsType<SyncRoulette>(records[edited.Id]);
        Assert.Equal("チョキ", Assert.Single(synced.Items).Label);
        Assert.Equal(editedAt, synced.UpdatedAt);
        Assert.Equal(
            "チョキ",
            Assert.Single(
                sut.GroupList.Single(g => g.Uuid == edited.Id).Items).Name);
        Assert.Equal(
            other.UpdatedAt,
            Assert.IsType<SyncRoulette>(records[other.Id]).UpdatedAt);
    }
}
