using Microsoft.Data.Sqlite;

namespace AppRoulette.Services;

/// <summary>
/// SQLite を使用した <see cref="IAppSettingsRepository"/> の実装です。
/// </summary>
public class SqliteAppSettingsRepository : IAppSettingsRepository
{
    private const string LAST_SELECTED_GROUP_ID_KEY = "LastSelectedGroupId";

    private readonly string _connectionString;

    /// <summary>
    /// アプリのデータベースを使用して SqliteAppSettingsRepository を初期化します。
    /// </summary>
    public SqliteAppSettingsRepository()
        : this(DatabaseInitializer.GetConnectionString())
    {
    }

    /// <summary>
    /// 接続先のデータベースを指定して SqliteAppSettingsRepository を初期化します。
    /// </summary>
    /// <param name="connectionString">データベースの接続文字列。</param>
    public SqliteAppSettingsRepository(string connectionString)
    {
        _connectionString = connectionString;
    }

    /// <summary>
    /// 最後に選択されたグループ ID を非同期で取得します。
    /// </summary>
    /// <returns>グループ ID。未保存または解析失敗時は 0。</returns>
    public async Task<int> GetLastSelectedGroupIdAsync()
    {
        await using var connection = new SqliteConnection(_connectionString);
        await connection.OpenAsync();

        await using var command = connection.CreateCommand();
        command.CommandText = @"
            SELECT Value
            FROM AppSettings
            WHERE Key = @key";
        command.Parameters.AddWithValue("@key", LAST_SELECTED_GROUP_ID_KEY);

        var value = await command.ExecuteScalarAsync();
        return value is string text && int.TryParse(text, out var groupId)
            ? groupId
            : 0;
    }

    /// <summary>
    /// 最後に選択されたグループ ID を非同期で保存します。
    /// </summary>
    /// <param name="groupId">保存するグループ ID。</param>
    public Task SaveLastSelectedGroupIdAsync(int groupId) =>
        SaveValueAsync(LAST_SELECTED_GROUP_ID_KEY, groupId.ToString());

    /// <inheritdoc />
    public async Task<bool> GetInitialSetupDoneAsync() =>
        await GetValueAsync(DatabaseInitializer.INITIAL_SETUP_DONE_KEY) == "1";

    /// <inheritdoc />
    public Task SaveInitialSetupDoneAsync() =>
        SaveValueAsync(DatabaseInitializer.INITIAL_SETUP_DONE_KEY, "1");

    /// <summary>
    /// 設定値を非同期で取得します。
    /// </summary>
    /// <param name="key">設定のキー。</param>
    /// <returns>設定値。無ければ <c>null</c>。</returns>
    private async Task<string?> GetValueAsync(string key)
    {
        await using var connection = new SqliteConnection(_connectionString);
        await connection.OpenAsync();

        await using var command = connection.CreateCommand();
        command.CommandText = "SELECT Value FROM AppSettings WHERE Key = @key";
        command.Parameters.AddWithValue("@key", key);

        return await command.ExecuteScalarAsync() as string;
    }

    /// <summary>
    /// 設定値を非同期で保存します。
    /// </summary>
    /// <param name="key">設定のキー。</param>
    /// <param name="value">設定値。</param>
    private async Task SaveValueAsync(string key, string value)
    {
        await using var connection = new SqliteConnection(_connectionString);
        await connection.OpenAsync();

        await using var command = connection.CreateCommand();
        command.CommandText = @"
            INSERT INTO AppSettings (Key, Value)
            VALUES (@key, @value)
            ON CONFLICT(Key) DO UPDATE SET Value = excluded.Value";
        command.Parameters.AddWithValue("@key", key);
        command.Parameters.AddWithValue("@value", value);

        await command.ExecuteNonQueryAsync();
    }
}
