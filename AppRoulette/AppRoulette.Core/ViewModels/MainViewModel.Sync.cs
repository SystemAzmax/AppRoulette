using AppRoulette.Models;
using AppRoulette.Resources;
using AppRoulette.Services;
using AppRoulette.Sync;

namespace AppRoulette.ViewModels;

/// <summary>
/// 同期フォルダー（OneDrive の <c>Apps\AppRoulette\sync</c>。「Apps」は言語によって
/// 「アプリ」などになる。または
/// iCloud Drive の <c>iCloud~com~systemazmax~AppRoulette\sync</c>）との同期
/// （<c>shared/sync-format.md</c> 3 章）。
/// 同期のたびに、端末の中のリストと履歴を同期フォルダーのファイルと合わせ、
/// 変わったファイルだけを書きます。
/// </summary>
public partial class MainViewModel
{
    /// <summary>
    /// リストを変えてから同期するまで待つ時間（ミリ秒）。
    /// 続けて変えたときに、まとめて書くためです。
    /// </summary>
    private const int SYNC_DEBOUNCE_MS = 2000;

    /// <summary>
    /// 同期フォルダー。同期しないとき・同期先のフォルダーが無いときは <c>null</c>。
    /// <see cref="_syncLocationResolver"/> があるときは、同期のたびに求め直します。
    /// </summary>
    private SyncFolder? _syncFolder;

    /// <summary>
    /// <see cref="_syncFolder"/> がある、OneDrive のすぐ下のフォルダーの名前。
    /// OneDrive でなければ <c>null</c>。
    /// </summary>
    private string? _oneDriveFolderName;

    /// <summary>同期先から同期フォルダーを求める処理。同期先を選べないときは <c>null</c>。</summary>
    private readonly ISyncLocationResolver? _syncLocationResolver;

    /// <summary>同期を同時に 2 つ動かさないための門。</summary>
    private readonly SemaphoreSlim _syncGate = new(1, 1);

    /// <summary>端末の中に覚えておく、同期のための値（2.6）。</summary>
    private SyncDeviceState? _syncState;

    /// <summary>変更のあとの同期を待っている間の取り消し。</summary>
    private CancellationTokenSource? _syncDebounceCts;

    /// <summary>リストを読み終えたか（読む前は同期しない）。</summary>
    private bool _isLoaded;

    /// <summary>同期の途中に、もう一度同期を求められたか。</summary>
    private bool _isSyncRequestedWhileRunning;

    /// <summary>
    /// 初めての同期の合わせ方（3.3）を「あとで」にしたか。
    /// この間は自動では同期せず、「今すぐ同期」でまた聞きます。
    /// </summary>
    private bool _isSyncStartPostponed;

    /// <summary>
    /// 次の同期で、消された可能性があるリスト（3.5）を見つけたら聞くか。
    /// 起動したとき・前面に戻ったとき・「今すぐ同期」で立て、
    /// 変えたあとと決まった間隔の同期では立てません（Apple 版と同じ）。
    /// </summary>
    private bool _asksAboutPendingInNextRun;

    /// <summary>
    /// 同期の欄を出すかどうかを取得します。同期先を選べるとき、
    /// または同期フォルダーを渡されたときは <c>true</c>。
    /// </summary>
    public bool IsSyncAvailable =>
        _syncLocationResolver is not null || _syncFolder is not null;

    /// <summary>
    /// 同期先を選べるかどうかを取得します。
    /// </summary>
    public bool IsSyncTargetSelectable => _syncLocationResolver is not null;

    /// <summary>
    /// 同期先（OneDrive・iCloud Drive）を取得・設定します。
    /// 変えると、端末の中に覚えている同期の値（見たことがある ID など）を空にし、
    /// 初めての同期と同じ始め方（3.3）で同期し直します。端末の中のデータは消しません。
    /// </summary>
    public SyncTarget SyncTarget
    {
        get => _syncState?.Target ?? SyncTarget.OneDrive;
        set
        {
            if (value == SyncTarget)
            {
                return;
            }

            _ = ChangeSyncTargetAsync(value);
        }
    }

    /// <summary>
    /// 起動したとき（リストを読んだあと）に呼びます。
    /// 古い版の同期フォルダーがあれば一度だけ知らせてから、同期フォルダーと合わせます。
    /// </summary>
    /// <returns>同期し終えたときに完了するタスク。</returns>
    public async Task SyncOnLaunchAsync()
    {
        await ShowLegacySyncNoticeOnceAsync();
        await SyncWithFolderAsync(isUserRequest: false, asksAboutPending: true);
    }

    /// <summary>
    /// ウィンドウが前面に戻ったときに、同期フォルダーと合わせます。
    /// </summary>
    /// <returns>同期し終えたときに完了するタスク。</returns>
    public Task SyncOnActivatedAsync() =>
        SyncWithFolderAsync(isUserRequest: false, asksAboutPending: true);

    /// <summary>
    /// ウィンドウが前面にいる間の決まった間隔で、同期フォルダーと合わせます
    /// （ほかの端末の変更を読むため。3.4）。
    /// 初めての同期の合わせ方を「あとで」にしている間は何もしません。
    /// </summary>
    /// <returns>同期し終えたときに完了するタスク。</returns>
    public Task SyncInBackgroundAsync() =>
        SyncWithFolderAsync(isUserRequest: false, asksAboutPending: false);

    /// <summary>
    /// 「今すぐ同期」：同期フォルダーと合わせます。
    /// </summary>
    private Task SyncAllAsync() =>
        SyncWithFolderAsync(isUserRequest: true, asksAboutPending: true);

    /// <summary>
    /// 同期先の同期フォルダーを求め直します。使えないときは、わけを同期の状態に出します。
    /// iCloud Drive のフォルダーは、Apple 版で同期をオンにすると後からできるので、
    /// 同期のたびに確かめます（フォルダーは作りません。7 章）。
    /// </summary>
    /// <returns>同期フォルダー。使えないときは <c>null</c>。</returns>
    private SyncFolder? ResolveSyncFolder()
    {
        if (_syncLocationResolver is null)
        {
            return _syncFolder;
        }

        var location = _syncLocationResolver.Resolve(SyncTarget);
        _syncFolder = location.Folder;
        _oneDriveFolderName = location.OneDriveFolderName;
        if (location.Folder is null)
        {
            SyncStatusText = location.Issue switch
            {
                SyncLocationIssue.ICloudDriveNotFound =>
                    CoreStrings.SyncStatus_ICloudDriveNotFound,
                SyncLocationIssue.ICloudContainerNotFound =>
                    CoreStrings.SyncStatus_ICloudFolderNotFound,
                _ => CoreStrings.SyncStatus_OneDriveNotFound,
            };
        }

        return location.Folder;
    }

    /// <summary>
    /// 同期先を変えます。同期の途中なら、終わるのを待ってから変えます。
    /// 見たことがある ID・保留中の ID・最後に同期した日時を空にし（2.6）、
    /// 新しい同期先と初めての同期の始め方（3.3）で合わせます。
    /// 端末の中のリストと履歴はそのまま残します。
    /// </summary>
    /// <param name="target">新しい同期先。</param>
    /// <returns>変えて同期し終えたときに完了するタスク。</returns>
    public async Task ChangeSyncTargetAsync(SyncTarget target)
    {
        _syncDebounceCts?.Cancel();
        await _syncGate.WaitAsync();
        try
        {
            var state = _syncState ??= new SyncDeviceState
            {
                DeviceId = _deviceId,
            };
            if (state.Target == target)
            {
                return;
            }

            state.Target = target;
            _isSyncStartPostponed = false;
            _syncFolder = null;
            OnPropertyChanged(nameof(SyncTarget));
            SyncStatusText = CoreStrings.SyncStatus_Ready;
            await ForgetSyncedFolderAsync(state);
        }
        finally
        {
            _syncGate.Release();
        }

        await SyncWithFolderAsync(isUserRequest: true, asksAboutPending: true);
    }

    /// <summary>
    /// OneDrive の同期フォルダーが、前に同期したときと違うフォルダーに替わっていたら
    /// （「Apps」から「アプリ」など）、同期先を変えたときと同じく始め方（3.3）からやり直します。
    /// そのまま合わせると、新しいフォルダーに無いリストを、ほかの端末で消されたものと扱うためです。
    /// </summary>
    /// <returns>確かめ終えたときに完了するタスク。</returns>
    private async Task RestartIfOneDriveFolderChangedAsync()
    {
        var state = _syncState ??= new SyncDeviceState
        {
            DeviceId = _deviceId,
        };
        if (_oneDriveFolderName is not { } name
            || string.Equals(
                state.OneDriveFolderName,
                name,
                StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        state.OneDriveFolderName = name;
        await ForgetSyncedFolderAsync(state);
    }

    /// <summary>
    /// 前の同期フォルダーについて覚えている値（見たことがある ID・保留中の ID・
    /// 最後に同期した日時）を空にして保存します（2.6）。端末の中のデータは消しません。
    /// </summary>
    /// <param name="state">端末の中に覚えている同期の値。</param>
    /// <returns>保存し終えたときに完了するタスク。</returns>
    private async Task ForgetSyncedFolderAsync(SyncDeviceState state)
    {
        state.Bookkeeping = new SyncBookkeeping();
        state.LastSyncedAt = null;

        // 前の同期フォルダーで読んだ、ほかの端末の履歴は出さない
        History.SetOtherDeviceFiles([]);
        RefreshHistory();
        if (_deviceStateStore is null)
        {
            return;
        }

        try
        {
            await _deviceStateStore.SaveAsync(state);
        }
        catch (Exception ex)
        {
            // 保存できなくても、この起動の間は新しい同期フォルダーで動く
            ApplicationLogger.LogError("同期先の保存", ex);
        }
    }

    /// <summary>
    /// 少し待ってから同期するよう予約します（3.4 の「変えたとき」「回したとき」）。
    /// 待っている間にまた呼ばれたら、そこから待ち直します。
    /// </summary>
    private void RequestSync()
    {
        if (!IsSyncAvailable)
        {
            return;
        }

        _syncDebounceCts?.Cancel();
        var cts = new CancellationTokenSource();
        _syncDebounceCts = cts;
        _ = SyncAfterDebounceAsync(cts.Token);
    }

    /// <summary>
    /// 決まった時間待ってから同期します。待っている間に取り消されたら同期しません。
    /// </summary>
    /// <param name="cancellationToken">取り消し。</param>
    private async Task SyncAfterDebounceAsync(
        CancellationToken cancellationToken)
    {
        try
        {
            await Task.Delay(
                TimeSpan.FromMilliseconds(SYNC_DEBOUNCE_MS),
                _timeProvider,
                cancellationToken);
        }
        catch (OperationCanceledException)
        {
            return;
        }

        await SyncWithFolderAsync(
            isUserRequest: false,
            asksAboutPending: false);
    }

    /// <summary>
    /// 同期フォルダーと合わせます。同期の途中に求められたときは、
    /// 終わってからもう一度合わせます。
    /// </summary>
    /// <param name="isUserRequest">「今すぐ同期」を押したときは <c>true</c>。</param>
    /// <param name="asksAboutPending">
    /// 消された可能性があるリストを見つけたら聞くときは <c>true</c>。
    /// </param>
    private async Task SyncWithFolderAsync(
        bool isUserRequest,
        bool asksAboutPending)
    {
        if (!IsSyncAvailable || !_isLoaded)
        {
            return;
        }

        if (isUserRequest)
        {
            _isSyncStartPostponed = false;
        }
        else if (_isSyncStartPostponed)
        {
            return;
        }

        _asksAboutPendingInNextRun |= asksAboutPending;
        if (!await _syncGate.WaitAsync(0))
        {
            _isSyncRequestedWhileRunning = true;
            return;
        }

        try
        {
            do
            {
                _isSyncRequestedWhileRunning = false;
                var asks = _asksAboutPendingInNextRun;
                _asksAboutPendingInNextRun = false;
                if (ResolveSyncFolder() is not { } folder)
                {
                    break;
                }

                await RestartIfOneDriveFolderChangedAsync();
                await SyncOnceAsync(folder, asks);
            }
            while (_isSyncRequestedWhileRunning && !_isSyncStartPostponed);
        }
        finally
        {
            _syncGate.Release();
        }
    }

    /// <summary>
    /// 同期フォルダーと 1 回合わせ、結果を同期の状態に出します。
    /// </summary>
    /// <param name="folder">同期フォルダー。</param>
    /// <param name="asksAboutPending">
    /// 消された可能性があるリストを見つけたら聞くときは <c>true</c>。
    /// </param>
    private async Task SyncOnceAsync(SyncFolder folder, bool asksAboutPending)
    {
        SyncStatusText = CoreStrings.SyncStatus_Syncing;
        try
        {
            // 保存待ちの編集は、更新日時を付けてから合わせる
            await FlushPendingItemSavesAsync();

            await folder.PrepareAsync();
            var remote = await folder.ReadRoulettesAsync();
            var remoteHistory = await folder.ReadHistoryFilesAsync();
            var remoteCleared = await folder.ReadHistoryClearedAsync();
            var deleted = await _groupRepository.GetDeletedGroupsAsync();
            var state = _syncState ??= new SyncDeviceState
            {
                DeviceId = _deviceId,
            };

            var merged = await MergeWithFolderAsync(remote, deleted, state);
            if (merged is null)
            {
                SyncStatusText = CoreStrings.SyncStatus_Ready;
                return;
            }

            var (result, snapshot, mode) = merged.Value;
            if (mode is not null)
            {
                // 3.3：始める前に消した日時は引き継がない。このあとに消したものは、
                // 始めたあとに消したものとして、ほかの端末にも伝える
                await History.ForgetClearedAtAsync();
            }

            await ApplyMergeResultAsync(result, deleted, snapshot);
            if (mode == SyncStartMode.UseRemote)
            {
                // 3.3「同期先のデータを使う」：この端末の履歴も捨てる
                await History.DiscardOwnResultsAsync();
            }

            foreach (var record in result.Writes)
            {
                await folder.WriteRouletteAsync(record);
            }

            foreach (var id in result.Removals)
            {
                await folder.RemoveRouletteAsync(id);
            }

            var bookkeeping = result.Bookkeeping;
            if (asksAboutPending && bookkeeping.PendingIds.Count > 0)
            {
                bookkeeping = await ResolvePendingAsync(
                    folder,
                    result.Library.DeletedRoulettes,
                    bookkeeping,
                    state.LastSyncedAt);
            }

            await SyncHistoryAsync(folder, remoteHistory, remoteCleared);

            state.Bookkeeping = bookkeeping;
            state.LastSyncedAt = Now();
            if (_deviceStateStore is not null)
            {
                await _deviceStateStore.SaveAsync(state);
            }

            SyncStatusText = CoreStrings.SyncStatus_Synced;
        }
        catch (SyncFormatException ex)
        {
            ApplicationLogger.LogError("同期フォルダーの確認", ex);
            SyncStatusText = ex.Kind switch
            {
                SyncReadErrorKind.NewerFormatVersion =>
                    CoreStrings.SyncStatus_NeedsUpdate,
                SyncReadErrorKind.NotAppRouletteFolder =>
                    CoreStrings.SyncStatus_NotAppFolder,
                _ => CoreStrings.SyncStatus_Failed,
            };
        }
        catch (Exception ex)
        {
            // 同期できなくても、端末の中のデータでそのまま使える
            ApplicationLogger.LogError("同期", ex);
            SyncStatusText = CoreStrings.SyncStatus_Failed;
        }
    }

    /// <summary>
    /// 端末の中のリストを、同期フォルダーのものと合わせます。
    /// 初めての同期で、両方にリストがあるときは、合わせ方を利用者に選んでもらいます（3.3）。
    /// </summary>
    /// <param name="remote">同期フォルダーから読んだもの。</param>
    /// <param name="deleted">端末の中の削除の記録。</param>
    /// <param name="state">端末の中に覚えている同期の値。</param>
    /// <returns>
    /// 合わせた結果、合わせる前のリストの中身、初めての同期の合わせ方。
    /// 合わせ方を「あとで」にしたときは <c>null</c>。
    /// </returns>
    private async Task<(
        SyncMergeResult Result,
        Dictionary<Guid, byte[]> Snapshot,
        SyncStartMode? Mode)?> MergeWithFolderAsync(
        SyncRemoteRoulettes remote,
        IReadOnlyList<SyncDeletedRoulette> deleted,
        SyncDeviceState state)
    {
        // 読み込んでいる間に回し始めていたら、止まってから合わせる
        await WaitForSpinEndAsync();

        SyncStartMode? mode = null;
        if (IsFirstSync(state))
        {
            mode = SyncStartMode.Merge;
            var remoteCount = remote.Records.Values.Count(r => !r.IsDeleted);
            if (GroupList.Count > 0 && remoteCount > 0)
            {
                mode = await ChooseSyncStartModeAsync(remoteCount);
                if (mode is null)
                {
                    _isSyncStartPostponed = true;
                    return null;
                }
            }
        }

        // 読み込みや選択の間に変えたものにも、更新日時を付けてから合わせる
        // （古い更新日時のままだと、同期フォルダーの前の内容に負けて元に戻る）
        await FlushPendingItemSavesAsync();

        // 合わせる直前の端末の中を使う（選ぶ間に変えたものも含める）
        var snapshot = TakeSnapshot();
        var library = CreateLibrary(deleted);
        var result = mode is { } startMode
            ? SyncMerge.StartSync(startMode, library, remote, _deviceId, Now())
            : SyncMerge.MergeRoulettes(
                library, remote, state.Bookkeeping, _deviceId, Now());
        return (result, snapshot, mode);
    }

    /// <summary>
    /// 初めての同期かどうかを調べます（同期したことも、同期フォルダーを見たこともない）。
    /// </summary>
    /// <param name="state">端末の中に覚えている同期の値。</param>
    /// <returns>初めてなら <c>true</c>。</returns>
    private static bool IsFirstSync(SyncDeviceState state) =>
        state.LastSyncedAt is null
        && state.Bookkeeping.SeenIds.Count == 0
        && state.Bookkeeping.PendingIds.Count == 0;

    /// <summary>
    /// この PC で履歴やリストを消すと、同期しているほかの端末からも消えるかどうかを取得します
    /// （消す前の確認の文に使います）。同期を始める前（3.3）は <c>false</c> です。
    /// 始める前に消した履歴は、ほかの端末に伝わりません（2.4）。始める前に消したリストが伝わるのは、
    /// 「合わせる」で始めた同期先に同じリストがあるときだけで、消すときには分かりません。
    /// </summary>
    private bool DeletesOnAllDevices =>
        IsSyncAvailable && _syncState is { } state && !IsFirstSync(state);

    /// <summary>
    /// 初めての同期の合わせ方を、利用者に選んでもらいます（3.3）。
    /// どちらかのデータが消える合わせ方は、もう一度確かめます。
    /// やめたら、合わせ方を選ぶところに戻ります。
    /// ダイアログを出せないときは「合わせる」にします。
    /// </summary>
    /// <param name="remoteCount">同期フォルダーにあるリストの数。</param>
    /// <returns>選んだ合わせ方。「あとで」なら <c>null</c>。</returns>
    private async Task<SyncStartMode?> ChooseSyncStartModeAsync(int remoteCount)
    {
        if (_dialogService is null)
        {
            return SyncStartMode.Merge;
        }

        var modes = new[]
        {
            SyncStartMode.Merge,
            SyncStartMode.UseRemote,
            SyncStartMode.UseLocal,
        };
        while (true)
        {
            var index = await _dialogService.ChooseAsync(
                CoreStrings.SyncStart_Title,
                Text.Format(
                    CoreStrings.SyncStart_MessageFormat,
                    GroupList.Count,
                    remoteCount),
                [
                    CoreStrings.SyncStart_Merge,
                    CoreStrings.SyncStart_UseRemote,
                    CoreStrings.SyncStart_UseLocal,
                ],
                CoreStrings.SyncStart_ConfirmButton,
                CoreStrings.SyncStart_LaterButton);
            if (index is not { } i || i < 0 || i >= modes.Length)
            {
                return null;
            }

            var mode = modes[i];
            if (mode == SyncStartMode.Merge
                || await ConfirmSyncStartModeAsync(mode))
            {
                return mode;
            }
        }
    }

    /// <summary>
    /// どちらかのデータが消える合わせ方を、もう一度確かめます。
    /// </summary>
    /// <param name="mode">「同期先のデータを使う」か「この PC のデータを使う」。</param>
    /// <returns>続けるなら <c>true</c>。</returns>
    private Task<bool> ConfirmSyncStartModeAsync(SyncStartMode mode)
    {
        var useRemote = mode == SyncStartMode.UseRemote;
        return _dialogService!.ConfirmAsync(
            useRemote
                ? CoreStrings.SyncStart_UseRemoteConfirmTitle
                : CoreStrings.SyncStart_UseLocalConfirmTitle,
            Text.Format(
                useRemote
                    ? CoreStrings.SyncStart_UseRemoteConfirmMessageFormat
                    : CoreStrings.SyncStart_UseLocalConfirmMessageFormat,
                GroupList.Count),
            useRemote
                ? CoreStrings.SyncStart_UseRemote
                : CoreStrings.SyncStart_UseLocal);
    }

    /// <summary>
    /// 合わせた結果を、端末の中（データベースと画面のリスト）に反映します。
    /// 合わせている間に利用者が変えたリストは、画面の内容を残して保存し直します。
    /// </summary>
    /// <param name="result">合わせた結果。</param>
    /// <param name="deleted">合わせる前の削除の記録。</param>
    /// <param name="snapshot">合わせる前のリストの中身（ID ごと）。</param>
    private async Task ApplyMergeResultAsync(
        SyncMergeResult result,
        IReadOnlyList<SyncDeletedRoulette> deleted,
        IReadOnlyDictionary<Guid, byte[]> snapshot)
    {
        var current = GroupList.ToDictionary(group => group.Uuid);
        var newGroups = new List<RouletteGroup>();
        var updates = new List<(RouletteGroup Group, SyncRoulette Roulette)>();
        var savedGroups = new List<RouletteGroup>();
        foreach (var roulette in result.Library.Roulettes)
        {
            if (!current.TryGetValue(roulette.Id, out var group))
            {
                var added = SyncRouletteMapper.ToGroup(roulette);
                newGroups.Add(added);
                savedGroups.Add(added);
            }
            else if (!snapshot.TryGetValue(roulette.Id, out var encoded)
                || !encoded.AsSpan().SequenceEqual(
                    SyncFormat.EncodeRoulette(roulette)))
            {
                var copy = SyncRouletteMapper.ToGroup(roulette);
                copy.Id = group.Id;
                savedGroups.Add(copy);
                updates.Add((group, roulette));
            }
        }

        // 合わせる前にあったリストのうち、結果に無いものを消す
        // （合わせている間に作ったリストは消さない）
        var liveIds = result.Library.Roulettes.Select(r => r.Id).ToHashSet();
        var removed = GroupList
            .Where(group => snapshot.ContainsKey(group.Uuid)
                && !liveIds.Contains(group.Uuid))
            .ToList();

        var keptTombstones = result.Library.DeletedRoulettes
            .ToDictionary(d => d.Id);
        var deletedBefore = deleted.ToDictionary(d => d.Id);
        await _groupRepository.ApplySyncChangesAsync(new SyncLocalChanges
        {
            SavedGroups = savedGroups,
            RemovedGroupIds = removed.Select(group => group.Uuid).ToList(),
            SavedDeletedRoulettes = keptTombstones.Values
                .Where(d => !deletedBefore.TryGetValue(d.Id, out var old)
                    || !SyncFormat.EncodeRoulette(old).AsSpan()
                        .SequenceEqual(SyncFormat.EncodeRoulette(d)))
                .ToList(),
            RemovedDeletedRouletteIds = deletedBefore.Keys
                .Where(id => !keptTombstones.ContainsKey(id))
                .ToList(),
        });

        await ApplyToGroupListAsync(newGroups, updates, removed, snapshot);
    }

    /// <summary>
    /// 合わせた結果を、画面のリストの一覧に反映します。
    /// </summary>
    /// <param name="newGroups">足すリスト（保存して番号を振ったもの）。</param>
    /// <param name="updates">中身を置き換えるリストと、置き換える内容。</param>
    /// <param name="removed">消すリスト。</param>
    /// <param name="snapshot">合わせる前のリストの中身（ID ごと）。</param>
    private async Task ApplyToGroupListAsync(
        IReadOnlyList<RouletteGroup> newGroups,
        IReadOnlyList<(RouletteGroup Group, SyncRoulette Roulette)> updates,
        IReadOnlyList<RouletteGroup> removed,
        IReadOnlyDictionary<Guid, byte[]> snapshot)
    {
        var selected = SelectedGroup;
        var selectedIndex = selected is null ? -1 : GroupList.IndexOf(selected);

        // 取り込むと今の名前が変わることがあるので、その前に調べる
        var isTypingName = IsTypingGroupName();

        // 足したリストが、消したリストの番号を使い回すことがあるので、
        // 足したリストを覚える前に、消したリストの記録を消す
        foreach (var group in removed)
        {
            CancelPendingItemSave(group.Id);
            ForgetSaveState(group.Id);
        }

        var isSelectedUpdated = false;
        foreach (var (group, roulette) in updates)
        {
            var before = snapshot[group.Uuid];
            if (!before.AsSpan().SequenceEqual(EncodeGroup(group)))
            {
                // 合わせている間に利用者が変えた：画面の内容を保存し直し、次の同期で合わせる
                await ResaveGroupAsync(group);
                continue;
            }

            CancelPendingItemSave(group.Id);
            SyncRouletteMapper.Apply(roulette, group);
            MarkSaved(group.Id, ItemsKey(group.Items));
            isSelectedUpdated |= ReferenceEquals(group, selected);
        }

        foreach (var group in newGroups)
        {
            MarkSaved(group.Id, ItemsKey(group.Items));
            GroupList.Add(group);
        }

        foreach (var group in removed)
        {
            GroupList.Remove(group);
        }

        var isSelectedKept = selected is not null
            && GroupList.Contains(selected);
        RunWhileReselecting(
            isSelectedKept ? selected : null,
            isTypingName,
            () =>
            {
                SortGroupList();
                SelectGroupAfterSync(
                    selected,
                    selectedIndex,
                    isSelectedUpdated);
            });
        UpdateGroupCommandStates();
        foreach (var group in removed)
        {
            await RemoveHistoryOfSafelyAsync(group.Uuid);
        }
    }

    /// <summary>
    /// 合わせた結果を反映したあと、前に選んでいたリストを選び直します。
    /// そのリストが消えたときは、同じ位置のリストを選びます。
    /// </summary>
    /// <param name="selected">反映する前に選んでいたリスト。</param>
    /// <param name="selectedIndex">反映する前の、選んでいた位置。</param>
    /// <param name="isSelectedUpdated">
    /// 選んでいたリストの中身を置き換えたかどうか。
    /// </param>
    private void SelectGroupAfterSync(
        RouletteGroup? selected,
        int selectedIndex,
        bool isSelectedUpdated)
    {
        if (selected is not null && GroupList.Contains(selected))
        {
            // 並べ替えで選択が外れても、同じリストを選び直す
            if (!ReferenceEquals(SelectedGroup, selected))
            {
                SelectedGroup = selected;
            }
            else if (isSelectedUpdated)
            {
                OnSelectedGroupChanged(selected);
            }
        }
        else if (GroupList.Count > 0)
        {
            SelectedGroup = GroupList[
                Math.Clamp(selectedIndex, 0, GroupList.Count - 1)];
        }
        else
        {
            SelectedGroup = null;
        }
    }

    /// <summary>
    /// リストの一覧を、表示の順（2.2 の並び順）に並べ直します。
    /// </summary>
    private void SortGroupList()
    {
        var ordered = GroupList
            .Select(group =>
                (Group: group, Roulette: SyncRouletteMapper.ToSync(group)))
            .ToList();
        ordered.Sort((x, y) =>
            SyncMerge.CompareDisplayOrder(x.Roulette, y.Roulette));
        for (var i = 0; i < ordered.Count; i++)
        {
            var index = GroupList.IndexOf(ordered[i].Group);
            if (index != i)
            {
                GroupList.Move(index, i);
            }
        }
    }

    /// <summary>
    /// 画面のリストの内容を、この端末の新しい変更として保存し直します。
    /// 合わせている間に利用者が変えたリストを、同期の結果で上書きしたままにしないためです。
    /// 更新日時も進めて、次の同期で同期フォルダーの内容に負けないようにします。
    /// </summary>
    /// <param name="group">保存し直すリスト。</param>
    private async Task ResaveGroupAsync(RouletteGroup group)
    {
        Stamp(group, Now());
        MarkUnsaved(group);
        await SavePendingItemsAsync(group);
    }

    /// <summary>
    /// 履歴を同期フォルダーと合わせます（3.2、2.4）。
    /// ほかの端末で履歴を消していれば取り込み、同期を始めたあとにこの端末で消していれば
    /// <c>history-cleared.json</c> を書きます。自分の履歴ファイルは、
    /// 中身が変わったときだけ書きます。
    /// </summary>
    /// <param name="folder">同期フォルダー。</param>
    /// <param name="remoteHistory">同期フォルダーの履歴ファイル。</param>
    /// <param name="remoteCleared">同期フォルダーの、履歴を消した日時。</param>
    private async Task SyncHistoryAsync(
        SyncFolder folder,
        SyncRemoteHistory remoteHistory,
        SyncHistoryCleared remoteCleared)
    {
        var liveIds = LiveRouletteIds();
        await History.ApplyClearedAtAsync(remoteCleared.ClearedAt, liveIds);

        // 開けなかったら、同期フォルダーの日時のほうが新しいかもしれないので、今回は書かない
        if (remoteCleared.IsReadable
            && History.ClearedAt is { } clearedAt
            && (remoteCleared.ClearedAt is not { } remoteValue
                || SyncTimestamp.ToMilliseconds(clearedAt)
                    > SyncTimestamp.ToMilliseconds(remoteValue)))
        {
            await folder.WriteHistoryClearedAsync(clearedAt);
        }

        var ownFile = History.CreateOwnFile(_deviceId, liveIds);
        var remoteOwnFile = remoteHistory.Files
            .FirstOrDefault(file => file.DeviceId == _deviceId);
        var shouldWrite = remoteOwnFile is null
            ? ownFile.Results.Count > 0
            : !SyncFormat.EncodeHistory(ownFile).AsSpan()
                .SequenceEqual(SyncFormat.EncodeHistory(remoteOwnFile));
        if (shouldWrite)
        {
            await folder.WriteHistoryAsync(ownFile);
        }

        History.SetOtherDeviceFiles(
            remoteHistory.Files, remoteHistory.UnreadableIds);
        RefreshHistory();
    }

    /// <summary>
    /// まだ保存していない変更を、待たずに保存します。
    /// 保存すると更新日時が付くので、合わせるときにこの端末の変更として扱えます。
    /// 保存できなくても更新日時は付き、変更を同期フォルダーに残せるので、
    /// 同期は続けます。
    /// </summary>
    private async Task FlushPendingItemSavesAsync()
    {
        foreach (var group in GetUnsavedGroups())
        {
            // 前に失敗したままで、そのあと変えていないものは、もう知らせてある
            var isReported = _unsavedItemsKeys.ContainsKey(group.Id)
                && !_saveDebounceTokens.ContainsKey(group.Id);
            try
            {
                await SavePendingItemsAsync(group);
            }
            catch (Exception ex) when (isReported)
            {
                ApplicationLogger.LogError("保存に失敗したリストの保存", ex);
            }
            catch (Exception ex)
            {
                ReportPendingSaveFailure(group, ex);
            }
        }
    }

    /// <summary>
    /// ルーレットが回っていれば、止まるまで待ちます。
    /// 回っている間に盤面のリストを変えたり、ダイアログを出したりしないためです。
    /// </summary>
    /// <returns>回っていないときに完了するタスク。</returns>
    private async Task WaitForSpinEndAsync()
    {
        while (_spinCompletion is { } completion)
        {
            await completion.Task;
        }
    }

    /// <summary>
    /// 今のリストの中身を、ID ごとに取っておきます
    /// （合わせている間に利用者が変えたかを、あとで比べるため）。
    /// </summary>
    /// <returns>ID ごとの、同期のファイルと同じ形の中身。</returns>
    private Dictionary<Guid, byte[]> TakeSnapshot() =>
        GroupList.ToDictionary(group => group.Uuid, EncodeGroup);

    /// <summary>
    /// 今のリストと削除の記録から、合わせる処理に渡すものを作ります。
    /// </summary>
    /// <param name="deleted">端末の中の削除の記録。</param>
    /// <returns>端末の中のルーレットと削除の記録。</returns>
    private SyncLibrary CreateLibrary(
        IReadOnlyList<SyncDeletedRoulette> deleted) => new()
    {
        Roulettes = GroupList.Select(SyncRouletteMapper.ToSync).ToList(),
        DeletedRoulettes = deleted.ToList(),
    };

    /// <summary>
    /// リストを、同期のファイルと同じ形の中身にします（変わったかを比べるため）。
    /// </summary>
    /// <param name="group">リスト。</param>
    /// <returns>同期のファイルの中身。</returns>
    private static byte[] EncodeGroup(RouletteGroup group) =>
        SyncFormat.EncodeRoulette(SyncRouletteMapper.ToSync(group));
}
