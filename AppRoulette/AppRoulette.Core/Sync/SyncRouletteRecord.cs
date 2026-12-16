namespace AppRoulette.Sync;

/// <summary>
/// 同期フォルダーに置くルーレット 1 件のファイルの中身
/// （<c>shared/sync-format.md</c> 2.2）。
/// ふつうのルーレット（<see cref="SyncRoulette"/>）か、
/// 削除の記録（<see cref="SyncDeletedRoulette"/>）のどちらかです。
/// </summary>
public abstract record SyncRouletteRecord
{
    /// <summary>ルーレットの ID。</summary>
    public required Guid Id { get; init; }

    /// <summary>
    /// 最後に変えた日時（UTC、ミリ秒まで）。削除の記録なら削除した日時。
    /// </summary>
    public required DateTimeOffset UpdatedAt { get; init; }

    /// <summary>
    /// 最後に変えた端末の ID。分からない（古いデータ）ときは <c>null</c>。
    /// </summary>
    public Guid? UpdatedBy { get; init; }

    /// <summary>削除の記録かどうか。</summary>
    public bool IsDeleted => this is SyncDeletedRoulette;
}

/// <summary>
/// 同期するルーレット（Windows 版のリスト）。
/// </summary>
public sealed record SyncRoulette : SyncRouletteRecord
{
    /// <summary>ルーレットの名前（前後の空白は取ったもの）。</summary>
    public string Name { get; init; } = string.Empty;

    /// <summary>当たったら除外するかどうか。</summary>
    public bool ExcludeWinners { get; init; }

    /// <summary>一覧の並び順（小さいほど上）。</summary>
    public long SortOrder { get; init; }

    /// <summary>項目（盤面の順）。</summary>
    public IReadOnlyList<SyncRouletteItem> Items { get; init; } = [];

    /// <summary>作った日時（UTC、ミリ秒まで）。</summary>
    public required DateTimeOffset CreatedAt { get; init; }
}

/// <summary>
/// ルーレットの削除の記録。ほかの端末に削除を伝えるために残します。
/// </summary>
public sealed record SyncDeletedRoulette : SyncRouletteRecord
{
    /// <summary>
    /// 削除した日時（<see cref="SyncRouletteRecord.UpdatedAt"/> と同じ）。
    /// </summary>
    public DateTimeOffset DeletedAt => UpdatedAt;
}

/// <summary>
/// 同期するルーレットの項目。
/// </summary>
/// <param name="Id">項目の ID。履歴が項目を指すのに使う。</param>
/// <param name="Label">項目名。</param>
/// <param name="Weight">重み（1〜5）。</param>
/// <param name="IsEnabled">有効かどうか。</param>
public sealed record SyncRouletteItem(
    Guid Id,
    string Label,
    int Weight,
    bool IsEnabled);
