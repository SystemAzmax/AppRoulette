using AppRoulette.Resources;
using Microsoft.Data.Sqlite;

namespace AppRoulette.Services;

/// <summary>
/// SQLite を使用した <see cref="IAppSettingsRepository"/> の実装です。
/// </summary>
public class SqliteAppSettingsRepository : IAppSettingsRepository
{
    private const string LAST_SELECTED_GROUP_ID_KEY = "LastSelectedGroupId";

    /// <summary>効果音を鳴らすかの設定のキー。</summary>
    private const string SOUND_EFFECTS_ENABLED_KEY = "SoundEffectsEnabled";

    /// <summary>
    /// 古い版の同期フォルダーのお知らせを出したかを保存するキー。
    /// </summary>
    private const string LEGACY_SYNC_NOTICE_SHOWN_KEY = "LegacySyncNoticeShown";

    /// <summary>外観（テーマ）の設定のキー。</summary>
    private const string THEME_KEY = "Theme";

    /// <summary>表示の言語の設定のキー。</summary>
    private const string DISPLAY_LANGUAGE_KEY = "DisplayLanguage";

    /// <summary>設定値で「はい」を表す文字。</summary>
    private const string TRUE_VALUE = "1";

    /// <summary>設定値で「いいえ」を表す文字。</summary>
    private const string FALSE_VALUE = "0";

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
        await GetValueAsync(DatabaseInitializer.INITIAL_SETUP_DONE_KEY)
            == TRUE_VALUE;

    /// <inheritdoc />
    public Task SaveInitialSetupDoneAsync() =>
        SaveValueAsync(DatabaseInitializer.INITIAL_SETUP_DONE_KEY, TRUE_VALUE);

    /// <inheritdoc />
    public async Task<bool> GetSoundEffectsEnabledAsync() =>
        await GetValueAsync(SOUND_EFFECTS_ENABLED_KEY) != FALSE_VALUE;

    /// <inheritdoc />
    public Task SaveSoundEffectsEnabledAsync(bool isEnabled) =>
        SaveValueAsync(
            SOUND_EFFECTS_ENABLED_KEY,
            isEnabled ? TRUE_VALUE : FALSE_VALUE);

    /// <inheritdoc />
    public async Task<bool> GetLegacySyncNoticeShownAsync() =>
        await GetValueAsync(LEGACY_SYNC_NOTICE_SHOWN_KEY) == TRUE_VALUE;

    /// <inheritdoc />
    public Task SaveLegacySyncNoticeShownAsync() =>
        SaveValueAsync(LEGACY_SYNC_NOTICE_SHOWN_KEY, TRUE_VALUE);

    /// <inheritdoc />
    public async Task<AppTheme> GetThemeAsync() =>
        AppAppearance.ThemeFromSettingValue(await GetValueAsync(THEME_KEY));

    /// <inheritdoc />
    public Task SaveThemeAsync(AppTheme theme) =>
        SaveValueAsync(
            THEME_KEY,
            AppAppearance.ThemeToSettingValue(theme) ?? string.Empty);

    /// <inheritdoc />
    public async Task<string?> GetDisplayLanguageAsync() =>
        AppAppearance.NormalizeLanguage(
            await GetValueAsync(DISPLAY_LANGUAGE_KEY));

    /// <inheritdoc />
    public Task SaveDisplayLanguageAsync(string? language) =>
        SaveValueAsync(
            DISPLAY_LANGUAGE_KEY,
            AppAppearance.NormalizeLanguage(language) ?? string.Empty);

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
