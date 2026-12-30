using AppRoulette.Models;
using AppRoulette.Services;
using AppRoulette.Sync;
using Microsoft.Data.Sqlite;

namespace AppRoulette.Tests.Services;

/// <summary>
/// 同期のための列（UUID、更新日時、削除の記録）について、
/// <see cref="DatabaseInitializer"/> の移行と SQLite のリポジトリを確かめるテスト。
/// 一時ファイルの SQLite データベースを使い、アプリのデータベースには触れません。
/// </summary>
public class SqliteSyncFoundationTests : IDisposable
{
    /// <summary>テストで使う日時。</summary>
    private static readonly DateTimeOffset TIME =
        new(2026, 12, 16, 9, 30, 0, 123, TimeSpan.Zero);

    /// <summary>テストで使う端末の ID。</summary>
    private static readonly Guid DEVICE_ID =
        Guid.Parse("0f0e0d0c-0b0a-4908-8706-050403020100");

    private readonly string _databasePath =
        Path.Combine(Path.GetTempPath(), $"AppRouletteTest-{Guid.NewGuid():N}.db");

    private readonly string _connectionString;

    /// <summary>
    /// 一時ファイルのデータベースの接続文字列を用意します（テーブルはまだ作りません）。
    /// </summary>
    public SqliteSyncFoundationTests()
    {
        _connectionString = new SqliteConnectionStringBuilder
        {
            DataSource = _databasePath,
            Mode = SqliteOpenMode.ReadWriteCreate,
            // テスト後にファイルを削除できるよう、接続をプールしない
            Pooling = false,
        }.ToString();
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
    /// 一時データベースに SQL を実行します。
    /// </summary>
    /// <param name="sql">実行する SQL。</param>
    private void Execute(string sql)
    {
        using var connection = new SqliteConnection(_connectionString);
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = sql;
        command.ExecuteNonQuery();
    }

    /// <summary>
    /// 一時データベースの、1 列目の値を文字列の一覧で読みます。
    /// </summary>
    /// <param name="sql">実行する SQL。</param>
    /// <returns>値の一覧（NULL は <c>null</c>）。</returns>
    private List<string?> Select(string sql)
    {
        using var connection = new SqliteConnection(_connectionString);
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = sql;
        using var reader = command.ExecuteReader();
        var values = new List<string?>();
        while (reader.Read())
        {
            values.Add(reader.IsDBNull(0) ? null : Convert.ToString(reader.GetValue(0)));
        }

        return values;
    }

    /// <summary>
    /// 今の版より前（同期の列が無い版）のデータベースを作ります。
    /// 表示中のリスト 3 つ（並び順 2、1、3）と、前に削除したリスト 1 つを持ちます。
    /// </summary>
    private void CreateVersion1Database()
    {
        Execute(@"
            CREATE TABLE Groups (
                Id INTEGER PRIMARY KEY,
                DisplayName TEXT NOT NULL,
                SortOrder INTEGER NOT NULL DEFAULT 0,
                IsDeleted INTEGER NOT NULL DEFAULT 0,
                ExcludeOnWin INTEGER NOT NULL DEFAULT 0
            );
            CREATE TABLE Items (
                Id INTEGER PRIMARY KEY AUTOINCREMENT,
                Label TEXT NOT NULL,
                Weight INTEGER NOT NULL,
                [GroupId] INTEGER NOT NULL,
                IsEnabled INTEGER NOT NULL DEFAULT 1
            );
            CREATE TABLE AppSettings (
                Key TEXT PRIMARY KEY,
                Value TEXT NOT NULL
            );
            INSERT INTO Groups (Id, DisplayName, SortOrder, IsDeleted, ExcludeOnWin)
            VALUES (1, 'B', 2, 0, 0), (2, 'A', 1, 0, 1), (3, 'C', 3, 0, 0),
                   (4, '削除済み', 4, 1, 0);
            INSERT INTO Items (Label, Weight, [GroupId], IsEnabled)
            VALUES ('A1', 2, 2, 1), ('A2', 1, 2, 0), ('B1', 1, 1, 1);");
    }

    // ---------------------------------------------------------------
    // DatabaseInitializer
    // ---------------------------------------------------------------

    /// <summary>
    /// 移行の途中で止まったら、列の追加も含めて元のままにし、
    /// 次の初期化で移行をやり直すことを確かめます。
    /// 最後の索引の作成を、同じ名前の表を置いて失敗させます。
    /// </summary>
    [Fact]
    public async Task InitializeDatabase_移行の途中で失敗した場合_次の初期化でやり直す()
    {
        // Arrange
        CreateVersion1Database();
        Execute("CREATE TABLE IX_Groups_Uuid (Id INTEGER);");

        // Act
        Assert.Throws<SqliteException>(
            () => DatabaseInitializer.InitializeDatabase(_connectionString));
        var columnsAfterFailure =
            Select("SELECT name FROM pragma_table_info('Groups');");
        Execute("DROP TABLE IX_Groups_Uuid;");
        DatabaseInitializer.InitializeDatabase(_connectionString);

        // Assert
        Assert.DoesNotContain("Uuid", columnsAfterFailure);
        var groups = await new SqliteGroupRepository(_connectionString)
            .GetGroupsAsync();
        Assert.Equal(
            new long[] { 0, 1, 2 },
            groups.Select(group => group.SortOrder));
        Assert.Equal(
            "1",
            Assert.Single(Select(
                "SELECT Value FROM AppSettings WHERE Key = "
                + $"'{DatabaseInitializer.INITIAL_SETUP_DONE_KEY}';")));
    }

    /// <summary>
    /// 古い版から上げたとき、リストと項目に小文字の UUID が付き、
    /// 表示中のリストの並び順が 0 から振り直され、初回のテンプレートを入れないことを確かめます。
    /// </summary>
    [Fact]
    public async Task InitializeDatabase_古い版から上げた場合_UUIDと並び順と初回の準備を移行する()
    {
        // Arrange
        CreateVersion1Database();

        // Act
        DatabaseInitializer.InitializeDatabase(_connectionString);

        // Assert
        var groups = await new SqliteGroupRepository(_connectionString).GetGroupsAsync();
        Assert.Equal(new[] { "A", "B", "C" }, groups.Select(group => group.DisplayName));
        Assert.Equal(new long[] { 0, 1, 2 }, groups.Select(group => group.SortOrder));
        Assert.True(groups[0].ExcludeOnWin);
        Assert.All(groups, group => Assert.Null(group.UpdatedBy));
        Assert.Equal(4, Select("SELECT DISTINCT Uuid FROM Groups").Count);

        var uuids = Select("SELECT Uuid FROM Groups UNION ALL SELECT Uuid FROM Items");
        Assert.All(uuids, uuid =>
        {
            Assert.NotNull(uuid);
            Assert.Equal(uuid!.ToLowerInvariant(), uuid);
            Assert.True(SyncFormat.TryParseGuid(uuid, out _));
        });

        var items = await new SqliteItemRepository(_connectionString)
            .GetItemsByGroupAsync(groups[0].Id);
        Assert.Equal(new[] { "A1", "A2" }, items.Select(item => item.Label));
        Assert.NotEqual(items[0].Uuid, items[1].Uuid);

        Assert.True(await new SqliteAppSettingsRepository(_connectionString)
            .GetInitialSetupDoneAsync());

        // 前に削除したリストは、削除の記録にしない（同期に出さない）
        Assert.Empty(await new SqliteGroupRepository(_connectionString)
            .GetDeletedGroupsAsync());
    }

    /// <summary>
    /// もう一度初期化しても、UUID と並び順が変わらないことを確かめます。
    /// </summary>
    [Fact]
    public void InitializeDatabase_二度目の場合_UUIDと並び順を変えない()
    {
        // Arrange
        CreateVersion1Database();
        DatabaseInitializer.InitializeDatabase(_connectionString);
        Execute("UPDATE Groups SET SortOrder = 7 WHERE Id = 3");
        var before = Select("SELECT Uuid || ':' || SortOrder FROM Groups ORDER BY Id");
        var itemsBefore = Select("SELECT Uuid FROM Items ORDER BY Id");

        // Act
        DatabaseInitializer.InitializeDatabase(_connectionString);

        // Assert
        Assert.Equal(before, Select("SELECT Uuid || ':' || SortOrder FROM Groups ORDER BY Id"));
        Assert.Equal(itemsBefore, Select("SELECT Uuid FROM Items ORDER BY Id"));
    }

    /// <summary>
    /// 新しく作ったデータベースでは、初回の準備が済んでいない（テンプレートを入れる）ことを確かめます。
    /// </summary>
    [Fact]
    public async Task InitializeDatabase_新しいデータベースの場合_初回の準備は済んでいない()
    {
        // Act
        DatabaseInitializer.InitializeDatabase(_connectionString);

        // Assert
        var settings = new SqliteAppSettingsRepository(_connectionString);
        Assert.False(await settings.GetInitialSetupDoneAsync());
        await settings.SaveInitialSetupDoneAsync();
        Assert.True(await settings.GetInitialSetupDoneAsync());
    }

    // ---------------------------------------------------------------
    // SqliteGroupRepository / SqliteItemRepository
    // ---------------------------------------------------------------

    /// <summary>
    /// 追加・保存したリストの値と項目の UUID を、そのまま読めることを確かめます。
    /// </summary>
    [Fact]
    public async Task SaveGroupWithItemsAsync_追加して保存した場合_同期の値をそのまま読める()
    {
        // Arrange
        DatabaseInitializer.InitializeDatabase(_connectionString);
        var groupRepository = new SqliteGroupRepository(_connectionString);
        var itemRepository = new SqliteItemRepository(_connectionString);
        var group = new RouletteGroup
        {
            DisplayName = "今日のランチ",
            SortOrder = 5,
            CreatedAt = TIME,
            UpdatedAt = TIME,
            UpdatedBy = DEVICE_ID,
        };
        var item = new RouletteItem("カレー") { Weight = 3 };

        // Act
        await groupRepository.SaveGroupWithItemsAsync(
            group,
            new[] { item });
        group.DisplayName = "夕食";
        group.ExcludeOnWin = true;
        group.UpdatedAt = TIME.AddMinutes(1);
        await groupRepository.SaveGroupWithItemsAsync(
            group,
            new[] { item });

        // Assert
        var stored = Assert.Single(await groupRepository.GetGroupsAsync());
        Assert.Equal(group.Id, stored.Id);
        Assert.Equal(group.Uuid, stored.Uuid);
        Assert.Equal("夕食", stored.DisplayName);
        Assert.True(stored.ExcludeOnWin);
        Assert.Equal(5, stored.SortOrder);
        Assert.Equal(TIME, stored.CreatedAt);
        Assert.Equal(TIME.AddMinutes(1), stored.UpdatedAt);
        Assert.Equal(DEVICE_ID, stored.UpdatedBy);

        var storedItem = Assert.Single(await itemRepository.GetItemsByGroupAsync(group.Id));
        Assert.Equal(item.Uuid, storedItem.Uuid);
        Assert.Equal(3, storedItem.Weight);
    }

    /// <summary>
    /// アイテムを保存できないときは、リストの名前と更新日時、
    /// 前のアイテムも変えないことを確かめます。
    /// </summary>
    [Fact]
    public async Task SaveGroupWithItemsAsync_アイテムの保存に失敗した場合_リストも元のままにする()
    {
        // Arrange
        DatabaseInitializer.InitializeDatabase(_connectionString);
        var groupRepository = new SqliteGroupRepository(_connectionString);
        var itemRepository = new SqliteItemRepository(_connectionString);
        var group = new RouletteGroup
        {
            DisplayName = "今日のランチ",
            CreatedAt = TIME,
            UpdatedAt = TIME,
        };
        await groupRepository.SaveGroupWithItemsAsync(
            group,
            new[] { new RouletteItem("カレー") });
        Execute(@"
            CREATE TRIGGER RejectItem BEFORE INSERT ON Items
            WHEN NEW.Label = '保存できない'
            BEGIN SELECT RAISE(ABORT, 'テスト用の保存失敗'); END;");

        // Act
        group.UpdatedAt = TIME.AddMinutes(1);
        await Assert.ThrowsAsync<SqliteException>(
            () => groupRepository.SaveGroupWithItemsAsync(
                group,
                new[]
                {
                    new RouletteItem("うどん"),
                    new RouletteItem("保存できない"),
                }));

        // Assert
        var stored = Assert.Single(await groupRepository.GetGroupsAsync());
        Assert.Equal(TIME, stored.UpdatedAt);
        Assert.Equal(
            "カレー",
            Assert.Single(await itemRepository.GetItemsByGroupAsync(group.Id))
                .Label);
    }

    /// <summary>
    /// リストを削除すると、削除の記録になり、その項目が消えることを確かめます。
    /// </summary>
    [Fact]
    public async Task DeleteGroupAsync_削除した場合_削除の記録にして項目を消す()
    {
        // Arrange
        DatabaseInitializer.InitializeDatabase(_connectionString);
        var groupRepository = new SqliteGroupRepository(_connectionString);
        var itemRepository = new SqliteItemRepository(_connectionString);
        var group = new RouletteGroup
        {
            DisplayName = "消すリスト",
            CreatedAt = TIME,
            UpdatedAt = TIME,
        };
        await groupRepository.SaveGroupWithItemsAsync(
            group,
            new[] { new RouletteItem("A") });

        // Act
        await groupRepository.DeleteGroupAsync(group.Id, TIME.AddHours(1), DEVICE_ID);

        // Assert
        Assert.Empty(await groupRepository.GetGroupsAsync());
        Assert.Empty(await itemRepository.GetItemsByGroupAsync(group.Id));
        var deleted = Assert.Single(await groupRepository.GetDeletedGroupsAsync());
        Assert.Equal(group.Uuid, deleted.Id);
        Assert.Equal(TIME.AddHours(1), deleted.DeletedAt);
        Assert.Equal(DEVICE_ID, deleted.UpdatedBy);
    }

    /// <summary>
    /// 並び順の保存で、渡したリストの並び順と更新日時だけが変わることを確かめます。
    /// </summary>
    [Fact]
    public async Task SaveGroupOrderAsync_渡したリストだけ並び順と更新日時を保存する()
    {
        // Arrange
        DatabaseInitializer.InitializeDatabase(_connectionString);
        var repository = new SqliteGroupRepository(_connectionString);
        var first = new RouletteGroup
        {
            DisplayName = "1",
            SortOrder = 0,
            CreatedAt = TIME,
            UpdatedAt = TIME,
        };
        var second = new RouletteGroup
        {
            DisplayName = "2",
            SortOrder = 1,
            CreatedAt = TIME,
            UpdatedAt = TIME,
        };
        await repository.SaveGroupWithItemsAsync(first, []);
        await repository.SaveGroupWithItemsAsync(second, []);

        // Act
        first.SortOrder = 2;
        first.UpdatedAt = TIME.AddMinutes(5);
        first.UpdatedBy = DEVICE_ID;
        await repository.SaveGroupOrderAsync(new[] { first });

        // Assert
        var groups = await repository.GetGroupsAsync();
        Assert.Equal(new[] { "2", "1" }, groups.Select(group => group.DisplayName));
        Assert.Equal(TIME, groups[0].UpdatedAt);
        Assert.Null(groups[0].UpdatedBy);
        Assert.Equal(TIME.AddMinutes(5), groups[1].UpdatedAt);
        Assert.Equal(DEVICE_ID, groups[1].UpdatedBy);
    }
}
