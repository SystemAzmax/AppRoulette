namespace AppRoulette.Sync;

/// <summary>
/// 端末の中のルーレットと削除の記録。合わせる処理の入力と結果に使います。
/// </summary>
public sealed class SyncLibrary
{
    /// <summary>ルーレット（結果では一覧の順）。</summary>
    public List<SyncRoulette> Roulettes { get; init; } = [];

    /// <summary>削除の記録（結果では ID の順）。</summary>
    public List<SyncDeletedRoulette> DeletedRoulettes { get; init; } = [];
}

/// <summary>
/// 同期フォルダーから読んだルーレット（<c>shared/sync-format.md</c> 3.1 の 1）。
/// </summary>
public sealed class SyncRemoteRoulettes
{
    /// <summary>
    /// 読めたファイルと、読めなかったファイルの ID で初期化します。
    /// 同じ ID のファイルが読めたものにもあれば、読めなかった ID からは外します。
    /// </summary>
    /// <param name="records">読めたファイル（ID ごとに 1 つ）。</param>
    /// <param name="unreadableIds">読めなかったファイルの ID。</param>
    public SyncRemoteRoulettes(
        IEnumerable<SyncRouletteRecord>? records = null,
        IEnumerable<Guid>? unreadableIds = null)
    {
        Records = new Dictionary<Guid, SyncRouletteRecord>();
        foreach (var record in records ?? [])
        {
            Records.TryAdd(record.Id, record);
        }

        UnreadableIds = new HashSet<Guid>(unreadableIds ?? []);
        UnreadableIds.ExceptWith(Records.Keys);
    }

    /// <summary>読めたファイル（ID ごとに 1 つ）。</summary>
    public Dictionary<Guid, SyncRouletteRecord> Records { get; }

    /// <summary>
    /// 決まった名前だが読めなかったファイルの ID
    /// （壊れている、同期中で開けない、新しい版など）。
    /// 今回は取り込みも書き出しもしません。
    /// </summary>
    public HashSet<Guid> UnreadableIds { get; }

    /// <summary>同期フォルダーにある ID（読めたものと読めなかったもの）。</summary>
    public HashSet<Guid> AllIds
    {
        get
        {
            var ids = new HashSet<Guid>(Records.Keys);
            ids.UnionWith(UnreadableIds);
            return ids;
        }
    }
}

/// <summary>
/// 端末の中に覚えておく、同期のための ID（<c>shared/sync-format.md</c> 2.6）。
/// </summary>
public sealed class SyncBookkeeping
{
    /// <summary>
    /// 最後に同期したときに、同期フォルダーの <c>roulettes/</c> にあった ID
    /// （削除の記録も、読めなかったファイルも含む）。
    /// </summary>
    public HashSet<Guid> SeenIds { get; init; } = [];

    /// <summary>
    /// 消された可能性があり、利用者がまだ選んでいないルーレットの ID（3.5）。
    /// </summary>
    public HashSet<Guid> PendingIds { get; init; } = [];
}

/// <summary>
/// 合わせた結果。
/// </summary>
public sealed class SyncMergeResult
{
    /// <summary>
    /// 合わせたあとの端末の中のルーレット（一覧の順）と削除の記録（ID の順）。
    /// </summary>
    public required SyncLibrary Library { get; init; }

    /// <summary>同期フォルダーに書くファイル（ID の順）。</summary>
    public required IReadOnlyList<SyncRouletteRecord> Writes { get; init; }

    /// <summary>
    /// 同期フォルダーから消すファイルの ID（90 日たった削除の記録。ID の順）。
    /// </summary>
    public required IReadOnlyList<Guid> Removals { get; init; }

    /// <summary>次の同期で使う ID。</summary>
    public required SyncBookkeeping Bookkeeping { get; init; }

    /// <summary>
    /// 端末の中から消したルーレットの ID
    /// （その履歴も出さず、自分の履歴ファイルから消す。3.1 の 3）。
    /// </summary>
    public required HashSet<Guid> RemovedRouletteIds { get; init; }
}

/// <summary>
/// 同期を始めるときに選ぶこと（<c>shared/sync-format.md</c> 3.3）。
/// </summary>
public enum SyncStartMode
{
    /// <summary>3.1 の決まりで合わせる（既定）。</summary>
    Merge,

    /// <summary>端末の中のルーレットと履歴を捨て、同期先に合わせる。</summary>
    UseRemote,

    /// <summary>同期先のルーレットをすべて削除の記録にし、端末の中のものを書く。</summary>
    UseLocal,
}

/// <summary>
/// 消された可能性があるルーレットについて、利用者が選んだこと
/// （<c>shared/sync-format.md</c> 3.5）。
/// </summary>
public enum PendingDecision
{
    /// <summary>端末の中から消す。同期フォルダーには何も書かない。</summary>
    Delete,

    /// <summary>
    /// 同期フォルダーに書き戻す。<c>updatedAt</c> と <c>updatedBy</c> を
    /// 今の日時とこの端末にする。
    /// </summary>
    Restore,
}

/// <summary>
/// 利用者に選んでもらう、消された可能性があるルーレット（3.5 の画面に出す）。
/// </summary>
/// <param name="Roulette">ルーレット。</param>
/// <param name="ChangedSinceLastSync">
/// 最後の同期のあとに、この端末で変えたかどうか（「この端末で変更あり」と出す）。
/// </param>
public sealed record PendingRoulette(
    SyncRoulette Roulette,
    bool ChangedSinceLastSync);
