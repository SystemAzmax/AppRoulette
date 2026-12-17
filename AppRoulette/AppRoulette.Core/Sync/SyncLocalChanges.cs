using AppRoulette.Models;

namespace AppRoulette.Sync;

/// <summary>
/// 同期で合わせた結果のうち、端末の中に保存する変更。
/// 同期の途中に利用者が変えたものを消さないよう、変わった分だけを持ちます。
/// </summary>
public sealed class SyncLocalChanges
{
    /// <summary>
    /// 追加・変更したリスト（アイテムを含む）。番号が 0 のものは追加します。
    /// 更新日時と更新した端末は、そのまま保存します（同期で採った値のため）。
    /// </summary>
    public IReadOnlyList<RouletteGroup> SavedGroups { get; init; } = [];

    /// <summary>
    /// 端末の中から消すリストの ID。
    /// 削除の記録は <see cref="SavedDeletedRoulettes"/> で別に持つため、行ごと消します。
    /// </summary>
    public IReadOnlyCollection<Guid> RemovedGroupIds { get; init; } = [];

    /// <summary>
    /// 足す・置き換える削除の記録。
    /// </summary>
    public IReadOnlyList<SyncDeletedRoulette> SavedDeletedRoulettes
    {
        get;
        init;
    } = [];

    /// <summary>
    /// 消す削除の記録の ID（90 日たったもの、編集が新しくて戻ったもの）。
    /// </summary>
    public IReadOnlyCollection<Guid> RemovedDeletedRouletteIds
    {
        get;
        init;
    } = [];
}
