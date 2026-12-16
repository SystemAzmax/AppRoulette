namespace AppRoulette.Sync;

/// <summary>
/// 端末の中と同期フォルダーを合わせます（<c>shared/sync-format.md</c> 3 章）。
/// ファイルは読み書きしない純粋な関数です。
/// 決まりを変えるときは、Apple 版の <c>shared/tools/sync_reference.py</c> と
/// 共通テストケース（<c>sync-merge.json</c>）も同時に直します。
/// </summary>
public static class SyncMerge
{
    /// <summary>削除の記録を残す期間（90 日）。</summary>
    public static readonly TimeSpan TOMBSTONE_RETENTION = TimeSpan.FromDays(90);

    /// <summary>画面に出す履歴の件数。</summary>
    public const int MAX_MERGED_HISTORY_COUNT = 100;

    // ---------------------------------------------------------------
    // ルーレット（3.1）
    // ---------------------------------------------------------------

    /// <summary>
    /// 端末の中と同期フォルダーのルーレットを合わせます（3.1、3.3 の「合わせる」、3.6）。
    /// </summary>
    /// <param name="library">端末の中のルーレットと削除の記録。</param>
    /// <param name="remote">同期フォルダーから読んだもの。</param>
    /// <param name="bookkeeping">前の同期で覚えた ID。</param>
    /// <param name="deviceId">
    /// この端末の ID（<c>updatedBy</c> が無いルーレットを書くときに入れる）。
    /// </param>
    /// <param name="now">今の日時（90 日の判定に使う）。</param>
    /// <returns>合わせた結果。</returns>
    public static SyncMergeResult MergeRoulettes(
        SyncLibrary library,
        SyncRemoteRoulettes remote,
        SyncBookkeeping bookkeeping,
        Guid deviceId,
        DateTimeOffset now)
    {
        var builder = new Builder(library, remote, now);
        var pendingIds = new HashSet<Guid>(bookkeeping.PendingIds);

        foreach (var id in builder.AllIds())
        {
            // 1. 読めなかったファイルのルーレットは、今回は取り込みも書き出しもしない
            if (remote.UnreadableIds.Contains(id))
            {
                continue;
            }

            var local = builder.LocalRecord(id);
            remote.Records.TryGetValue(id, out var remoteRecord);
            if (local is null && remoteRecord is null)
            {
                continue;
            }

            if (local is null)
            {
                // 同期フォルダーにしかない → それを採る
                builder.TakeRemote(remoteRecord!);
            }
            else if (remoteRecord is null)
            {
                MergeLocalOnly(
                    builder, local, bookkeeping, pendingIds, deviceId);
            }
            else
            {
                // 同期フォルダーに現れた保留中の ID は、保留を外してふつうに合わせる
                pendingIds.Remove(id);
                if (PrefersRemote(local, remoteRecord))
                {
                    builder.TakeRemote(remoteRecord);
                }
                else
                {
                    builder.TakeLocal(local, deviceId, remoteRecord);
                }
            }
        }

        // 保留中の ID は、端末の中にあり同期フォルダーに無いものだけ残す
        var folderIds = remote.AllIds;
        pendingIds.RemoveWhere(id =>
            !builder.HasRoulette(id) || folderIds.Contains(id));
        return builder.Result(new SyncBookkeeping
        {
            SeenIds = folderIds,
            PendingIds = pendingIds,
        });
    }

    /// <summary>
    /// 同期を始めるとき（同期先を変えるときも）に合わせます（3.3、3.6）。
    /// <see cref="SyncStartMode.UseRemote"/> のときは、端末の中の履歴も
    /// 捨てます（呼ぶ側で行う）。
    /// </summary>
    /// <param name="mode">利用者が選んだ合わせ方。</param>
    /// <param name="library">端末の中のルーレットと削除の記録。</param>
    /// <param name="remote">同期フォルダーから読んだもの。</param>
    /// <param name="deviceId">この端末の ID。</param>
    /// <param name="now">今の日時。</param>
    /// <returns>合わせた結果。</returns>
    public static SyncMergeResult StartSync(
        SyncStartMode mode,
        SyncLibrary library,
        SyncRemoteRoulettes remote,
        Guid deviceId,
        DateTimeOffset now)
    {
        switch (mode)
        {
            case SyncStartMode.Merge:
                // 同期先を変えたら「見たことがある ID」は空から始める（2.6）
                return MergeRoulettes(
                    library, remote, new SyncBookkeeping(), deviceId, now);

            case SyncStartMode.UseRemote:
                var result = MergeRoulettes(
                    new SyncLibrary(),
                    remote,
                    new SyncBookkeeping(),
                    deviceId,
                    now);
                var removed = library.Roulettes.Select(r => r.Id).ToHashSet();
                removed.ExceptWith(result.Library.Roulettes.Select(r => r.Id));
                return new SyncMergeResult
                {
                    Library = result.Library,
                    Writes = result.Writes,
                    Removals = result.Removals,
                    Bookkeeping = result.Bookkeeping,
                    RemovedRouletteIds = removed,
                };

            case SyncStartMode.UseLocal:
                return UseLocal(library, remote, deviceId, now);

            default:
                throw new ArgumentOutOfRangeException(nameof(mode), mode, null);
        }
    }

    /// <summary>
    /// どちらを採るかを決めます（3.1 の 2）。
    /// <c>updatedAt</c> の新しいほう → 同じなら削除の記録 → それも同じなら
    /// <c>updatedBy</c> を小文字で比べて大きいほう（無ければ空の文字列。2.8）
    /// → それも同じなら同期フォルダーのほう。
    /// </summary>
    /// <param name="local">端末の中のもの。</param>
    /// <param name="remote">同期フォルダーのもの。</param>
    /// <returns>同期フォルダーのほうを採るなら <c>true</c>。</returns>
    public static bool PrefersRemote(
        SyncRouletteRecord local,
        SyncRouletteRecord remote)
    {
        var localTime = SyncTimestamp.ToMilliseconds(local.UpdatedAt);
        var remoteTime = SyncTimestamp.ToMilliseconds(remote.UpdatedAt);
        if (localTime != remoteTime)
        {
            return remoteTime > localTime;
        }

        if (local.IsDeleted != remote.IsDeleted)
        {
            return remote.IsDeleted;
        }

        var order = string.CompareOrdinal(
            UpdatedByText(remote),
            UpdatedByText(local));
        return order >= 0;
    }

    /// <summary>
    /// 削除の記録が 90 日たったかを調べます（削除した日時 + 90 日 ≦ 今）。
    /// </summary>
    /// <param name="deletedAt">削除した日時。</param>
    /// <param name="now">今の日時。</param>
    /// <returns>90 日たっていれば <c>true</c>。</returns>
    public static bool IsExpired(
        DateTimeOffset deletedAt,
        DateTimeOffset now) =>
        SyncTimestamp.ToMilliseconds(deletedAt)
            + (long)TOMBSTONE_RETENTION.TotalMilliseconds
        <= SyncTimestamp.ToMilliseconds(now);

    /// <summary>
    /// ルーレットを一覧の順（<c>sortOrder</c>、<c>createdAt</c>、<c>id</c>）に比べます。
    /// </summary>
    /// <param name="x">比べるルーレット。</param>
    /// <param name="y">比べるルーレット。</param>
    /// <returns>x が先なら負、同じなら 0、あとなら正。</returns>
    public static int CompareDisplayOrder(SyncRoulette x, SyncRoulette y)
    {
        var order = x.SortOrder.CompareTo(y.SortOrder);
        if (order != 0)
        {
            return order;
        }

        order = SyncTimestamp.ToMilliseconds(x.CreatedAt)
            .CompareTo(SyncTimestamp.ToMilliseconds(y.CreatedAt));
        return order != 0 ? order : SyncFormat.CompareIds(x.Id, y.Id);
    }

    // ---------------------------------------------------------------
    // 消された可能性があるルーレット（3.5）
    // ---------------------------------------------------------------

    /// <summary>
    /// 利用者に選んでもらうルーレットを、一覧の順に取得します。
    /// </summary>
    /// <param name="library">端末の中のルーレット。</param>
    /// <param name="bookkeeping">保留中の ID。</param>
    /// <param name="lastSyncedAt">
    /// 最後に同期した日時（これより新しく変えたものに「この端末で変更あり」を付ける）。
    /// </param>
    /// <returns>選んでもらうルーレット。</returns>
    public static IReadOnlyList<PendingRoulette> PendingRoulettes(
        SyncLibrary library,
        SyncBookkeeping bookkeeping,
        DateTimeOffset? lastSyncedAt)
    {
        var pending = library.Roulettes
            .Where(r => bookkeeping.PendingIds.Contains(r.Id))
            .ToList();
        pending.Sort(CompareDisplayOrder);
        return pending
            .Select(r => new PendingRoulette(
                r,
                lastSyncedAt is not { } last
                    || SyncTimestamp.ToMilliseconds(r.UpdatedAt)
                        > SyncTimestamp.ToMilliseconds(last)))
            .ToList();
    }

    /// <summary>
    /// 利用者が選んだ結果を反映します（3.5、3.6）。選んでいない ID は保留のままです。
    /// 「すべて削除する」「すべて戻す」は、全件に同じ値を入れて呼びます。
    /// </summary>
    /// <param name="decisions">ルーレットの ID ごとの選択。</param>
    /// <param name="library">端末の中のルーレットと削除の記録。</param>
    /// <param name="bookkeeping">保留中の ID。</param>
    /// <param name="deviceId">この端末の ID。</param>
    /// <param name="now">今の日時。</param>
    /// <returns>反映した結果。</returns>
    public static SyncMergeResult ResolvePending(
        IReadOnlyDictionary<Guid, PendingDecision> decisions,
        SyncLibrary library,
        SyncBookkeeping bookkeeping,
        Guid deviceId,
        DateTimeOffset now)
    {
        var roulettes = new List<SyncRoulette>(library.Roulettes);
        var pendingIds = new HashSet<Guid>(bookkeeping.PendingIds);
        var writes = new List<SyncRouletteRecord>();
        var removed = new HashSet<Guid>();
        foreach (var (id, decision) in decisions)
        {
            if (!pendingIds.Remove(id))
            {
                continue;
            }

            var index = roulettes.FindIndex(r => r.Id == id);
            if (index < 0)
            {
                continue;
            }

            if (decision == PendingDecision.Delete)
            {
                // 削除の記録も残さない（同期フォルダーではすでに消えているため）
                roulettes.RemoveAt(index);
                removed.Add(id);
            }
            else
            {
                roulettes[index] = roulettes[index] with
                {
                    UpdatedAt = now,
                    UpdatedBy = deviceId,
                };
                writes.Add(roulettes[index]);
            }
        }

        roulettes.Sort(CompareDisplayOrder);
        writes.Sort(CompareRecordIds);
        return new SyncMergeResult
        {
            Library = new SyncLibrary
            {
                Roulettes = roulettes,
                DeletedRoulettes = new List<SyncDeletedRoulette>(
                    library.DeletedRoulettes),
            },
            Writes = writes,
            Removals = [],
            Bookkeeping = new SyncBookkeeping
            {
                SeenIds = new HashSet<Guid>(bookkeeping.SeenIds),
                PendingIds = pendingIds,
            },
            RemovedRouletteIds = removed,
        };
    }

    // ---------------------------------------------------------------
    // 履歴（3.2、2.3、2.4）
    // ---------------------------------------------------------------

    /// <summary>
    /// 画面に出す履歴を作ります（新しい順、100 件まで）。
    /// 端末の中に無い（削除した・存在しない）ルーレットの結果と、
    /// <paramref name="clearedAt"/> より前の結果を除きます。
    /// 並びは <c>spunAt</c> の新しい順、同じなら <c>id</c> の順です。
    /// </summary>
    /// <param name="ownResults">
    /// この端末で回した結果（同期フォルダーにある自分のファイルより新しいので、こちらを使う）。
    /// </param>
    /// <param name="otherFiles">
    /// ほかの端末の履歴ファイル（自分の ID のファイルが混じっていても読まない）。
    /// </param>
    /// <param name="ownDeviceId">この端末の ID。</param>
    /// <param name="clearedAt">履歴を消した日時。無ければ <c>null</c>。</param>
    /// <param name="liveRouletteIds">
    /// 端末の中にあるルーレットの ID（保留中のものも含む）。
    /// </param>
    /// <returns>画面に出す履歴。</returns>
    public static IReadOnlyList<SyncSpinResult> MergedHistory(
        IEnumerable<SyncSpinResult> ownResults,
        IEnumerable<SyncHistoryFile> otherFiles,
        Guid ownDeviceId,
        DateTimeOffset? clearedAt,
        IReadOnlySet<Guid> liveRouletteIds)
    {
        var others = otherFiles
            .Where(file => file.DeviceId != ownDeviceId)
            .SelectMany(file => file.Results);
        var seen = new HashSet<Guid>();
        var candidates = ownResults
            .Concat(others)
            .Where(result => IsShown(result, clearedAt, liveRouletteIds))
            .Where(result => seen.Add(result.Id))
            .ToList();
        candidates.Sort(CompareNewestFirst);
        return candidates.Take(MAX_MERGED_HISTORY_COUNT).ToList();
    }

    /// <summary>
    /// 自分の履歴ファイルに書く結果を作ります（古い順、100 件まで）。
    /// <paramref name="clearedAt"/> より前の結果と、端末の中に無いルーレットの
    /// 結果を除きます（3.2 の 1、3）。
    /// </summary>
    /// <param name="ownResults">この端末で回した結果。</param>
    /// <param name="clearedAt">履歴を消した日時。無ければ <c>null</c>。</param>
    /// <param name="liveRouletteIds">端末の中にあるルーレットの ID。</param>
    /// <returns>自分の履歴ファイルに書く結果。</returns>
    public static IReadOnlyList<SyncSpinResult> OwnHistoryToWrite(
        IEnumerable<SyncSpinResult> ownResults,
        DateTimeOffset? clearedAt,
        IReadOnlySet<Guid> liveRouletteIds)
    {
        var kept = ownResults
            .Where(result => IsShown(result, clearedAt, liveRouletteIds))
            .ToList();
        kept.Sort(CompareOldestFirst);
        return kept
            .Skip(Math.Max(
                0,
                kept.Count - SyncFormat.MAX_HISTORY_RESULTS_PER_DEVICE))
            .ToList();
    }

    /// <summary>
    /// 履歴を消した日時を合わせます（新しいほう）。
    /// </summary>
    /// <param name="x">片方の日時。</param>
    /// <param name="y">もう片方の日時。</param>
    /// <returns>新しいほうの日時。どちらも無ければ <c>null</c>。</returns>
    public static DateTimeOffset? LatestClearedAt(
        DateTimeOffset? x,
        DateTimeOffset? y)
    {
        if (x is null)
        {
            return y;
        }

        if (y is null)
        {
            return x;
        }

        return SyncTimestamp.ToMilliseconds(x.Value)
            >= SyncTimestamp.ToMilliseconds(y.Value) ? x : y;
    }

    // ---------------------------------------------------------------
    // 内部
    // ---------------------------------------------------------------

    /// <summary>
    /// 端末の中にだけある ID を合わせます（3.1 の 2、3.6）。
    /// </summary>
    /// <param name="builder">組み立て中の結果。</param>
    /// <param name="local">端末の中のもの。</param>
    /// <param name="bookkeeping">前の同期で覚えた ID。</param>
    /// <param name="pendingIds">保留中の ID（書き換える）。</param>
    /// <param name="deviceId">この端末の ID。</param>
    private static void MergeLocalOnly(
        Builder builder,
        SyncRouletteRecord local,
        SyncBookkeeping bookkeeping,
        HashSet<Guid> pendingIds,
        Guid deviceId)
    {
        var id = local.Id;
        if (local.IsDeleted)
        {
            if (bookkeeping.SeenIds.Contains(id) || pendingIds.Contains(id))
            {
                // 同期フォルダーで 90 日たって消えた（または保留中に消した）→ 端末の中からも消す
                builder.DropLocalTombstone(id);
                pendingIds.Remove(id);
            }
            else
            {
                builder.TakeLocal(local, deviceId, null);
            }
        }
        else if (pendingIds.Contains(id))
        {
            // 保留中：書き戻しも削除もしない（3.5 でまた聞く）
        }
        else if (bookkeeping.SeenIds.Contains(id))
        {
            // ほかの端末で消された可能性がある → 利用者に選んでもらう
            pendingIds.Add(id);
        }
        else
        {
            // この端末で作ったもの → 書く
            builder.TakeLocal(local, deviceId, null);
        }
    }

    /// <summary>
    /// 3.3 の「この端末のデータを使う」で合わせます。
    /// 端末の中のルーレットを今の日時で書き、同期先にだけあるものは今の日時の
    /// 削除の記録にします（ほかの端末に残っている、もっと新しい変更に負けないように）。
    /// </summary>
    /// <param name="library">端末の中のルーレットと削除の記録。</param>
    /// <param name="remote">同期フォルダーから読んだもの。</param>
    /// <param name="deviceId">この端末の ID。</param>
    /// <param name="now">今の日時。</param>
    /// <returns>合わせた結果。</returns>
    private static SyncMergeResult UseLocal(
        SyncLibrary library,
        SyncRemoteRoulettes remote,
        Guid deviceId,
        DateTimeOffset now)
    {
        var builder = new Builder(library, remote, now);
        var folderIds = remote.AllIds;
        foreach (var roulette in library.Roulettes)
        {
            remote.Records.TryGetValue(roulette.Id, out var remoteRecord);
            var stamped = roulette with
            {
                UpdatedAt = now,
                UpdatedBy = deviceId,
            };
            builder.TakeLocal(stamped, deviceId, remoteRecord);
        }

        var localIds = library.Roulettes.Select(r => r.Id).ToHashSet();
        var remoteOnly = folderIds.Where(id => !localIds.Contains(id)).ToList();
        remoteOnly.Sort(SyncFormat.CompareIds);
        foreach (var id in remoteOnly)
        {
            remote.Records.TryGetValue(id, out var remoteRecord);
            var deleted = new SyncDeletedRoulette
            {
                Id = id,
                UpdatedAt = now,
                UpdatedBy = deviceId,
            };
            builder.TakeLocal(deleted, deviceId, remoteRecord);
        }

        // 同期フォルダーに無い、端末の中だけの削除の記録は、伝える相手が無いので消す
        foreach (var deleted in library.DeletedRoulettes)
        {
            if (!folderIds.Contains(deleted.Id))
            {
                builder.DropLocalTombstone(deleted.Id);
            }
        }

        return builder.Result(new SyncBookkeeping { SeenIds = folderIds });
    }

    /// <summary>
    /// 履歴の結果を出す（書く）かを調べます。
    /// </summary>
    /// <param name="result">回した結果。</param>
    /// <param name="clearedAt">履歴を消した日時。</param>
    /// <param name="liveRouletteIds">端末の中にあるルーレットの ID。</param>
    /// <returns>出すなら <c>true</c>。</returns>
    private static bool IsShown(
        SyncSpinResult result,
        DateTimeOffset? clearedAt,
        IReadOnlySet<Guid> liveRouletteIds)
    {
        if (!liveRouletteIds.Contains(result.RouletteId))
        {
            return false;
        }

        // clearedAt より前（同じ時刻は残す）の結果は出さない
        return clearedAt is not { } cleared
            || SyncTimestamp.ToMilliseconds(result.SpunAt)
                >= SyncTimestamp.ToMilliseconds(cleared);
    }

    /// <summary>
    /// 履歴の結果を古い順（同じ時刻なら <c>id</c> の順）に比べます。
    /// </summary>
    /// <param name="x">比べる結果。</param>
    /// <param name="y">比べる結果。</param>
    /// <returns>x が先なら負、同じなら 0、あとなら正。</returns>
    private static int CompareOldestFirst(SyncSpinResult x, SyncSpinResult y)
    {
        var order = SyncTimestamp.ToMilliseconds(x.SpunAt)
            .CompareTo(SyncTimestamp.ToMilliseconds(y.SpunAt));
        return order != 0 ? order : SyncFormat.CompareIds(x.Id, y.Id);
    }

    /// <summary>
    /// 履歴の結果を新しい順（同じ時刻なら <c>id</c> の順）に比べます。
    /// </summary>
    /// <param name="x">比べる結果。</param>
    /// <param name="y">比べる結果。</param>
    /// <returns>x が先なら負、同じなら 0、あとなら正。</returns>
    private static int CompareNewestFirst(SyncSpinResult x, SyncSpinResult y)
    {
        var order = SyncTimestamp.ToMilliseconds(y.SpunAt)
            .CompareTo(SyncTimestamp.ToMilliseconds(x.SpunAt));
        return order != 0 ? order : SyncFormat.CompareIds(x.Id, y.Id);
    }

    /// <summary>
    /// ルーレットか削除の記録を ID の順に比べます。
    /// </summary>
    /// <param name="x">比べるもの。</param>
    /// <param name="y">比べるもの。</param>
    /// <returns>x が先なら負、同じなら 0、あとなら正。</returns>
    private static int CompareRecordIds(
        SyncRouletteRecord x,
        SyncRouletteRecord y) => SyncFormat.CompareIds(x.Id, y.Id);

    /// <summary>
    /// 比べるための <c>updatedBy</c>（小文字。無ければ空の文字列）を取得します。
    /// </summary>
    /// <param name="record">ルーレットか削除の記録。</param>
    /// <returns>比べるための文字列。</returns>
    private static string UpdatedByText(SyncRouletteRecord record) =>
        record.UpdatedBy is { } id ? SyncFormat.IdText(id) : string.Empty;

    /// <summary>
    /// ファイルに書いたときに同じ中身かを、書いたバイト列で調べます。
    /// </summary>
    /// <param name="x">比べるもの。</param>
    /// <param name="y">比べるもの。</param>
    /// <returns>同じ中身なら <c>true</c>。</returns>
    private static bool SameContent(
        SyncRouletteRecord x,
        SyncRouletteRecord y) =>
        SyncFormat.EncodeRoulette(x).AsSpan()
            .SequenceEqual(SyncFormat.EncodeRoulette(y));

    /// <summary>
    /// 合わせた結果を組み立てます。
    /// </summary>
    private sealed class Builder
    {
        private readonly SyncRemoteRoulettes _remote;
        private readonly DateTimeOffset _now;
        private readonly Dictionary<Guid, SyncRoulette> _roulettes = new();
        private readonly Dictionary<Guid, SyncDeletedRoulette> _tombstones =
            new();
        private readonly Dictionary<Guid, SyncRouletteRecord> _writes = new();
        private readonly HashSet<Guid> _removals = [];
        private readonly HashSet<Guid> _removedRouletteIds = [];

        /// <summary>
        /// 端末の中のものから組み立てを始めます。
        /// </summary>
        /// <param name="library">端末の中のルーレットと削除の記録。</param>
        /// <param name="remote">同期フォルダーから読んだもの。</param>
        /// <param name="now">今の日時。</param>
        public Builder(
            SyncLibrary library,
            SyncRemoteRoulettes remote,
            DateTimeOffset now)
        {
            _remote = remote;
            _now = now;
            foreach (var roulette in library.Roulettes)
            {
                _roulettes.TryAdd(roulette.Id, roulette);
            }

            // ルーレットと同じ ID の削除の記録は無いはずだが、あればルーレットを採る
            foreach (var deleted in library.DeletedRoulettes)
            {
                if (_roulettes.ContainsKey(deleted.Id))
                {
                    continue;
                }

                if (!_tombstones.TryGetValue(deleted.Id, out var existing)
                    || SyncTimestamp.ToMilliseconds(deleted.DeletedAt)
                        > SyncTimestamp.ToMilliseconds(existing.DeletedAt))
                {
                    _tombstones[deleted.Id] = deleted;
                }
            }
        }

        /// <summary>
        /// 端末の中と同期フォルダーの、どちらかにある ID を決まった順に取得します。
        /// </summary>
        /// <returns>ID（小文字の文字列の順）。</returns>
        public List<Guid> AllIds()
        {
            var ids = new HashSet<Guid>(_roulettes.Keys);
            ids.UnionWith(_tombstones.Keys);
            ids.UnionWith(_remote.AllIds);
            var ordered = ids.ToList();
            ordered.Sort(SyncFormat.CompareIds);
            return ordered;
        }

        /// <summary>
        /// 端末の中にルーレットがあるかを調べます。
        /// </summary>
        /// <param name="id">ルーレットの ID。</param>
        /// <returns>あれば <c>true</c>。</returns>
        public bool HasRoulette(Guid id) => _roulettes.ContainsKey(id);

        /// <summary>
        /// 端末の中のルーレットか削除の記録を取得します。
        /// </summary>
        /// <param name="id">ルーレットの ID。</param>
        /// <returns>無ければ <c>null</c>。</returns>
        public SyncRouletteRecord? LocalRecord(Guid id)
        {
            if (_roulettes.TryGetValue(id, out var roulette))
            {
                return roulette;
            }

            return _tombstones.TryGetValue(id, out var deleted)
                ? deleted
                : null;
        }

        /// <summary>
        /// 同期フォルダーのほうを採り、端末の中を置き換えます。
        /// </summary>
        /// <param name="record">同期フォルダーのもの。</param>
        public void TakeRemote(SyncRouletteRecord record)
        {
            var id = record.Id;
            if (record is SyncRoulette roulette)
            {
                _roulettes[id] = roulette;
                _tombstones.Remove(id);
                return;
            }

            if (_roulettes.Remove(id))
            {
                _removedRouletteIds.Add(id);
            }

            if (IsExpired(record.UpdatedAt, _now))
            {
                // 90 日たった削除の記録は、端末の中からも同期フォルダーからも消す
                _tombstones.Remove(id);
                _removals.Add(id);
            }
            else
            {
                _tombstones[id] = (SyncDeletedRoulette)record;
            }
        }

        /// <summary>
        /// 端末の中のほうを採り、同期フォルダーに書きます（中身が同じなら書かない）。
        /// </summary>
        /// <param name="record">端末の中のもの。</param>
        /// <param name="deviceId">この端末の ID。</param>
        /// <param name="remoteRecord">同期フォルダーのもの。無ければ <c>null</c>。</param>
        public void TakeLocal(
            SyncRouletteRecord record,
            Guid deviceId,
            SyncRouletteRecord? remoteRecord)
        {
            var id = record.Id;

            // updatedBy が無い古いデータは、この端末の ID を入れて書く（updatedAt は変えない）
            record = record with { UpdatedBy = record.UpdatedBy ?? deviceId };
            if (record is SyncRoulette roulette)
            {
                _roulettes[id] = roulette;
                _tombstones.Remove(id);
            }
            else
            {
                if (_roulettes.Remove(id))
                {
                    _removedRouletteIds.Add(id);
                }

                if (IsExpired(record.UpdatedAt, _now)
                    && remoteRecord?.IsDeleted != false)
                {
                    // 90 日たった削除の記録：同期フォルダーに削除の記録があれば消し、
                    // 無ければ何もしない。同期フォルダーにルーレットが残っているときは、
                    // 消したことを伝えるために書く（次の同期で消える）
                    _tombstones.Remove(id);
                    if (remoteRecord is not null)
                    {
                        _removals.Add(id);
                    }

                    return;
                }

                _tombstones[id] = (SyncDeletedRoulette)record;
            }

            if (remoteRecord is not null && SameContent(record, remoteRecord))
            {
                return;
            }

            _writes[id] = record;
        }

        /// <summary>
        /// 端末の中の削除の記録を消します。
        /// </summary>
        /// <param name="id">ルーレットの ID。</param>
        public void DropLocalTombstone(Guid id) => _tombstones.Remove(id);

        /// <summary>
        /// 組み立てた結果を取得します。
        /// </summary>
        /// <param name="bookkeeping">次の同期で使う ID。</param>
        /// <returns>合わせた結果。</returns>
        public SyncMergeResult Result(SyncBookkeeping bookkeeping)
        {
            var roulettes = _roulettes.Values.ToList();
            roulettes.Sort(CompareDisplayOrder);
            var tombstones = _tombstones.Values.ToList();
            tombstones.Sort(CompareRecordIds);
            var writes = _writes.Values.ToList();
            writes.Sort(CompareRecordIds);
            var removals = _removals.ToList();
            removals.Sort(SyncFormat.CompareIds);
            return new SyncMergeResult
            {
                Library = new SyncLibrary
                {
                    Roulettes = roulettes,
                    DeletedRoulettes = tombstones,
                },
                Writes = writes,
                Removals = removals,
                Bookkeeping = bookkeeping,
                RemovedRouletteIds = new HashSet<Guid>(_removedRouletteIds),
            };
        }
    }
}
