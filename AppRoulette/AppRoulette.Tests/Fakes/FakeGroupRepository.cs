using AppRoulette.Models;
using AppRoulette.Services;
using AppRoulette.Sync;

namespace AppRoulette.Tests.Fakes;

/// <summary>
/// テスト用の <see cref="IGroupRepository"/> フェイク実装です。
/// 既定では、今の版から上げた PC と同じく、空のリスト Roulette1〜9 を持って始まります。
/// </summary>
internal class FakeGroupRepository : IGroupRepository
{
    /// <summary>既定で持っているリストの数（今の版から上げた PC の Roulette1〜9）。</summary>
    public const int DEFAULT_GROUP_COUNT = 9;

    /// <summary>既定で持っているリストの作成日時。</summary>
    public static readonly DateTimeOffset INITIAL_TIME =
        new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);

    private readonly List<RouletteGroup> _groups = new();
    private readonly List<SyncDeletedRoulette> _deleted = new();
    private int _nextId = 1;

    /// <summary>
    /// 指定した数の空のリスト（Roulette1〜）を持つフェイクを作ります。
    /// </summary>
    /// <param name="initialGroupCount">最初に持っているリストの数。</param>
    public FakeGroupRepository(int initialGroupCount = DEFAULT_GROUP_COUNT)
    {
        for (var i = 0; i < initialGroupCount; i++)
        {
            _groups.Add(new RouletteGroup(_nextId, $"Roulette{_nextId}")
            {
                SortOrder = i,
                CreatedAt = INITIAL_TIME,
                UpdatedAt = INITIAL_TIME,
            });
            _nextId++;
        }
    }

    /// <summary>
    /// グループ一覧の取得で例外を投げるかどうかを取得または設定します。
    /// </summary>
    public bool ShouldFailOnLoad { get; set; }

    /// <summary>
    /// グループの追加で例外を投げるかどうかを取得または設定します。
    /// </summary>
    public bool ShouldFailOnAdd { get; set; }

    /// <summary>
    /// リストと一緒に、アイテムを保存したり消したりするフェイクを取得または設定します。
    /// SQLite の実装と同じく、リストとアイテムを 1 つのデータベースとして扱うためです。
    /// </summary>
    public FakeItemRepository? ItemRepository { get; set; }

    /// <summary>
    /// <see cref="SaveGroupAsync"/> が呼ばれた回数を取得します。
    /// </summary>
    public int SaveGroupCallCount { get; private set; }

    /// <summary>
    /// 保存している削除の記録を取得します。
    /// </summary>
    public IReadOnlyList<SyncDeletedRoulette> DeletedGroups => _deleted;

    /// <summary>
    /// 保存しているグループ（削除していないもの）を、表示順で取得します。
    /// </summary>
    public IReadOnlyList<RouletteGroup> StoredGroups => Ordered().ToList();

    /// <summary>
    /// 削除の記録を足します（以前に削除したことがある状態を作るのに使います）。
    /// </summary>
    /// <param name="deleted">足す削除の記録。</param>
    public void AddDeletedGroup(SyncDeletedRoulette deleted) => _deleted.Add(deleted);

    /// <inheritdoc />
    public Task<IReadOnlyList<RouletteGroup>> GetGroupsAsync()
    {
        if (ShouldFailOnLoad)
        {
            throw new IOException("テスト用の読み込み失敗");
        }

        var groups = Ordered().Select(Copy).ToList();
        return Task.FromResult((IReadOnlyList<RouletteGroup>)groups);
    }

    /// <inheritdoc />
    public Task<IReadOnlyList<SyncDeletedRoulette>> GetDeletedGroupsAsync() =>
        Task.FromResult((IReadOnlyList<SyncDeletedRoulette>)_deleted.ToList());

    /// <inheritdoc />
    public Task SaveGroupAsync(RouletteGroup group)
    {
        SaveGroupCallCount++;
        var stored = _groups.FirstOrDefault(g => g.Id == group.Id);
        if (stored is not null)
        {
            CopyValues(group, stored);
        }

        return Task.CompletedTask;
    }

    /// <inheritdoc />
    public async Task SaveGroupWithItemsAsync(
        RouletteGroup group,
        IReadOnlyList<RouletteItem> items)
    {
        if (group.Id == 0 && ShouldFailOnAdd)
        {
            throw new IOException("テスト用の保存失敗");
        }

        // SQLite と同じく、アイテムを保存できなければ、リストも変えない
        var id = group.Id == 0 ? _nextId++ : group.Id;
        if (ItemRepository is not null)
        {
            await ItemRepository.SaveItemsByGroupAsync(id, items);
        }

        if (group.Id == 0)
        {
            group.Id = id;
            _groups.Add(Copy(group));
        }
        else
        {
            CopyValues(group, _groups.First(g => g.Id == id));
        }
    }

    /// <inheritdoc />
    public Task DeleteGroupAsync(int groupId, DateTimeOffset deletedAt, Guid deletedBy)
    {
        var stored = _groups.FirstOrDefault(g => g.Id == groupId);
        if (stored is not null)
        {
            _groups.Remove(stored);
            _ = ItemRepository?.DeleteItemsByGroupAsync(groupId);
            _deleted.Add(new SyncDeletedRoulette
            {
                Id = stored.Uuid,
                UpdatedAt = deletedAt,
                UpdatedBy = deletedBy,
            });
        }

        return Task.CompletedTask;
    }

    /// <inheritdoc />
    public Task SaveGroupOrderAsync(IReadOnlyList<RouletteGroup> groups)
    {
        foreach (var group in groups)
        {
            var stored = _groups.First(g => g.Id == group.Id);
            stored.SortOrder = group.SortOrder;
            stored.UpdatedAt = group.UpdatedAt;
            stored.UpdatedBy = group.UpdatedBy;
        }

        return Task.CompletedTask;
    }

    /// <summary>
    /// <see cref="ApplySyncChangesAsync"/> が呼ばれた回数を取得します。
    /// </summary>
    public int ApplySyncChangesCallCount { get; private set; }

    /// <summary>
    /// <see cref="ApplySyncChangesAsync"/> の途中で呼ぶ処理を取得または設定します。
    /// 同期の結果を保存している間の操作を、テストで作るためです。
    /// </summary>
    public Action? ApplyingSyncChanges { get; set; }

    /// <inheritdoc />
    public async Task ApplySyncChangesAsync(SyncLocalChanges changes)
    {
        ApplySyncChangesCallCount++;
        ApplyingSyncChanges?.Invoke();
        foreach (var id in changes.RemovedGroupIds)
        {
            var stored = _groups.FirstOrDefault(g => g.Uuid == id);
            if (stored is not null)
            {
                _groups.Remove(stored);
                _ = ItemRepository?.DeleteItemsByGroupAsync(stored.Id);
            }
        }

        var replacedIds = changes.RemovedDeletedRouletteIds
            .Concat(changes.SavedDeletedRoulettes.Select(d => d.Id))
            .ToHashSet();
        _deleted.RemoveAll(d => replacedIds.Contains(d.Id));
        _deleted.AddRange(changes.SavedDeletedRoulettes);
        foreach (var group in changes.SavedGroups)
        {
            await SaveGroupWithItemsAsync(group, group.Items);
        }
    }

    /// <summary>
    /// 今のグループを削除の記録にしたうえで、指定したグループ一覧を追加します。
    /// <see cref="FakeBackupRepository"/> から呼び出します。
    /// </summary>
    /// <param name="groups">置き換え後のグループ一覧（表示順）。</param>
    /// <param name="replacedAt">置き換えた日時。</param>
    /// <param name="deviceId">置き換えた端末の ID。</param>
    public void ReplaceAll(
        IReadOnlyList<RouletteGroup> groups,
        DateTimeOffset replacedAt,
        Guid deviceId)
    {
        foreach (var stored in _groups.ToList())
        {
            _ = DeleteGroupAsync(stored.Id, replacedAt, deviceId);
        }

        foreach (var group in groups)
        {
            group.Id = 0;
            SaveGroupWithItemsAsync(group, group.Items)
                .GetAwaiter()
                .GetResult();
        }
    }

    /// <summary>
    /// 削除していないグループを表示順で返します。
    /// </summary>
    private IEnumerable<RouletteGroup> Ordered() =>
        _groups
            .OrderBy(g => g.SortOrder)
            .ThenBy(g => g.CreatedAt)
            .ThenBy(g => SyncFormat.IdText(g.Uuid), StringComparer.Ordinal);

    /// <summary>
    /// アイテムを含まないグループのコピーを作ります。
    /// </summary>
    private static RouletteGroup Copy(RouletteGroup group)
    {
        var copy = new RouletteGroup(group.Id, group.DisplayName);
        CopyValues(group, copy);
        return copy;
    }

    /// <summary>
    /// グループの値（アイテムと番号を除く）を写します。
    /// </summary>
    private static void CopyValues(RouletteGroup source, RouletteGroup target)
    {
        target.Uuid = source.Uuid;
        target.DisplayName = source.DisplayName;
        target.ExcludeOnWin = source.ExcludeOnWin;
        target.SortOrder = source.SortOrder;
        target.CreatedAt = source.CreatedAt;
        target.UpdatedAt = source.UpdatedAt;
        target.UpdatedBy = source.UpdatedBy;
    }
}
