using AppRoulette.Models;

namespace AppRoulette.Sync;

/// <summary>
/// 端末の中のリスト（<see cref="RouletteGroup"/>）と、同期のルーレット
/// （<see cref="SyncRoulette"/>）を変換します。
/// 同期のファイルを読むとき（<see cref="SyncFormat.DecodeRoulette"/>）と同じ
/// 決まりで整えるので、書いて読み直しても中身が変わりません
/// （中身が同じファイルを書き直さないため）。
/// </summary>
public static class SyncRouletteMapper
{
    /// <summary>
    /// 端末の中のリストを、同期のルーレットにします。
    /// 名前と項目名は前後の空白を取り、名前が空なら「Roulette」にします。
    /// 空の項目、同じ ID の 2 つ目以降の項目、31 件目以降の項目は入れません。
    /// </summary>
    /// <param name="group">端末の中のリスト。</param>
    /// <returns>同期のルーレット。</returns>
    public static SyncRoulette ToSync(RouletteGroup group)
    {
        var name = group.DisplayName.Trim();
        var itemIds = new HashSet<Guid>();
        var items = new List<SyncRouletteItem>();
        foreach (var item in group.Items)
        {
            var label = item.Name.Trim();
            if (label.Length == 0 || !itemIds.Add(item.Uuid))
            {
                continue;
            }

            items.Add(new SyncRouletteItem(
                item.Uuid,
                label,
                Math.Clamp(
                    item.Weight,
                    SyncFormat.MIN_WEIGHT,
                    SyncFormat.MAX_WEIGHT),
                item.IsEnabled));
            if (items.Count == SyncFormat.MAX_ITEMS_PER_ROULETTE)
            {
                break;
            }
        }

        return new SyncRoulette
        {
            Id = group.Uuid,
            Name = name.Length > 0 ? name : SyncFormat.DEFAULT_ROULETTE_NAME,
            ExcludeWinners = group.ExcludeOnWin,
            SortOrder = group.SortOrder,
            Items = items,
            CreatedAt = SyncTimestamp.Truncate(group.CreatedAt),
            UpdatedAt = SyncTimestamp.Truncate(group.UpdatedAt),
            UpdatedBy = group.UpdatedBy,
        };
    }

    /// <summary>
    /// 同期のルーレットから、端末の中のリストを新しく作ります
    /// （番号は保存したときに振られます）。
    /// </summary>
    /// <param name="roulette">同期のルーレット。</param>
    /// <returns>端末の中のリスト。</returns>
    public static RouletteGroup ToGroup(SyncRoulette roulette)
    {
        var group = new RouletteGroup();
        Apply(roulette, group);
        return group;
    }

    /// <summary>
    /// 同期のルーレットの内容を、端末の中のリストに写します（番号は変えません）。
    /// 更新日時と更新した端末も、同期のルーレットのものにします。
    /// </summary>
    /// <param name="roulette">同期のルーレット。</param>
    /// <param name="group">写す先のリスト。</param>
    public static void Apply(SyncRoulette roulette, RouletteGroup group)
    {
        group.Uuid = roulette.Id;
        group.DisplayName = roulette.Name;
        group.ExcludeOnWin = roulette.ExcludeWinners;
        group.SortOrder = roulette.SortOrder;
        group.CreatedAt = roulette.CreatedAt;
        group.UpdatedAt = roulette.UpdatedAt;
        group.UpdatedBy = roulette.UpdatedBy;
        group.Items = roulette.Items
            .Select(item => new RouletteItem(item.Label)
            {
                Uuid = item.Id,
                Weight = item.Weight,
                IsEnabled = item.IsEnabled,
            })
            .ToList();
    }
}
