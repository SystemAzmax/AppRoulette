using AppRoulette.Services;
using Microsoft.Data.Sqlite;

namespace AppRoulette.Tests.Services;

/// <summary>
/// <see cref="SqliteAppSettingsRepository"/> の効果音の設定のテスト。
/// 一時ファイルの SQLite データベースを使い、アプリのデータベースには触れません。
/// </summary>
public class SqliteAppSettingsRepositoryTests : IDisposable
{
    private readonly string _databasePath = Path.Combine(
        Path.GetTempPath(),
        $"AppRouletteTest-{Guid.NewGuid():N}.db");

    private readonly SqliteAppSettingsRepository _sut;

    /// <summary>
    /// 一時ファイルのデータベースを作り、テーブルを用意します。
    /// </summary>
    public SqliteAppSettingsRepositoryTests()
    {
        var connectionString = new SqliteConnectionStringBuilder
        {
            DataSource = _databasePath,
            Mode = SqliteOpenMode.ReadWriteCreate,
            // テスト後にファイルを削除できるよう、接続をプールしない
            Pooling = false,
        }.ToString();
        DatabaseInitializer.InitializeDatabase(connectionString);
        _sut = new SqliteAppSettingsRepository(connectionString);
    }

    /// <summary>
    /// 一時ファイルのデータベースを削除します。
    /// </summary>
    public void Dispose()
    {
        if (File.Exists(_databasePath))
        {
            File.Delete(_databasePath);
        }
    }

    /// <summary>
    /// 保存していないときは、効果音を鳴らす設定になることを確かめます。
    /// </summary>
    [Fact]
    public async Task GetSoundEffectsEnabledAsync_保存していないときは鳴らす()
    {
        Assert.True(await _sut.GetSoundEffectsEnabledAsync());
    }

    /// <summary>
    /// 保存した設定を、そのまま読めることを確かめます。
    /// </summary>
    [Fact]
    public async Task SaveSoundEffectsEnabledAsync_保存した設定を読める()
    {
        // Act & Assert
        await _sut.SaveSoundEffectsEnabledAsync(false);
        Assert.False(await _sut.GetSoundEffectsEnabledAsync());

        await _sut.SaveSoundEffectsEnabledAsync(true);
        Assert.True(await _sut.GetSoundEffectsEnabledAsync());
    }

    /// <summary>
    /// 古い版の同期フォルダーのお知らせは、保存するまで「出していない」で、
    /// 保存したら「出した」になることを確かめます。
    /// </summary>
    [Fact]
    public async Task SaveLegacySyncNoticeShownAsync_保存したら出したことになる()
    {
        // Act & Assert
        Assert.False(await _sut.GetLegacySyncNoticeShownAsync());

        await _sut.SaveLegacySyncNoticeShownAsync();
        Assert.True(await _sut.GetLegacySyncNoticeShownAsync());
    }
}
