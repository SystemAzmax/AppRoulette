namespace AppRoulette.Sync;

/// <summary>
/// OneDrive の中の、アプリのフォルダーの場所を求めます
/// （<c>shared/sync-format.md</c> 2 章）。
/// 同期フォルダーは <c>%OneDrive%\Apps\AppRoulette\sync\</c> です。
/// ただし、Apple 版や Web 版が先に同期を始めると、OneDrive は「Apps」を
/// 利用者の言語の名前（日本語なら「アプリ」）で作るので、そのときはそちらを使います。
/// 名前が違うフォルダー（「sync 2」など）は使いません。
/// </summary>
public static class OneDriveSyncLocation
{
    /// <summary>OneDrive のフォルダーを示す環境変数の名前。</summary>
    private const string ONEDRIVE_ENVIRONMENT_VARIABLE = "OneDrive";

    /// <summary>本アプリが作るときの、アプリのフォルダーを入れるフォルダーの名前。</summary>
    public const string DEFAULT_PARENT_NAME = "Apps";

    /// <summary>日本語の利用者に、OneDrive が「Apps」の代わりに付ける名前。</summary>
    private const string JAPANESE_PARENT_NAME = "アプリ";

    /// <summary>アプリのフォルダーの名前。</summary>
    private const string APP_FOLDER_NAME = "AppRoulette";

    /// <summary>同期フォルダーの名前。</summary>
    public const string SYNC_FOLDER_NAME = "sync";

    /// <summary>
    /// 古い版の同期フォルダーの名前（新しい版は読みも書きもしない。6 章）。
    /// </summary>
    public const string LEGACY_GROUPS_FOLDER_NAME = "groups";

    /// <summary>
    /// この PC の OneDrive のフォルダーのパスを求めます。
    /// </summary>
    /// <returns>OneDrive のフォルダーのパス。設定されていなければ <c>null</c>。</returns>
    public static string? DetectOneDriveFolder() =>
        Environment.GetEnvironmentVariable(ONEDRIVE_ENVIRONMENT_VARIABLE);

    /// <summary>
    /// OneDrive の中の、アプリのフォルダーのパスを求めます。
    /// 「Apps」以外の名前のフォルダーに同期のデータがあれば、「Apps」にあってもそちらを使います。
    /// 本アプリが作るのは「Apps」だけなので、もう一方が Apple 版・Web 版の使う場所だからです。
    /// 利用者が控えとしてコピーしたものと区別できないとき（候補が 2 つ以上あり、
    /// 「アプリ」が無いとき）は「Apps」を使います。
    /// </summary>
    /// <param name="oneDriveFolder">OneDrive のフォルダーのパス。</param>
    /// <param name="excludedFolders">探さないフォルダーのパス（デスクトップなど）。</param>
    /// <returns>アプリのフォルダーのパス（まだ無くてもよい）。</returns>
    /// <exception cref="IOException">OneDrive のフォルダーの中を一覧できない場合。</exception>
    /// <exception cref="UnauthorizedAccessException">同上。</exception>
    public static string FindAppFolder(
        string oneDriveFolder,
        IEnumerable<string> excludedFolders)
    {
        var excluded = excludedFolders
            .Select(Path.TrimEndingDirectorySeparator)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        var candidates = Directory
            .EnumerateDirectories(oneDriveFolder)
            .Where(parent => !IsNamed(parent, DEFAULT_PARENT_NAME)
                && !excluded.Contains(parent)
                && HasSyncData(parent))
            .ToList();
        var found = candidates.Find(
                parent => IsNamed(parent, JAPANESE_PARENT_NAME))
            ?? (candidates.Count == 1 ? candidates[0] : null)
            ?? Path.Combine(oneDriveFolder, DEFAULT_PARENT_NAME);
        return Path.Combine(found, APP_FOLDER_NAME);
    }

    /// <summary>
    /// フォルダーの名前を、大文字・小文字を区別せずに比べます。
    /// </summary>
    /// <param name="path">フォルダーのパス。</param>
    /// <param name="name">比べる名前。</param>
    /// <returns>同じ名前なら <c>true</c>。</returns>
    private static bool IsNamed(string path, string name) =>
        string.Equals(
            Path.GetFileName(path),
            name,
            StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// フォルダーの中に、アプリのフォルダーと同期のデータがあるかを調べます。中身は読みません。
    /// </summary>
    /// <param name="parent">OneDrive のすぐ下のフォルダーのパス。</param>
    /// <returns>あれば <c>true</c>。</returns>
    private static bool HasSyncData(string parent) =>
        File.Exists(Path.Combine(
            SyncFolderPath(Path.Combine(parent, APP_FOLDER_NAME)),
            SyncFormat.FORMAT_FILE_NAME));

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
