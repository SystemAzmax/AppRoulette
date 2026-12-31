using AppRoulette.Sync;
using Microsoft.Data.Sqlite;

namespace AppRoulette.Services;

/// <summary>
/// SQLite を使用した <see cref="IHistoryRepository"/> の実装です。
/// 回した結果は History テーブルに、
/// 履歴を消した日時は AppSettings テーブルに置きます。
/// </summary>
public class SqliteHistoryRepository : IHistoryRepository
{
    /// <summary>履歴を消した日時を覚えておく設定のキー。</summary>
    public const string CLEARED_AT_KEY = "HistoryClearedAt";

    private readonly string _connectionString;

    /// <summary>
    /// アプリのデータベースを使用して SqliteHistoryRepository を初期化します。
    /// </summary>
    public SqliteHistoryRepository()
        : this(DatabaseInitializer.GetConnectionString())
    {
    }

    /// <summary>
    /// 接続先のデータベースを指定して SqliteHistoryRepository を初期化します。
    /// </summary>
    /// <param name="connectionString">データベースの接続文字列。</param>
    public SqliteHistoryRepository(string connectionString)
    {
        _connectionString = connectionString;
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<SyncSpinResult>> GetResultsAsync()
    {
        await using var connection = new SqliteConnection(_connectionString);
        await connection.OpenAsync();

        await using var command = connection.CreateCommand();
        command.CommandText = @"
            SELECT Uuid, RouletteUuid, ItemUuid, Label, SpunAt
            FROM History
            ORDER BY SpunAt, Uuid";

        var results = new List<SyncSpinResult>();
        await using var reader = await command.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            var id = SqliteGroupRepository.ReadGuid(reader, 0);
            var rouletteId = SqliteGroupRepository.ReadGuid(reader, 1);
            var itemId = SqliteGroupRepository.ReadGuid(reader, 2);
            if (id is null || rouletteId is null || itemId is null)
            {
                // 壊れた行は飛ばす（ほかの結果は読む）
                continue;
            }

            results.Add(new SyncSpinResult(
                id.Value,
                rouletteId.Value,
                itemId.Value,
                reader.GetString(3),
                SqliteGroupRepository.ReadTime(reader, 4)));
        }

        return results;
    }

    /// <inheritdoc />
    public async Task AddResultAsync(SyncSpinResult result)
    {
        await using var connection = new SqliteConnection(_connectionString);
        await connection.OpenAsync();

        await using var command = connection.CreateCommand();
        command.CommandText = @"
            INSERT OR REPLACE INTO History
                (Uuid, RouletteUuid, ItemUuid, Label, SpunAt)
            VALUES (@uuid, @rouletteUuid, @itemUuid, @label, @spunAt)";
        command.Parameters.AddWithValue("@uuid", SyncFormat.IdText(result.Id));
        command.Parameters.AddWithValue(
            "@rouletteUuid",
            SyncFormat.IdText(result.RouletteId));
        command.Parameters.AddWithValue(
            "@itemUuid",
            SyncFormat.IdText(result.ItemId));
        command.Parameters.AddWithValue("@label", result.Label);
        command.Parameters.AddWithValue(
            "@spunAt",
            SyncTimestamp.Format(result.SpunAt));

        await command.ExecuteNonQueryAsync();
    }

    /// <inheritdoc />
    public async Task DeleteResultsAsync(IReadOnlyCollection<Guid> ids)
    {
        if (ids.Count == 0)
        {
            return;
        }

        await using var connection = new SqliteConnection(_connectionString);
        await connection.OpenAsync();
        await using var transaction =
            (SqliteTransaction)await connection.BeginTransactionAsync();

        foreach (var id in ids)
        {
            await using var command = connection.CreateCommand();
            command.Transaction = transaction;
            command.CommandText = "DELETE FROM History WHERE Uuid = @uuid";
            command.Parameters.AddWithValue("@uuid", SyncFormat.IdText(id));
            await command.ExecuteNonQueryAsync();
        }

        await transaction.CommitAsync();
    }

    /// <inheritdoc />
    public async Task<DateTimeOffset?> GetClearedAtAsync()
    {
        await using var connection = new SqliteConnection(_connectionString);
        await connection.OpenAsync();
        return await ReadClearedAtAsync(connection, null);
    }

    /// <inheritdoc />
    public async Task ClearAsync(DateTimeOffset clearedAt)
    {
        await using var connection = new SqliteConnection(_connectionString);
        await connection.OpenAsync();
        await using var transaction =
            (SqliteTransaction)await connection.BeginTransactionAsync();

        await using (var delete = connection.CreateCommand())
        {
            delete.Transaction = transaction;
            delete.CommandText = "DELETE FROM History";
            await delete.ExecuteNonQueryAsync();
        }

        await WriteClearedAtAsync(connection, transaction, clearedAt);
        await transaction.CommitAsync();
    }

    /// <inheritdoc />
    public async Task SaveClearedAtAsync(DateTimeOffset clearedAt)
    {
        await using var connection = new SqliteConnection(_connectionString);
        await connection.OpenAsync();
        await using var transaction =
            (SqliteTransaction)await connection.BeginTransactionAsync();
        await WriteClearedAtAsync(connection, transaction, clearedAt);
        await transaction.CommitAsync();
    }

    /// <inheritdoc />
    public async Task ForgetClearedAtAsync()
    {
        await using var connection = new SqliteConnection(_connectionString);
        await connection.OpenAsync();
        await using var command = connection.CreateCommand();
        command.CommandText = "DELETE FROM AppSettings WHERE Key = @key";
        command.Parameters.AddWithValue("@key", CLEARED_AT_KEY);
        await command.ExecuteNonQueryAsync();
    }

    /// <summary>
    /// 履歴を消した日時を保存します。保存している日時のほうが新しければ残します。
    /// </summary>
    /// <param name="connection">SQLite 接続。</param>
    /// <param name="transaction">トランザクション。</param>
    /// <param name="clearedAt">履歴を消した日時。</param>
    private static async Task WriteClearedAtAsync(
        SqliteConnection connection,
        SqliteTransaction transaction,
        DateTimeOffset clearedAt)
    {
        var latest = SyncMerge.LatestClearedAt(
            await ReadClearedAtAsync(connection, transaction),
            clearedAt);
        await using var save = connection.CreateCommand();
        save.Transaction = transaction;
        save.CommandText = @"
            INSERT INTO AppSettings (Key, Value)
            VALUES (@key, @value)
            ON CONFLICT(Key) DO UPDATE SET Value = excluded.Value";
        save.Parameters.AddWithValue("@key", CLEARED_AT_KEY);
        save.Parameters.AddWithValue(
            "@value",
            SyncTimestamp.Format(latest!.Value));
        await save.ExecuteNonQueryAsync();
    }

    /// <summary>
    /// 履歴を消した日時を読みます。
    /// </summary>
    /// <param name="connection">SQLite 接続。</param>
    /// <param name="transaction">トランザクション。無ければ <c>null</c>。</param>
    /// <returns>履歴を消した日時。無い・読めなければ <c>null</c>。</returns>
    private static async Task<DateTimeOffset?> ReadClearedAtAsync(
        SqliteConnection connection,
        SqliteTransaction? transaction)
    {
        await using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = "SELECT Value FROM AppSettings WHERE Key = @key";
        command.Parameters.AddWithValue("@key", CLEARED_AT_KEY);

        return await command.ExecuteScalarAsync() is string text
            && SyncTimestamp.TryParse(text, out var clearedAt)
                ? clearedAt
                : null;
    }
}
