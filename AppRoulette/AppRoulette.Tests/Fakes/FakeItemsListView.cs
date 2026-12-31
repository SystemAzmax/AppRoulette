using System.Collections.Specialized;
using AppRoulette.ViewModels;

namespace AppRoulette.Tests.Fakes;

/// <summary>
/// 「詳細」タブの一覧（ListView）の動きをまねます。
/// </summary>
internal static class FakeItemsListView
{
    /// <summary>
    /// 選んでいる行が動いたら、選択を外すようにします
    /// （WinUI の ListView は、行が動くと選択を外すため）。
    /// </summary>
    /// <param name="sut">選択を外す対象の ViewModel。</param>
    public static void Attach(MainViewModel sut) =>
        sut.EditableItems.CollectionChanged += (_, e) =>
        {
            if (e.Action == NotifyCollectionChangedAction.Move
                && e.OldItems!.Contains(sut.SelectedEditableItem))
            {
                sut.SelectedEditableItem = null;
            }
        };
}
