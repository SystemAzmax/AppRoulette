using AppRoulette.Models;
using AppRoulette.Sync;
using Microsoft.Data.Sqlite;

namespace AppRoulette.Services;

/// <summary>
/// SQLite を使用した <see cref="IBackupRepository"/> の実装。
/// Groups テーブルと Items テーブルを 1 つのトランザクションで置き換えます。
/// </summary>
public class SqliteBackupRepository : IBackupRepository
{
    private readonly string _connectionString;

    /// <summary>
    /// アプリのデータベースを使用して SqliteBackupRepository を初期化します。
    /// </summary>
    public SqliteBackupRepository()
        : this(DatabaseInitializer.GetConnectionString())
    {
    }

    /// <summary>
    /// 接続先のデータベースを指定して SqliteBackupRepository を初期化します。
    /// </summary>
    /// <param name="connectionString">データベースの接続文字列。</param>
    public SqliteBackupRepository(string connectionString)
    {
        _connectionString = connectionString;
    }

    /// <inheritdoc />
    public async Task ReplaceAllAsync(
        IReadOnlyList<RouletteGroup> groups,
        DateTimeOffset replacedAt,
        Guid deviceId)
    {
        await using var connection = new SqliteConnection(_connectionString);
        await connection.OpenAsync();
        await using var transaction = connection.BeginTransaction();

        try
        {
            // 今のリストは行を残して削除の記録にする（同期で、ほかの端末からも消すため）
            await using (var deleteGroupsCommand = connection.CreateCommand())
            {
                deleteGroupsCommand.Transaction = transaction;
                deleteGroupsCommand.CommandText = @"
                    UPDATE Groups SET
                        IsDeleted = 1,
                        DeletedAt = @replacedAt,
                        UpdatedAt = @replacedAt,
                        UpdatedBy = @deviceId
                    WHERE IsDeleted = 0";
                deleteGroupsCommand.Parameters.AddWithValue(
                    "@replacedAt",
                    SyncTimestamp.Format(replacedAt));
                deleteGroupsCommand.Parameters.AddWithValue(
                    "@deviceId",
                    SyncFormat.IdText(deviceId));
                await deleteGroupsCommand.ExecuteNonQueryAsync();
            }

            await using (var deleteItemsCommand = connection.CreateCommand())
            {
                deleteItemsCommand.Transaction = transaction;
                deleteItemsCommand.CommandText = "DELETE FROM Items";
                await deleteItemsCommand.ExecuteNonQueryAsync();
            }

            foreach (var group in groups)
            {
                await using (var groupCommand = connection.CreateCommand())
                {
                    groupCommand.Transaction = transaction;
                    AddGroupCommand.Prepare(groupCommand, group);
                    group.Id = Convert.ToInt32(
                        await groupCommand.ExecuteScalarAsync());
                }

                foreach (var item in group.Items)
                {
                    await using var itemCommand = connection.CreateCommand();
                    itemCommand.Transaction = transaction;
                    itemCommand.CommandText = @"
                        INSERT INTO Items (
                            Label, Weight, [GroupId], IsEnabled, Uuid)
                        VALUES (@label, @weight, @groupId, @isEnabled, @uuid);";
                    itemCommand.Parameters.AddWithValue("@label", item.Name);
                    itemCommand.Parameters.AddWithValue("@weight", item.Weight);
                    itemCommand.Parameters.AddWithValue("@groupId", group.Id);
                    itemCommand.Parameters.AddWithValue(
                        "@isEnabled", item.IsEnabled ? 1 : 0);
                    itemCommand.Parameters.AddWithValue(
                        "@uuid", SyncFormat.IdText(item.Uuid));
                    await itemCommand.ExecuteNonQueryAsync();
                }
            }

            await transaction.CommitAsync();
        }
        catch
        {
            await transaction.RollbackAsync();
            throw;
        }
    }
}
