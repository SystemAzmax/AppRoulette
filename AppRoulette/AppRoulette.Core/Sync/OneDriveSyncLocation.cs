namespace AppRoulette.Sync;

/// <summary>
/// OneDrive の中の、アプリのフォルダーの場所を求めます
/// （<c>shared/sync-format.md</c> 2 章）。
/// 同期フォルダーは <c>%OneDrive%\Apps\AppRoulette\sync\</c> です。
/// 名前が違うフォルダー（「sync 2」など）は使いません。
/// </summary>
public static class OneDriveSyncLocation
{
    /// <summary>OneDrive のフォルダーを示す環境変数の名前。</summary>
    private const string ONEDRIVE_ENVIRONMENT_VARIABLE = "OneDrive";

    /// <summary>OneDrive の中の、アプリのフォルダーの相対パス。</summary>
    private const string APP_FOLDER_RELATIVE_PATH = @"Apps\AppRoulette";

    /// <summary>同期フォルダーの名前。</summary>
    public const string SYNC_FOLDER_NAME = "sync";

    /// <summary>
    /// 古い版の同期フォルダーの名前（新しい版は読みも書きもしない。6 章）。
    /// </summary>
    public const string LEGACY_GROUPS_FOLDER_NAME = "groups";

    /// <summary>
    /// この PC の OneDrive の中の、アプリのフォルダーのパスを求めます。
    /// </summary>
    /// <returns>
    /// アプリのフォルダーのパス（まだ無くてもよい）。
    /// OneDrive が無いときは <c>null</c>。
    /// </returns>
    public static string? DetectAppFolder()
    {
        var oneDrive = Environment.GetEnvironmentVariable(
            ONEDRIVE_ENVIRONMENT_VARIABLE);
        return string.IsNullOrEmpty(oneDrive) || !Directory.Exists(oneDrive)
            ? null
            : Path.Combine(oneDrive, APP_FOLDER_RELATIVE_PATH);
    }

    /// <summary>
    /// アプリのフォルダーの中の、同期フォルダーのパスを取得します。
    /// </summary>
    /// <param name="appFolder">アプリのフォルダーのパス。</param>
    /// <returns>同期フォルダーのパス。</returns>
    public static string SyncFolderPath(string appFolder) =>
        Path.Combine(appFolder, SYNC_FOLDER_NAME);

    /// <summary>
    /// 古い版の同期フォルダー（<c>groups</c>）があるかを調べます。
    /// 中身は読みません。
    /// </summary>
    /// <param name="appFolder">アプリのフォルダーのパス。</param>
    /// <returns>あれば <c>true</c>。</returns>
    public static bool HasLegacyGroupsFolder(string appFolder) =>
        Directory.Exists(Path.Combine(appFolder, LEGACY_GROUPS_FOLDER_NAME));
}
