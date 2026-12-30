using System.Collections.Specialized;
using AppRoulette.ViewModels;

namespace AppRoulette.Tests.Fakes;

/// <summary>
/// リストを選ぶ画面の ComboBox の動きをまねます。
/// </summary>
internal static class FakeGroupComboBox
{
    /// <summary>
    /// 一覧の中でどれかのリストが動いたら、選択を外すようにします
    /// （WinUI の ComboBox は、選んでいない項目が動いたときも選択を外すため）。
    /// 項目が増えたときと、選んでいない項目が消えたときは、外しません。
    /// </summary>
    /// <param name="sut">選択を外す対象の ViewModel。</param>
    public static void Attach(MainViewModel sut) =>
        sut.GroupList.CollectionChanged += (_, e) =>
        {
            if (e.Action == NotifyCollectionChangedAction.Move)
            {
                sut.SelectedGroup = null;
            }
        };
}
