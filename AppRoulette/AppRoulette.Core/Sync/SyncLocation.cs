namespace AppRoulette.Sync;

/// <summary>
/// 同期先の同期フォルダーが使えないわけ。
/// </summary>
public enum SyncLocationIssue
{
    /// <summary>使える。</summary>
    None = 0,

    /// <summary>この PC に OneDrive が無い。</summary>
    OneDriveNotFound,

    /// <summary>この PC に iCloud Drive（iCloud for Windows）が無い。</summary>
    ICloudDriveNotFound,

    /// <summary>
    /// iCloud Drive に、アプリのフォルダー（Apple 版のコンテナ）がまだ無い。
    /// 先に Apple 版で iCloud Drive の同期をオンにしてもらう（7 章）。
    /// </summary>
    ICloudContainerNotFound,
}

/// <summary>
/// 同期先から求めた同期フォルダー。
/// </summary>
/// <param name="Folder">同期フォルダー。使えないときは <c>null</c>。</param>
/// <param name="Issue">使えないわけ。</param>
public sealed record SyncLocation(SyncFolder? Folder, SyncLocationIssue Issue);

/// <summary>
/// 同期先から、同期フォルダーを求めます。
/// iCloud Drive のフォルダーは後からできることがあるので、同期のたびに呼びます。
/// </summary>
public interface ISyncLocationResolver
{
    /// <summary>
    /// 同期先の同期フォルダーを求めます。フォルダーは作りません。
    /// </summary>
    /// <param name="target">同期先。</param>
    /// <returns>同期フォルダーか、使えないわけ。</returns>
    SyncLocation Resolve(SyncTarget target);
}

/// <summary>
/// この PC の OneDrive と iCloud Drive から、同期フォルダーを求めます。
/// 同じ場所なら同じ <see cref="SyncFolder"/> を返します。
/// </summary>
public sealed class SyncLocationResolver : ISyncLocationResolver
{
    private SyncFolder? _lastFolder;

    /// <inheritdoc />
    public SyncLocation Resolve(SyncTarget target)
    {
        string path;
        if (target == SyncTarget.ICloudDrive)
        {
            var drive = ICloudDriveSyncLocation.DetectDriveFolder();
            if (drive is null)
            {
                return new SyncLocation(null, SyncLocationIssue.ICloudDriveNotFound);
            }

            var container = ICloudDriveSyncLocation.ContainerFolderPath(drive);
            if (!Directory.Exists(container))
            {
                return new SyncLocation(
                    null,
                    SyncLocationIssue.ICloudContainerNotFound);
            }

            path = ICloudDriveSyncLocation.SyncFolderPath(container);
        }
        else
        {
            var appFolder = OneDriveSyncLocation.DetectAppFolder();
            if (appFolder is null)
            {
                return new SyncLocation(null, SyncLocationIssue.OneDriveNotFound);
            }

            path = OneDriveSyncLocation.SyncFolderPath(appFolder);
        }

        if (_lastFolder is null
            || !string.Equals(
                _lastFolder.FolderPath,
                path,
                StringComparison.OrdinalIgnoreCase))
        {
            _lastFolder = new SyncFolder(path);
        }

        return new SyncLocation(_lastFolder, SyncLocationIssue.None);
    }
}
