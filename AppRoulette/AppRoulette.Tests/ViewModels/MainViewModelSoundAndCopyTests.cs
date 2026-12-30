using AppRoulette.Models;
using AppRoulette.Tests.Fakes;
using AppRoulette.ViewModels;

namespace AppRoulette.Tests.ViewModels;

/// <summary>
/// 効果音の設定と結果のコピーについて、
/// <see cref="MainViewModel"/> を確かめるテスト。
/// </summary>
public class MainViewModelSoundAndCopyTests
{
    private readonly FakeGroupRepository _groups;
    private readonly FakeItemRepository _items = new();
    private readonly FakeAppSettingsRepository _settings = new();

    /// <summary>
    /// 最初のリスト Roulette1 にアイテム 3 件を入れて始めます。
    /// </summary>
    public MainViewModelSoundAndCopyTests()
    {
        _groups = new FakeGroupRepository { ItemRepository = _items };
        _items.InitializeWithItems(new[]
        {
            new Item("カレー", groupId: 1),
            new Item("ラーメン", groupId: 1),
            new Item("うどん", groupId: 1),
        });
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
    /// 保存していないときは、効果音を鳴らす設定で始まることを確かめます。
    /// </summary>
    [Fact]
    public async Task IsSoundEffectsEnabled_保存していないときは鳴らす()
    {
        // Act
        var sut = await CreateSutAsync();

        // Assert
        Assert.True(sut.IsSoundEffectsEnabled);
        Assert.Equal(0, _settings.SaveSoundEffectsEnabledCallCount);
    }

    /// <summary>
    /// 保存した設定を起動のときに読み、読んだ値は保存し直さないことを確かめます。
    /// </summary>
    [Fact]
    public async Task IsSoundEffectsEnabled_保存した設定を読む()
    {
        // Arrange
        _settings.SoundEffectsEnabled = false;

        // Act
        var sut = await CreateSutAsync();

        // Assert
        Assert.False(sut.IsSoundEffectsEnabled);
        Assert.Equal(0, _settings.SaveSoundEffectsEnabledCallCount);
    }

    /// <summary>
    /// 設定を変えると保存することを確かめます。
    /// </summary>
    [Fact]
    public async Task IsSoundEffectsEnabled_変えると保存する()
    {
        // Arrange
        var sut = await CreateSutAsync();

        // Act
        sut.IsSoundEffectsEnabled = false;

        // Assert
        Assert.Equal(1, _settings.SaveSoundEffectsEnabledCallCount);
        Assert.False(_settings.SoundEffectsEnabled);
    }

    /// <summary>
    /// 設定を読めないときは、鳴らす設定のまま起動することを確かめます。
    /// </summary>
    [Fact]
    public async Task IsSoundEffectsEnabled_読めないときは鳴らす設定のまま起動する()
    {
        // Arrange
        _settings.SoundEffectsEnabled = false;
        _settings.ShouldFailOnLoadSoundEffects = true;

        // Act
        var sut = await CreateSutAsync();

        // Assert
        Assert.True(sut.IsSoundEffectsEnabled);
        Assert.NotNull(sut.SelectedGroup);
    }

    /// <summary>
    /// 結果が出ていないときは、コピーする文字を作らないことを確かめます。
    /// </summary>
    [Fact]
    public async Task CreateResultCopyText_結果が出ていないときはnull()
    {
        // Act
        var sut = await CreateSutAsync();

        // Assert
        Assert.Null(sut.CreateResultCopyText());
    }

    /// <summary>
    /// 結果を「リスト名：項目名」の 1 行にすることを確かめます。
    /// </summary>
    [Fact]
    public async Task CreateResultCopyText_リスト名と当たった項目名の1行にする()
    {
        // Arrange
        var sut = await CreateSutAsync();

        // Act
        sut.SpinCommand.Execute(null);

        // Assert
        var winner = sut.WheelItems[sut.SelectedItemIndex].Name;
        Assert.Equal(
            $"{sut.SelectedGroup!.DisplayName}：{winner}",
            sut.CreateResultCopyText());
    }

    /// <summary>
    /// 回したあとにリストやアイテムを変えても、
    /// 回したときの結果のままにすることを確かめます。
    /// </summary>
    [Fact]
    public async Task CreateResultCopyText_回したあとに編集した場合_回したときの結果にする()
    {
        // Arrange
        var sut = await CreateSutAsync();
        sut.SpinCommand.Execute(null);

        // Act
        sut.ItemsText = "そば";
        sut.SelectedGroup = sut.GroupList[1];

        // Assert
        Assert.Equal(
            $"{sut.GroupList[0].DisplayName}：カレー",
            sut.CreateResultCopyText());
    }

    /// <summary>
    /// 英語の表示では「リスト名: 項目名」の形にすることを確かめます。
    /// </summary>
    [Fact]
    public async Task CreateResultCopyText_英語の表示ではコロンと空白で区切る()
    {
        // Arrange
        using var culture = TestCulture.Use("en-US");
        var sut = await CreateSutAsync();

        // Act
        sut.SpinCommand.Execute(null);

        // Assert
        var winner = sut.WheelItems[sut.SelectedItemIndex].Name;
        Assert.Equal(
            $"{sut.SelectedGroup!.DisplayName}: {winner}",
            sut.CreateResultCopyText());
    }
}
