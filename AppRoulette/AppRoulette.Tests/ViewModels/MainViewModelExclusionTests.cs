using AppRoulette.Models;
using AppRoulette.Tests.Fakes;
using AppRoulette.ViewModels;

namespace AppRoulette.Tests.ViewModels;

/// <summary>
/// 「除外中：2 / 6」の表示と、除外したアイテムを戻す「リセット」について、
/// <see cref="MainViewModel"/> を確かめるテスト。
/// </summary>
public class MainViewModelExclusionTests
{
    /// <summary>テストで使う端末の ID。</summary>
    private static readonly Guid DEVICE_ID =
        Guid.Parse("11111111-2222-4333-8444-555555555555");

    /// <summary>テストの「今」の日時。</summary>
    private static readonly DateTimeOffset NOW =
        new(2026, 12, 16, 10, 0, 0, 0, TimeSpan.Zero);

    /// <summary>最初のリストに入れるアイテムの数。</summary>
    private const int ITEM_COUNT = 4;

    /// <summary>保存を待つ最長の時間。</summary>
    private static readonly TimeSpan SAVE_TIMEOUT = TimeSpan.FromSeconds(5);

    /// <summary>保存を待つときに確かめる間隔（ミリ秒）。</summary>
    private const int POLL_INTERVAL_MILLISECONDS = 10;

    private readonly FakeGroupRepository _groups;
    private readonly FakeItemRepository _items = new();

    /// <summary>
    /// 最初のリスト Roulette1 にアイテム 4 件を入れて始めます。
    /// </summary>
    public MainViewModelExclusionTests()
    {
        _groups = new FakeGroupRepository { ItemRepository = _items };
        _items.InitializeWithItems(Enumerable.Range(1, ITEM_COUNT)
            .Select(i => new Item($"アイテム{i}", groupId: 1)));
    }

    /// <summary>
    /// SUT を作り、初期化します。
    /// </summary>
    /// <param name="dialogService">確認に使うダイアログ。省略すると、常に実行を選ぶ。</param>
    /// <returns>初期化した SUT。</returns>
    private async Task<MainViewModel> CreateSutAsync(
        FakeDialogService? dialogService = null)
    {
        var sut = new MainViewModel(
            new FakeRandomService(0),
            _items,
            _groups,
            new FakeAppSettingsRepository(),
            dialogService: dialogService
                ?? new FakeDialogService(confirmResult: true),
            deviceStateStore: new FakeSyncDeviceStateStore(DEVICE_ID),
            timeProvider: new FakeTimeProvider(NOW));
        await sut.InitializeCommand.ExecuteAsync(null);
        return sut;
    }

    /// <summary>
    /// 「当たったら除外」を ON にして 1 回回し、当たったアイテムを除外します。
    /// </summary>
    /// <param name="sut">回す SUT。</param>
    private static void SpinAndExcludeWinner(MainViewModel sut)
    {
        sut.IsExcludeOnWinEnabled = true;
        sut.SpinCommand.Execute(null);
        sut.ExcludeWinnerIfNeeded();
    }

    /// <summary>
    /// 条件を満たすまで待ちます。自動保存のように、遅れて終わる処理に使います。
    /// </summary>
    /// <param name="condition">待つ条件。</param>
    private static async Task WaitUntilAsync(Func<bool> condition)
    {
        var deadline = DateTime.UtcNow + SAVE_TIMEOUT;
        while (!condition() && DateTime.UtcNow < deadline)
        {
            await Task.Delay(POLL_INTERVAL_MILLISECONDS);
        }
    }

    /// <summary>
    /// 「当たったら除外」が OFF で除外中のアイテムも無いときは、
    /// 「除外中」を出さず、リセットもできないことを確かめます。
    /// </summary>
    [Fact]
    public async Task IsExclusionStatusVisible_除外モードOFFで除外中のアイテムが無いときは出さない()
    {
        // Arrange & Act
        var sut = await CreateSutAsync();

        // Assert
        Assert.False(sut.IsExclusionStatusVisible);
        Assert.Equal(0, sut.ExcludedItemCount);
        Assert.False(sut.RestoreExcludedItemsCommand.CanExecute(null));
    }

    /// <summary>
    /// 「当たったら除外」を ON にすると、除外中のアイテムが無くても
    /// 「除外中：0 / 4」を出し、そのことを画面に知らせることを確かめます。
    /// </summary>
    [Fact]
    public async Task IsExclusionStatusVisible_除外モードをONにすると出す()
    {
        // Arrange
        var sut = await CreateSutAsync();
        var changed = new List<string?>();
        sut.PropertyChanged += (_, e) => changed.Add(e.PropertyName);

        // Act
        sut.IsExcludeOnWinEnabled = true;

        // Assert
        Assert.True(sut.IsExclusionStatusVisible);
        Assert.Equal("除外中：0 / 4", sut.ExclusionStatusText);
        Assert.Contains(
            nameof(MainViewModel.IsExclusionStatusVisible), changed);
        Assert.Contains(nameof(MainViewModel.ExclusionStatusText), changed);
        Assert.False(sut.RestoreExcludedItemsCommand.CanExecute(null));
    }

    /// <summary>
    /// 当たったアイテムを除外すると、除外中の数とすべての数を出し、
    /// リセットできるようになることを確かめます。
    /// </summary>
    [Fact]
    public async Task ExclusionStatusText_当たって除外すると除外中の数とすべての数を出す()
    {
        // Arrange
        var sut = await CreateSutAsync();
        var canExecuteChanged = 0;
        sut.RestoreExcludedItemsCommand.CanExecuteChanged +=
            (_, _) => canExecuteChanged++;

        // Act
        SpinAndExcludeWinner(sut);

        // Assert
        Assert.Equal(1, sut.ExcludedItemCount);
        Assert.Equal("除外中：1 / 4", sut.ExclusionStatusText);
        Assert.True(sut.RestoreExcludedItemsCommand.CanExecute(null));
        Assert.True(canExecuteChanged > 0);
    }

    /// <summary>
    /// 編集表に名前が空の行があって、リストと位置がずれていても、
    /// 当たったアイテムだけを除外することを確かめます。
    /// </summary>
    [Fact]
    public async Task ExcludeWinnerIfNeeded_名前が空の行があっても当たったアイテムを除外する()
    {
        // Arrange
        var sut = await CreateSutAsync();
        sut.EditableItems[0].Name = string.Empty;

        // Act
        SpinAndExcludeWinner(sut);

        // Assert
        Assert.Equal(
            [("アイテム2", false), ("アイテム3", true), ("アイテム4", true)],
            sut.SelectedGroup!.Items.Select(i => (i.Name, i.IsEnabled)));
        Assert.Equal(
            [true, false, true, true],
            sut.EditableItems.Select(i => i.IsEnabled));
    }

    /// <summary>
    /// 「当たったら除外」が OFF でも、手で「有効」を外したアイテムがあれば
    /// 「除外中」を出すことを確かめます。
    /// </summary>
    [Fact]
    public async Task IsExclusionStatusVisible_除外モードOFFでも無効のアイテムがあれば出す()
    {
        // Arrange
        var sut = await CreateSutAsync();

        // Act
        sut.EditableItems[0].IsEnabled = false;

        // Assert
        Assert.False(sut.IsExcludeOnWinEnabled);
        Assert.True(sut.IsExclusionStatusVisible);
        Assert.Equal("除外中：1 / 4", sut.ExclusionStatusText);
    }

    /// <summary>
    /// 英語の表示では「Removed: 1 / 4」の形で出すことを確かめます。
    /// </summary>
    [Fact]
    public async Task ExclusionStatusText_英語の表示ではRemovedの形で出す()
    {
        // Arrange
        using var culture = TestCulture.Use("en-US");
        var sut = await CreateSutAsync();

        // Act
        SpinAndExcludeWinner(sut);

        // Assert
        Assert.Equal("Removed: 1 / 4", sut.ExclusionStatusText);
    }

    /// <summary>
    /// 回転中はリセットできないことを確かめます。
    /// </summary>
    [Fact]
    public async Task RestoreExcludedItemsCommand_回転中は実行できない()
    {
        // Arrange
        var sut = await CreateSutAsync();
        SpinAndExcludeWinner(sut);

        // Act
        sut.IsSpinning = true;

        // Assert
        Assert.False(sut.RestoreExcludedItemsCommand.CanExecute(null));
    }

    /// <summary>
    /// 確認のあと、すべてのアイテムを有効に戻し、
    /// 更新日時と端末を記録して保存することを確かめます。
    /// </summary>
    [Fact]
    public async Task RestoreExcludedItemsCommand_確認のあとすべて有効に戻して保存する()
    {
        // Arrange
        var dialog = new FakeDialogService(confirmResult: true);
        var sut = await CreateSutAsync(dialog);
        SpinAndExcludeWinner(sut);
        sut.EditableItems.First(item => item.IsEnabled).IsEnabled = false;
        await WaitUntilAsync(() => _items.GetItemsByGroupAsync(1).Result
            .Count(item => !item.IsEnabled) == 2);
        var group = sut.SelectedGroup!;
        group.UpdatedAt = DateTimeOffset.MinValue;

        // Act
        await sut.RestoreExcludedItemsCommand.ExecuteAsync(null);

        // Assert
        Assert.Equal(1, dialog.ConfirmCallCount);
        Assert.Contains(group.DisplayName, dialog.LastConfirmMessage);
        Assert.Contains("2", dialog.LastConfirmMessage);
        Assert.All(group.Items, item => Assert.True(item.IsEnabled));
        Assert.All(sut.EditableItems, item => Assert.True(item.IsEnabled));
        Assert.Equal(ITEM_COUNT, sut.WheelItems.Count);
        Assert.Equal(-1, sut.SelectedItemIndex);
        Assert.Equal("除外中：0 / 4", sut.ExclusionStatusText);
        Assert.True(sut.IsExclusionStatusVisible);
        Assert.False(sut.RestoreExcludedItemsCommand.CanExecute(null));

        await WaitUntilAsync(() => _items.GetItemsByGroupAsync(1).Result
            .All(item => item.IsEnabled));
        Assert.All(
            await _items.GetItemsByGroupAsync(1),
            item => Assert.True(item.IsEnabled));
        Assert.Equal(NOW, group.UpdatedAt);
        Assert.Equal(DEVICE_ID, group.UpdatedBy);
    }

    /// <summary>
    /// 確認でキャンセルしたときは、除外したアイテムを戻さないことを確かめます。
    /// </summary>
    [Fact]
    public async Task RestoreExcludedItemsCommand_キャンセルしたときは戻さない()
    {
        // Arrange
        var dialog = new FakeDialogService(confirmResult: false);
        var sut = await CreateSutAsync(dialog);
        SpinAndExcludeWinner(sut);

        // Act
        await sut.RestoreExcludedItemsCommand.ExecuteAsync(null);

        // Assert
        Assert.Equal(1, dialog.ConfirmCallCount);
        Assert.Equal(1, sut.ExcludedItemCount);
        Assert.Equal(ITEM_COUNT - 1, sut.WheelItems.Count);
    }

    /// <summary>
    /// リストを切り替えると、切り替え先のリストの除外中の数を出すことを確かめます。
    /// </summary>
    [Fact]
    public async Task ExclusionStatusText_リストを切り替えると切り替え先の数を出す()
    {
        // Arrange
        var sut = await CreateSutAsync();
        SpinAndExcludeWinner(sut);

        // Act
        sut.SelectedGroup = sut.GroupList[1];

        // Assert
        Assert.Equal(0, sut.ExcludedItemCount);
        Assert.False(sut.IsExclusionStatusVisible);
        Assert.False(sut.RestoreExcludedItemsCommand.CanExecute(null));
    }
}
