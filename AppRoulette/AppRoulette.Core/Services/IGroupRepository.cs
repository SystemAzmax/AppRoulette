namespace AppRoulette.Services;

using AppRoulette.Models;
using AppRoulette.Sync;

/// <summary>
/// ルーレットグループ（リスト）へのデータアクセスを定義するインターフェースです。
/// </summary>
public interface IGroupRepository
{
    /// <summary>
    /// 削除していないグループ一覧を、表示順（<c>SortOrder</c>、<c>CreatedAt</c>、
    /// <c>Uuid</c> の順）で非同期に取得します。アイテムは含みません。
    /// </summary>
    /// <returns>削除していないグループ一覧。</returns>
    Task<IReadOnlyList<RouletteGroup>> GetGroupsAsync();

    /// <summary>
    /// 削除の記録（同期でほかの端末に削除を伝えるもの）を非同期で取得します。
    /// 今の版より前に削除したグループは含みません。
    /// </summary>
    /// <returns>削除の記録の一覧。</returns>
    Task<IReadOnlyList<SyncDeletedRoulette>> GetDeletedGroupsAsync();

    /// <summary>
    /// グループの表示名、「当たったら除外」、並び順、更新日時、更新した端末を
    /// 非同期で保存します。
    /// </summary>
    /// <param name="group">保存するグループ。</param>
    Task SaveGroupAsync(RouletteGroup group);

    /// <summary>
    /// グループとそのアイテムを、1 つのトランザクションで保存します。
    /// 番号が 0 のグループは追加し、<see cref="RouletteGroup.Id"/> に番号を入れます。
    /// アイテムは、渡した一覧で置き換えます。
    /// </summary>
    /// <param name="group">保存するグループ。</param>
    /// <param name="items">保存するアイテム一覧。</param>
    Task SaveGroupWithItemsAsync(
        RouletteGroup group,
        IReadOnlyList<RouletteItem> items);

    /// <summary>
    /// 指定されたグループを削除の記録にし、そのアイテムを消します。
    /// </summary>
    /// <param name="groupId">削除するグループの識別子。</param>
    /// <param name="deletedAt">削除した日時。</param>
    /// <param name="deletedBy">削除した端末の ID。</param>
    Task DeleteGroupAsync(
        int groupId,
        DateTimeOffset deletedAt,
        Guid deletedBy);

    /// <summary>
    /// 指定されたグループの並び順、更新日時、更新した端末を非同期で保存します。
    /// 並べ替えで値が変わったグループだけを渡します。
    /// </summary>
    /// <param name="groups">保存するグループ一覧。</param>
    Task SaveGroupOrderAsync(IReadOnlyList<RouletteGroup> groups);

    /// <summary>
    /// 同期で合わせた結果を、1 つのトランザクションで保存します。
    /// 追加したグループには <see cref="RouletteGroup.Id"/> に番号を入れます。
    /// </summary>
    /// <param name="changes">保存する変更。</param>
    Task ApplySyncChangesAsync(SyncLocalChanges changes);
}
