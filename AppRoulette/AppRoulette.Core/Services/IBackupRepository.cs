using AppRoulette.Models;

namespace AppRoulette.Services;

/// <summary>
/// バックアップからの復元で、全データを置き換えるリポジトリのインターフェースです。
/// </summary>
public interface IBackupRepository
{
    /// <summary>
    /// 全リストとアイテムを、指定したリスト一覧で置き換えます。
    /// 置き換えは 1 つのトランザクションで行い、失敗した場合は何も変更しません。
    /// 今のリストは削除の記録にし、置き換え後のリストは新しく追加して
    /// <see cref="RouletteGroup.Id"/> に番号を入れます。
    /// </summary>
    /// <param name="groups">置き換え後のリスト一覧（表示順）。</param>
    /// <param name="replacedAt">置き換えた日時（削除の記録の日時）。</param>
    /// <param name="deviceId">置き換えた端末の ID。</param>
    Task ReplaceAllAsync(
        IReadOnlyList<RouletteGroup> groups,
        DateTimeOffset replacedAt,
        Guid deviceId);
}
