namespace AppRoulette.Models;

using CommunityToolkit.Mvvm.ComponentModel;

/// <summary>
/// ルーレットのグループを表すモデルクラス。
/// アイテムを最大 <see cref="MAX_ITEM_COUNT"/> 件まで保持します。
/// </summary>
public class RouletteGroup : ObservableObject
{
    /// <summary>グループあたりのアイテム最大件数。</summary>
    public const int MAX_ITEM_COUNT = 30;

    /// <summary>
    /// 旧形式（<see cref="Services.JsonDataPersistenceService"/>）で作るグループ数。
    /// 今の版では、リストの数に上限はありません。
    /// </summary>
    public const int GROUP_COUNT = 9;

    private string _displayName = string.Empty;

    private bool _excludeOnWin;

    /// <summary>
    /// グループの識別子（1 始まり）を取得または設定します。
    /// 端末の中でだけ使う番号です。同期では <see cref="Uuid"/> を使います。
    /// </summary>
    public int Id { get; set; }

    /// <summary>
    /// 同期で使うリストの ID（UUID）を取得または設定します。
    /// </summary>
    public Guid Uuid { get; set; } = Guid.NewGuid();

    /// <summary>
    /// 一覧の並び順（小さいほど上）を取得または設定します。
    /// リストを削除しても、ほかのリストの値は振り直しません。
    /// </summary>
    public long SortOrder { get; set; }

    /// <summary>
    /// リストを作った日時（UTC、ミリ秒まで）を取得または設定します。
    /// </summary>
    public DateTimeOffset CreatedAt { get; set; }

    /// <summary>
    /// リストを最後に変えた日時（UTC、ミリ秒まで）を取得または設定します。
    /// </summary>
    public DateTimeOffset UpdatedAt { get; set; }

    /// <summary>
    /// リストを最後に変えた端末の ID を取得または設定します。
    /// 今の版より前に作ったリストで、まだ変えていないものは <c>null</c> です。
    /// </summary>
    public Guid? UpdatedBy { get; set; }

    /// <summary>
    /// グループの表示名を取得または設定します。
    /// </summary>
    public string DisplayName
    {
        get => _displayName;
        set => SetProperty(ref _displayName, value);
    }

    /// <summary>
    /// 「当たったら除外」モードの有効状態を取得または設定します。
    /// true の場合、当選したアイテムの IsEnabled を false にします。
    /// </summary>
    public bool ExcludeOnWin
    {
        get => _excludeOnWin;
        set => SetProperty(ref _excludeOnWin, value);
    }

    /// <summary>
    /// グループに属するルーレットアイテムの一覧を取得または設定します。
    /// </summary>
    public List<RouletteItem> Items { get; set; } = new();

    /// <summary>
    /// 指定した識別子と表示名で <see cref="RouletteGroup"/> を初期化します。
    /// </summary>
    /// <param name="id">グループの識別子（1 始まり）。</param>
    /// <param name="displayName">グループの表示名。</param>
    public RouletteGroup(int id, string displayName)
    {
        Id = id;
        DisplayName = displayName;
    }

    /// <summary>
    /// JSON デシリアライズ用のパラメーターなしコンストラクターです。
    /// </summary>
    public RouletteGroup() { }

    /// <summary>
    /// アイテムを追加します。
    /// アイテム数が <see cref="MAX_ITEM_COUNT"/> に達している場合は追加しません。
    /// </summary>
    /// <param name="item">追加するアイテム。</param>
    /// <returns>追加に成功した場合は <c>true</c>、上限に達していた場合は <c>false</c>。</returns>
    public bool TryAddItem(RouletteItem item)
    {
        if (Items.Count >= MAX_ITEM_COUNT)
        {
            return false;
        }

        Items.Add(item);
        return true;
    }
}
