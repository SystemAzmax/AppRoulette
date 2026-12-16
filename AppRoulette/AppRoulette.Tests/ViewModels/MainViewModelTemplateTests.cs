using System.Globalization;
using AppRoulette.Services;
using AppRoulette.Tests.Fakes;
using AppRoulette.ViewModels;

namespace AppRoulette.Tests.ViewModels;

/// <summary>
/// テンプレートからリストを作ることについて、
/// <see cref="MainViewModel"/> を確かめるテスト。
/// </summary>
public class MainViewModelTemplateTests
{
    /// <summary>テストで使う端末の ID。</summary>
    private static readonly Guid DEVICE_ID =
        Guid.Parse("11111111-2222-4333-8444-555555555555");

    /// <summary>テストの「今」の日時。</summary>
    private static readonly DateTimeOffset NOW =
        new(2026, 12, 16, 10, 0, 0, 0, TimeSpan.Zero);

    private readonly FakeGroupRepository _groups;
    private readonly FakeItemRepository _items = new();

    /// <summary>
    /// 空のリスト Roulette1〜9 で始めます。
    /// </summary>
    public MainViewModelTemplateTests()
    {
        _groups = new FakeGroupRepository { ItemRepository = _items };
    }

    /// <summary>
    /// SUT を作り、初期化します。
    /// </summary>
    /// <param name="templateProvider">
    /// テンプレートを返す処理。省略すると、日本語のアプリのテンプレート。
    /// </param>
    /// <returns>初期化した SUT。</returns>
    private async Task<MainViewModel> CreateSutAsync(
        Func<IReadOnlyList<RouletteTemplate>>? templateProvider = null)
    {
        var sut = new MainViewModel(
            new FakeRandomService(0),
            _items,
            _groups,
            new FakeAppSettingsRepository(),
            dialogService: new FakeDialogService(confirmResult: true),
            deviceStateStore: new FakeSyncDeviceStateStore(DEVICE_ID),
            timeProvider: new FakeTimeProvider(NOW),
            templateProvider: templateProvider ?? (() =>
                RouletteTemplates.LoadBundled(new CultureInfo("ja-JP"))));
        await sut.InitializeCommand.ExecuteAsync(null);
        return sut;
    }

    /// <summary>
    /// テンプレートの名前とアイテムで、一覧の最後にリストを作って選択し、
    /// 保存することを確かめます。
    /// </summary>
    [Fact]
    public async Task AddGroupFromTemplateCommand_テンプレートのリストを作って選択する()
    {
        // Arrange
        var sut = await CreateSutAsync();
        var template = sut.Templates[0];
        var lastSortOrder = sut.GroupList[^1].SortOrder;

        // Act
        await sut.AddGroupFromTemplateCommand.ExecuteAsync(template);

        // Assert
        var group = sut.SelectedGroup!;
        Assert.Same(group, sut.GroupList[^1]);
        Assert.Equal(template.Name, group.DisplayName);
        Assert.Equal(lastSortOrder + 1, group.SortOrder);
        Assert.Equal(NOW, group.UpdatedAt);
        Assert.Equal(DEVICE_ID, group.UpdatedBy);
        Assert.Equal(
            template.Items.Select(item => (item.Name, item.Weight)),
            group.Items.Select(item => (item.Name, item.Weight)));

        var stored = await _items.GetItemsByGroupAsync(group.Id);
        Assert.Equal(
            template.Items.Select(item => item.Name),
            stored.Select(item => item.Label));
        Assert.Contains(_groups.StoredGroups, g => g.Uuid == group.Uuid);
    }

    /// <summary>
    /// 同じテンプレートから 2 回作っても、リストと項目の ID は別になることを
    /// 確かめます（同期で別のリストとして扱うため）。
    /// </summary>
    [Fact]
    public async Task AddGroupFromTemplateCommand_2回作った場合_IDは別になる()
    {
        // Arrange
        var sut = await CreateSutAsync();
        var template = sut.Templates[0];

        // Act
        await sut.AddGroupFromTemplateCommand.ExecuteAsync(template);
        var first = sut.SelectedGroup!;
        await sut.AddGroupFromTemplateCommand.ExecuteAsync(template);
        var second = sut.SelectedGroup!;

        // Assert
        Assert.NotEqual(first.Uuid, second.Uuid);
        Assert.Empty(first.Items.Select(item => item.Uuid)
            .Intersect(second.Items.Select(item => item.Uuid)));
    }

    /// <summary>
    /// リストが 1 つも無いときも、テンプレートから作れることを確かめます。
    /// </summary>
    [Fact]
    public async Task AddGroupFromTemplateCommand_リストが無い場合_最初のリストにする()
    {
        // Arrange
        var sut = await CreateSutAsync();
        while (sut.GroupList.Count > 0)
        {
            await sut.DeleteGroupCommand.ExecuteAsync(null);
        }

        // Act
        await sut.AddGroupFromTemplateCommand.ExecuteAsync(sut.Templates[1]);

        // Assert
        var group = Assert.Single(sut.GroupList);
        Assert.Same(group, sut.SelectedGroup);
        Assert.Equal(0, group.SortOrder);
        Assert.False(sut.HasNoGroups);
    }

    /// <summary>
    /// テンプレートを渡さなかった場合は、何もしないことを確かめます。
    /// </summary>
    [Fact]
    public async Task AddGroupFromTemplateCommand_テンプレートが無い場合_何もしない()
    {
        // Arrange
        var sut = await CreateSutAsync();
        var count = sut.GroupList.Count;

        // Act
        await sut.AddGroupFromTemplateCommand.ExecuteAsync(null);

        // Assert
        Assert.Equal(count, sut.GroupList.Count);
    }

    /// <summary>
    /// テンプレートを読めない場合は、空の一覧にして、
    /// テンプレートから作れないようにすることを確かめます。
    /// </summary>
    [Fact]
    public async Task Templates_読めない場合_空にして作れないようにする()
    {
        // Arrange
        var sut = await CreateSutAsync(
            () => throw new InvalidDataException("テスト用の失敗"));

        // Act
        var templates = sut.Templates;

        // Assert
        Assert.Empty(templates);
        Assert.False(sut.HasTemplates);
    }
}
