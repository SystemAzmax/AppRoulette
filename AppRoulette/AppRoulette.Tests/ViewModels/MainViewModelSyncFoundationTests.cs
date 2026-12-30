using System.Globalization;
using AppRoulette.Models;
using AppRoulette.Services;
using AppRoulette.Sync;
using AppRoulette.Tests.Fakes;
using AppRoulette.ViewModels;

namespace AppRoulette.Tests.ViewModels;

/// <summary>
/// 同期のための記録（初回のテンプレート、UUID、更新日時と更新した端末、削除の記録、並び順）
/// について、<see cref="MainViewModel"/> を確かめるテスト。
/// </summary>
public class MainViewModelSyncFoundationTests
{
    /// <summary>テストで使う端末の ID。</summary>
    private static readonly Guid DEVICE_ID =
        Guid.Parse("11111111-2222-4333-8444-555555555555");

    /// <summary>テストの「今」の日時。</summary>
    private static readonly DateTimeOffset NOW =
        new(2026, 12, 16, 10, 0, 0, 0, TimeSpan.Zero);

    private readonly FakeGroupRepository _groups;
    private readonly FakeItemRepository _items = new();
    private readonly FakeAppSettingsRepository _settings = new();
    private readonly FakeTimeProvider _time = new(NOW);

    /// <summary>
    /// 既定では、今の版から上げた PC（空のリスト Roulette1〜9）で始めます。
    /// </summary>
    public MainViewModelSyncFoundationTests()
    {
        _groups = new FakeGroupRepository { ItemRepository = _items };
    }

    /// <summary>
    /// SUT を作り、初期化します。
    /// </summary>
    /// <param name="groups">グループのフェイク。省略すると既定のもの。</param>
    /// <param name="backupRepository">バックアップのフェイク。</param>
    /// <returns>初期化した SUT。</returns>
    private async Task<MainViewModel> CreateSutAsync(
        FakeGroupRepository? groups = null,
        FakeBackupRepository? backupRepository = null)
    {
        var groupRepository = groups ?? _groups;
        groupRepository.ItemRepository ??= _items;
        var sut = new MainViewModel(
            new FakeRandomService(0),
            _items,
            groupRepository,
            _settings,
            dialogService: new FakeDialogService(confirmResult: true),
            backupRepository: backupRepository,
            deviceStateStore: new FakeSyncDeviceStateStore(DEVICE_ID),
            timeProvider: _time,
            templateProvider: () =>
                RouletteTemplates.LoadBundled(new CultureInfo("ja-JP")));
        await sut.InitializeCommand.ExecuteAsync(null);
        return sut;
    }

    /// <summary>
    /// 自動保存が終わり、保存状態が「保存済み」になるまで（最大 5 秒）待ちます。
    /// </summary>
    private static async Task WaitForAutoSaveAsync(MainViewModel sut)
    {
        var deadline = DateTime.UtcNow.AddSeconds(5);
        while (sut.SaveStatusText != "保存済み" && DateTime.UtcNow < deadline)
        {
            await Task.Delay(10);
        }
    }

    /// <summary>
    /// 保存しているグループを、番号で取得します。
    /// </summary>
    private RouletteGroup Stored(int id) => _groups.StoredGroups.Single(g => g.Id == id);

    // ---------------------------------------------------------------
    // 初回のテンプレート
    // ---------------------------------------------------------------

    [Fact]
    public async Task InitializeAsync_新しく入れた場合_テンプレート3つを入れる()
    {
        // Arrange
        var groups = new FakeGroupRepository(initialGroupCount: 0);

        // Act
        var sut = await CreateSutAsync(groups);

        // Assert
        Assert.Equal(
            new[] { "今日のランチ", "じゃんけん", "サイコロ（1〜6）" },
            sut.GroupList.Select(group => group.DisplayName));
        Assert.Equal(new[] { 6, 3, 6 }, sut.GroupList.Select(group => group.Items.Count));
        Assert.Equal(new long[] { 0, 1, 2 }, sut.GroupList.Select(group => group.SortOrder));
        Assert.All(sut.GroupList, group =>
        {
            Assert.Equal(DEVICE_ID, group.UpdatedBy);
            Assert.Equal(NOW, group.UpdatedAt);
            Assert.Equal(NOW, group.CreatedAt);
        });
        Assert.Equal("グー", sut.GroupList[1].Items[0].Name);
        Assert.True(_settings.InitialSetupDone);
        Assert.Same(sut.GroupList[0], sut.SelectedGroup);
    }

    [Fact]
    public async Task InitializeAsync_初回の準備が済んでいてリストが無い場合_テンプレートを入れ直さない()
    {
        // Arrange
        _settings.InitialSetupDone = true;

        // Act
        var sut = await CreateSutAsync(new FakeGroupRepository(initialGroupCount: 0));

        // Assert
        Assert.Empty(sut.GroupList);
        Assert.True(sut.HasNoGroups);
    }

    [Fact]
    public async Task InitializeAsync_削除の記録だけがある場合_テンプレートを入れない()
    {
        // Arrange：ほかの端末から同期した削除の記録だけがある
        var groups = new FakeGroupRepository(initialGroupCount: 0);
        groups.AddDeletedGroup(new SyncDeletedRoulette
        {
            Id = Guid.NewGuid(),
            UpdatedAt = NOW.AddDays(-1),
        });

        // Act
        var sut = await CreateSutAsync(groups);

        // Assert
        Assert.Empty(sut.GroupList);
        Assert.True(_settings.InitialSetupDone);
    }

    [Fact]
    public async Task InitializeAsync_今の版から上げた場合_リストをそのまま使う()
    {
        // Act
        var sut = await CreateSutAsync();

        // Assert
        Assert.Equal(
            Enumerable.Range(1, FakeGroupRepository.DEFAULT_GROUP_COUNT)
                .Select(i => $"Roulette{i}"),
            sut.GroupList.Select(group => group.DisplayName));
        Assert.True(_settings.InitialSetupDone);
        Assert.Equal(0, _items.SaveItemsCallCount);
    }

    [Fact]
    public void LoadBundled_日本語以外の場合_英語の名前を使う()
    {
        // Act
        var english = RouletteTemplates.LoadBundled(new CultureInfo("fr-FR"));
        var japanese = RouletteTemplates.LoadBundled(new CultureInfo("ja"));

        // Assert
        Assert.Equal(
            new[] { "Today's Lunch", "Rock Paper Scissors", "Dice (1-6)" },
            english.Select(template => template.Name));
        Assert.Equal("Curry", english[0].Items[0].Name);
        Assert.Equal("今日のランチ", japanese[0].Name);
        Assert.All(english.SelectMany(template => template.Items), item =>
            Assert.InRange(item.Weight, SyncFormat.MIN_WEIGHT, SyncFormat.MAX_WEIGHT));
    }

    [Fact]
    public async Task InitializeAsync_端末のIDを読む()
    {
        // Act
        var sut = await CreateSutAsync();

        // Assert
        Assert.Equal(DEVICE_ID, sut.DeviceId);
    }

    // ---------------------------------------------------------------
    // アイテムの保存
    // ---------------------------------------------------------------

    [Fact]
    public async Task SelectedGroup_選んだだけの場合_保存せず更新日時を進めない()
    {
        // Arrange
        _items.InitializeWithItems(new[] { new Item("A", groupId: 2) });
        var sut = await CreateSutAsync();

        // Act
        foreach (var group in sut.GroupList.ToList())
        {
            sut.SelectedGroup = group;
            await WaitForAutoSaveAsync(sut);
        }

        // Assert
        Assert.Equal(0, _items.SaveItemsCallCount);
        Assert.All(_groups.StoredGroups, group =>
        {
            Assert.Equal(FakeGroupRepository.INITIAL_TIME, group.UpdatedAt);
            Assert.Null(group.UpdatedBy);
        });
    }

    [Fact]
    public async Task ItemsText_アイテムを変えた場合_更新日時と端末を記録して同じ名前のIDを引き継ぐ()
    {
        // Arrange
        var sut = await CreateSutAsync();
        sut.ItemsText = "A,1\nB,2";
        await WaitForAutoSaveAsync(sut);
        var firstIds = sut.SelectedGroup!.Items.Select(item => item.Uuid).ToList();
        _time.Advance(TimeSpan.FromMinutes(1));

        // Act
        sut.ItemsText = "C,1\nB,3\nA,1";
        await WaitForAutoSaveAsync(sut);

        // Assert
        var items = sut.SelectedGroup.Items;
        Assert.Equal(firstIds[1], items[1].Uuid);
        Assert.Equal(firstIds[0], items[2].Uuid);
        Assert.DoesNotContain(items[0].Uuid, firstIds);

        var stored = Stored(sut.SelectedGroup.Id);
        Assert.Equal(NOW.AddMinutes(1), stored.UpdatedAt);
        Assert.Equal(DEVICE_ID, stored.UpdatedBy);
        Assert.Equal(
            items.Select(item => item.Uuid),
            (await _items.GetItemsByGroupAsync(stored.Id)).Select(item => item.Uuid));
    }

    [Fact]
    public async Task EditableItems_有効を切り替えた場合_IDを変えずに更新日時を記録する()
    {
        // Arrange
        var sut = await CreateSutAsync();
        sut.ItemsText = "A\nB\nC";
        await WaitForAutoSaveAsync(sut);
        var ids = sut.SelectedGroup!.Items.Select(item => item.Uuid).ToList();
        _time.Advance(TimeSpan.FromMinutes(2));

        // Act
        sut.EditableItems[0].IsEnabled = false;
        await WaitForAutoSaveAsync(sut);

        // Assert
        Assert.Equal(ids, sut.SelectedGroup.Items.Select(item => item.Uuid));
        Assert.False(sut.SelectedGroup.Items[0].IsEnabled);
        Assert.Equal(NOW.AddMinutes(2), Stored(sut.SelectedGroup.Id).UpdatedAt);
    }

    /// <summary>
    /// 名前の前後に空白があるアイテムを保存している場合に、リストを選び直しても、
    /// ID と「無効」が変わらず、保存もしないことを確かめます。
    /// </summary>
    /// <param name="name">前後に空白がある名前。</param>
    [Theory]
    [InlineData("りんご ")]
    [InlineData("りんご　")]
    [InlineData(" りんご")]
    public async Task SelectedGroup_名前の前後に空白がある場合_選び直してもIDと無効を保つ(
        string name)
    {
        // Arrange
        var item = new Item(name, groupId: 1) { IsEnabled = false };
        _items.InitializeWithItems(
            [item, new Item("みかん", groupId: 1), new Item("もも", groupId: 1)]);
        var sut = await CreateSutAsync();

        // Act
        sut.SelectedGroup = sut.GroupList[1];
        sut.SelectedGroup = sut.GroupList[0];
        await WaitForAutoSaveAsync(sut);

        // Assert
        var first = sut.SelectedGroup.Items[0];
        Assert.Equal(item.Uuid, first.Uuid);
        Assert.False(first.IsEnabled);
        Assert.Equal(2, sut.WheelItems.Count);
        Assert.Equal(item.Uuid, sut.EditableItems[0].Uuid);
        Assert.False(sut.EditableItems[0].IsEnabled);
        Assert.Equal(0, _items.SaveItemsCallCount);
    }

    /// <summary>
    /// 名前の前後に空白があるアイテムがある場合に、テキストのほかの行を変えても、
    /// ID と「無効」が変わらないことを確かめます。
    /// </summary>
    [Fact]
    public async Task ItemsText_名前の前後に空白がある場合_IDと無効を引き継ぐ()
    {
        // Arrange
        var item = new Item("りんご ", groupId: 1) { IsEnabled = false };
        _items.InitializeWithItems(
            [item, new Item("みかん", groupId: 1), new Item("もも", groupId: 1)]);
        var sut = await CreateSutAsync();

        // Act
        sut.ItemsText = "りんご ,1\nみかん,3\nもも,1";
        await WaitForAutoSaveAsync(sut);

        // Assert
        var first = sut.SelectedGroup!.Items[0];
        Assert.Equal(item.Uuid, first.Uuid);
        Assert.False(first.IsEnabled);
    }

    /// <summary>
    /// 「詳細」タブで名前の前後に空白を入れた場合に、空白を取って保存し、
    /// 入力の途中の行の文字は変えないことを確かめます。
    /// </summary>
    [Fact]
    public async Task EditableItems_名前の前後に空白を入れた場合_取って保存する()
    {
        // Arrange
        var sut = await CreateSutAsync();
        sut.ItemsText = "りんご\nみかん\nもも";
        await WaitForAutoSaveAsync(sut);

        // Act
        sut.EditableItems[0].Name = "青りんご　";
        await WaitForAutoSaveAsync(sut);

        // Assert
        var group = sut.SelectedGroup!;
        Assert.Equal("青りんご　", sut.EditableItems[0].Name);
        Assert.Equal("青りんご", group.Items[0].Name);
        Assert.Equal(
            ["青りんご", "みかん", "もも"],
            (await _items.GetItemsByGroupAsync(group.Id)).Select(i => i.Label));
    }

    [Fact]
    public async Task ImportItemsFromCsvAsync_読み込んだ場合_同じ名前のIDを引き継いで有効に戻す()
    {
        // Arrange
        var sut = await CreateSutAsync();
        sut.ItemsText = "A\nB\nC";
        await WaitForAutoSaveAsync(sut);
        sut.EditableItems[0].IsEnabled = false;
        await WaitForAutoSaveAsync(sut);
        var idOfA = sut.SelectedGroup!.Items[0].Uuid;

        // Act
        await sut.ImportItemsFromCsvAsync("アイテム名,Weight\nA,1\nD,1");
        await WaitForAutoSaveAsync(sut);

        // Assert
        Assert.Equal(idOfA, sut.SelectedGroup.Items[0].Uuid);
        Assert.True(sut.SelectedGroup.Items[0].IsEnabled);
    }

    // ---------------------------------------------------------------
    // リストの名前・「当たったら除外」
    // ---------------------------------------------------------------

    [Fact]
    public async Task RenameGroupCommand_名前を変えた場合_更新日時を記録し同じ名前なら記録しない()
    {
        // Arrange
        var sut = await CreateSutAsync();
        var id = sut.SelectedGroup!.Id;

        // Act
        sut.GroupNameText = sut.SelectedGroup.DisplayName;
        await sut.RenameGroupCommand.ExecuteAsync(null);
        var countAfterSameName = _groups.SaveGroupCallCount;
        sut.GroupNameText = "仕事用";
        await sut.RenameGroupCommand.ExecuteAsync(null);

        // Assert
        Assert.Equal(0, countAfterSameName);
        Assert.Equal("仕事用", Stored(id).DisplayName);
        Assert.Equal(NOW, Stored(id).UpdatedAt);
        Assert.Equal(DEVICE_ID, Stored(id).UpdatedBy);
    }

    [Fact]
    public async Task IsExcludeOnWinEnabled_変えた場合_更新日時を記録して保存する()
    {
        // Arrange
        var sut = await CreateSutAsync();
        var id = sut.SelectedGroup!.Id;

        // Act
        sut.IsExcludeOnWinEnabled = true;
        await Task.Delay(50);

        // Assert
        Assert.True(Stored(id).ExcludeOnWin);
        Assert.Equal(NOW, Stored(id).UpdatedAt);
        Assert.Equal(DEVICE_ID, Stored(id).UpdatedBy);
    }

    // ---------------------------------------------------------------
    // リストの追加・複製・削除・並べ替え
    // ---------------------------------------------------------------

    [Fact]
    public async Task DeleteGroupCommand_削除した場合_削除の記録にして並び順を振り直さない()
    {
        // Arrange
        var sut = await CreateSutAsync();
        var deletedUuid = sut.GroupList[0].Uuid;

        // Act
        await sut.DeleteGroupCommand.ExecuteAsync(null);

        // Assert
        var deleted = Assert.Single(_groups.DeletedGroups);
        Assert.Equal(deletedUuid, deleted.Id);
        Assert.Equal(NOW, deleted.DeletedAt);
        Assert.Equal(DEVICE_ID, deleted.UpdatedBy);
        Assert.Equal(
            Enumerable.Range(1, FakeGroupRepository.DEFAULT_GROUP_COUNT - 1)
                .Select(i => (long)i),
            _groups.StoredGroups.Select(group => group.SortOrder));
        Assert.All(_groups.StoredGroups, group => Assert.Null(group.UpdatedBy));
    }

    [Fact]
    public async Task AddGroupCommand_追加した場合_並び順は最大値の次になる()
    {
        // Arrange：先頭を消して、並び順 1〜8 が残っている
        var sut = await CreateSutAsync();
        await sut.DeleteGroupCommand.ExecuteAsync(null);

        // Act
        await sut.AddGroupCommand.ExecuteAsync(null);

        // Assert
        var added = sut.SelectedGroup!;
        Assert.Equal(FakeGroupRepository.DEFAULT_GROUP_COUNT, added.SortOrder);
        Assert.Equal(NOW, added.CreatedAt);
        Assert.Equal(DEVICE_ID, added.UpdatedBy);
        Assert.Equal(added.Uuid, Stored(added.Id).Uuid);
    }

    [Fact]
    public async Task DeleteGroupCommand_すべて削除した場合_リストが無い状態になり追加できる()
    {
        // Arrange
        var sut = await CreateSutAsync();

        // Act
        while (sut.DeleteGroupCommand.CanExecute(null))
        {
            await sut.DeleteGroupCommand.ExecuteAsync(null);
        }

        var emptyCount = sut.GroupList.Count;
        var hasNoGroups = sut.HasNoGroups;
        await sut.AddGroupCommand.ExecuteAsync(null);

        // Assert
        Assert.Equal(0, emptyCount);
        Assert.True(hasNoGroups);
        Assert.Equal(
            FakeGroupRepository.DEFAULT_GROUP_COUNT,
            _groups.DeletedGroups.Count);
        var added = Assert.Single(sut.GroupList);
        Assert.Equal(0, added.SortOrder);
        Assert.False(sut.HasNoGroups);
        Assert.Same(added, sut.SelectedGroup);
    }

    [Fact]
    public async Task DuplicateGroupCommand_複製した場合_項目に新しいIDを付ける()
    {
        // Arrange
        var sut = await CreateSutAsync();
        sut.ItemsText = "A\nB";
        await WaitForAutoSaveAsync(sut);
        var source = sut.SelectedGroup!;

        // Act
        await sut.DuplicateGroupCommand.ExecuteAsync(null);

        // Assert
        var copy = sut.SelectedGroup!;
        Assert.NotEqual(source.Uuid, copy.Uuid);
        Assert.Equal(
            source.Items.Select(item => item.Name),
            copy.Items.Select(item => item.Name));
        Assert.Empty(source.Items.Select(item => item.Uuid)
            .Intersect(copy.Items.Select(item => item.Uuid)));
        Assert.Equal(FakeGroupRepository.DEFAULT_GROUP_COUNT, copy.SortOrder);
    }

    [Fact]
    public async Task MoveGroupDownCommand_並べ替えた場合_値が変わったリストだけ記録する()
    {
        // Arrange
        var sut = await CreateSutAsync();
        var first = sut.GroupList[0];
        var second = sut.GroupList[1];

        // Act
        await sut.MoveGroupDownCommand.ExecuteAsync(null);

        // Assert
        Assert.Equal(1, Stored(first.Id).SortOrder);
        Assert.Equal(0, Stored(second.Id).SortOrder);
        Assert.Equal(DEVICE_ID, Stored(first.Id).UpdatedBy);
        Assert.Equal(DEVICE_ID, Stored(second.Id).UpdatedBy);
        Assert.Equal(
            FakeGroupRepository.DEFAULT_GROUP_COUNT - 2,
            _groups.StoredGroups.Count(group => group.UpdatedBy is null));
    }

    [Fact]
    public async Task MoveGroupDownCommand_削除で番号が空いている場合_0から振り直す()
    {
        // Arrange：先頭を消して、並び順 1〜8 が残っている
        var sut = await CreateSutAsync();
        await sut.DeleteGroupCommand.ExecuteAsync(null);
        sut.SelectedGroup = sut.GroupList[0];

        // Act
        await sut.MoveGroupDownCommand.ExecuteAsync(null);

        // Assert
        Assert.Equal(
            Enumerable.Range(0, FakeGroupRepository.DEFAULT_GROUP_COUNT - 1)
                .Select(i => (long)i),
            _groups.StoredGroups.Select(group => group.SortOrder));
        Assert.Equal(
            sut.GroupList.Select(group => group.Id),
            _groups.StoredGroups.Select(group => group.Id));
    }

    // ---------------------------------------------------------------
    // バックアップからの復元
    // ---------------------------------------------------------------

    [Fact]
    public async Task RestoreBackupAsync_復元した場合_今のリストを削除の記録にして新しいリストにする()
    {
        // Arrange
        var backup = new FakeBackupRepository(_groups, _items);
        var sut = await CreateSutAsync(backupRepository: backup);
        var oldUuids = sut.GroupList.Select(group => group.Uuid).ToList();
        var json = BackupSerializer.Serialize(
            new[]
            {
                new RouletteGroup(1, "朝会") { Items = { new RouletteItem("Aさん") } },
                new RouletteGroup(2, "昼食"),
            },
            NOW.UtcDateTime);

        // Act
        await sut.RestoreBackupAsync(json);

        // Assert
        Assert.Equal(new[] { "朝会", "昼食" }, sut.GroupList.Select(group => group.DisplayName));
        Assert.Equal(new long[] { 0, 1 }, _groups.StoredGroups.Select(group => group.SortOrder));
        Assert.All(_groups.StoredGroups, group =>
        {
            Assert.Equal(NOW, group.CreatedAt);
            Assert.Equal(DEVICE_ID, group.UpdatedBy);
            Assert.DoesNotContain(group.Uuid, oldUuids);
        });
        Assert.Equal(
            oldUuids.Order(),
            _groups.DeletedGroups.Select(deleted => deleted.Id).Order());
        Assert.All(_groups.DeletedGroups, deleted => Assert.Equal(NOW, deleted.DeletedAt));
    }
}
