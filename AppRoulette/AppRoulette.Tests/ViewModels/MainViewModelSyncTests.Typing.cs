using AppRoulette.Models;
using AppRoulette.Sync;
using AppRoulette.Tests.Fakes;
using AppRoulette.ViewModels;

namespace AppRoulette.Tests.ViewModels;

/// <summary>
/// アイテムを打っている途中に同期の結果が届いたときについて、
/// <see cref="MainViewModel"/> を確かめるテスト。
/// </summary>
public sealed partial class MainViewModelSyncTests
{
    /// <summary>打っている途中の重み。</summary>
    private const int TYPED_WEIGHT = 5;

    /// <summary>
    /// 選んでいるリストのアイテムを a、b、c（重みはすべて 1）にして同期します。
    /// </summary>
    /// <returns>同期済みの SUT。</returns>
    private async Task<MainViewModel> CreateSyncedSutWithThreeItemsAsync()
    {
        var sut = await CreateSyncedSutAsync();
        sut.ItemsText = "a\nb\nc";
        await sut.SavePendingChangesAsync();
        await sut.SyncAllCommand.ExecuteAsync(null);
        _time.Advance(TimeSpan.FromMinutes(1));
        return sut;
    }

    /// <summary>
    /// b の重みを打って、まだ確定していない状態にします。
    /// 画面と同じく、行を作り直す直前に、そのときの行に確定します。
    /// </summary>
    /// <param name="sut">SUT。</param>
    private static void TypeWeightOfB(MainViewModel sut)
    {
        var typedRow = sut.EditableItems.Single(row => row.Name == "b");
        sut.EditableItemsReplacing += (_, _) =>
            typedRow.Weight = TYPED_WEIGHT;
    }

    /// <summary>
    /// アイテムの名前と重みを、比べやすい文字にします。
    /// </summary>
    /// <param name="items">アイテム。</param>
    /// <returns>「a=1 b=1」の形の文字。</returns>
    private static string Describe(IEnumerable<RouletteItem> items) =>
        string.Join(' ', items.Select(item => $"{item.Name}={item.Weight}"));

    /// <summary>
    /// 重みを打っている間に、ほかの端末で同じリストのアイテムが変わったら、
    /// 届いた内容を残したまま、打った重みを同じアイテムに入れて、
    /// 次の同期でほかの端末にも伝えることを確かめます。
    /// </summary>
    [Fact]
    public async Task SyncAllCommand_重みを打っている間にアイテムが足された場合_同じアイテムに入れる()
    {
        // Arrange
        var sut = await CreateSyncedSutWithThreeItemsAsync();
        var id = sut.SelectedGroup!.Uuid;
        await ChangeSelectedOnOtherDeviceAsync(
            sut,
            remote => remote with
            {
                Items = remote.Items
                    .Prepend(new SyncRouletteItem(Guid.NewGuid(), "x", 1, true))
                    .ToArray(),
            });
        TypeWeightOfB(sut);

        // Act
        await sut.SyncAllCommand.ExecuteAsync(null);
        var rows = Describe(sut.EditableItems);
        var text = sut.ItemsText;
        await sut.SavePendingChangesAsync();
        await sut.SyncAllCommand.ExecuteAsync(null);

        // Assert
        const string EXPECTED = "x=1 a=1 b=5 c=1";
        Assert.Equal(EXPECTED, rows);
        Assert.Equal("x,1\na,1\nb,5\nc,1", text);
        Assert.Equal(EXPECTED, Describe(sut.SelectedGroup!.Items));
        var stored = await _items.GetItemsByGroupAsync(sut.SelectedGroup.Id);
        Assert.Equal(
            EXPECTED,
            string.Join(' ', stored.Select(i => $"{i.Label}={i.Weight}")));
        var remote = Assert.IsType<SyncRoulette>(
            (await ReadRemoteAsync()).Records[id]);
        Assert.Equal(
            EXPECTED,
            string.Join(
                ' ',
                remote.Items.Select(item => $"{item.Label}={item.Weight}")));
    }

    /// <summary>
    /// 重みを打っているアイテムが、ほかの端末で消されたら、
    /// 打った重みを、残ったアイテムに入れないことを確かめます。
    /// </summary>
    [Fact]
    public async Task SyncAllCommand_重みを打っているアイテムが消えた場合_ほかのアイテムを変えない()
    {
        // Arrange
        var sut = await CreateSyncedSutWithThreeItemsAsync();
        await ChangeSelectedOnOtherDeviceAsync(
            sut,
            remote => remote with
            {
                Items = remote.Items
                    .Where(item => item.Label != "b")
                    .ToArray(),
            });
        TypeWeightOfB(sut);

        // Act
        await sut.SyncAllCommand.ExecuteAsync(null);

        // Assert
        Assert.Equal("a=1 c=1", Describe(sut.EditableItems));
        Assert.Equal("a=1 c=1", Describe(sut.SelectedGroup!.Items));
    }

    /// <summary>
    /// 重みを打っているリストが、ほかの端末で削除されたら、
    /// 打った重みを、次に選ぶリストに入れないことを確かめます。
    /// 次のリストに同じ ID のアイテムがあっても、別のリストなので入れません。
    /// </summary>
    [Fact]
    public async Task SyncAllCommand_重みを打っているリストが消えた場合_次のリストを変えない()
    {
        // Arrange
        var sut = await CreateSyncedSutWithThreeItemsAsync();
        var next = sut.GroupList[1];
        next.Items = sut.SelectedGroup!.Items
            .Select(item => new RouletteItem(item.Name) { Uuid = item.Uuid })
            .ToList();
        await DeleteOnOtherDeviceAsync(sut.SelectedGroup.Uuid);
        TypeWeightOfB(sut);

        // Act
        await sut.SyncAllCommand.ExecuteAsync(null);

        // Assert
        Assert.Same(next, sut.SelectedGroup);
        Assert.Equal("a=1 b=1 c=1", Describe(sut.EditableItems));
        Assert.Equal("a=1 b=1 c=1", Describe(next.Items));
    }

    /// <summary>
    /// アイテムが変わっていなければ、同期の結果が届いて画面の選択が外れても、
    /// 「詳細」タブの行とテキストに触らず、打っている途中の内容を残すことを
    /// 確かめます。
    /// </summary>
    /// <param name="isOtherListAdded">
    /// 別のリストが一覧の先頭に増えた場合は <c>true</c>、
    /// 選んでいるリストの名前と並び順が変わった場合は <c>false</c>。
    /// </param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task SyncAllCommand_アイテムが変わらない場合_行とテキストに触らない(
        bool isOtherListAdded)
    {
        // Arrange
        var sut = await CreateSyncedSutWithThreeItemsAsync();
        FakeGroupComboBox.Attach(sut);
        if (isOtherListAdded)
        {
            await AddListAtTopOnOtherDeviceAsync();
        }
        else
        {
            await ChangeSelectedOnOtherDeviceAsync(
                sut,
                remote => remote with { Name = "今日のランチ", SortOrder = 99 });
        }

        // 次のアイテムを打とうとして、改行したところ
        sut.ItemsText = "a\nb\nc\n";
        await sut.SavePendingChangesAsync();
        sut.SelectedEditableItem = sut.EditableItems[1];
        var rows = sut.EditableItems.ToList();
        var isReplacing = false;
        sut.EditableItemsReplacing += (_, _) => isReplacing = true;

        // Act
        await sut.SyncAllCommand.ExecuteAsync(null);

        // Assert
        Assert.Equal(
            isOtherListAdded ? "2/10" : "9/9",
            sut.SelectedGroupPositionText);
        Assert.False(isReplacing);
        Assert.Equal(rows, sut.EditableItems);
        Assert.Same(rows[1], sut.SelectedEditableItem);
        Assert.Equal("a\nb\nc\n", sut.ItemsText);
        Assert.Equal(3, sut.ItemCount);
    }
}
