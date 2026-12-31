namespace AppRoulette.Services;

using AppRoulette.Sync;

/// <summary>
/// この端末で回した結果（履歴）と、履歴を消した日時を保存する場所です。
/// ほかの端末の結果は、同期フォルダーから読むので、ここには保存しません。
/// </summary>
public interface IHistoryRepository
{
    /// <summary>
    /// この端末で回した結果を、古い順に非同期で取得します。
    /// </summary>
    /// <returns>回した結果の一覧。</returns>
    Task<IReadOnlyList<SyncSpinResult>> GetResultsAsync();

    /// <summary>
    /// 回した結果を 1 件、非同期で追加します。
    /// </summary>
    /// <param name="result">追加する結果。</param>
    Task AddResultAsync(SyncSpinResult result);

    /// <summary>
    /// 指定した ID の結果を非同期で消します。無い ID は無視します。
    /// </summary>
    /// <param name="ids">消す結果の ID。</param>
    Task DeleteResultsAsync(IReadOnlyCollection<Guid> ids);

    /// <summary>
    /// 履歴を消した日時を非同期で取得します（<c>shared/sync-format.md</c> 2.4）。
    /// </summary>
    /// <returns>履歴を消した日時。一度も消していなければ <c>null</c>。</returns>
    Task<DateTimeOffset?> GetClearedAtAsync();

    /// <summary>
    /// この端末の結果をすべて消し、履歴を消した日時を非同期で保存します。
    /// すでに保存している日時のほうが新しい場合は、そちらを残します。
    /// </summary>
    /// <param name="clearedAt">履歴を消した日時。</param>
    Task ClearAsync(DateTimeOffset clearedAt);

    /// <summary>
    /// 履歴を消した日時だけを非同期で保存します（ほかの端末で消したとき）。
    /// すでに保存している日時のほうが新しい場合は、そちらを残します。
    /// この端末の結果は消しません。
    /// </summary>
    /// <param name="clearedAt">履歴を消した日時。</param>
    Task SaveClearedAtAsync(DateTimeOffset clearedAt);

    /// <summary>
    /// 保存している、履歴を消した日時を非同期で忘れます（同期を始めるとき）。
    /// この端末の結果は消しません。
    /// </summary>
    Task ForgetClearedAtAsync();
}
