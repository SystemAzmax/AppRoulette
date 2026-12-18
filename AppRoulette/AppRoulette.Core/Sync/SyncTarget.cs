namespace AppRoulette.Sync;

/// <summary>
/// 同期先（<c>shared/sync-format.md</c> 1 章、2.6）。
/// どちらも同じ形式のファイルを置き、違うのは場所だけです。
/// </summary>
public enum SyncTarget
{
    /// <summary>OneDrive（<c>%OneDrive%\Apps\AppRoulette\sync\</c>）。</summary>
    OneDrive = 0,

    /// <summary>
    /// iCloud Drive（<c>%USERPROFILE%\iCloudDrive\iCloud~com~systemazmax~AppRoulette\sync\</c>）。
    /// </summary>
    ICloudDrive = 1,
}
