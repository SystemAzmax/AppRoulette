using System.Collections.Specialized;
using AppRoulette.ViewModels;

namespace AppRoulette.Tests.Fakes;

/// <summary>
/// リストを選ぶ画面の ComboBox の動きをまねます。
/// </summary>
internal static class FakeGroupComboBox
{
    /// <summary>
    /// 選んでいるリストが一覧の中で動いたら、選択を外すようにします
    /// （WinUI の ComboBox は、選んでいる項目が動くと選択を外すため）。
    /// </summary>
    /// <param name="sut">選択を外す対象の ViewModel。</param>
    public static void Attach(MainViewModel sut) =>
        sut.GroupList.CollectionChanged += (_, e) =>
        {
            if (e.Action == NotifyCollectionChangedAction.Move
                && ReferenceEquals(e.OldItems![0], sut.SelectedGroup))
            {
                sut.SelectedGroup = null;
            }
        };
}
