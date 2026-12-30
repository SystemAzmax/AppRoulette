using AppRoulette.Sync;
using AppRoulette.Tests.Fakes;
using AppRoulette.ViewModels;

namespace AppRoulette.Tests.ViewModels;

/// <summary>
/// 同期の結果を画面に反映したあとの、リストの選択とリスト名の入力欄について、
/// <see cref="MainViewModel"/> を確かめるテスト。
/// </summary>
public sealed partial class MainViewModelSyncTests
{
    /// <summary>
    /// ほかの端末が、選んでいるリストを変えて、同期フォルダーに書いた状態にします。
    /// </summary>
    /// <param name="sut">SUT。</param>
    /// <param name="change">リストの変え方。</param>
    private async Task ChangeSelectedOnOtherDeviceAsync(
        MainViewModel sut,
        Func<SyncRoulette, SyncRoulette> change)
    {
        var remote = Assert.IsType<SyncRoulette>(
            (await ReadRemoteAsync()).Records[sut.SelectedGroup!.Uuid]);
        await OtherDevice().WriteRouletteAsync(change(remote) with
        {
            UpdatedAt = _time.GetUtcNow().AddMinutes(1),
            UpdatedBy = OTHER_DEVICE_ID,
        });
        _time.Advance(TimeSpan.FromMinutes(2));
    }

    /// <summary>
    /// ほかの端末が、リストを削除して、同期フォルダーに書いた状態にします。
    /// </summary>
    /// <param name="id">削除するリストの ID。</param>
    private async Task DeleteOnOtherDeviceAsync(Guid id)
    {
        await OtherDevice().WriteRouletteAsync(new SyncDeletedRoulette
        {
            Id = id,
            UpdatedAt = _time.GetUtcNow().AddMinutes(1),
            UpdatedBy = OTHER_DEVICE_ID,
        });
        _time.Advance(TimeSpan.FromMinutes(2));
    }

    /// <summary>
    /// ほかの端末が、一覧の先頭にリストを足して、同期フォルダーに書いた状態にします。
    /// </summary>
    private async Task AddListAtTopOnOtherDeviceAsync()
    {
        var added = await PutRemoteRouletteAsync("足したリスト");
        await OtherDevice().WriteRouletteAsync(added with { SortOrder = -1 });
        _time.Advance(TimeSpan.FromMinutes(1));
    }

    /// <summary>
    /// ほかの端末の並べ替えを取り込んで、画面のリストの選択が外れても、
    /// 同じリストを選んだままにすることを確かめます。
    /// </summary>
    [Fact]
    public async Task SyncAllCommand_選んでいるリストがほかの端末で動いた場合_選んだままにする()
    {
        // Arrange
        var sut = await CreateSyncedSutAsync();
        sut.SelectedGroup = sut.GroupList[^1];
        var selected = sut.SelectedGroup;
        FakeGroupComboBox.Attach(sut);
        await ChangeSelectedOnOtherDeviceAsync(
            sut,
            remote => remote with { SortOrder = -1 });

        // Act
        await sut.SyncAllCommand.ExecuteAsync(null);

        // Assert
        Assert.Same(selected, sut.SelectedGroup);
        Assert.Equal("Roulette9", sut.GroupNameText);
        Assert.Equal($"1/{LOCAL_COUNT}", sut.SelectedGroupPositionText);
    }

    /// <summary>
    /// 選んでいるリストが変わらなくても、ほかの端末で足したリストを取り込んだら、
    /// 位置の表示と「下へ」のボタンを更新することを確かめます。
    /// </summary>
    [Fact]
    public async Task SyncAllCommand_ほかの端末でリストが足された場合_位置とボタンを更新する()
    {
        // Arrange
        var sut = await CreateSyncedSutAsync();
        sut.SelectedGroup = sut.GroupList[^1];
        var shownPosition = sut.SelectedGroupPositionText;
        var isMoveDownEnabled = sut.MoveGroupDownCommand.CanExecute(null);
        await PutRemoteRouletteAsync("足したリスト");
        _time.Advance(TimeSpan.FromMinutes(1));

        // 画面と同じく、知らせがあったときだけ読み直す
        sut.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(sut.SelectedGroupPositionText))
            {
                shownPosition = sut.SelectedGroupPositionText;
            }
        };
        sut.MoveGroupDownCommand.CanExecuteChanged += (_, _) =>
            isMoveDownEnabled = sut.MoveGroupDownCommand.CanExecute(null);

        // Act
        await sut.SyncAllCommand.ExecuteAsync(null);

        // Assert
        Assert.Equal($"{LOCAL_COUNT}/{LOCAL_COUNT + 1}", shownPosition);
        Assert.True(isMoveDownEnabled);
    }

    /// <summary>
    /// 「変更」を押す前のリスト名があるときに、同じリストの変更を取り込んでも、
    /// 入力欄に触らず（触ると、入力の位置が先頭に戻るため）、
    /// アイテムだけを新しくすること、そのあとで別のリストを選んだら、
    /// そのリストの名前を出すことを確かめます。
    /// </summary>
    /// <param name="isMoved">
    /// ほかの端末で並び順も変えて、画面のリストの選択が外れるかどうか。
    /// </param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task SyncAllCommand_リスト名を入力している場合_入力した文字を残す(
        bool isMoved)
    {
        // Arrange
        var sut = await CreateSyncedSutAsync();
        sut.SelectedGroup = sut.GroupList[^1];
        FakeGroupComboBox.Attach(sut);
        await ChangeSelectedOnOtherDeviceAsync(
            sut,
            remote => remote with
            {
                Name = "今日のランチ",
                SortOrder = isMoved ? -1 : remote.SortOrder,
                Items = new[]
                {
                    new SyncRouletteItem(Guid.NewGuid(), "うどん", 1, true),
                },
            });
        sut.GroupNameText = "仕事用";
        var isNameTextChanged = false;
        sut.PropertyChanged += (_, e) =>
            isNameTextChanged |= e.PropertyName == nameof(sut.GroupNameText);

        // Act
        await sut.SyncAllCommand.ExecuteAsync(null);

        // Assert
        Assert.Equal("今日のランチ", sut.SelectedGroup?.DisplayName);
        Assert.Equal("うどん", Assert.Single(sut.EditableItems).Name);
        Assert.Equal("仕事用", sut.GroupNameText);
        Assert.False(isNameTextChanged);
        Assert.True(sut.IsGroupNameUnsaved);
        Assert.True(sut.RenameGroupCommand.CanExecute(null));

        sut.SelectedGroup = sut.GroupList.First(g => g.Id == 3);
        Assert.Equal("Roulette3", sut.GroupNameText);
        Assert.False(sut.IsGroupNameUnsaved);
    }

    /// <summary>
    /// リスト名を入力していなければ、ほかの端末で変えた名前を、
    /// 入力欄にも出すことを確かめます。
    /// </summary>
    [Fact]
    public async Task SyncAllCommand_リスト名を入力していない場合_新しい名前を入力欄に出す()
    {
        // Arrange
        var sut = await CreateSyncedSutAsync();
        await ChangeSelectedOnOtherDeviceAsync(
            sut,
            remote => remote with { Name = "今日のランチ" });

        // Act
        await sut.SyncAllCommand.ExecuteAsync(null);

        // Assert
        Assert.Equal("今日のランチ", sut.GroupNameText);
        Assert.False(sut.IsGroupNameUnsaved);
    }

    /// <summary>
    /// リスト名を入力しているリストが、ほかの端末で削除されたら、
    /// 入力した文字を、次に選ぶリストに残さないことを確かめます。
    /// </summary>
    [Fact]
    public async Task SyncAllCommand_リスト名を入力しているリストが消えた場合_次のリストの名前を出す()
    {
        // Arrange
        var sut = await CreateSyncedSutAsync();
        var removedId = sut.SelectedGroup!.Uuid;
        await DeleteOnOtherDeviceAsync(removedId);
        sut.GroupNameText = "仕事用";

        // Act
        await sut.SyncAllCommand.ExecuteAsync(null);

        // Assert
        Assert.NotEqual(removedId, sut.SelectedGroup?.Uuid);
        Assert.Equal("Roulette2", sut.GroupNameText);
        Assert.False(sut.IsGroupNameUnsaved);
    }

    /// <summary>
    /// リスト名を入力している間に、ほかの端末で足した別のリストが一覧の先頭に入り、
    /// 画面のリストの選択が外れても、入力した文字を残すことを確かめます。
    /// </summary>
    [Fact]
    public async Task SyncAllCommand_リスト名を入力中に別のリストが先頭に増えた場合_入力した文字を残す()
    {
        // Arrange
        var sut = await CreateSyncedSutAsync();
        var selected = sut.SelectedGroup;
        FakeGroupComboBox.Attach(sut);
        await AddListAtTopOnOtherDeviceAsync();
        sut.GroupNameText = "仕事用";

        // Act
        await sut.SyncAllCommand.ExecuteAsync(null);

        // Assert
        Assert.Same(selected, sut.SelectedGroup);
        Assert.Equal($"2/{LOCAL_COUNT + 1}", sut.SelectedGroupPositionText);
        Assert.Equal("仕事用", sut.GroupNameText);
        Assert.True(sut.IsGroupNameUnsaved);
    }

    /// <summary>
    /// 選んでいるリストが、ほかの端末で削除されたら、同じ位置のリストを、
    /// 最後のリストだったときは新しい最後のリストを選ぶことを確かめます。
    /// </summary>
    /// <param name="index">選んでいるリストの位置（0 から）。</param>
    /// <param name="expectedName">次に選ぶリストの名前。</param>
    [Theory]
    [InlineData(3, "Roulette5")]
    [InlineData(LOCAL_COUNT - 1, "Roulette8")]
    public async Task SyncAllCommand_選んでいるリストが消えた場合_同じ位置のリストを選ぶ(
        int index,
        string expectedName)
    {
        // Arrange
        var sut = await CreateSyncedSutAsync();
        sut.SelectedGroup = sut.GroupList[index];
        await DeleteOnOtherDeviceAsync(sut.SelectedGroup.Uuid);

        // Act
        await sut.SyncAllCommand.ExecuteAsync(null);

        // Assert
        Assert.Equal(LOCAL_COUNT - 1, sut.GroupList.Count);
        Assert.Equal(expectedName, sut.SelectedGroup?.DisplayName);
        Assert.Equal(expectedName, sut.GroupNameText);
    }
}
