namespace AppRoulette.Sync;

/// <summary>
/// iCloud for Windows が作る iCloud Drive の中の、アプリのフォルダーの場所を求めます
/// （<c>shared/sync-format.md</c> 2 章、7 章）。
/// iCloud for Windows は Apple 版の iCloud コンテナを、コンテナの ID の <c>.</c> を
/// <c>~</c> に変えた名前のフォルダーで見せます（エクスプローラーには「AppRoulette」と出ます）。
/// コンテナの <c>Documents/</c> の中身がこのフォルダーのすぐ中に来るので、
/// 同期フォルダーは <c>%USERPROFILE%\iCloudDrive\iCloud~com~systemazmax~AppRoulette\sync\</c> です。
/// </summary>
public static class ICloudDriveSyncLocation
{
    /// <summary>iCloud Drive のフォルダーの名前（ユーザーのフォルダーの中）。</summary>
    private const string ICLOUD_DRIVE_FOLDER_NAME = "iCloudDrive";

    /// <summary>Apple 版の iCloud コンテナを見せるフォルダーの名前。</summary>
    public const string CONTAINER_FOLDER_NAME = "iCloud~com~systemazmax~AppRoulette";

    /// <summary>
    /// この PC の iCloud Drive のフォルダーのパスを求めます。
    /// </summary>
    /// <returns>iCloud Drive のフォルダーのパス。無いときは <c>null</c>。</returns>
    public static string? DetectDriveFolder()
    {
        var profile = Environment.GetFolderPath(
            Environment.SpecialFolder.UserProfile);
        if (string.IsNullOrEmpty(profile))
        {
            return null;
        }

        var drive = Path.Combine(profile, ICLOUD_DRIVE_FOLDER_NAME);
        return Directory.Exists(drive) ? drive : null;
    }

    /// <summary>
    /// iCloud Drive の中の、アプリのフォルダー（Apple 版のコンテナ）のパスを取得します。
    /// このフォルダーは Windows 版からは作りません（7 章）。
    /// </summary>
    /// <param name="driveFolder">iCloud Drive のフォルダーのパス。</param>
    /// <returns>アプリのフォルダーのパス。</returns>
    public static string ContainerFolderPath(string driveFolder) =>
        Path.Combine(driveFolder, CONTAINER_FOLDER_NAME);

    /// <summary>
    /// アプリのフォルダーの中の、同期フォルダーのパスを取得します。
    /// </summary>
    /// <param name="containerFolder">アプリのフォルダーのパス。</param>
    /// <returns>同期フォルダーのパス。</returns>
    public static string SyncFolderPath(string containerFolder) =>
        Path.Combine(containerFolder, OneDriveSyncLocation.SYNC_FOLDER_NAME);
}
