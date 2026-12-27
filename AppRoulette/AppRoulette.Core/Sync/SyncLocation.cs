using AppRoulette.Services;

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
/// <param name="OneDriveFolderName">
/// 同期フォルダーがある、OneDrive のすぐ下のフォルダーの名前（「Apps」「アプリ」など）。
/// OneDrive でなければ <c>null</c>。
/// </param>
public sealed record SyncLocation(
    SyncFolder? Folder,
    SyncLocationIssue Issue,
    string? OneDriveFolderName = null);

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
    private readonly Func<string?> _oneDriveFolderProvider;

    private SyncFolder? _lastFolder;

    /// <summary>
    /// この PC の OneDrive を使って初期化します。
    /// </summary>
    public SyncLocationResolver()
        : this(OneDriveSyncLocation.DetectOneDriveFolder)
    {
    }

    /// <summary>
    /// OneDrive のフォルダーの求め方を指定して初期化します。
    /// </summary>
    /// <param name="oneDriveFolderProvider">
    /// OneDrive のフォルダーのパスを返す処理（無ければ <c>null</c>）。
    /// </param>
    public SyncLocationResolver(Func<string?> oneDriveFolderProvider) =>
        _oneDriveFolderProvider = oneDriveFolderProvider;

    /// <inheritdoc />
    public SyncLocation Resolve(SyncTarget target)
    {
        string path;
        string? oneDriveFolderName = null;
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
            var appFolder = FindOneDriveAppFolder();
            if (appFolder is null)
            {
                return new SyncLocation(null, SyncLocationIssue.OneDriveNotFound);
            }

            path = OneDriveSyncLocation.SyncFolderPath(appFolder);
            oneDriveFolderName = Path.GetFileName(
                Path.GetDirectoryName(appFolder));
        }

        if (_lastFolder is null
            || !string.Equals(
                _lastFolder.FolderPath,
                path,
                StringComparison.OrdinalIgnoreCase))
        {
            _lastFolder = new SyncFolder(path);
        }

        return new SyncLocation(
            _lastFolder,
            SyncLocationIssue.None,
            oneDriveFolderName);
    }

    /// <summary>
    /// OneDrive の中の、アプリのフォルダーを探します。
    /// 一時的に調べられないときに別のフォルダーへ替わらないよう、
    /// そのときは OneDrive が無いものとして、次の同期で調べ直します。
    /// </summary>
    /// <returns>アプリのフォルダーのパス。OneDrive が無ければ <c>null</c>。</returns>
    private string? FindOneDriveAppFolder()
    {
        var oneDrive = _oneDriveFolderProvider();
        if (string.IsNullOrEmpty(oneDrive) || !Directory.Exists(oneDrive))
        {
            return null;
        }

        try
        {
            // OneDrive の「バックアップ」で、OneDrive の中に置かれることがあるもの
            return OneDriveSyncLocation.FindAppFolder(
                oneDrive,
                [
                    Environment.GetFolderPath(
                        Environment.SpecialFolder.DesktopDirectory),
                    Environment.GetFolderPath(
                        Environment.SpecialFolder.MyDocuments),
                    Environment.GetFolderPath(
                        Environment.SpecialFolder.MyPictures),
                    Environment.GetFolderPath(
                        Environment.SpecialFolder.MyMusic),
                    Environment.GetFolderPath(
                        Environment.SpecialFolder.MyVideos),
                ]);
        }
        catch (Exception ex) when (ex is IOException
            or UnauthorizedAccessException)
        {
            ApplicationLogger.LogError("OneDrive のフォルダーの確認", ex);
            return null;
        }
    }
}
