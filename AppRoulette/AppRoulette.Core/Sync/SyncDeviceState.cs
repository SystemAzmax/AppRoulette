namespace AppRoulette.Sync;

/// <summary>
/// 端末の中に覚えておく、同期のための値（<c>shared/sync-format.md</c> 2.5、2.6）。
/// 同期フォルダーには書きません。バックアップで別の PC に移らないよう、
/// データベースとは別のファイルに置きます。
/// </summary>
public sealed class SyncDeviceState
{
    /// <summary>この端末の ID（<c>updatedBy</c> と、履歴ファイルの名前に使う）。</summary>
    public required Guid DeviceId { get; init; }

    /// <summary>前の同期で覚えた ID（見たことがある ID と、保留中の ID）。</summary>
    public SyncBookkeeping Bookkeeping { get; set; } = new();

    /// <summary>同期先。覚えていなければ OneDrive。</summary>
    public SyncTarget Target { get; set; } = SyncTarget.OneDrive;

    /// <summary>
    /// 同期した OneDrive のすぐ下のフォルダーの名前（「Apps」「アプリ」など）。
    /// 覚えていなければ、1.4.0 までが使っていた「Apps」。
    /// </summary>
    public string OneDriveFolderName { get; set; } =
        OneDriveSyncLocation.DEFAULT_PARENT_NAME;

    /// <summary>最後に同期した日時。まだ同期していなければ <c>null</c>。</summary>
    public DateTimeOffset? LastSyncedAt { get; set; }

    /// <summary>
    /// 新しい端末の ID で、同期していない状態を作ります。
    /// </summary>
    /// <returns>新しい状態。</returns>
    public static SyncDeviceState CreateNew() =>
        new() { DeviceId = Guid.NewGuid() };
}

/// <summary>
/// 端末の中に覚えておく、同期のための値を読み書きします。
/// </summary>
public interface ISyncDeviceStateStore
{
    /// <summary>
    /// 覚えている値を読みます。無い・読めない・別の PC から移ってきたときは、
    /// 新しい端末の ID で作り直して保存します。
    /// </summary>
    /// <returns>端末の値。</returns>
    Task<SyncDeviceState> LoadAsync();

    /// <summary>
    /// 値を保存します。
    /// </summary>
    /// <param name="state">保存する値。</param>
    /// <returns>保存し終えたときに完了するタスク。</returns>
    Task SaveAsync(SyncDeviceState state);
}
