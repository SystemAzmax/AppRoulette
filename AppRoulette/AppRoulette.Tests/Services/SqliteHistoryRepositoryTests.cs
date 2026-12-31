using AppRoulette.Services;
using AppRoulette.Sync;
using Microsoft.Data.Sqlite;

namespace AppRoulette.Tests.Services;

/// <summary>
/// <see cref="SqliteHistoryRepository"/> のテスト。
/// 一時ファイルの SQLite データベースを使い、アプリのデータベースには触れません。
/// </summary>
public class SqliteHistoryRepositoryTests : IDisposable
{
    /// <summary>テストで使う日時。</summary>
    private static readonly DateTimeOffset TIME =
        new(2026, 12, 16, 9, 30, 0, 123, TimeSpan.Zero);

    /// <summary>テストで使うリストの ID。</summary>
    private static readonly Guid ROULETTE_ID =
        Guid.Parse("5f0c3b8e-2a41-4c7e-9a43-0e1f7f6d2b10");

    private readonly string _databasePath = Path.Combine(
        Path.GetTempPath(),
        $"AppRouletteTest-{Guid.NewGuid():N}.db");

    private readonly string _connectionString;

    private readonly SqliteHistoryRepository _sut;

    /// <summary>
    /// 一時ファイルのデータベースを作り、テーブルを用意します。
    /// </summary>
    public SqliteHistoryRepositoryTests()
    {
        _connectionString = new SqliteConnectionStringBuilder
        {
            DataSource = _databasePath,
            Mode = SqliteOpenMode.ReadWriteCreate,
            // テスト後にファイルを削除できるよう、接続をプールしない
            Pooling = false,
        }.ToString();
        DatabaseInitializer.InitializeDatabase(_connectionString);
        _sut = new SqliteHistoryRepository(_connectionString);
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
    /// 回した結果を 1 件作ります。
    /// </summary>
    /// <param name="minutes">基準の日時から進める分。</param>
    /// <param name="label">当たった項目名。</param>
    /// <returns>回した結果。</returns>
    private static SyncSpinResult Result(
        int minutes,
        string label = "カレー") =>
        new(
            Guid.NewGuid(),
            ROULETTE_ID,
            Guid.NewGuid(),
            label,
            TIME.AddMinutes(minutes));

    /// <summary>
    /// 追加した結果を、すべての値を保ったまま古い順に読めることを確かめます。
    /// </summary>
    [Fact]
    public async Task GetResultsAsync_追加した場合_古い順にすべての値を読める()
    {
        // Arrange
        var newer = Result(5, "ラーメン");
        var older = Result(0);

        // Act
        await _sut.AddResultAsync(newer);
        await _sut.AddResultAsync(older);
        var results = await _sut.GetResultsAsync();

        // Assert
        Assert.Equal(new[] { older, newer }, results);
    }

    /// <summary>
    /// 指定した ID の結果だけを消すことを確かめます。
    /// </summary>
    [Fact]
    public async Task DeleteResultsAsync_指定した結果だけを消す()
    {
        // Arrange
        var first = Result(0);
        var second = Result(1);
        var third = Result(2);
        foreach (var result in new[] { first, second, third })
        {
            await _sut.AddResultAsync(result);
        }

        // Act
        await _sut.DeleteResultsAsync(new[] { first.Id, third.Id });

        // Assert
        Assert.Equal(new[] { second }, await _sut.GetResultsAsync());
    }

    /// <summary>
    /// 一度も消していなければ、履歴を消した日時は無いことを確かめます。
    /// </summary>
    [Fact]
    public async Task GetClearedAtAsync_消していない場合_nullを返す()
    {
        // Act
        var clearedAt = await _sut.GetClearedAtAsync();

        // Assert
        Assert.Null(clearedAt);
    }

    /// <summary>
    /// 消すと、結果がすべて消え、消した日時を覚えることを確かめます。
    /// </summary>
    [Fact]
    public async Task ClearAsync_結果を消して日時を覚える()
    {
        // Arrange
        await _sut.AddResultAsync(Result(0));
        await _sut.AddResultAsync(Result(1));

        // Act
        await _sut.ClearAsync(TIME);

        // Assert
        Assert.Empty(await _sut.GetResultsAsync());
        Assert.Equal(TIME, await _sut.GetClearedAtAsync());
    }

    /// <summary>
    /// 覚えている日時のほうが新しいときは、そちらを残すことを確かめます。
    /// </summary>
    [Fact]
    public async Task ClearAsync_覚えている日時のほうが新しい場合_そちらを残す()
    {
        // Arrange
        var newer = TIME.AddHours(1);
        await _sut.ClearAsync(newer);

        // Act
        await _sut.ClearAsync(TIME);

        // Assert
        Assert.Equal(newer, await _sut.GetClearedAtAsync());
    }

    /// <summary>
    /// 消した日時を忘れると、結果は残り、前より古い日時も覚えられることを確かめます。
    /// </summary>
    [Fact]
    public async Task ForgetClearedAtAsync_日時だけを忘れる()
    {
        // Arrange
        await _sut.ClearAsync(TIME.AddHours(1));
        var result = Result(0);
        await _sut.AddResultAsync(result);

        // Act
        await _sut.ForgetClearedAtAsync();

        // Assert
        Assert.Null(await _sut.GetClearedAtAsync());
        Assert.Equal(new[] { result }, await _sut.GetResultsAsync());
        await _sut.SaveClearedAtAsync(TIME);
        Assert.Equal(TIME, await _sut.GetClearedAtAsync());
    }

    /// <summary>
    /// 履歴のテーブルが無い、今の版より前のデータベースにも、
    /// 初期化でテーブルを足すことを確かめます。
    /// </summary>
    [Fact]
    public async Task InitializeDatabase_履歴のテーブルが無い場合_足す()
    {
        // Arrange
        using (var connection = new SqliteConnection(_connectionString))
        {
            connection.Open();
            using var command = connection.CreateCommand();
            command.CommandText = "DROP TABLE History;";
            command.ExecuteNonQuery();
        }

        // Act
        DatabaseInitializer.InitializeDatabase(_connectionString);
        await _sut.AddResultAsync(Result(0));

        // Assert
        Assert.Single(await _sut.GetResultsAsync());
    }
}
