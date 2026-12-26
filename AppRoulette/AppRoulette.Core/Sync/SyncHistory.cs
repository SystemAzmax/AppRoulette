namespace AppRoulette.Sync;

/// <summary>
/// 回した端末の種類（<c>shared/sync-format.md</c> 2.3 の <c>deviceKind</c>）。
/// </summary>
public enum SyncDeviceKind
{
    /// <summary>iPhone（知らない値もこれとして読む）。</summary>
    Phone,

    /// <summary>iPad。</summary>
    Pad,

    /// <summary>Apple Watch。</summary>
    Watch,

    /// <summary>Apple TV。</summary>
    Tv,

    /// <summary>Windows の PC。</summary>
    Windows,

    /// <summary>Web 版（ブラウザー）。</summary>
    Web,

    /// <summary>Mac 版。</summary>
    Mac,
}

/// <summary>
/// 回した結果 1 件（<c>shared/sync-format.md</c> 2.3）。
/// </summary>
/// <param name="Id">結果の ID。</param>
/// <param name="RouletteId">回したルーレットの ID。</param>
/// <param name="ItemId">当たった項目の ID。</param>
/// <param name="Label">当たった項目名（回したときのもの）。</param>
/// <param name="SpunAt">回した日時（UTC、ミリ秒まで）。</param>
public sealed record SyncSpinResult(
    Guid Id,
    Guid RouletteId,
    Guid ItemId,
    string Label,
    DateTimeOffset SpunAt);

/// <summary>
/// 端末ごとの履歴ファイルの中身（<c>history/&lt;端末の ID&gt;.json</c>）。
/// </summary>
/// <param name="DeviceId">書いた端末の ID。</param>
/// <param name="DeviceKind">書いた端末の種類。</param>
/// <param name="Results">回した結果（古い順）。</param>
public sealed record SyncHistoryFile(
    Guid DeviceId,
    SyncDeviceKind DeviceKind,
    IReadOnlyList<SyncSpinResult> Results);
