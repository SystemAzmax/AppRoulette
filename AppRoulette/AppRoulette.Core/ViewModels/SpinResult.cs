namespace AppRoulette.ViewModels;

/// <summary>
/// ルーレットを 1 回回した結果。
/// 回し始めたときに決めた内容で、そのあとで編集や同期があっても変わりません。
/// </summary>
/// <param name="ListId">回したリストの ID。</param>
/// <param name="ListName">回したリストの名前。</param>
/// <param name="ItemId">当たったアイテムの ID。</param>
/// <param name="ItemName">当たったアイテムの名前。</param>
public sealed record SpinResult(
    Guid ListId,
    string ListName,
    Guid ItemId,
    string ItemName);
