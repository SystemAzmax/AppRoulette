using AppRoulette.Resources;
using AppRoulette.Tests.Fakes;
using AppRoulette.ViewModels;

namespace AppRoulette.Tests.ViewModels;

/// <summary>
/// 外観（テーマ）と表示の言語の設定について、
/// <see cref="MainViewModel"/> を確かめるテスト。
/// </summary>
public class MainViewModelAppearanceTests
{
    private readonly FakeGroupRepository _groups;
    private readonly FakeItemRepository _items = new();
    private readonly FakeAppSettingsRepository _settings = new();

    /// <summary>
    /// アイテムの無いリストで始めます。
    /// </summary>
    public MainViewModelAppearanceTests()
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
            _settings);
        await sut.InitializeCommand.ExecuteAsync(null);
        return sut;
    }

    /// <summary>
    /// 保存していないときは、どちらも Windows に合わせ、再起動は要らないことを
    /// 確かめます。
    /// </summary>
    [Fact]
    public async Task 保存していないときは_Windowsに合わせる()
    {
        // Act
        var sut = await CreateSutAsync();

        // Assert
        Assert.Equal(AppTheme.System, sut.Theme);
        Assert.Null(sut.DisplayLanguage);
        Assert.False(sut.IsLanguageRestartRequired);
    }

    /// <summary>
    /// 保存した設定を起動のときに読み、読んだ値は保存し直さないことを確かめます。
    /// </summary>
    [Fact]
    public async Task 保存した設定を読み_保存し直さない()
    {
        // Arrange
        _settings.Theme = AppTheme.Dark;
        _settings.DisplayLanguage = AppAppearance.ENGLISH;

        // Act
        var sut = await CreateSutAsync();

        // Assert
        Assert.Equal(AppTheme.Dark, sut.Theme);
        Assert.Equal(AppAppearance.ENGLISH, sut.DisplayLanguage);
        Assert.False(sut.IsLanguageRestartRequired);
        Assert.Equal(0, _settings.SaveThemeCallCount);
        Assert.Equal(0, _settings.SaveDisplayLanguageCallCount);
    }

    /// <summary>
    /// テーマを変えると保存することを確かめます。
    /// </summary>
    [Fact]
    public async Task Theme_変えると保存する()
    {
        // Arrange
        var sut = await CreateSutAsync();

        // Act
        sut.Theme = AppTheme.Light;

        // Assert
        Assert.Equal(AppTheme.Light, _settings.Theme);
        Assert.Equal(1, _settings.SaveThemeCallCount);
    }

    /// <summary>
    /// 表示の言語を変えると保存し、起動したときの言語と違えば再起動が要り、
    /// 戻せば要らなくなることを確かめます。
    /// </summary>
    [Fact]
    public async Task DisplayLanguage_変えると保存し_再起動が要るかが変わる()
    {
        // Arrange
        var sut = await CreateSutAsync();
        var changed = new List<string?>();
        sut.PropertyChanged += (_, e) => changed.Add(e.PropertyName);

        // Act
        sut.DisplayLanguage = AppAppearance.JAPANESE;

        // Assert
        Assert.Equal(AppAppearance.JAPANESE, _settings.DisplayLanguage);
        Assert.True(sut.IsLanguageRestartRequired);
        Assert.Contains(
            nameof(MainViewModel.IsLanguageRestartRequired),
            changed);

        // Act（戻す）
        sut.DisplayLanguage = null;

        // Assert
        Assert.Null(_settings.DisplayLanguage);
        Assert.False(sut.IsLanguageRestartRequired);
        Assert.Equal(2, _settings.SaveDisplayLanguageCallCount);
    }

    /// <summary>
    /// 選べない言語は、Windows に合わせる（null）として扱うことを確かめます。
    /// </summary>
    [Fact]
    public async Task DisplayLanguage_選べない言語はWindowsに合わせる()
    {
        // Arrange
        _settings.DisplayLanguage = AppAppearance.ENGLISH;
        var sut = await CreateSutAsync();

        // Act
        sut.DisplayLanguage = "fr-FR";

        // Assert
        Assert.Null(sut.DisplayLanguage);
        Assert.Null(_settings.DisplayLanguage);
        Assert.True(sut.IsLanguageRestartRequired);
    }
}
