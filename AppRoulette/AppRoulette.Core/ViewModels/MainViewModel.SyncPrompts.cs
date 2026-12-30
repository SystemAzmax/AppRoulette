using AppRoulette.Resources;
using AppRoulette.Services;
using AppRoulette.Sync;

namespace AppRoulette.ViewModels;

/// <summary>
/// 同期で利用者に聞くこと・知らせること。
/// 消された可能性があるリストの扱い（<c>shared/sync-format.md</c> 3.5）と、
/// 古い版の同期フォルダー（<c>groups</c>）のお知らせ（6 章）。
/// </summary>
public partial class MainViewModel
{
    /// <summary>「すべて削除する」の選択肢の番号。</summary>
    private const int PENDING_DELETE_ALL_INDEX = 0;

    /// <summary>「すべて戻す」の選択肢の番号。</summary>
    private const int PENDING_RESTORE_ALL_INDEX = 1;

    /// <summary>「1 件ずつ選ぶ」の選択肢の番号。</summary>
    private const int PENDING_CHOOSE_EACH_INDEX = 2;

    /// <summary>
    /// 1 件ずつ選ぶときの選択肢（並びの順）。
    /// 選んだ状態で出す最初の選択肢は、データが消えない「戻す」にします。
    /// </summary>
    private static readonly PendingDecision[] EACH_PENDING_DECISIONS =
    [
        PendingDecision.Restore,
        PendingDecision.Delete,
    ];

    /// <summary>
    /// 消された可能性があるリストを、どうするか利用者に選んでもらい、反映します（3.5）。
    /// 選ばなかったリストは保留のまま、この PC では今までどおり使えます。
    /// </summary>
    /// <param name="folder">同期フォルダー。</param>
    /// <param name="deleted">端末の中の削除の記録（合わせたあとのもの）。</param>
    /// <param name="bookkeeping">合わせたあとの、見た ID と保留中の ID。</param>
    /// <param name="lastSyncedAt">
    /// 前に同期した日時（これより新しく変えたリストに「この PC で変更あり」と出す）。
    /// </param>
    /// <returns>選んだ結果を反映したあとの、見た ID と保留中の ID。</returns>
    private async Task<SyncBookkeeping> ResolvePendingAsync(
        SyncFolder folder,
        IReadOnlyList<SyncDeletedRoulette> deleted,
        SyncBookkeeping bookkeeping,
        DateTimeOffset? lastSyncedAt)
    {
        var library = CreateLibrary(deleted);
        var pending = SyncMerge.PendingRoulettes(
            library,
            bookkeeping,
            lastSyncedAt);
        if (pending.Count == 0)
        {
            return bookkeeping;
        }

        // 同期のファイルを書いている間に回し始めていたら、止まってから聞く
        await WaitForSpinEndAsync();
        var decisions = await ChoosePendingDecisionsAsync(pending);

        // 選んでいる間に求められた同期では、もう一度聞かない
        _asksAboutPendingInNextRun = false;
        if (decisions.Count == 0)
        {
            return bookkeeping;
        }

        // 選んでいる間に変えたリストも含めて、今の端末の中から反映する
        var snapshot = TakeSnapshot();
        var resolved = SyncMerge.ResolvePending(
            decisions,
            CreateLibrary(deleted),
            bookkeeping,
            _deviceId,
            Now());
        await ApplyMergeResultAsync(resolved, deleted, snapshot);
        foreach (var record in resolved.Writes)
        {
            await folder.WriteRouletteAsync(record);
        }

        return resolved.Bookkeeping;
    }

    /// <summary>
    /// 消された可能性があるリストを、どうするか選んでもらいます。
    /// 「すべて削除する」は、もう一度確かめます。やめたら選び直せます。
    /// </summary>
    /// <param name="pending">消された可能性があるリスト（一覧の順）。</param>
    /// <returns>
    /// リストの ID ごとの選択。「あとで」なら空（すべて保留のまま）。
    /// </returns>
    private async Task<Dictionary<Guid, PendingDecision>>
        ChoosePendingDecisionsAsync(IReadOnlyList<PendingRoulette> pending)
    {
        if (_dialogService is null)
        {
            return [];
        }

        var names = string.Join(
            Environment.NewLine,
            pending.Select(p => Text.Format(
                p.ChangedSinceLastSync
                    ? CoreStrings.SyncPending_ChangedNameFormat
                    : CoreStrings.SyncPending_NameFormat,
                p.Roulette.Name)));
        while (true)
        {
            var index = await _dialogService.ChooseAsync(
                CoreStrings.SyncPending_Title,
                Text.Format(
                    CoreStrings.SyncPending_MessageFormat,
                    pending.Count,
                    names),
                [
                    CoreStrings.SyncPending_DeleteAll,
                    CoreStrings.SyncPending_RestoreAll,
                    CoreStrings.SyncPending_ChooseEach,
                ],
                CoreStrings.SyncPending_ConfirmButton,
                CoreStrings.SyncPending_LaterButton);
            switch (index)
            {
                case PENDING_DELETE_ALL_INDEX:
                    if (await _dialogService.ConfirmAsync(
                            CoreStrings.SyncPending_DeleteAllConfirmTitle,
                            Text.Format(
                                CoreStrings
                                    .SyncPending_DeleteAllConfirmMessageFormat,
                                pending.Count),
                            CoreStrings.SyncPending_DeleteAll))
                    {
                        return DecideAll(pending, PendingDecision.Delete);
                    }

                    break;
                case PENDING_RESTORE_ALL_INDEX:
                    return DecideAll(pending, PendingDecision.Restore);
                case PENDING_CHOOSE_EACH_INDEX:
                    return await ChooseEachPendingAsync(pending);
                default:
                    return [];
            }
        }
    }

    /// <summary>
    /// 消された可能性があるリストを、1 件ずつ「戻す／削除する」から選んでもらいます。
    /// 「残りはあとで」を押したら、そこから先のリストは保留のままにします。
    /// </summary>
    /// <param name="pending">消された可能性があるリスト（一覧の順）。</param>
    /// <returns>選んだリストの ID ごとの選択。</returns>
    private async Task<Dictionary<Guid, PendingDecision>>
        ChooseEachPendingAsync(IReadOnlyList<PendingRoulette> pending)
    {
        var decisions = new Dictionary<Guid, PendingDecision>();
        for (var i = 0; i < pending.Count; i++)
        {
            var roulette = pending[i].Roulette;
            var index = await _dialogService!.ChooseAsync(
                Text.Format(
                    CoreStrings.SyncPending_EachTitleFormat,
                    i + 1,
                    pending.Count),
                Text.Format(
                    pending[i].ChangedSinceLastSync
                        ? CoreStrings.SyncPending_EachChangedMessageFormat
                        : CoreStrings.SyncPending_EachMessageFormat,
                    roulette.Name,
                    roulette.Items.Count),
                [
                    CoreStrings.SyncPending_Restore,
                    CoreStrings.SyncPending_Delete,
                ],
                CoreStrings.SyncPending_ConfirmButton,
                CoreStrings.SyncPending_EachLaterButton);
            if (index is not { } chosen
                || chosen < 0
                || chosen >= EACH_PENDING_DECISIONS.Length)
            {
                break;
            }

            decisions[roulette.Id] = EACH_PENDING_DECISIONS[chosen];
        }

        return decisions;
    }

    /// <summary>
    /// すべてのリストに、同じ選択を入れます。
    /// </summary>
    /// <param name="pending">消された可能性があるリスト。</param>
    /// <param name="decision">選択。</param>
    /// <returns>リストの ID ごとの選択。</returns>
    private static Dictionary<Guid, PendingDecision> DecideAll(
        IReadOnlyList<PendingRoulette> pending,
        PendingDecision decision) =>
        pending.ToDictionary(p => p.Roulette.Id, _ => decision);

    /// <summary>
    /// 古い版の同期フォルダー（<c>groups</c>）があれば、一度だけ知らせます（6 章）。
    /// 古い版の PC とは同期しなくなるので、すべての PC を新しい版に上げてもらうためです。
    /// フォルダーがあるかを見るだけで、中身は読みません。
    /// </summary>
    private async Task ShowLegacySyncNoticeOnceAsync()
    {
        if (SyncTarget != SyncTarget.OneDrive)
        {
            return;
        }

        var appFolder = Path.GetDirectoryName(ResolveSyncFolder()?.FolderPath);
        if (_dialogService is null
            || string.IsNullOrEmpty(appFolder)
            || !OneDriveSyncLocation.HasLegacyGroupsFolder(appFolder))
        {
            return;
        }

        try
        {
            if (await _appSettingsRepository.GetLegacySyncNoticeShownAsync())
            {
                return;
            }

            await _dialogService.ShowMessageAsync(
                CoreStrings.LegacySync_Title,
                CoreStrings.LegacySync_Message);
            await _appSettingsRepository.SaveLegacySyncNoticeShownAsync();
        }
        catch (Exception ex)
        {
            // 知らせられなくても、同期はそのまま続ける
            ApplicationLogger.LogError("古い同期フォルダーのお知らせ", ex);
        }
    }
}
