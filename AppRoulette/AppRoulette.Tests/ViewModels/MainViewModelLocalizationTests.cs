using System.Globalization;
using AppRoulette.Services;
using AppRoulette.Tests.Fakes;
using AppRoulette.ViewModels;

namespace AppRoulette.Tests.ViewModels;

/// <summary>
/// 表示言語が英語のときに、<see cref="MainViewModel"/> が
/// 英語の名前と見出しを使うこと、
/// CSV の見出しは日本語と英語のどちらでも読めることを確かめるテスト。
/// </summary>
public class MainViewModelLocalizationTests
{
    private readonly FakeGroupRepository _groups;
    private readonly FakeItemRepository _items = new();

    /// <summary>
    /// 空のリスト Roulette1〜9 で始めます。
    /// </summary>
    public MainViewModelLocalizationTests()
    {
        _groups = new FakeGroupRepository { ItemRepository = _items };
    }

    /// <summary>
    /// SUT を作り、初期化します。
    /// </summary>
    /// <returns>初期化した SUT。</returns>
    private async Task<MainViewModel> CreateSutAsync()
    {
        var sut = new MainViewModel(
            new FakeRandomService(0),
            _items,
            _groups,
            new FakeAppSettingsRepository(),
            dialogService: new FakeDialogService(confirmResult: true),
            deviceStateStore: new FakeSyncDeviceStateStore(Guid.NewGuid()),
            timeProvider: new FakeTimeProvider(
                FakeGroupRepository.INITIAL_TIME),
            templateProvider: () =>
                RouletteTemplates.LoadBundled(CultureInfo.CurrentUICulture));
        await sut.InitializeCommand.ExecuteAsync(null);
        return sut;
    }

    /// <summary>
    /// 英語の画面では、追加したリストの名前を英語にすることを確かめます。
    /// </summary>
    [Fact]
    public async Task AddGroupCommand_英語の場合_英語の名前で追加する()
    {
        // Arrange
        using var culture = TestCulture.Use(TestCulture.ENGLISH_CULTURE);
        var sut = await CreateSutAsync();

        // Act
        await sut.AddGroupCommand.ExecuteAsync(null);

        // Assert
        Assert.Equal("New List", sut.SelectedGroup?.DisplayName);
    }

    /// <summary>
    /// 英語の画面では、複製したリストの名前を英語にすることを確かめます。
    /// </summary>
    [Fact]
    public async Task DuplicateGroupCommand_英語の場合_英語の名前で複製する()
    {
        // Arrange
        using var culture = TestCulture.Use(TestCulture.ENGLISH_CULTURE);
        var sut = await CreateSutAsync();

        // Act
        await sut.DuplicateGroupCommand.ExecuteAsync(null);

        // Assert
        Assert.Equal("Roulette1 Copy", sut.SelectedGroup?.DisplayName);
    }

    /// <summary>
    /// CSV に書き出す見出しが、画面の言語に合うことを確かめます。
    /// </summary>
    /// <param name="cultureName">表示言語。</param>
    /// <param name="expectedHeader">期待する見出し。</param>
    [Theory]
    [InlineData("ja-JP", "アイテム名,Weight")]
    [InlineData("en-US", "Item,Weight")]
    public async Task ExportItemsToCsv_表示言語の見出しを付ける(
        string cultureName,
        string expectedHeader)
    {
        // Arrange
        using var culture = TestCulture.Use(cultureName);
        var sut = await CreateSutAsync();

        // Act
        var csv = sut.ExportItemsToCsv();

        // Assert
        Assert.Equal(expectedHeader + "\n", csv);
    }

    /// <summary>
    /// 別の言語の画面で書き出した CSV も、見出しを除いて読み込むことを確かめます。
    /// </summary>
    /// <param name="cultureName">読み込むときの表示言語。</param>
    /// <param name="header">CSV の見出し。</param>
    [Theory]
    [InlineData("ja-JP", "Item,Weight")]
    [InlineData("en-US", "アイテム名,Weight")]
    [InlineData("en-US", "Item,Weight")]
    public async Task ImportItemsFromCsvAsync_どちらの言語の見出しも除いて読み込む(
        string cultureName,
        string header)
    {
        // Arrange
        using var culture = TestCulture.Use(cultureName);
        var sut = await CreateSutAsync();

        // Act
        await sut.ImportItemsFromCsvAsync(header + "\nA,3\nB\n");

        // Assert
        Assert.Equal("A,3\nB,1", sut.ItemsText);
    }

    /// <summary>
    /// 英語の画面では、バックアップの読み込みの誤りを英語で知らせることを確かめます。
    /// </summary>
    [Fact]
    public void BackupSerializer_英語の場合_英語の誤りの文を使う()
    {
        // Arrange
        using var culture = TestCulture.Use(TestCulture.ENGLISH_CULTURE);
        var json = "{ \"App\": \"OtherApp\", \"FormatVersion\": 1, "
            + "\"Groups\": [] }";

        // Act
        var ex = Assert.Throws<BackupFormatException>(
            () => BackupSerializer.Deserialize(json));

        // Assert
        Assert.Equal("This file isn't an AppRoulette backup.", ex.Message);
    }
}
