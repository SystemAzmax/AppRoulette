using AppRoulette.Models;
using AppRoulette.Sync;
using Microsoft.Data.Sqlite;

namespace AppRoulette.Services;

/// <summary>
/// SQLite を使ってグループ（リスト）を保存するリポジトリです。
/// 削除したグループは行を残し、削除の記録（<c>DeletedAt</c>）として使います。
/// </summary>
public class SqliteGroupRepository : IGroupRepository
{
    /// <summary>グループを読むときに選ぶ列。</summary>
    private const string GROUP_COLUMNS = @"
        Id, DisplayName, ExcludeOnWin, SortOrder,
        Uuid, CreatedAt, UpdatedAt, UpdatedBy";

    private readonly string _connectionString;

    /// <summary>
    /// アプリのデータベースを使用して初期化します。
    /// </summary>
    public SqliteGroupRepository()
        : this(DatabaseInitializer.GetConnectionString())
    {
    }

    /// <summary>
    /// 接続先のデータベースを指定して初期化します。
    /// </summary>
    /// <param name="connectionString">データベースの接続文字列。</param>
    public SqliteGroupRepository(string connectionString)
    {
        _connectionString = connectionString;
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<RouletteGroup>> GetGroupsAsync()
    {
        var groups = new List<RouletteGroup>();

        await using var connection = new SqliteConnection(_connectionString);
        await connection.OpenAsync();

        await using var command = connection.CreateCommand();
        command.CommandText = $@"
            SELECT {GROUP_COLUMNS}
            FROM Groups
            WHERE IsDeleted = 0
            ORDER BY SortOrder, CreatedAt, Uuid";

        await using var reader = await command.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            groups.Add(new RouletteGroup(reader.GetInt32(0), reader.GetString(1))
            {
                ExcludeOnWin = reader.GetInt32(2) != 0,
                SortOrder = reader.GetInt64(3),
                Uuid = ReadGuid(reader, 4) ?? Guid.NewGuid(),
                CreatedAt = ReadTime(reader, 5),
                UpdatedAt = ReadTime(reader, 6),
                UpdatedBy = ReadGuid(reader, 7),
            });
        }

        return groups;
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<SyncDeletedRoulette>>
        GetDeletedGroupsAsync()
    {
        var deleted = new List<SyncDeletedRoulette>();

        await using var connection = new SqliteConnection(_connectionString);
        await connection.OpenAsync();

        await using var command = connection.CreateCommand();
        command.CommandText = @"
            SELECT Uuid, DeletedAt, UpdatedBy
            FROM Groups
            WHERE IsDeleted = 1 AND DeletedAt IS NOT NULL AND Uuid IS NOT NULL";

        await using var reader = await command.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            if (ReadGuid(reader, 0) is not { } id)
            {
                continue;
            }

            deleted.Add(new SyncDeletedRoulette
            {
                Id = id,
                UpdatedAt = ReadTime(reader, 1),
                UpdatedBy = ReadGuid(reader, 2),
            });
        }

        return deleted;
    }

    /// <inheritdoc />
    public async Task SaveGroupAsync(RouletteGroup group)
    {
        await using var connection = new SqliteConnection(_connectionString);
        await connection.OpenAsync();

        await using var command = connection.CreateCommand();
        command.CommandText = @"
            UPDATE Groups SET
                DisplayName = @displayName,
                ExcludeOnWin = @excludeOnWin,
                SortOrder = @sortOrder,
                UpdatedAt = @updatedAt,
                UpdatedBy = @updatedBy
            WHERE Id = @id";
        command.Parameters.AddWithValue("@id", group.Id);
        command.Parameters.AddWithValue("@displayName", group.DisplayName);
        command.Parameters.AddWithValue(
            "@excludeOnWin",
            group.ExcludeOnWin ? 1 : 0);
        AddOrderParameters(command, group);

        await command.ExecuteNonQueryAsync();
    }

    /// <inheritdoc />
    public async Task SaveGroupWithItemsAsync(
        RouletteGroup group,
        IReadOnlyList<RouletteItem> items)
    {
        await using var connection = new SqliteConnection(_connectionString);
        await connection.OpenAsync();
        await using var transaction = connection.BeginTransaction();

        try
        {
            await SaveGroupWithItemsAsync(
                connection, transaction, group, items);
            await transaction.CommitAsync();
        }
        catch
        {
            await transaction.RollbackAsync();
            throw;
        }
    }

    /// <inheritdoc />
    public async Task DeleteGroupAsync(
        int groupId,
        DateTimeOffset deletedAt,
        Guid deletedBy)
    {
        await using var connection = new SqliteConnection(_connectionString);
        await connection.OpenAsync();
        await using var transaction = connection.BeginTransaction();

        try
        {
            await using (var command = connection.CreateCommand())
            {
                command.Transaction = transaction;
                command.CommandText = @"
                    UPDATE Groups SET
                        IsDeleted = 1,
                        DeletedAt = @deletedAt,
                        UpdatedAt = @deletedAt,
                        UpdatedBy = @deletedBy
                    WHERE Id = @id";
                command.Parameters.AddWithValue("@id", groupId);
                command.Parameters.AddWithValue(
                    "@deletedAt",
                    SyncTimestamp.Format(deletedAt));
                command.Parameters.AddWithValue(
                    "@deletedBy",
                    SyncFormat.IdText(deletedBy));
                await command.ExecuteNonQueryAsync();
            }

            await using (var command = connection.CreateCommand())
            {
                command.Transaction = transaction;
                command.CommandText = "DELETE FROM Items WHERE [GroupId] = @id";
                command.Parameters.AddWithValue("@id", groupId);
                await command.ExecuteNonQueryAsync();
            }

            await transaction.CommitAsync();
        }
        catch
        {
            await transaction.RollbackAsync();
            throw;
        }
    }

    /// <inheritdoc />
    public async Task SaveGroupOrderAsync(IReadOnlyList<RouletteGroup> groups)
    {
        await using var connection = new SqliteConnection(_connectionString);
        await connection.OpenAsync();
        await using var transaction = connection.BeginTransaction();

        try
        {
            foreach (var group in groups)
            {
                await using var command = connection.CreateCommand();
                command.Transaction = transaction;
                command.CommandText = @"
                    UPDATE Groups SET
                        SortOrder = @sortOrder,
                        UpdatedAt = @updatedAt,
                        UpdatedBy = @updatedBy
                    WHERE Id = @id";
                command.Parameters.AddWithValue("@id", group.Id);
                AddOrderParameters(command, group);

                await command.ExecuteNonQueryAsync();
            }

            await transaction.CommitAsync();
        }
        catch
        {
            await transaction.RollbackAsync();
            throw;
        }
    }

    /// <inheritdoc />
    public async Task ApplySyncChangesAsync(SyncLocalChanges changes)
    {
        await using var connection = new SqliteConnection(_connectionString);
        await connection.OpenAsync();
        await using var transaction = connection.BeginTransaction();

        try
        {
            // 1. 端末の中から消すリストは、アイテムごと行を消す
            foreach (var id in changes.RemovedGroupIds)
            {
                await ExecuteAsync(
                    connection,
                    transaction,
                    @"DELETE FROM Items WHERE [GroupId] IN
                        (SELECT Id FROM Groups
                         WHERE Uuid = @uuid AND IsDeleted = 0);
                      DELETE FROM Groups WHERE Uuid = @uuid AND IsDeleted = 0;",
                    command => command.Parameters.AddWithValue(
                        "@uuid", SyncFormat.IdText(id)));
            }

            // 2. 削除の記録を消す・置き換える
            var replacedIds = changes.RemovedDeletedRouletteIds
                .Concat(changes.SavedDeletedRoulettes.Select(d => d.Id));
            foreach (var id in replacedIds)
            {
                await ExecuteAsync(
                    connection,
                    transaction,
                    "DELETE FROM Groups WHERE Uuid = @uuid AND IsDeleted = 1",
                    command => command.Parameters.AddWithValue(
                        "@uuid", SyncFormat.IdText(id)));
            }

            foreach (var deleted in changes.SavedDeletedRoulettes)
            {
                await ExecuteAsync(
                    connection,
                    transaction,
                    @"INSERT INTO Groups (
                          DisplayName, SortOrder, IsDeleted, ExcludeOnWin,
                          Uuid, CreatedAt, UpdatedAt, UpdatedBy, DeletedAt)
                      VALUES (
                          '', 0, 1, 0,
                          @uuid, @deletedAt, @deletedAt, @updatedBy,
                          @deletedAt)",
                    command =>
                    {
                        command.Parameters.AddWithValue(
                            "@uuid", SyncFormat.IdText(deleted.Id));
                        command.Parameters.AddWithValue(
                            "@deletedAt",
                            SyncTimestamp.Format(deleted.DeletedAt));
                        command.Parameters.AddWithValue(
                            "@updatedBy",
                            deleted.UpdatedBy is { } updatedBy
                                ? SyncFormat.IdText(updatedBy)
                                : DBNull.Value);
                    });
            }

            // 3. 追加・変更したリストとアイテムを保存する
            foreach (var group in changes.SavedGroups)
            {
                await SaveGroupWithItemsAsync(
                    connection, transaction, group, group.Items);
            }

            await transaction.CommitAsync();
        }
        catch
        {
            await transaction.RollbackAsync();
            throw;
        }
    }

    /// <summary>
    /// トランザクションの中で、リストをアイテムごと保存します。
    /// 番号が 0 のリストは追加し、番号を入れます。
    /// </summary>
    /// <param name="connection">データベースの接続。</param>
    /// <param name="transaction">トランザクション。</param>
    /// <param name="group">保存するリスト。</param>
    /// <param name="items">保存するアイテム一覧。</param>
    private static async Task SaveGroupWithItemsAsync(
        SqliteConnection connection,
        SqliteTransaction transaction,
        RouletteGroup group,
        IReadOnlyList<RouletteItem> items)
    {
        if (group.Id == 0)
        {
            await using var addCommand = connection.CreateCommand();
            addCommand.Transaction = transaction;
            AddGroupCommand.Prepare(addCommand, group);
            group.Id = Convert.ToInt32(await addCommand.ExecuteScalarAsync());
        }
        else
        {
            await ExecuteAsync(
                connection,
                transaction,
                @"UPDATE Groups SET
                      DisplayName = @displayName,
                      ExcludeOnWin = @excludeOnWin,
                      CreatedAt = @createdAt,
                      SortOrder = @sortOrder,
                      UpdatedAt = @updatedAt,
                      UpdatedBy = @updatedBy
                  WHERE Id = @id;
                  DELETE FROM Items WHERE [GroupId] = @id;",
                command =>
                {
                    command.Parameters.AddWithValue("@id", group.Id);
                    command.Parameters.AddWithValue(
                        "@displayName", group.DisplayName);
                    command.Parameters.AddWithValue(
                        "@excludeOnWin", group.ExcludeOnWin ? 1 : 0);
                    command.Parameters.AddWithValue(
                        "@createdAt", SyncTimestamp.Format(group.CreatedAt));
                    AddOrderParameters(command, group);
                });
        }

        foreach (var item in items)
        {
            await ExecuteAsync(
                connection,
                transaction,
                @"INSERT INTO Items (Label, Weight, [GroupId], IsEnabled, Uuid)
                  VALUES (@label, @weight, @groupId, @isEnabled, @uuid)",
                command =>
                {
                    command.Parameters.AddWithValue("@label", item.Name);
                    command.Parameters.AddWithValue("@weight", item.Weight);
                    command.Parameters.AddWithValue("@groupId", group.Id);
                    command.Parameters.AddWithValue(
                        "@isEnabled", item.IsEnabled ? 1 : 0);
                    command.Parameters.AddWithValue(
                        "@uuid", SyncFormat.IdText(item.Uuid));
                });
        }
    }

    /// <summary>
    /// トランザクションの中で、結果を返さない SQL を実行します。
    /// </summary>
    /// <param name="connection">データベースの接続。</param>
    /// <param name="transaction">トランザクション。</param>
    /// <param name="sql">実行する SQL。</param>
    /// <param name="addParameters">パラメーターを足す処理。</param>
    private static async Task ExecuteAsync(
        SqliteConnection connection,
        SqliteTransaction transaction,
        string sql,
        Action<SqliteCommand> addParameters)
    {
        await using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = sql;
        addParameters(command);
        await command.ExecuteNonQueryAsync();
    }

    /// <summary>
    /// 並び順、更新日時、更新した端末のパラメーターを足します。
    /// </summary>
    /// <param name="command">SQL のコマンド。</param>
    /// <param name="group">保存するグループ。</param>
    private static void AddOrderParameters(
        SqliteCommand command,
        RouletteGroup group)
    {
        command.Parameters.AddWithValue("@sortOrder", group.SortOrder);
        command.Parameters.AddWithValue(
            "@updatedAt",
            SyncTimestamp.Format(group.UpdatedAt));
        command.Parameters.AddWithValue(
            "@updatedBy",
            group.UpdatedBy is { } updatedBy
                ? SyncFormat.IdText(updatedBy)
                : DBNull.Value);
    }

    /// <summary>
    /// UUID の列を読みます。
    /// </summary>
    /// <param name="reader">読み取り中の結果。</param>
    /// <param name="ordinal">列の番号。</param>
    /// <returns>UUID。無い・読めなければ <c>null</c>。</returns>
    internal static Guid? ReadGuid(SqliteDataReader reader, int ordinal) =>
        !reader.IsDBNull(ordinal)
        && SyncFormat.TryParseGuid(reader.GetString(ordinal), out var id)
            ? id
            : null;

    /// <summary>
    /// 日時の列を読みます。
    /// </summary>
    /// <param name="reader">読み取り中の結果。</param>
    /// <param name="ordinal">列の番号。</param>
    /// <returns>日時。無い・読めなければ 1970 年 1 月 1 日。</returns>
    internal static DateTimeOffset ReadTime(
        SqliteDataReader reader,
        int ordinal) =>
        !reader.IsDBNull(ordinal)
        && SyncTimestamp.TryParse(reader.GetString(ordinal), out var time)
            ? time
            : DateTimeOffset.UnixEpoch;
}

/// <summary>
/// グループを 1 件追加する SQL を組み立てます
/// （<see cref="SqliteGroupRepository"/> と
/// <see cref="SqliteBackupRepository"/> で使う）。
/// </summary>
internal static class AddGroupCommand
{
    /// <summary>
    /// グループを追加し、番号を返す SQL とパラメーターを設定します。
    /// </summary>
    /// <param name="command">SQL のコマンド。</param>
    /// <param name="group">追加するグループ。</param>
    public static void Prepare(SqliteCommand command, RouletteGroup group)
    {
        command.CommandText = @"
            INSERT INTO Groups (
                DisplayName, SortOrder, IsDeleted, ExcludeOnWin,
                Uuid, CreatedAt, UpdatedAt, UpdatedBy)
            VALUES (
                @displayName, @sortOrder, 0, @excludeOnWin,
                @uuid, @createdAt, @updatedAt, @updatedBy)
            RETURNING Id";
        command.Parameters.AddWithValue("@displayName", group.DisplayName);
        command.Parameters.AddWithValue("@sortOrder", group.SortOrder);
        command.Parameters.AddWithValue(
            "@excludeOnWin",
            group.ExcludeOnWin ? 1 : 0);
        command.Parameters.AddWithValue("@uuid", SyncFormat.IdText(group.Uuid));
        command.Parameters.AddWithValue(
            "@createdAt",
            SyncTimestamp.Format(group.CreatedAt));
        command.Parameters.AddWithValue(
            "@updatedAt",
            SyncTimestamp.Format(group.UpdatedAt));
        command.Parameters.AddWithValue(
            "@updatedBy",
            group.UpdatedBy is { } updatedBy
                ? SyncFormat.IdText(updatedBy)
                : DBNull.Value);
    }
}
