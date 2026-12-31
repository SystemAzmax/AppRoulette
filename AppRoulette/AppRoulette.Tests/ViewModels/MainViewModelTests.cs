using AppRoulette.Models;
using AppRoulette.Services;
using AppRoulette.Sync;
using AppRoulette.Tests.Fakes;
using AppRoulette.ViewModels;

namespace AppRoulette.Tests.ViewModels;

/// <summary>
/// <see cref="MainViewModel"/> のユニットテストクラスです。
/// </summary>
public class MainViewModelTests
{
    // ---------------------------------------------------------------
    // ヘルパー
    // ---------------------------------------------------------------

    /// <summary>
    /// (廃止予定) FakeAppSettingsRepository を生成します。
    /// テストからは CreateSut(itemCountInGroup1: X) を使用してください。
    /// </summary>
    [Obsolete("Use CreateSut(itemCountInGroup1) instead")]
    private static FakeAppSettingsRepository CreateDefaultFakeService(
        int itemCountInGroup1 = 0)
    {
        _ = itemCountInGroup1;
        return new FakeAppSettingsRepository();
    }

    /// <summary>
    /// SUT を生成します。（レガシ: FakeAppSettingsRepository 対応）
    /// 注意：このオーバーロードは廃止予定です。使用しないでください。
    /// </summary>
    [Obsolete("FakeAppSettingsRepository を直接使用しないでください。CreateSut を使用してください。")]
    private static MainViewModel CreateSut(
        FakeAppSettingsRepository _unused)
    {
        return new(
            new FakeRandomService(0),
            new FakeItemRepository(),
            new FakeGroupRepository(),
            new FakeAppSettingsRepository());
    }

    /// <summary>
    /// SUT を生成します。
    /// </summary>
    private static MainViewModel CreateSut(
        IRandomService? fakeRandom = null,
        int itemCountInGroup1 = 0,
        FakeItemRepository? customRepository = null,
        FakeGroupRepository? customGroupRepository = null,
        FakeAppSettingsRepository? customSettingsRepository = null,
        FakeDialogService? dialogService = null,
        FakeBackupRepository? backupRepository = null,
        SyncFolder? syncFolder = null)
    {
        FakeItemRepository fakeRepo = customRepository ?? new FakeItemRepository();
        FakeGroupRepository fakeGroupRepo = customGroupRepository ?? new FakeGroupRepository();
        FakeAppSettingsRepository fakeSettingsRepository = customSettingsRepository ?? new FakeAppSettingsRepository();

        // SQLite と同じく、リストを削除したらそのアイテムも消す
        fakeGroupRepo.ItemRepository ??= fakeRepo;

        // customRepository が未指定かつ itemCountInGroup1 > 0 の場合、Roulette1にアイテムを設定
        if (customRepository is null && itemCountInGroup1 > 0)
        {
            var items = Enumerable.Range(1, itemCountInGroup1)
                .Select(i => new Item($"アイテム{i}", groupId: 1))
                .ToList();
            fakeRepo.InitializeWithItems(items);
        }

        return new(
            fakeRandom ?? new FakeRandomService(0),
            fakeRepo,
            fakeGroupRepo,
            fakeSettingsRepository,
            syncFolder,
            dialogService,
            backupRepository);
    }

    /// <summary>
    /// 条件を満たすまで、最大 5 秒待ちます。
    /// 自動保存のように、遅れて終わる処理の結果を確かめるときに使います。
    /// </summary>
    /// <param name="condition">待つ条件。</param>
    private static async Task WaitUntilAsync(Func<bool> condition)
    {
        var deadline = DateTime.UtcNow.AddSeconds(5);
        while (!condition() && DateTime.UtcNow < deadline)
        {
            await Task.Delay(10);
        }
    }

    /// <summary>
    /// 予約された自動保存が終わり、保存状態が「保存済み」になるまで待ちます。
    /// 編集から保存までは遅れがあるため、決まった時間だけ待つと、遅い環境で保存の前に確かめてしまいます。
    /// </summary>
    /// <param name="sut">自動保存を待つ ViewModel。</param>
    private static Task WaitForAutoSaveAsync(MainViewModel sut) =>
        WaitUntilAsync(() => sut.SaveStatusText == "保存済み");

    // ---------------------------------------------------------------
    // InitializeAsync
    // ---------------------------------------------------------------

    [Fact]
    public async Task InitializeAsync_呼び出し時_グループ一覧が設定される()
    {
        // Arrange
        var sut = CreateSut();

        // Act
        await sut.InitializeCommand.ExecuteAsync(null);

        // Assert
        Assert.Equal(9, sut.GroupList.Count);
    }

    [Fact]
    public async Task InitializeAsync_呼び出し時_最初のグループが選択される()
    {
        // Arrange
        var sut = CreateSut();

        // Act
        await sut.InitializeCommand.ExecuteAsync(null);

        // Assert
        Assert.NotNull(sut.SelectedGroup);
        Assert.Equal(1, sut.SelectedGroup.Id);
    }

    [Fact]
    public async Task InitializeAsync_保存済みグループ名がある場合_表示名に反映される()
    {
        // Arrange
        var fakeGroupRepo = new FakeGroupRepository();
        var storedGroup = (await fakeGroupRepo.GetGroupsAsync())[0];
        storedGroup.DisplayName = "仕事用";
        await fakeGroupRepo.SaveGroupWithItemsAsync(storedGroup, []);
        var sut = CreateSut(customGroupRepository: fakeGroupRepo);

        // Act
        await sut.InitializeCommand.ExecuteAsync(null);

        // Assert
        Assert.Equal("仕事用", sut.GroupList[0].DisplayName);
        Assert.Equal("仕事用", sut.GroupNameText);
    }

    [Fact]
    public async Task InitializeAsync_グループが空の場合_SelectedGroupがnullになる()
    {
        // Arrange：すべてのリストを削除したあとの起動（初回の準備は済んでいる）
        var settings = new FakeAppSettingsRepository { InitialSetupDone = true };
        var sut = CreateSut(
            customGroupRepository: new FakeGroupRepository(initialGroupCount: 0),
            customSettingsRepository: settings);

        // Act
        await sut.InitializeCommand.ExecuteAsync(null);

        // Assert
        Assert.Null(sut.SelectedGroup);
        Assert.Empty(sut.GroupList);
        Assert.True(sut.HasNoGroups);
    }

    // ---------------------------------------------------------------
    // SelectedGroup 変更
    // ---------------------------------------------------------------

    [Fact]
    public async Task SelectedGroup_グループを切り替えた場合_ItemsTextが更新される()
    {
        // Arrange
        var fakeRepo = new FakeItemRepository();
        fakeRepo.InitializeWithItems(new List<Item>
        {
            new("アイテムA", groupId: 1),
            new("アイテムX", groupId: 2),
            new("アイテムY", groupId: 2),
        });
        var sut = CreateSut(customRepository: fakeRepo);
        await sut.InitializeCommand.ExecuteAsync(null);

        // Act
        sut.SelectedGroup = sut.GroupList[1];

        // Assert
        Assert.Contains("アイテムX", sut.ItemsText);
        Assert.Contains("アイテムY", sut.ItemsText);
    }

    [Fact]
    public async Task SelectedGroup_グループを切り替えた場合_ItemCountが更新される()
    {
        // Arrange
        var sut = CreateSut(itemCountInGroup1: 3);
        await sut.InitializeCommand.ExecuteAsync(null);

        // Act（Roulette1が選択された時点でアイテム数が反映される）
        var result = sut.ItemCount;

        // Assert
        Assert.Equal(3, result);
    }

    [Fact]
    public async Task SelectedGroup_nullに変更した場合_ItemsTextが空になる()
    {
        // Arrange
        var sut = CreateSut(itemCountInGroup1: 2);
        await sut.InitializeCommand.ExecuteAsync(null);

        // Act
        sut.SelectedGroup = null;

        // Assert
        Assert.Equal(string.Empty, sut.ItemsText);
        Assert.Equal(0, sut.ItemCount);
    }

    [Fact]
    public async Task RenameGroupCommand_実行した場合_選択中グループ名を保存する()
    {
        // Arrange
        var fakeGroupRepo = new FakeGroupRepository();
        var sut = CreateSut(customGroupRepository: fakeGroupRepo);
        await sut.InitializeCommand.ExecuteAsync(null);

        // Act
        sut.GroupNameText = "抽選用";
        await sut.RenameGroupCommand.ExecuteAsync(null);

        var restartedSut = CreateSut(customGroupRepository: fakeGroupRepo);
        await restartedSut.InitializeCommand.ExecuteAsync(null);

        // Assert
        Assert.Equal("抽選用", sut.SelectedGroup?.DisplayName);
        Assert.Equal("抽選用", restartedSut.GroupList[0].DisplayName);
        Assert.Equal("保存済み", sut.SaveStatusText);
    }

    [Fact]
    public async Task GroupNameText_保存済み名と異なる場合_未保存状態になる()
    {
        // Arrange
        var sut = CreateSut();
        await sut.InitializeCommand.ExecuteAsync(null);

        // Act
        sut.GroupNameText = "抽選用";

        // Assert
        Assert.True(sut.IsGroupNameUnsaved);
    }

    [Fact]
    public async Task RenameGroupCommand_実行した場合_未保存状態が解除される()
    {
        // Arrange
        var sut = CreateSut();
        await sut.InitializeCommand.ExecuteAsync(null);
        sut.GroupNameText = "抽選用";

        // Act
        await sut.RenameGroupCommand.ExecuteAsync(null);

        // Assert
        Assert.False(sut.IsGroupNameUnsaved);
    }

    [Fact]
    public async Task ResetGroupNameCommand_実行した場合_入力欄のみ既定名にする()
    {
        // Arrange
        var fakeGroupRepo = new FakeGroupRepository();
        var sut = CreateSut(customGroupRepository: fakeGroupRepo);
        await sut.InitializeCommand.ExecuteAsync(null);
        sut.GroupNameText = "作業用";
        await sut.RenameGroupCommand.ExecuteAsync(null);

        // Act
        await sut.ResetGroupNameCommand.ExecuteAsync(null);

        var restartedSut = CreateSut(customGroupRepository: fakeGroupRepo);
        await restartedSut.InitializeCommand.ExecuteAsync(null);

        // Assert
        Assert.Equal("作業用", sut.SelectedGroup?.DisplayName);
        Assert.Equal("新しいリスト", sut.GroupNameText);
        Assert.Equal("作業用", restartedSut.GroupList[0].DisplayName);
    }

    [Fact]
    public async Task AddGroupCommand_実行した場合_グループを追加して保存する()
    {
        // Arrange
        var fakeGroupRepo = new FakeGroupRepository();
        var sut = CreateSut(customGroupRepository: fakeGroupRepo);
        await sut.InitializeCommand.ExecuteAsync(null);

        // Act
        await sut.AddGroupCommand.ExecuteAsync(null);

        var restartedSut = CreateSut(customGroupRepository: fakeGroupRepo);
        await restartedSut.InitializeCommand.ExecuteAsync(null);

        // Assert
        Assert.Equal(10, sut.GroupList.Count);
        Assert.Equal("新しいリスト", sut.SelectedGroup?.DisplayName);
        Assert.Equal(10, restartedSut.GroupList.Count);
        Assert.Equal("新しいリスト", restartedSut.GroupList[9].DisplayName);
    }

    [Fact]
    public async Task AddGroupCommand_Roulette9が存在する場合_新しいリストを追加する()
    {
        // Arrange
        var fakeGroupRepo = new FakeGroupRepository();
        var sut = CreateSut(customGroupRepository: fakeGroupRepo);
        await sut.InitializeCommand.ExecuteAsync(null);
        await sut.DeleteGroupCommand.ExecuteAsync(null);

        // Act
        await sut.AddGroupCommand.ExecuteAsync(null);

        // Assert
        Assert.Contains(sut.GroupList, g => g.DisplayName == "Roulette9");
        Assert.Equal("新しいリスト", sut.SelectedGroup?.DisplayName);
    }

    [Fact]
    public async Task DuplicateGroupCommand_実行した場合_名前とアイテムを複製して選択する()
    {
        // Arrange
        var fakeGroupRepo = new FakeGroupRepository();
        var fakeItemRepo = new FakeItemRepository();
        fakeItemRepo.InitializeWithItems(new List<Item>
        {
            new("アイテムA", weight: 3, groupId: 1),
            new("アイテムB", weight: 5, groupId: 1),
        });
        var sut = CreateSut(
            customRepository: fakeItemRepo,
            customGroupRepository: fakeGroupRepo);
        await sut.InitializeCommand.ExecuteAsync(null);

        // Act
        await sut.DuplicateGroupCommand.ExecuteAsync(null);

        var duplicatedGroup = sut.SelectedGroup;
        var duplicatedItems = await fakeItemRepo.GetItemsByGroupAsync(duplicatedGroup!.Id);
        var restartedSut = CreateSut(
            customRepository: fakeItemRepo,
            customGroupRepository: fakeGroupRepo);
        await restartedSut.InitializeCommand.ExecuteAsync(null);

        // Assert
        Assert.Equal(10, sut.GroupList.Count);
        Assert.Equal("Roulette1 のコピー", duplicatedGroup.DisplayName);
        Assert.Equal("Roulette1 のコピー", sut.GroupNameText);
        Assert.Equal(2, sut.ItemCount);
        Assert.Equal("アイテムA,3\nアイテムB,5", sut.ItemsText);
        Assert.Collection(
            duplicatedItems,
            item =>
            {
                Assert.Equal("アイテムA", item.Label);
                Assert.Equal(3, item.Weight);
            },
            item =>
            {
                Assert.Equal("アイテムB", item.Label);
                Assert.Equal(5, item.Weight);
            });
        Assert.Equal(10, restartedSut.GroupList.Count);
        Assert.Equal(
            "Roulette1 のコピー",
            restartedSut.GroupList[9].DisplayName);
    }

    [Fact]
    public async Task DuplicateGroupCommand_無効なアイテムと当たったら除外がある場合_引き継いで保存する()
    {
        // Arrange
        var fakeGroupRepo = new FakeGroupRepository();
        var fakeItemRepo = new FakeItemRepository();
        fakeItemRepo.InitializeWithItems(new List<Item>
        {
            new("アイテムA", groupId: 1),
            new("アイテムB", groupId: 1) { IsEnabled = false },
            new("アイテムC", groupId: 1),
        });
        var sut = CreateSut(
            customRepository: fakeItemRepo,
            customGroupRepository: fakeGroupRepo);
        await sut.InitializeCommand.ExecuteAsync(null);
        sut.IsExcludeOnWinEnabled = true;

        // Act
        await sut.DuplicateGroupCommand.ExecuteAsync(null);

        var restartedSut = CreateSut(
            customRepository: fakeItemRepo,
            customGroupRepository: fakeGroupRepo);
        await restartedSut.InitializeCommand.ExecuteAsync(null);

        // Assert
        Assert.Equal("Roulette1 のコピー", sut.SelectedGroup!.DisplayName);
        Assert.True(sut.IsExcludeOnWinEnabled);
        Assert.Equal(new[] { true, false, true }, sut.SelectedGroup.Items.Select(item => item.IsEnabled));
        var restartedCopy = restartedSut.GroupList[9];
        Assert.True(restartedCopy.ExcludeOnWin);
        Assert.Equal(new[] { true, false, true }, restartedCopy.Items.Select(item => item.IsEnabled));
    }

    [Fact]
    public async Task DeleteGroupCommand_実行した場合_グループとアイテムを削除する()
    {
        // Arrange
        var fakeGroupRepo = new FakeGroupRepository();
        var fakeItemRepo = new FakeItemRepository();
        fakeItemRepo.InitializeWithItems(new List<Item>
        {
            new("アイテムA", groupId: 1),
        });
        var sut = CreateSut(
            customRepository: fakeItemRepo,
            customGroupRepository: fakeGroupRepo);
        await sut.InitializeCommand.ExecuteAsync(null);

        // Act
        await sut.DeleteGroupCommand.ExecuteAsync(null);

        var items = await fakeItemRepo.GetItemsByGroupAsync(1);
        var restartedSut = CreateSut(customGroupRepository: fakeGroupRepo);
        await restartedSut.InitializeCommand.ExecuteAsync(null);

        // Assert
        Assert.Equal(8, sut.GroupList.Count);
        Assert.Empty(items);
        Assert.Equal(8, restartedSut.GroupList.Count);
        Assert.DoesNotContain(restartedSut.GroupList, g => g.Id == 1);
    }

    [Fact]
    public async Task DeleteGroupCommand_確認でキャンセルした場合_グループとアイテムを削除しない()
    {
        // Arrange
        var fakeGroupRepo = new FakeGroupRepository();
        var fakeItemRepo = new FakeItemRepository();
        fakeItemRepo.InitializeWithItems(new List<Item>
        {
            new("アイテムA", groupId: 1),
        });
        var dialog = new FakeDialogService(confirmResult: false);
        var sut = CreateSut(
            customRepository: fakeItemRepo,
            customGroupRepository: fakeGroupRepo,
            dialogService: dialog);
        await sut.InitializeCommand.ExecuteAsync(null);

        // Act
        await sut.DeleteGroupCommand.ExecuteAsync(null);

        var items = await fakeItemRepo.GetItemsByGroupAsync(1);
        var restartedSut = CreateSut(customGroupRepository: fakeGroupRepo);
        await restartedSut.InitializeCommand.ExecuteAsync(null);

        // Assert
        Assert.Equal(1, dialog.ConfirmCallCount);
        Assert.Equal(9, sut.GroupList.Count);
        Assert.Equal(1, sut.SelectedGroup?.Id);
        Assert.Single(items);
        Assert.Contains(restartedSut.GroupList, g => g.Id == 1);
    }

    [Fact]
    public async Task DeleteGroupCommand_確認で削除を選んだ場合_リスト名とアイテム数を示して削除する()
    {
        // Arrange
        var fakeItemRepo = new FakeItemRepository();
        fakeItemRepo.InitializeWithItems(new List<Item>
        {
            new("アイテムA", groupId: 1),
            new("アイテムB", groupId: 1),
        });
        var dialog = new FakeDialogService(confirmResult: true);
        var sut = CreateSut(
            customRepository: fakeItemRepo,
            dialogService: dialog);
        await sut.InitializeCommand.ExecuteAsync(null);

        // Act
        await sut.DeleteGroupCommand.ExecuteAsync(null);

        var items = await fakeItemRepo.GetItemsByGroupAsync(1);

        // Assert
        Assert.Equal(1, dialog.ConfirmCallCount);
        Assert.Contains("「Roulette1」", dialog.LastConfirmMessage);
        Assert.Contains("2 件", dialog.LastConfirmMessage);
        Assert.Equal(8, sut.GroupList.Count);
        Assert.Empty(items);
    }

    [Fact]
    public async Task ClearItemsCommand_確認でキャンセルした場合_アイテムを削除しない()
    {
        // Arrange
        var dialog = new FakeDialogService(confirmResult: false);
        var fakeItemRepo = new FakeItemRepository();
        fakeItemRepo.InitializeWithItems(new List<Item>
        {
            new("アイテムA", groupId: 1),
            new("アイテムB", groupId: 1),
            new("アイテムC", groupId: 1),
        });
        var sut = CreateSut(
            customRepository: fakeItemRepo,
            dialogService: dialog);
        await sut.InitializeCommand.ExecuteAsync(null);

        // Act
        await sut.ClearItemsCommand.ExecuteAsync(null);
        await Task.Delay(100);

        var items = await fakeItemRepo.GetItemsByGroupAsync(1);

        // Assert
        Assert.Equal(1, dialog.ConfirmCallCount);
        Assert.Equal(3, sut.ItemCount);
        Assert.Equal(3, sut.EditableItems.Count);
        Assert.Equal(3, items.Count);
    }

    [Fact]
    public async Task ClearItemsCommand_確認で削除を選んだ場合_アイテム数を示して削除する()
    {
        // Arrange
        var dialog = new FakeDialogService(confirmResult: true);
        var fakeItemRepo = new FakeItemRepository();
        fakeItemRepo.InitializeWithItems(new List<Item>
        {
            new("アイテムA", groupId: 1),
            new("アイテムB", groupId: 1),
            new("アイテムC", groupId: 1),
        });
        var sut = CreateSut(
            customRepository: fakeItemRepo,
            dialogService: dialog);
        await sut.InitializeCommand.ExecuteAsync(null);

        // Act
        await sut.ClearItemsCommand.ExecuteAsync(null);
        await WaitForAutoSaveAsync(sut);

        var items = await fakeItemRepo.GetItemsByGroupAsync(1);

        // Assert
        Assert.Equal(1, dialog.ConfirmCallCount);
        Assert.Contains("3 件", dialog.LastConfirmMessage);
        Assert.Equal(0, sut.ItemCount);
        Assert.Equal(string.Empty, sut.ItemsText);
        Assert.Empty(items);
    }

    [Fact]
    public async Task ClearItemsCommand_アイテムが無い場合_確認を表示しない()
    {
        // Arrange
        var dialog = new FakeDialogService(confirmResult: false);
        var sut = CreateSut(dialogService: dialog);
        await sut.InitializeCommand.ExecuteAsync(null);

        // Act
        await sut.ClearItemsCommand.ExecuteAsync(null);

        // Assert
        Assert.Equal(0, dialog.ConfirmCallCount);
        Assert.Equal(0, sut.ItemCount);
    }

    // ---------------------------------------------------------------
    // CSV インポート・エクスポート
    // ---------------------------------------------------------------

    [Fact]
    public async Task ImportItemsFromCsvAsync_アイテムが無い場合_確認せずにヘッダーを除いて読み込む()
    {
        // Arrange
        var dialog = new FakeDialogService(confirmResult: false);
        var sut = CreateSut(dialogService: dialog);
        await sut.InitializeCommand.ExecuteAsync(null);

        // Act
        await sut.ImportItemsFromCsvAsync("アイテム名,Weight\r\nアイテムA,3\r\nアイテムB\r\n");

        // Assert
        Assert.Equal(0, dialog.ConfirmCallCount);
        Assert.Empty(dialog.ShownMessages);
        Assert.Equal("アイテムA,3\nアイテムB,1", sut.ItemsText);
        Assert.Equal(2, sut.ItemCount);
    }

    [Theory]
    [InlineData("1,000円,3", "1,000円", 3)]
    [InlineData("\"1,000円\",3", "1,000円", 3)]
    [InlineData("\"1,000円\",3,", "1,000円", 3)]
    [InlineData("\"1,000円\"", "1,000円", 1)]
    [InlineData("\"a\",\"3\"", "a", 3)]
    [InlineData("\"a\",3,メモ", "a", 3)]
    [InlineData("\"\"\"特\"\"盛, 大\",2", "\"特\"盛, 大", 2)]
    [InlineData("\"A\", \"B\",3", "\"A\", \"B\"", 3)]
    [InlineData("\"A\"セット,3", "\"A\"セット", 3)]
    [InlineData("a,3,", "a", 3)]
    [InlineData("a,3, ,", "a", 3)]
    [InlineData("a,,", "a", 1)]
    public async Task ImportItemsFromCsvAsync_引用符や余った列がある行_名前と重みを読み取る(
        string line,
        string expectedName,
        int expectedWeight)
    {
        // Arrange
        var sut = CreateSut();
        await sut.InitializeCommand.ExecuteAsync(null);

        // Act
        await sut.ImportItemsFromCsvAsync(line);

        // Assert
        var item = Assert.Single(sut.SelectedGroup!.Items);
        Assert.Equal(expectedName, item.Name);
        Assert.Equal(expectedWeight, item.Weight);
    }

    [Fact]
    public async Task ImportItemsFromCsvAsync_見出しや空の行に余った列がある場合_除いて読み込む()
    {
        // Arrange
        var sut = CreateSut();
        await sut.InitializeCommand.ExecuteAsync(null);

        // Act
        await sut.ImportItemsFromCsvAsync(
            "アイテム名,Weight,\r\nカレー,2,\r\n,,\r\n1,000円,3\r\n");

        // Assert
        Assert.Equal("カレー,2\n1,000円,3", sut.ItemsText);
    }

    [Fact]
    public async Task ImportItemsFromCsvAsync_既存アイテムがありキャンセルした場合_置き換えない()
    {
        // Arrange
        var dialog = new FakeDialogService(confirmResult: false);
        var sut = CreateSut(itemCountInGroup1: 2, dialogService: dialog);
        await sut.InitializeCommand.ExecuteAsync(null);
        var originalText = sut.ItemsText;

        // Act
        await sut.ImportItemsFromCsvAsync("アイテムX,5");

        // Assert
        Assert.Equal(1, dialog.ConfirmCallCount);
        Assert.Equal(originalText, sut.ItemsText);
        Assert.Equal(2, sut.ItemCount);
    }

    [Fact]
    public async Task ImportItemsFromCsvAsync_既存アイテムがあり置き換えを選んだ場合_件数を示して置き換えて保存する()
    {
        // Arrange
        var fakeRepo = new FakeItemRepository();
        fakeRepo.InitializeWithItems(new List<Item>
        {
            new("アイテムA", groupId: 1),
            new("アイテムB", groupId: 1),
        });
        var dialog = new FakeDialogService(confirmResult: true);
        var sut = CreateSut(customRepository: fakeRepo, dialogService: dialog);
        await sut.InitializeCommand.ExecuteAsync(null);

        // Act
        await sut.ImportItemsFromCsvAsync("アイテムX,5");
        await WaitForAutoSaveAsync(sut);

        var items = await fakeRepo.GetItemsByGroupAsync(1);

        // Assert
        Assert.Equal(1, dialog.ConfirmCallCount);
        Assert.Contains("「Roulette1」のアイテム 2 件", dialog.LastConfirmMessage);
        Assert.Contains("CSV ファイルのアイテム 1 件", dialog.LastConfirmMessage);
        Assert.Equal("アイテムX,5", sut.ItemsText);
        Assert.Single(items);
        Assert.Equal("アイテムX", items[0].Label);
        Assert.Equal(5, items[0].Weight);
    }

    [Fact]
    public async Task ImportItemsFromCsvAsync_読み込めるアイテムが無い場合_メッセージを表示して変更しない()
    {
        // Arrange
        var dialog = new FakeDialogService();
        var sut = CreateSut(itemCountInGroup1: 2, dialogService: dialog);
        await sut.InitializeCommand.ExecuteAsync(null);
        var originalText = sut.ItemsText;

        // Act
        await sut.ImportItemsFromCsvAsync("アイテム名,Weight\n\n");

        // Assert
        Assert.Equal(0, dialog.ConfirmCallCount);
        Assert.Single(dialog.ShownMessages);
        Assert.Contains("読み込めるアイテムがありませんでした", dialog.ShownMessages[0]);
        Assert.Equal(originalText, sut.ItemsText);
    }

    [Fact]
    public async Task ImportItemsFromCsvAsync_最大件数を超える場合_超えた件数を知らせて最大件数まで読み込む()
    {
        // Arrange
        var dialog = new FakeDialogService();
        var sut = CreateSut(dialogService: dialog);
        await sut.InitializeCommand.ExecuteAsync(null);
        var csv = string.Join(
            "\n",
            Enumerable.Range(1, RouletteGroup.MAX_ITEM_COUNT + 2).Select(i => $"アイテム{i},1"));

        // Act
        await sut.ImportItemsFromCsvAsync(csv);

        // Assert
        Assert.Equal(RouletteGroup.MAX_ITEM_COUNT, sut.ItemCount);
        Assert.Single(dialog.ShownMessages);
        Assert.Contains("31 件目以降の 2 件は読み込みませんでした", dialog.ShownMessages[0]);
    }

    [Fact]
    public async Task ImportItemsFromCsvAsync_既存アイテムがあり最大件数を超える場合_確認で超えた件数を知らせる()
    {
        // Arrange
        var dialog = new FakeDialogService(confirmResult: true);
        var sut = CreateSut(itemCountInGroup1: 1, dialogService: dialog);
        await sut.InitializeCommand.ExecuteAsync(null);
        var csv = string.Join(
            "\n",
            Enumerable.Range(1, RouletteGroup.MAX_ITEM_COUNT + 2).Select(i => $"アイテム{i},1"));

        // Act
        await sut.ImportItemsFromCsvAsync(csv);

        // Assert
        Assert.Contains("31 件目以降の 2 件は読み込みません", dialog.LastConfirmMessage);
        Assert.Empty(dialog.ShownMessages);
        Assert.Equal(RouletteGroup.MAX_ITEM_COUNT, sut.ItemCount);
    }

    [Fact]
    public async Task ExportItemsToCsv_書き出したCSVを読み込んだ場合_同じアイテムに戻る()
    {
        // Arrange
        var fakeRepo = new FakeItemRepository();
        fakeRepo.InitializeWithItems(new List<Item>
        {
            new("アイテムA", weight: 3, groupId: 1),
            new("アイテムB", weight: 5, groupId: 1),
        });
        var sut = CreateSut(customRepository: fakeRepo, dialogService: new FakeDialogService());
        await sut.InitializeCommand.ExecuteAsync(null);
        var originalText = sut.ItemsText;

        // Act
        var csv = sut.ExportItemsToCsv();
        await sut.ImportItemsFromCsvAsync(csv);

        // Assert
        Assert.StartsWith("アイテム名,Weight\n", csv);
        Assert.Equal(originalText, sut.ItemsText);
    }

    /// <summary>
    /// 引用符で始まる名前を、CSV に書き出して読み込んでも
    /// 変わらないことを確かめます。
    /// </summary>
    /// <param name="name">アイテムの名前。</param>
    [Theory]
    [InlineData("\"A\"")]
    [InlineData("\"特\"盛, 大")]
    [InlineData("\"")]
    [InlineData("1,000円")]
    public async Task ExportItemsToCsv_引用符やカンマのある名前_読み込むと元に戻る(
        string name)
    {
        // Arrange
        var fakeRepo = new FakeItemRepository();
        fakeRepo.InitializeWithItems(new List<Item>
        {
            new(name, weight: 3, groupId: 1),
        });
        var sut = CreateSut(
            customRepository: fakeRepo,
            dialogService: new FakeDialogService());
        await sut.InitializeCommand.ExecuteAsync(null);

        // Act
        await sut.ImportItemsFromCsvAsync(sut.ExportItemsToCsv());

        // Assert
        var item = Assert.Single(sut.SelectedGroup!.Items);
        Assert.Equal(name, item.Name);
        Assert.Equal(3, item.Weight);
    }

    /// <summary>
    /// 改行のある名前を CSV に書き出して読み込んでも、
    /// 2 つのアイテムに分かれないことを確かめます。
    /// </summary>
    [Fact]
    public async Task ExportItemsToCsv_改行のある名前_読み込むと1つの名前になる()
    {
        // Arrange
        var fakeRepo = new FakeItemRepository();
        fakeRepo.InitializeWithItems(new List<Item>
        {
            new("りんご\nみかん", weight: 3, groupId: 1),
        });
        var sut = CreateSut(
            customRepository: fakeRepo,
            dialogService: new FakeDialogService());
        await sut.InitializeCommand.ExecuteAsync(null);

        // Act
        await sut.ImportItemsFromCsvAsync(sut.ExportItemsToCsv());

        // Assert
        var item = Assert.Single(sut.SelectedGroup!.Items);
        Assert.Equal("りんご みかん", item.Name);
        Assert.Equal(3, item.Weight);
    }

    /// <summary>
    /// 引用符で囲んだ名前の中の改行は、空白にして 1 つの名前として
    /// 読むことを確かめます。
    /// </summary>
    [Fact]
    public async Task ImportItemsFromCsvAsync_引用符の中に改行がある場合_1つの名前として読む()
    {
        // Arrange
        var sut = CreateSut();
        await sut.InitializeCommand.ExecuteAsync(null);

        // Act
        await sut.ImportItemsFromCsvAsync(
            "アイテム名,Weight\r\n\"りんご\r\n\r\nみかん\",2\r\nバナナ,3\r\n");

        // Assert
        Assert.Equal("りんご みかん,2\nバナナ,3", sut.ItemsText);
    }

    /// <summary>
    /// 閉じる引用符が無い行は、次の行とつながず、
    /// そのまま名前として読むことを確かめます。
    /// </summary>
    [Fact]
    public async Task ImportItemsFromCsvAsync_引用符が閉じていない場合_行ごとに読む()
    {
        // Arrange
        var sut = CreateSut();
        await sut.InitializeCommand.ExecuteAsync(null);

        // Act
        await sut.ImportItemsFromCsvAsync("\"A,3\nB\"C,2\nD,1");

        // Assert
        Assert.Equal("\"A,3\nB\"C,2\nD,1", sut.ItemsText);
    }

    // ---------------------------------------------------------------
    // バックアップ・復元
    // ---------------------------------------------------------------

    /// <summary>
    /// 復元テスト用のバックアップファイルの内容を作成します。
    /// リスト 2 件、アイテム 3 件を含みます。
    /// </summary>
    private static string CreateBackupJsonForRestore()
    {
        var groups = new List<RouletteGroup>
        {
            new(1, "朝会")
            {
                ExcludeOnWin = true,
                Items =
                {
                    new RouletteItem("Aさん") { Weight = 2 },
                    new RouletteItem("Bさん") { IsEnabled = false },
                },
            },
            new(2, "昼食")
            {
                Items = { new RouletteItem("カレー") },
            },
        };

        return BackupSerializer.Serialize(groups, DateTime.UtcNow);
    }

    [Fact]
    public async Task CreateBackupJson_保存前の編集がある場合_編集を含めて全リストを書き出す()
    {
        // Arrange
        var sut = CreateSut(itemCountInGroup1: 1);
        await sut.InitializeCommand.ExecuteAsync(null);
        sut.ItemsText = "編集したアイテム,4";
        sut.IsExcludeOnWinEnabled = true;

        // Act
        var json = sut.CreateBackupJson();
        var groups = BackupSerializer.Deserialize(json);

        // Assert
        Assert.Equal(sut.GroupList.Count, groups.Count);
        Assert.Equal("Roulette1", groups[0].DisplayName);
        Assert.True(groups[0].ExcludeOnWin);
        var item = Assert.Single(groups[0].Items);
        Assert.Equal("編集したアイテム", item.Name);
        Assert.Equal(4, item.Weight);
    }

    [Fact]
    public async Task RestoreBackupAsync_復元を選んだ場合_全リストを置き換えて再起動後も残る()
    {
        // Arrange
        var groupRepo = new FakeGroupRepository();
        var itemRepo = new FakeItemRepository();
        itemRepo.InitializeWithItems(new List<Item> { new("元のアイテム", groupId: 1) });
        var dialog = new FakeDialogService(confirmResult: true);
        var sut = CreateSut(
            customRepository: itemRepo,
            customGroupRepository: groupRepo,
            dialogService: dialog,
            backupRepository: new FakeBackupRepository(groupRepo, itemRepo));
        await sut.InitializeCommand.ExecuteAsync(null);

        // Act
        await sut.RestoreBackupAsync(CreateBackupJsonForRestore());

        var allItems = await itemRepo.GetItemsAsync();
        var restartedSut = CreateSut(customRepository: itemRepo, customGroupRepository: groupRepo);
        await restartedSut.InitializeCommand.ExecuteAsync(null);

        // Assert
        Assert.Equal(1, dialog.ConfirmCallCount);
        Assert.Contains("今のリスト 9 件", dialog.LastConfirmMessage);
        Assert.Contains("バックアップのリスト 2 件（アイテム 3 件）", dialog.LastConfirmMessage);
        Assert.Contains("復元しました", dialog.ShownMessages.Last());
        Assert.Equal(new[] { "朝会", "昼食" }, sut.GroupList.Select(g => g.DisplayName));
        Assert.Equal("朝会", sut.SelectedGroup?.DisplayName);
        Assert.Equal("Aさん,2\nBさん,1", sut.ItemsText);
        Assert.DoesNotContain(allItems, item => item.Label == "元のアイテム");
        Assert.Equal(new[] { "朝会", "昼食" }, restartedSut.GroupList.Select(g => g.DisplayName));
        Assert.True(restartedSut.GroupList[0].ExcludeOnWin);
        Assert.False(restartedSut.GroupList[0].Items[1].IsEnabled);
    }

    [Fact]
    public async Task RestoreBackupAsync_キャンセルした場合_データを変更しない()
    {
        // Arrange
        var groupRepo = new FakeGroupRepository();
        var itemRepo = new FakeItemRepository();
        itemRepo.InitializeWithItems(new List<Item> { new("元のアイテム", groupId: 1) });
        var dialog = new FakeDialogService(confirmResult: false);
        var backupRepo = new FakeBackupRepository(groupRepo, itemRepo);
        var sut = CreateSut(
            customRepository: itemRepo,
            customGroupRepository: groupRepo,
            dialogService: dialog,
            backupRepository: backupRepo);
        await sut.InitializeCommand.ExecuteAsync(null);

        // Act
        await sut.RestoreBackupAsync(CreateBackupJsonForRestore());

        // Assert
        Assert.Equal(1, dialog.ConfirmCallCount);
        Assert.Equal(0, backupRepo.ReplaceAllCallCount);
        Assert.Equal(9, sut.GroupList.Count);
        Assert.Equal("元のアイテム,1", sut.ItemsText);
    }

    [Fact]
    public async Task RestoreBackupAsync_このアプリのバックアップではない場合_確認せずに理由を表示する()
    {
        // Arrange
        var groupRepo = new FakeGroupRepository();
        var itemRepo = new FakeItemRepository();
        var dialog = new FakeDialogService(confirmResult: true);
        var backupRepo = new FakeBackupRepository(groupRepo, itemRepo);
        var sut = CreateSut(
            customRepository: itemRepo,
            customGroupRepository: groupRepo,
            dialogService: dialog,
            backupRepository: backupRepo);
        await sut.InitializeCommand.ExecuteAsync(null);

        // Act
        await sut.RestoreBackupAsync("{ \"App\": \"OtherApp\", \"FormatVersion\": 1 }");

        // Assert
        Assert.Equal(0, dialog.ConfirmCallCount);
        Assert.Equal(0, backupRepo.ReplaceAllCallCount);
        Assert.Contains(
            "かんたんルーレットのバックアップファイルではありません",
            Assert.Single(dialog.ShownMessages));
        Assert.Equal(9, sut.GroupList.Count);
    }

    [Fact]
    public async Task RestoreBackupAsync_保存に失敗した場合_理由を表示してデータを変更しない()
    {
        // Arrange
        var groupRepo = new FakeGroupRepository();
        var itemRepo = new FakeItemRepository();
        itemRepo.InitializeWithItems(new List<Item> { new("元のアイテム", groupId: 1) });
        var dialog = new FakeDialogService(confirmResult: true);
        var backupRepo = new FakeBackupRepository(groupRepo, itemRepo, shouldFail: true);
        var sut = CreateSut(
            customRepository: itemRepo,
            customGroupRepository: groupRepo,
            dialogService: dialog,
            backupRepository: backupRepo);
        await sut.InitializeCommand.ExecuteAsync(null);

        // Act
        await sut.RestoreBackupAsync(CreateBackupJsonForRestore());

        // Assert
        Assert.Equal(1, backupRepo.ReplaceAllCallCount);
        Assert.Contains("データは変更されていません", Assert.Single(dialog.ShownMessages));
        Assert.Equal("保存失敗", sut.SaveStatusText);
        Assert.Equal(9, sut.GroupList.Count);
        Assert.Equal("元のアイテム,1", sut.ItemsText);
    }

    [Fact]
    public async Task RestoreBackupAsync_リストがnullだけの場合_確認せずに理由を表示してデータを変更しない()
    {
        // Arrange
        var groupRepo = new FakeGroupRepository();
        var itemRepo = new FakeItemRepository();
        itemRepo.InitializeWithItems(new List<Item> { new("元のアイテム", groupId: 1) });
        var dialog = new FakeDialogService(confirmResult: true);
        var backupRepo = new FakeBackupRepository(groupRepo, itemRepo);
        var sut = CreateSut(
            customRepository: itemRepo,
            customGroupRepository: groupRepo,
            dialogService: dialog,
            backupRepository: backupRepo);
        await sut.InitializeCommand.ExecuteAsync(null);

        // Act
        await sut.RestoreBackupAsync(
            "{ \"App\": \"AppRoulette\", \"FormatVersion\": 1, \"Groups\": [ null ] }");

        // Assert
        Assert.Equal(0, dialog.ConfirmCallCount);
        Assert.Equal(0, backupRepo.ReplaceAllCallCount);
        Assert.Contains("リストがありません", Assert.Single(dialog.ShownMessages));
        Assert.Equal(9, sut.GroupList.Count);
        Assert.Equal("元のアイテム,1", sut.ItemsText);
    }

    [Fact]
    public async Task RestoreBackupAsync_置き換えたあとの表示に失敗した場合_変更されていないとは表示しない()
    {
        // Arrange
        var groupRepo = new FakeGroupRepository();
        var itemRepo = new FakeItemRepository();
        var dialog = new FakeDialogService(confirmResult: true);
        var backupRepo = new FakeBackupRepository(groupRepo, itemRepo);
        var sut = CreateSut(
            customRepository: itemRepo,
            customGroupRepository: groupRepo,
            dialogService: dialog,
            backupRepository: backupRepo);
        await sut.InitializeCommand.ExecuteAsync(null);
        sut.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(MainViewModel.GroupList))
            {
                throw new InvalidOperationException("テスト用の表示の失敗");
            }
        };

        // Act
        await sut.RestoreBackupAsync(CreateBackupJsonForRestore());

        // Assert
        var message = Assert.Single(dialog.ShownMessages);
        Assert.Equal(1, backupRepo.ReplaceAllCallCount);
        Assert.DoesNotContain("変更されていません", message);
        Assert.Contains("アプリを起動し直してください", message);
        Assert.Contains("テスト用の表示の失敗", message);
        Assert.Equal("保存済み", sut.SaveStatusText);
    }

    [Fact]
    public async Task RestoreBackupAsync_保存待ちの編集がある場合_復元後に古い内容を書き込まない()
    {
        // Arrange
        var groupRepo = new FakeGroupRepository();
        var itemRepo = new FakeItemRepository();
        var sut = CreateSut(
            customRepository: itemRepo,
            customGroupRepository: groupRepo,
            dialogService: new FakeDialogService(confirmResult: true),
            backupRepository: new FakeBackupRepository(groupRepo, itemRepo));
        await sut.InitializeCommand.ExecuteAsync(null);

        // 復元後に選択されない 2 件目のリストで、保存待ちの編集を作る
        sut.SelectedGroup = sut.GroupList[1];
        sut.ItemsText = "保存待ちの古い編集,1";

        // Act
        await sut.RestoreBackupAsync(CreateBackupJsonForRestore());
        await Task.Delay(100);

        // 復元したリストは新しく追加するため、元の 2 件目とは番号が違う
        var restoredItems = await itemRepo.GetItemsByGroupAsync(sut.GroupList[1].Id);
        var oldItems = await itemRepo.GetItemsByGroupAsync(2);

        // Assert
        Assert.Equal(new[] { "カレー" }, restoredItems.Select(item => item.Label));
        Assert.Empty(oldItems);
    }

    [Fact]
    public async Task MoveGroupDownCommand_実行した場合_並び順を保存する()
    {
        // Arrange
        var fakeGroupRepo = new FakeGroupRepository();
        var sut = CreateSut(customGroupRepository: fakeGroupRepo);
        await sut.InitializeCommand.ExecuteAsync(null);

        // Act
        await sut.MoveGroupDownCommand.ExecuteAsync(null);

        var restartedSut = CreateSut(customGroupRepository: fakeGroupRepo);
        await restartedSut.InitializeCommand.ExecuteAsync(null);

        // Assert
        Assert.Equal(2, sut.GroupList[0].Id);
        Assert.Equal(1, sut.GroupList[1].Id);
        Assert.Equal(2, restartedSut.GroupList[0].Id);
        Assert.Equal(1, restartedSut.GroupList[1].Id);
    }

    /// <summary>
    /// 並べ替えで画面のリストの選択が外れても、並び順を保存できたかどうかに
    /// 関わらず、同じリストを選んだままにすることを確かめます。
    /// </summary>
    /// <param name="failsToSave">並び順の保存に失敗するかどうか。</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task MoveGroupDownCommand_画面の選択が外れる場合_同じリストを選んだままにする(
        bool failsToSave)
    {
        // Arrange
        var groups = new FakeGroupRepository
        {
            ShouldFailOnSaveOrder = failsToSave,
        };
        var sut = CreateSut(
            itemCountInGroup1: 3,
            customGroupRepository: groups);
        await sut.InitializeCommand.ExecuteAsync(null);
        var moved = sut.SelectedGroup;
        FakeGroupComboBox.Attach(sut);

        // Act
        await sut.MoveGroupDownCommand.ExecuteAsync(null);

        // Assert
        Assert.Equal(failsToSave, sut.IsErrorOpen);
        Assert.NotNull(moved);
        Assert.Same(moved, sut.SelectedGroup);
        Assert.Equal("Roulette1", sut.GroupNameText);
        Assert.Equal(3, sut.EditableItems.Count);
        Assert.Equal("2/9", sut.SelectedGroupPositionText);
        Assert.True(sut.MoveGroupUpCommand.CanExecute(null));
        Assert.True(sut.DeleteGroupCommand.CanExecute(null));
    }

    /// <summary>
    /// 「変更」を押す前のリスト名があるときに並べ替えても、入力した文字を残し、
    /// 別のリストを選んだら、そのリストの名前にすることを確かめます。
    /// </summary>
    [Fact]
    public async Task MoveGroupDownCommand_リスト名を入力している場合_入力した文字を残す()
    {
        // Arrange
        var sut = CreateSut();
        await sut.InitializeCommand.ExecuteAsync(null);
        FakeGroupComboBox.Attach(sut);
        sut.GroupNameText = "仕事用";

        // Act
        await sut.MoveGroupDownCommand.ExecuteAsync(null);
        var nameAfterMove = sut.GroupNameText;
        var isUnsaved = sut.IsGroupNameUnsaved;
        var displayName = sut.SelectedGroup?.DisplayName;
        sut.SelectedGroup = sut.GroupList[2];

        // Assert
        Assert.Equal("仕事用", nameAfterMove);
        Assert.True(isUnsaved);
        Assert.Equal("Roulette1", displayName);
        Assert.Equal("Roulette3", sut.GroupNameText);
        Assert.False(sut.IsGroupNameUnsaved);
    }

    /// <summary>
    /// 並べ替えで画面のリストの選択が外れても、「詳細」タブの行を作り直さず、
    /// 選んでいる行を残すこと、そのあとでリストが選ばれなくなったら、
    /// 行を消すことを確かめます。
    /// </summary>
    [Fact]
    public async Task MoveGroupDownCommand_画面の選択が外れる場合_行を作り直さない()
    {
        // Arrange
        var sut = CreateSut(itemCountInGroup1: 3);
        await sut.InitializeCommand.ExecuteAsync(null);
        FakeGroupComboBox.Attach(sut);
        var rows = sut.EditableItems.ToList();
        sut.SelectedEditableItem = rows[1];

        // Act
        await sut.MoveGroupDownCommand.ExecuteAsync(null);

        // Assert
        Assert.Equal("2/9", sut.SelectedGroupPositionText);
        Assert.Equal(rows, sut.EditableItems);
        Assert.Same(rows[1], sut.SelectedEditableItem);

        sut.SelectedGroup = null;
        Assert.Empty(sut.EditableItems);
        Assert.Empty(sut.ItemsText);
    }

    // ---------------------------------------------------------------
    // ItemsText 変更（アイテム数・保存）
    // ---------------------------------------------------------------

    [Fact]
    public async Task ItemsText_テキストを変更した場合_ItemCountが更新される()
    {
        // Arrange
        var sut = CreateSut();
        await sut.InitializeCommand.ExecuteAsync(null);

        // Act
        sut.ItemsText = "アイテム1";

        // Assert
        Assert.Equal(1, sut.ItemCount);
    }

    [Fact]
    public async Task ItemsText_空行が含まれる場合_空行を除いたアイテム数になる()
    {
        // Arrange
        var sut = CreateSut();
        await sut.InitializeCommand.ExecuteAsync(null);

        // Act
        sut.ItemsText = "アイテム1\n\nアイテム2\n  \nアイテム3";

        // Assert
        Assert.Equal(3, sut.ItemCount);
    }

    [Fact]
    public async Task ItemsText_改行が増えた場合_保存が呼ばれる()
    {
        // Arrange
        var fakeRepo = new FakeItemRepository();
        var sut = CreateSut(customRepository: fakeRepo);
        await sut.InitializeCommand.ExecuteAsync(null);
        var itemsCountBefore = (await fakeRepo.GetItemsAsync()).Count;

        // Act（行数を増やす：1行⇒2行）
        sut.ItemsText = "アイテム1";
        sut.ItemsText = "アイテム1\nアイテム2";

        Assert.Equal("保存中", sut.SaveStatusText);

        // 非同期保存の完了を待つ
        await WaitForAutoSaveAsync(sut);

        // Assert - SQLite にアイテムが増えていることを確認
        var itemsAfter = await fakeRepo.GetItemsAsync();
        Assert.True(itemsAfter.Count > itemsCountBefore, "SQLite にアイテムが保存されていません");
        Assert.Equal("保存済み", sut.SaveStatusText);
    }

    [Fact]
    public async Task ItemsText_改行が増えない場合_保存が呼ばれる()
    {
        // Arrange
        var fakeRepo = new FakeItemRepository();
        var sut = CreateSut(customRepository: fakeRepo);
        await sut.InitializeCommand.ExecuteAsync(null);

        // Act
        sut.ItemsText = "アイテム1";
        await WaitForAutoSaveAsync(sut);
        sut.ItemsText = "アイテムA"; // 行数変化なし

        await WaitForAutoSaveAsync(sut);

        // Assert
        var items = await fakeRepo.GetItemsByGroupAsync(1);
        Assert.Single(sut.GroupList[0].Items);
        Assert.Equal("アイテムA", sut.GroupList[0].Items[0].Name);
        Assert.Single(items);
        Assert.Equal("アイテムA", items[0].Label);
        Assert.Equal("保存済み", sut.SaveStatusText);
    }

    [Fact]
    public async Task InitializeAsync_SQLiteのWeight_ItemsTextとItemsに復元される()
    {
        // Arrange
        var fakeRepo = new FakeItemRepository();
        fakeRepo.InitializeWithItems(new List<Item>
        {
            new("アイテムA", weight: 5, groupId: 1),
            new("アイテムB", weight: 2, groupId: 1),
        });
        var sut = CreateSut(customRepository: fakeRepo);

        // Act
        await sut.InitializeCommand.ExecuteAsync(null);

        // Assert
        Assert.Equal("アイテムA,5\nアイテムB,2", sut.ItemsText);
        Assert.Equal(5, sut.SelectedGroup?.Items[0].Weight);
        Assert.Equal(2, sut.SelectedGroup?.Items[1].Weight);
    }

    [Fact]
    public async Task ItemsText_同一ラベルのWeight変更_SQLiteに更新される()
    {
        // Arrange
        var fakeRepo = new FakeItemRepository();
        fakeRepo.InitializeWithItems(new List<Item>
        {
            new("アイテムA", weight: 1, groupId: 1),
        });
        var sut = CreateSut(customRepository: fakeRepo);
        await sut.InitializeCommand.ExecuteAsync(null);

        // Act
        sut.ItemsText = "アイテムA,4";
        await WaitForAutoSaveAsync(sut);

        // Assert
        var items = await fakeRepo.GetItemsByGroupAsync(1);
        Assert.Single(items);
        Assert.Equal("アイテムA", items[0].Label);
        Assert.Equal(4, items[0].Weight);
    }

    [Fact]
    public async Task ItemsText_名前Weight形式を保存した場合_再初期化で復元される()
    {
        // Arrange
        var fakeRepo = new FakeItemRepository();
        var sut = CreateSut(customRepository: fakeRepo);
        await sut.InitializeCommand.ExecuteAsync(null);

        // Act
        sut.ItemsText = "アイテムA,5\nアイテムB,2";
        await WaitForAutoSaveAsync(sut);

        var restartedSut = CreateSut(customRepository: fakeRepo);
        await restartedSut.InitializeCommand.ExecuteAsync(null);

        // Assert
        Assert.Equal("アイテムA,5\nアイテムB,2", restartedSut.ItemsText);
        Assert.Equal(5, restartedSut.SelectedGroup?.Items[0].Weight);
        Assert.Equal(2, restartedSut.SelectedGroup?.Items[1].Weight);
    }

    // ---------------------------------------------------------------
    // SpinCommand.CanExecute
    // ---------------------------------------------------------------

    [Fact]
    public async Task SpinCommand_アイテムが0件の場合_CanExecuteがfalseになる()
    {
        // Arrange
        var sut = CreateSut(itemCountInGroup1: 0);
        await sut.InitializeCommand.ExecuteAsync(null);

        // Act & Assert
        Assert.False(sut.SpinCommand.CanExecute(null));
    }

    [Fact]
    public async Task SpinCommand_アイテムが1件以上でスピン中でない場合_CanExecuteがtrueになる()
    {
        // Arrange
        var sut = CreateSut(itemCountInGroup1: 3);
        await sut.InitializeCommand.ExecuteAsync(null);

        // Assert
        Assert.True(sut.SpinCommand.CanExecute(null));
    }

    [Fact]
    public async Task SpinCommand_スピン中の場合_CanExecuteがfalseになる()
    {
        // Arrange
        var sut = CreateSut(itemCountInGroup1: 3);
        await sut.InitializeCommand.ExecuteAsync(null);

        // Act
        sut.IsSpinning = true;

        // Assert
        Assert.False(sut.SpinCommand.CanExecute(null));
    }

    // ---------------------------------------------------------------
    // Spin 実行
    // ---------------------------------------------------------------

    [Fact]
    public async Task Spin_指定インデックスが返される()
    {
        // Arrange
        var sut = CreateSut(
            fakeRandom: new FakeRandomService(2),
            itemCountInGroup1: 5);
        await sut.InitializeCommand.ExecuteAsync(null);

        // Act
        sut.SpinCommand.Execute(null);

        // Assert
        Assert.Equal(2, sut.SelectedItemIndex);
    }

    [Fact]
    public async Task Spin_実行した場合_アイテム数の範囲内のインデックスが返る()
    {
        // Arrange
        const int itemCount = 5;
        const int fixedIndex = 4;
        var sut = CreateSut(
            fakeRandom: new FakeRandomService(fixedIndex),
            itemCountInGroup1: itemCount);
        await sut.InitializeCommand.ExecuteAsync(null);

        // Act
        sut.SpinCommand.Execute(null);

        // Assert
        Assert.InRange(sut.SelectedItemIndex, 0, itemCount - 1);
    }

    // ---------------------------------------------------------------
    // ParseItems & FormatItems
    // ---------------------------------------------------------------

    /// <summary>
    /// 空の行や空白だけの行があっても、アイテムの番号から正しい行を探すこと、
    /// 番号が <see cref="MainViewModel.ParseItems"/> の結果と合うことを確かめます。
    /// </summary>
    /// <param name="newLine">改行の文字。</param>
    [Theory]
    [InlineData("\r")]
    [InlineData("\n")]
    [InlineData("\r\n")]
    public void FindItemLine_空の行がある場合_アイテムの行を探す(string newLine)
    {
        // Arrange
        var text = string.Join(
            newLine, "", "りんご,1", "", "　", "みかん,2", "もも");
        var items = MainViewModel.ParseItems(text.Replace('\r', '\n'));

        // Act
        var lines = Enumerable.Range(0, items.Count)
            .Select(i => MainViewModel.FindItemLine(text, i)!.Value)
            .Select(line => text.Substring(line.Start, line.Length));

        // Assert
        Assert.Equal(["りんご,1", "みかん,2", "もも"], lines);
    }

    /// <summary>
    /// 番号に合うアイテムの行が無いときは <c>null</c> を返すことを確かめます。
    /// </summary>
    /// <param name="text">テキスト。</param>
    /// <param name="itemIndex">アイテムの番号。</param>
    [Theory]
    [InlineData("", 0)]
    [InlineData("りんご", 1)]
    [InlineData("りんご", -1)]
    public void FindItemLine_行が無い場合_nullを返す(string text, int itemIndex)
    {
        Assert.Null(MainViewModel.FindItemLine(text, itemIndex));
    }

    [Fact]
    public async Task ParseItems_改行区切りのテキスト_アイテムリストに変換できる()
    {
        // Act
        var result = MainViewModel.ParseItems("アイテムA\nアイテムB\nアイテムC");

        // Assert
        Assert.Equal(3, result.Count);
        Assert.Equal("アイテムA", result[0].Name);
        Assert.Equal(1, result[0].Weight);
        Assert.Equal("アイテムB", result[1].Name);
        Assert.Equal(1, result[1].Weight);
        Assert.Equal("アイテムC", result[2].Name);
        Assert.Equal(1, result[2].Weight);
    }

    [Fact]
    public async Task ParseItems_CSV形式_Weightを設定できる()
    {
        // Act
        var result = MainViewModel.ParseItems("アイテムA,5\nアイテムB,2\nアイテムC,1");

        // Assert
        Assert.Equal(3, result.Count);
        Assert.Equal("アイテムA", result[0].Name);
        Assert.Equal(5, result[0].Weight);
        Assert.Equal("アイテムB", result[1].Name);
        Assert.Equal(2, result[1].Weight);
        Assert.Equal("アイテムC", result[2].Name);
        Assert.Equal(1, result[2].Weight);
    }

    [Fact]
    public async Task ParseItems_Weight省略_デフォルト値1を使用する()
    {
        // Act
        var result = MainViewModel.ParseItems("アイテムA,3\nアイテムB\nアイテムC,2");

        // Assert
        Assert.Equal(3, result.Count);
        Assert.Equal(3, result[0].Weight);
        Assert.Equal(1, result[1].Weight); // 省略されたため1
        Assert.Equal(2, result[2].Weight);
    }

    [Fact]
    public async Task ParseItems_Weight非数値_デフォルト値1を使用する()
    {
        // Act
        var result = MainViewModel.ParseItems("アイテムA,abc\nアイテムB,5");

        // Assert
        Assert.Equal(2, result.Count);
        Assert.Equal("アイテムA,abc", result[0].Name); // 名前の一部とみなす
        Assert.Equal(1, result[0].Weight); // 非数値なため1
        Assert.Equal(5, result[1].Weight);
    }

    [Theory]
    [InlineData("1,000円,3", "1,000円", 3)]
    [InlineData("Tokyo, Japan", "Tokyo, Japan", 1)]
    [InlineData("a,2.5", "a,2.5", 1)]
    [InlineData("a,4,5", "a,4", 5)]
    [InlineData("a,,2", "a,", 2)]
    [InlineData("a,", "a", 1)]
    [InlineData("a, +4 ", "a", 4)]
    [InlineData("a,-3", "a", 1)]
    [InlineData("a,99999999999", "a", 1)]
    [InlineData("a,-99999999999", "a", 1)]
    [InlineData("1,000", "1", 1)]
    public void ParseItems_カンマを含む行_最後のカンマのあとが整数のときだけ重みとして読む(
        string line,
        string expectedName,
        int expectedWeight)
    {
        // Act
        var result = MainViewModel.ParseItems(line);

        // Assert
        var item = Assert.Single(result);
        Assert.Equal(expectedName, item.Name);
        Assert.Equal(expectedWeight, item.Weight);
    }

    [Fact]
    public async Task ParseItems_Weight範囲外_制限される()
    {
        // Act
        var result = MainViewModel.ParseItems("アイテムA,10\nアイテムB,0\nアイテムC,-5");

        // Assert
        Assert.Equal(3, result.Count);
        Assert.Equal(5, result[0].Weight); // 最大5に制限
        Assert.Equal(1, result[1].Weight); // 最小1に制限
        Assert.Equal(1, result[2].Weight); // 最小1に制限
    }

    [Fact]
    public async Task ParseItems_空行が含まれる場合_空行を除外する()
    {
        // Act
        var result = MainViewModel.ParseItems("アイテムA\n\nアイテムB");

        // Assert
        Assert.Equal(2, result.Count);
    }

    [Fact]
    public async Task FormatItems_アイテムリスト_CSV形式のテキストに変換できる()
    {
        // Act
        var items = new List<RouletteItem>
        {
            new("アイテムA") { Weight = 5 },
            new("アイテムB") { Weight = 2 }
        };
        var result = MainViewModel.FormatItems(items);

        // Assert
        Assert.Equal("アイテムA,5\nアイテムB,2", result);
    }

    [Fact]
    public async Task FormatItems_Weight1を含む_CSVで1を出力する()
    {
        // Act
        var items = new List<RouletteItem>
        {
            new("アイテムA") { Weight = 1 },
            new("アイテムB") { Weight = 3 }
        };
        var result = MainViewModel.FormatItems(items);

        // Assert
        Assert.Equal("アイテムA,1\nアイテムB,3", result);
    }

    // ---------------------------------------------------------------
    // 表形式編集
    // ---------------------------------------------------------------

    [Fact]
    public async Task InitializeAsync_SQLiteのItems_EditableItemsに復元される()
    {
        // Arrange
        var fakeRepo = new FakeItemRepository();
        fakeRepo.InitializeWithItems(new List<Item>
        {
            new("アイテムA", weight: 4, groupId: 1),
            new("アイテムB", weight: 2, groupId: 1),
        });
        var sut = CreateSut(customRepository: fakeRepo);

        // Act
        await sut.InitializeCommand.ExecuteAsync(null);

        // Assert
        Assert.Equal(2, sut.EditableItems.Count);
        Assert.Equal("アイテムA", sut.EditableItems[0].Name);
        Assert.Equal(4, sut.EditableItems[0].Weight);
        Assert.Equal("アイテムB", sut.EditableItems[1].Name);
        Assert.Equal(2, sut.EditableItems[1].Weight);
    }

    [Fact]
    public async Task AddItemRowCommand_実行した場合_ItemsTextとSelectedGroupに反映される()
    {
        // Arrange
        var sut = CreateSut();
        await sut.InitializeCommand.ExecuteAsync(null);

        // Act
        sut.AddItemRowCommand.Execute(null);

        // Assert
        Assert.Single(sut.EditableItems);
        Assert.Equal("新しいアイテム", sut.EditableItems[0].Name);
        Assert.Equal("新しいアイテム,1", sut.ItemsText);
        Assert.Single(sut.SelectedGroup!.Items);
        Assert.Equal("新しいアイテム", sut.SelectedGroup.Items[0].Name);
    }

    [Fact]
    public async Task EditableItems_名前とWeightを変更した場合_ItemsTextとSelectedGroupに反映される()
    {
        // Arrange
        var sut = CreateSut();
        await sut.InitializeCommand.ExecuteAsync(null);
        sut.ItemsText = "アイテムA,1";

        // Act
        sut.EditableItems[0].Name = "アイテムB";
        sut.EditableItems[0].Weight = 5;

        // Assert
        Assert.Equal("アイテムB,5", sut.ItemsText);
        Assert.Equal("アイテムB", sut.SelectedGroup!.Items[0].Name);
        Assert.Equal(5, sut.SelectedGroup.Items[0].Weight);
    }

    [Fact]
    public async Task EditableItems_重複名がある場合_状態表示に重複が表示される()
    {
        // Arrange
        var sut = CreateSut();
        await sut.InitializeCommand.ExecuteAsync(null);

        // Act
        sut.ItemsText = "アイテムA,1\nアイテムA,3";

        // Assert
        Assert.Contains("重複: アイテムA", sut.ItemEditStatusText);
    }

    [Fact]
    public async Task EditableItems_最大件数の場合_追加不可と状態表示になる()
    {
        // Arrange
        var sut = CreateSut();
        await sut.InitializeCommand.ExecuteAsync(null);

        // Act
        sut.ItemsText = string.Join('\n', Enumerable.Range(1, RouletteGroup.MAX_ITEM_COUNT)
            .Select(i => $"アイテム{i},1"));

        // Assert
        Assert.Equal(RouletteGroup.MAX_ITEM_COUNT, sut.EditableItems.Count);
        Assert.Contains($"最大{RouletteGroup.MAX_ITEM_COUNT}件", sut.ItemEditStatusText);
        Assert.False(sut.AddItemRowCommand.CanExecute(null));
    }

    [Fact]
    public async Task SortItemsCommand_実行した場合_名前順に並び替える()
    {
        // Arrange
        var sut = CreateSut();
        await sut.InitializeCommand.ExecuteAsync(null);
        sut.ItemsText = "C,1\nA,1\nB,1";

        // Act
        sut.SortItemsCommand.Execute(null);

        // Assert
        Assert.Equal("A,1\nB,1\nC,1", sut.ItemsText);
        Assert.Equal("A", sut.SelectedGroup!.Items[0].Name);
        Assert.Equal("B", sut.SelectedGroup.Items[1].Name);
        Assert.Equal("C", sut.SelectedGroup.Items[2].Name);
    }

    [Fact]
    public async Task ShuffleItemsCommand_すべての乱数の出方を試した場合_どの並びも同じ回数だけ出る()
    {
        // Arrange
        const int permutationCount = 24;
        var orders = new List<string>();

        // 4 件のシャッフルは、上限が 4・3・2 の乱数を 1 つずつ使う
        for (var first = 0; first < 4; first++)
        {
            for (var second = 0; second < 3; second++)
            {
                for (var third = 0; third < 2; third++)
                {
                    var sut = CreateSut(
                        new SequenceRandomService(first, second, third));
                    await sut.InitializeCommand.ExecuteAsync(null);
                    sut.ItemsText = "A,1\nB,1\nC,1\nD,1";

                    // Act
                    sut.ShuffleItemsCommand.Execute(null);

                    orders.Add(string.Concat(
                        sut.SelectedGroup!.Items.Select(item => item.Name)));
                }
            }
        }

        // Assert
        Assert.Equal(permutationCount, orders.Count);
        Assert.Equal(permutationCount, orders.Distinct().Count());
    }

    [Fact]
    public async Task ShuffleItemsCommand_実行した場合_重みと有効と選択中の行を保つ()
    {
        // Arrange
        var sut = CreateSut(new SequenceRandomService(0, 0));
        await sut.InitializeCommand.ExecuteAsync(null);
        sut.ItemsText = "A,1\nB,2\nC,3";
        sut.EditableItems[1].IsEnabled = false;
        var selected = sut.EditableItems[1];
        sut.SelectedEditableItem = selected;
        FakeItemsListView.Attach(sut);

        // Act
        sut.ShuffleItemsCommand.Execute(null);

        // Assert
        Assert.Equal("C,3\nB,2\nA,1", sut.ItemsText);
        Assert.Equal(
            new[] { true, false, true },
            sut.SelectedGroup!.Items.Select(item => item.IsEnabled));
        Assert.Same(selected, sut.SelectedEditableItem);
    }

    /// <summary>
    /// 行を上や下へ動かしたら、動かした行を選んだままにすることを確かめます。
    /// 続けて押したときに、同じ行が動くようにするためです。
    /// </summary>
    /// <param name="isUp">上へ動かす場合は <c>true</c>。</param>
    /// <param name="expected">動かしたあとのテキスト。</param>
    [Theory]
    [InlineData(true, "C,1\nA,1\nB,1\nD,1")]
    [InlineData(false, "A,1\nB,1\nD,1\nC,1")]
    public async Task MoveItemRowCommands_行を動かした場合_同じ行を選んだままにする(
        bool isUp,
        string expected)
    {
        // Arrange
        var sut = CreateSut();
        await sut.InitializeCommand.ExecuteAsync(null);
        sut.ItemsText = "A,1\nB,1\nC,1\nD,1";
        var row = sut.EditableItems[2];
        sut.SelectedEditableItem = row;
        FakeItemsListView.Attach(sut);
        var command = isUp
            ? sut.MoveItemRowUpCommand
            : sut.MoveItemRowDownCommand;

        // Act（下へは 1 回で端に着くので、押せるだけ押す）
        for (var i = 0; i < 2 && command.CanExecute(null); i++)
        {
            command.Execute(null);
        }

        // Assert
        Assert.Same(row, sut.SelectedEditableItem);
        Assert.Equal(expected, sut.ItemsText);
        Assert.False(command.CanExecute(null));
    }

    /// <summary>
    /// 「詳細」タブで名前か重みを変えたら、その行を選ぶことを確かめます。
    /// 「選択削除」などが、今変えた行に効くようにするためです。
    /// 有効・無効を切り替えただけのときは、選んでいる行を変えません。
    /// </summary>
    /// <param name="change">2 行目の変え方。</param>
    /// <param name="expectedIndex">変えたあとに選ばれている行の番号。</param>
    [Theory]
    [InlineData("名前", 1)]
    [InlineData("重み", 1)]
    [InlineData("有効・無効", 0)]
    public async Task EditableItems_名前か重みを変えた場合_その行を選ぶ(
        string change,
        int expectedIndex)
    {
        // Arrange
        var sut = CreateSut(itemCountInGroup1: 3);
        await sut.InitializeCommand.ExecuteAsync(null);
        var row = sut.EditableItems[1];

        // Act
        switch (change)
        {
            case "名前":
                row.Name = "変えた名前";
                break;
            case "重み":
                row.Weight = 5;
                break;
            default:
                row.IsEnabled = false;
                break;
        }

        // Assert
        Assert.Same(
            sut.EditableItems[expectedIndex],
            sut.SelectedEditableItem);
    }

    /// <summary>
    /// 行を作り直したら、先頭の行を選ぶことを確かめます。
    /// </summary>
    /// <param name="action">行を作り直す操作。</param>
    [Theory]
    [InlineData("起動")]
    [InlineData("リストの切り替え")]
    [InlineData("テキストの変更")]
    [InlineData("並べ替え")]
    public async Task EditableItems_作り直した場合_先頭の行を選ぶ(string action)
    {
        // Arrange
        var sut = CreateSut(itemCountInGroup1: 3);
        if (action != "起動")
        {
            await sut.InitializeCommand.ExecuteAsync(null);
            sut.SelectedEditableItem = sut.EditableItems[^1];
        }

        // Act
        switch (action)
        {
            case "起動":
                await sut.InitializeCommand.ExecuteAsync(null);
                break;
            case "リストの切り替え":
                sut.SelectedGroup = sut.GroupList[1];
                sut.SelectedGroup = sut.GroupList[0];
                break;
            case "テキストの変更":
                sut.ItemsText = "c\nb\na";
                break;
            default:
                sut.SortItemsCommand.Execute(null);
                break;
        }

        // Assert
        Assert.Equal(3, sut.EditableItems.Count);
        Assert.Same(sut.EditableItems[0], sut.SelectedEditableItem);
    }

    // ---------------------------------------------------------------
    // CountLines
    // ---------------------------------------------------------------

    [Fact]
    public void CountLines_空文字の場合_0を返す()
    {
        // Act
        var result = MainViewModel.CountLines(string.Empty);

        // Assert
        Assert.Equal(0, result);
    }

    [Fact]
    public void CountLines_改行なしの場合_1を返す()
    {
        // Act
        var result = MainViewModel.CountLines("アイテム1");

        // Assert
        Assert.Equal(1, result);
    }

    [Fact]
    public void CountLines_改行ありの場合_行数を返す()
    {
        // Act
        var result = MainViewModel.CountLines("アイテム1\nアイテム2\nアイテム3");

        // Assert
        Assert.Equal(3, result);
    }

    // ---------------------------------------------------------------
    // グループID永続化
    // ---------------------------------------------------------------

    [Fact]
    public async Task SelectedGroup_グループを切り替えた場合_グループIDを保存する()
    {
        // Arrange
        var fakeSettingsRepository = new FakeAppSettingsRepository();
        var fakeRepo = new FakeItemRepository();
        var sut = CreateSut(customSettingsRepository: fakeSettingsRepository, customRepository: fakeRepo);
        await sut.InitializeCommand.ExecuteAsync(null);

        sut.SelectedGroup = sut.GroupList[2]; // Roulette3 を選択

        // Assert: SelectGroupが呼び出されると、新規作成した永続化サービスではなく既存のsutが使用するため
        // 初回InitializeAsyncで1回、SelectedGroup変更で1回、合計2回呼ばれることを確認
        await Task.Delay(100);
        Assert.True(fakeSettingsRepository.SaveLastSelectedGroupIdCallCount > 0);
        // LastSavedGroupId は最後に設定された値が Roulette3 (Id=3) であること
        Assert.Equal(3, fakeSettingsRepository.LastSavedGroupId);
    }

    [Fact]
    public async Task InitializeAsync_保存されたグループIDがある場合_該当グループを復元する()
    {
        // Arrange
        var fakeSettingsRepository = new FakeAppSettingsRepository
        {
            LastSavedGroupId = 2 // Roulette2 を保存済み
        };
        var fakeRepo = new FakeItemRepository();
        var sut = CreateSut(customSettingsRepository: fakeSettingsRepository, customRepository: fakeRepo);

        // Act
        await sut.InitializeCommand.ExecuteAsync(null);

        // Assert
        Assert.NotNull(sut.SelectedGroup);
        Assert.Equal(2, sut.SelectedGroup.Id);
    }

    [Fact]
    public async Task InitializeAsync_保存されたグループIDがない場合_最初のグループを選択する()
    {
        // Arrange
        var fakeSettingsRepository = new FakeAppSettingsRepository
        {
            LastSavedGroupId = 0 // グループID未保存
        };
        var fakeRepo = new FakeItemRepository();
        var sut = CreateSut(customSettingsRepository: fakeSettingsRepository, customRepository: fakeRepo);

        // Act
        await sut.InitializeCommand.ExecuteAsync(null);

        // Assert
        Assert.NotNull(sut.SelectedGroup);
        Assert.Equal(1, sut.SelectedGroup.Id);
    }

    [Fact]
    public async Task InitializeAsync_保存されたグループIDが範囲外の場合_最初のグループを選択する()
    {
        // Arrange
        var fakeSettingsRepository = new FakeAppSettingsRepository
        {
            LastSavedGroupId = 99 // 存在しないグループID
        };
        var fakeRepo = new FakeItemRepository();
        var sut = CreateSut(customSettingsRepository: fakeSettingsRepository, customRepository: fakeRepo);

        // Act
        await sut.InitializeCommand.ExecuteAsync(null);

        // Assert
        Assert.NotNull(sut.SelectedGroup);
        Assert.Equal(1, sut.SelectedGroup.Id);
    }

    // ---------------------------------------------------------------
    // 一時的な無効化 / 当たったら除外
    // ---------------------------------------------------------------

    [Fact]
    public async Task WheelItems_無効化アイテムがある場合_有効アイテムのみ返す()
    {
        // Arrange
        var sut = CreateSut(itemCountInGroup1: 3);
        await sut.InitializeCommand.ExecuteAsync(null);

        // Act
        sut.SelectedGroup!.Items[1].IsEnabled = false;

        // Assert
        Assert.Equal(2, sut.WheelItems.Count);
        Assert.All(sut.WheelItems, item => Assert.True(item.IsEnabled));
    }

    [Fact]
    public async Task Spin_無効化アイテムがある場合_有効アイテムから選択される()
    {
        // Arrange
        var sut = CreateSut(itemCountInGroup1: 3);
        await sut.InitializeCommand.ExecuteAsync(null);
        sut.SelectedGroup!.Items[0].IsEnabled = false;

        // Act
        sut.SpinCommand.Execute(null);

        // Assert
        Assert.InRange(sut.SelectedItemIndex, 0, 1);
        Assert.True(sut.WheelItems[sut.SelectedItemIndex].IsEnabled);
    }

    [Fact]
    public async Task Spin_全アイテムが無効の場合_実行できない()
    {
        // Arrange
        var sut = CreateSut(itemCountInGroup1: 2);
        await sut.InitializeCommand.ExecuteAsync(null);
        foreach (var item in sut.SelectedGroup!.Items)
        {
            item.IsEnabled = false;
        }

        // Assert
        Assert.False(sut.SpinCommand.CanExecute(null));
    }

    [Fact]
    public async Task ExcludeWinnerIfNeeded_モード有効時_当選アイテムが無効化される()
    {
        // Arrange
        var sut = CreateSut(itemCountInGroup1: 3);
        await sut.InitializeCommand.ExecuteAsync(null);
        sut.IsExcludeOnWinEnabled = true;
        sut.SpinCommand.Execute(null);
        var winner = sut.WheelItems[sut.SelectedItemIndex];

        // Act
        sut.ExcludeWinnerIfNeeded();

        // Assert
        Assert.False(winner.IsEnabled);
        Assert.Equal(2, sut.WheelItems.Count);
    }

    [Fact]
    public async Task ExcludeWinnerIfNeeded_モード無効時_当選アイテムは無効化されない()
    {
        // Arrange
        var sut = CreateSut(itemCountInGroup1: 3);
        await sut.InitializeCommand.ExecuteAsync(null);
        sut.SpinCommand.Execute(null);
        var winner = sut.WheelItems[sut.SelectedItemIndex];

        // Act
        sut.ExcludeWinnerIfNeeded();

        // Assert
        Assert.True(winner.IsEnabled);
        Assert.Equal(3, sut.WheelItems.Count);
    }

    [Fact]
    public async Task ExcludeWinnerIfNeeded_有効アイテムが残り1件の場合_無効化されない()
    {
        // Arrange
        var sut = CreateSut(itemCountInGroup1: 1);
        await sut.InitializeCommand.ExecuteAsync(null);
        sut.IsExcludeOnWinEnabled = true;
        sut.SpinCommand.Execute(null);
        var winner = sut.WheelItems[sut.SelectedItemIndex];

        // Act
        sut.ExcludeWinnerIfNeeded();

        // Assert
        Assert.True(winner.IsEnabled);
        Assert.Single(sut.WheelItems);
    }

    [Fact]
    public async Task EditableItems_有効チェックを外した場合_再初期化で無効状態が復元される()
    {
        // Arrange
        var fakeRepo = new FakeItemRepository();
        fakeRepo.InitializeWithItems(new List<Item>
        {
            new("アイテムA", weight: 1, groupId: 1),
            new("アイテムB", weight: 3, groupId: 1),
            new("アイテムC", weight: 1, groupId: 1),
        });
        var sut = CreateSut(customRepository: fakeRepo);
        await sut.InitializeCommand.ExecuteAsync(null);

        // Act
        sut.EditableItems[1].IsEnabled = false;
        await WaitForAutoSaveAsync(sut);

        var restartedSut = CreateSut(customRepository: fakeRepo);
        await restartedSut.InitializeCommand.ExecuteAsync(null);

        // Assert
        var items = restartedSut.SelectedGroup!.Items;
        Assert.True(items[0].IsEnabled);
        Assert.False(items[1].IsEnabled);
        Assert.True(items[2].IsEnabled);
        Assert.Equal(3, items[1].Weight);
    }

    [Fact]
    public async Task ItemsText_テキストを書き換えた場合_同じ名前のアイテムの有効無効を引き継ぐ()
    {
        // Arrange
        var fakeRepo = new FakeItemRepository();
        fakeRepo.InitializeWithItems(new List<Item>
        {
            new("アイテムA", weight: 1, groupId: 1),
            new("アイテムB", weight: 1, groupId: 1) { IsEnabled = false },
            new("アイテムC", weight: 1, groupId: 1),
        });
        var sut = CreateSut(customRepository: fakeRepo);
        await sut.InitializeCommand.ExecuteAsync(null);

        // Act（アイテムB の Weight を変え、アイテムD を追加する）
        sut.ItemsText = "アイテムA,1\nアイテムB,3\nアイテムC,1\nアイテムD,1";
        await WaitForAutoSaveAsync(sut);

        var restartedSut = CreateSut(customRepository: fakeRepo);
        await restartedSut.InitializeCommand.ExecuteAsync(null);

        // Assert
        var expected = new[] { true, false, true, true };
        Assert.Equal(expected, sut.SelectedGroup!.Items.Select(item => item.IsEnabled));
        Assert.Equal(expected, sut.EditableItems.Select(item => item.IsEnabled));
        Assert.Equal(3, sut.SelectedGroup.Items[1].Weight);
        Assert.Equal(expected, restartedSut.SelectedGroup!.Items.Select(item => item.IsEnabled));
    }

    [Fact]
    public async Task ItemsText_行を足した場合_カンマのある名前のアイテムは変わらない()
    {
        // Arrange
        var fakeRepo = new FakeItemRepository();
        fakeRepo.InitializeWithItems(new List<Item>
        {
            new("1,000円", weight: 3, groupId: 1) { IsEnabled = false },
            new("2,000", weight: 2, groupId: 1),
            new("Tokyo, Japan", weight: 1, groupId: 1),
        });
        var sut = CreateSut(customRepository: fakeRepo);
        await sut.InitializeCommand.ExecuteAsync(null);
        var expected = sut.SelectedGroup!.Items
            .Select(item => (item.Name, item.Weight, item.IsEnabled, item.Uuid))
            .ToList();

        // Act
        sut.ItemsText += "\nアイテムD";
        await WaitForAutoSaveAsync(sut);

        var restartedSut = CreateSut(customRepository: fakeRepo);
        await restartedSut.InitializeCommand.ExecuteAsync(null);

        // Assert
        Assert.Equal("1,000円", expected[0].Name);
        Assert.False(expected[0].IsEnabled);
        Assert.Equal(4, sut.SelectedGroup.Items.Count);
        Assert.Equal(
            expected,
            sut.SelectedGroup.Items.Take(3).Select(
                item => (item.Name, item.Weight, item.IsEnabled, item.Uuid)));
        Assert.Equal(
            expected,
            restartedSut.SelectedGroup!.Items.Take(3).Select(
                item => (item.Name, item.Weight, item.IsEnabled, item.Uuid)));
    }

    [Fact]
    public async Task ImportItemsFromCsvAsync_置き換えた場合_有効無効は引き継がずすべて有効にする()
    {
        // Arrange
        var fakeRepo = new FakeItemRepository();
        fakeRepo.InitializeWithItems(new List<Item>
        {
            new("アイテムA", weight: 1, groupId: 1),
            new("アイテムB", weight: 1, groupId: 1) { IsEnabled = false },
        });
        var sut = CreateSut(
            customRepository: fakeRepo,
            dialogService: new FakeDialogService(confirmResult: true));
        await sut.InitializeCommand.ExecuteAsync(null);

        // Act
        await sut.ImportItemsFromCsvAsync("アイテムA,1\nアイテムB,2");

        // Assert
        Assert.All(sut.SelectedGroup!.Items, item => Assert.True(item.IsEnabled));
        Assert.All(sut.EditableItems, item => Assert.True(item.IsEnabled));
    }

    /// <summary>
    /// 名前と重みが今と同じ CSV でも、除外したアイテムを有効に戻して保存すること、
    /// 変わるものが無ければ、更新日時を進めないことを確かめます。
    /// </summary>
    /// <param name="hasExcludedItem">除外したアイテムがあるかどうか。</param>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task ImportItemsFromCsvAsync_書き出したCSVをそのまま読み込んだ場合_すべて有効にする(
        bool hasExcludedItem)
    {
        // Arrange
        var fakeRepo = new FakeItemRepository();
        fakeRepo.InitializeWithItems(new List<Item>
        {
            new("アイテムA", weight: 1, groupId: 1),
            new("アイテムB", weight: 2, groupId: 1)
            {
                IsEnabled = !hasExcludedItem,
            },
        });
        var sut = CreateSut(
            customRepository: fakeRepo,
            dialogService: new FakeDialogService(confirmResult: true));
        await sut.InitializeCommand.ExecuteAsync(null);
        var updatedAt = sut.SelectedGroup!.UpdatedAt;

        // Act
        await sut.ImportItemsFromCsvAsync(sut.ExportItemsToCsv());
        await WaitForAutoSaveAsync(sut);

        // Assert
        Assert.All(sut.EditableItems, item => Assert.True(item.IsEnabled));
        Assert.All(sut.WheelItems, item => Assert.True(item.IsEnabled));
        Assert.Equal(2, sut.WheelItems.Count);
        Assert.All(
            await fakeRepo.GetItemsByGroupAsync(1),
            item => Assert.True(item.IsEnabled));
        Assert.Equal(
            hasExcludedItem,
            sut.SelectedGroup.UpdatedAt > updatedAt);
    }

    [Fact]
    public async Task ExcludeWinnerIfNeeded_モード有効時_再初期化で除外状態が復元される()
    {
        // Arrange
        var fakeRepo = new FakeItemRepository();
        fakeRepo.InitializeWithItems(new List<Item>
        {
            new("アイテムA", groupId: 1),
            new("アイテムB", groupId: 1),
            new("アイテムC", groupId: 1),
        });
        var sut = CreateSut(customRepository: fakeRepo);
        await sut.InitializeCommand.ExecuteAsync(null);
        sut.IsExcludeOnWinEnabled = true;
        sut.SpinCommand.Execute(null);
        var winnerName = sut.WheelItems[sut.SelectedItemIndex].Name;

        // Act
        sut.ExcludeWinnerIfNeeded();
        await WaitForAutoSaveAsync(sut);

        var restartedSut = CreateSut(customRepository: fakeRepo);
        await restartedSut.InitializeCommand.ExecuteAsync(null);

        // Assert
        var winner = restartedSut.SelectedGroup!.Items.Single(item => item.Name == winnerName);
        Assert.False(winner.IsEnabled);
        Assert.Equal(2, restartedSut.WheelItems.Count);
    }

    [Fact]
    public async Task IsExcludeOnWinEnabled_設定変更時_選択中グループへ反映される()
    {
        // Arrange
        var sut = CreateSut(itemCountInGroup1: 1);
        await sut.InitializeCommand.ExecuteAsync(null);

        // Act
        sut.IsExcludeOnWinEnabled = true;

        // Assert
        Assert.True(sut.SelectedGroup!.ExcludeOnWin);
    }

    // ---------------------------------------------------------------
    // 回転中の操作
    // ---------------------------------------------------------------

    /// <summary>
    /// 回っている間は、編集や履歴の消去をできない状態にし、
    /// 止まったら元に戻すことを確かめます。
    /// </summary>
    [Fact]
    public async Task IsSpinning_変えた場合_操作できるかどうかも変えて知らせる()
    {
        // Arrange
        var sut = CreateSut(itemCountInGroup1: 2);
        await sut.InitializeCommand.ExecuteAsync(null);
        var changedNames = new List<string?>();
        sut.PropertyChanged += (_, e) => changedNames.Add(e.PropertyName);
        var notifiedCanClear = new List<bool>();
        sut.ClearHistoryCommand.CanExecuteChanged += (_, _) =>
            notifiedCanClear.Add(sut.ClearHistoryCommand.CanExecute(null));

        // Act
        sut.IsSpinning = true;
        var isNotSpinningWhileSpinning = sut.IsNotSpinning;
        var canClearWhileSpinning = sut.ClearHistoryCommand.CanExecute(null);
        sut.IsSpinning = false;

        // Assert
        Assert.False(isNotSpinningWhileSpinning);
        Assert.False(canClearWhileSpinning);
        Assert.True(sut.IsNotSpinning);
        Assert.True(sut.ClearHistoryCommand.CanExecute(null));
        Assert.Equal(
            2,
            changedNames.Count(name => name == nameof(sut.IsNotSpinning)));
        Assert.Equal(new[] { false, true }, notifiedCanClear);
    }

    // ---------------------------------------------------------------
    // 閉じる前の保存
    // ---------------------------------------------------------------

    /// <summary>
    /// 編集のすぐあとに呼んでも、自動保存を待たずに保存することを確かめます。
    /// </summary>
    [Fact]
    public async Task SavePendingChangesAsync_保存待ちの編集がある場合_待たずに保存する()
    {
        // Arrange
        var fakeRepo = new FakeItemRepository();
        var sut = CreateSut(customRepository: fakeRepo);
        await sut.InitializeCommand.ExecuteAsync(null);
        sut.ItemsText = "アイテムA";

        // Act
        var isSaved = await sut.SavePendingChangesAsync();

        // Assert
        Assert.True(isSaved);
        Assert.Equal(1, fakeRepo.SaveItemsCallCount);
        Assert.Equal(
            "アイテムA",
            Assert.Single(await fakeRepo.GetItemsByGroupAsync(1)).Label);
        Assert.Equal("保存済み", sut.SaveStatusText);
    }

    /// <summary>
    /// 保存できなかったら、利用者に知らせて <c>false</c> を返すことを確かめます。
    /// </summary>
    [Fact]
    public async Task SavePendingChangesAsync_保存に失敗した場合_知らせてfalseを返す()
    {
        // Arrange
        var fakeRepo = new FakeItemRepository();
        var sut = CreateSut(customRepository: fakeRepo);
        await sut.InitializeCommand.ExecuteAsync(null);
        sut.ItemsText = "アイテムA";
        fakeRepo.ShouldFailOnSave = true;

        // Act
        var isSaved = await sut.SavePendingChangesAsync();

        // Assert
        Assert.False(isSaved);
        Assert.True(sut.IsErrorOpen);
        Assert.Contains("「Roulette1」の変更を保存できませんでした", sut.ErrorMessage);
    }

    /// <summary>
    /// 自動保存に失敗したままの編集も、もう一度保存することを確かめます。
    /// </summary>
    [Fact]
    public async Task SavePendingChangesAsync_自動保存に失敗したあとの場合_保存し直す()
    {
        // Arrange
        var fakeRepo = new FakeItemRepository();
        var sut = CreateSut(customRepository: fakeRepo);
        await sut.InitializeCommand.ExecuteAsync(null);
        fakeRepo.ShouldFailOnSave = true;
        sut.ItemsText = "アイテムA";
        await WaitUntilAsync(() => sut.SaveStatusText == "保存失敗");

        // Act
        var isSavedWhileFailing = await sut.SavePendingChangesAsync();
        fakeRepo.ShouldFailOnSave = false;
        var isSavedAfterRecovery = await sut.SavePendingChangesAsync();

        // Assert
        Assert.False(isSavedWhileFailing);
        Assert.True(isSavedAfterRecovery);
        Assert.Equal(
            "アイテムA",
            Assert.Single(await fakeRepo.GetItemsByGroupAsync(1)).Label);
        Assert.Equal("保存済み", sut.SaveStatusText);
    }

    /// <summary>
    /// 名前の変更の保存に失敗したあと、直ってからもう一度「変更」を押すと、
    /// 保存し直して「未保存」の印を消すことを確かめます。
    /// </summary>
    [Fact]
    public async Task RenameGroupCommand_保存に失敗したあとに押し直した場合_保存し直す()
    {
        // Arrange
        var groups = new FakeGroupRepository
        {
            ItemRepository = new FakeItemRepository { ShouldFailOnSave = true },
        };
        var sut = CreateSut(
            customRepository: groups.ItemRepository,
            customGroupRepository: groups);
        await sut.InitializeCommand.ExecuteAsync(null);
        sut.GroupNameText = "仕事用";
        await sut.RenameGroupCommand.ExecuteAsync(null);
        var isNotified = sut.IsErrorOpen;
        var isUnsavedWhileFailing = sut.IsGroupNameUnsaved;
        var isSavedWhileFailing = await sut.SavePendingChangesAsync();

        // Act
        groups.ItemRepository.ShouldFailOnSave = false;
        await sut.RenameGroupCommand.ExecuteAsync(null);

        // Assert
        Assert.True(isNotified);
        Assert.True(isUnsavedWhileFailing);
        Assert.False(isSavedWhileFailing);
        Assert.Equal("仕事用", groups.StoredGroups[0].DisplayName);
        Assert.False(sut.IsGroupNameUnsaved);
        Assert.Equal("保存済み", sut.SaveStatusText);
    }

    /// <summary>
    /// 名前の変更の保存に失敗したままなら、別のリストを選んで戻っても、
    /// 別のリストを保存できても、「未保存」の印と失敗の表示を残し、
    /// 保存できたら消すことを確かめます。
    /// </summary>
    [Fact]
    public async Task IsGroupNameUnsaved_保存に失敗したあとに選び直した場合_保存できるまで残す()
    {
        // Arrange
        var groups = new FakeGroupRepository
        {
            ItemRepository = new FakeItemRepository { ShouldFailOnSave = true },
        };
        var sut = CreateSut(
            customRepository: groups.ItemRepository,
            customGroupRepository: groups);
        await sut.InitializeCommand.ExecuteAsync(null);
        var renamed = sut.SelectedGroup!;
        sut.GroupNameText = "仕事用";
        await sut.RenameGroupCommand.ExecuteAsync(null);
        groups.ItemRepository.ShouldFailOnSave = false;

        // Act
        sut.SelectedGroup = sut.GroupList[1];
        var isOtherUnsaved = sut.IsGroupNameUnsaved;
        sut.GroupNameText = "休日用";
        await sut.RenameGroupCommand.ExecuteAsync(null);
        var statusAfterOther = sut.SaveStatusText;
        sut.SelectedGroup = renamed;
        var isUnsaved = sut.IsGroupNameUnsaved;
        await sut.SavePendingChangesAsync();

        // Assert
        Assert.False(isOtherUnsaved);
        Assert.Equal("保存失敗", statusAfterOther);
        Assert.True(isUnsaved);
        Assert.Equal("仕事用", groups.StoredGroups[0].DisplayName);
        Assert.False(sut.IsGroupNameUnsaved);
        Assert.Equal("保存済み", sut.SaveStatusText);
    }

    /// <summary>
    /// 保存に失敗したままのリストを、削除するか、バックアップの復元で
    /// 置き換えたら、そのあとの保存で失敗の表示を残さないことを確かめます。
    /// </summary>
    /// <param name="restores">
    /// 復元で置き換える場合は <c>true</c>。削除する場合は <c>false</c>。
    /// </param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task SaveStatusText_失敗したリストが無くなった場合_保存済みに戻す(
        bool restores)
    {
        // Arrange
        var items = new FakeItemRepository { ShouldFailOnSave = true };
        var groups = new FakeGroupRepository { ItemRepository = items };
        var sut = CreateSut(
            customRepository: items,
            customGroupRepository: groups,
            dialogService: new FakeDialogService(confirmResult: true),
            backupRepository: new FakeBackupRepository(groups, items));
        await sut.InitializeCommand.ExecuteAsync(null);
        sut.GroupNameText = "仕事用";
        await sut.RenameGroupCommand.ExecuteAsync(null);
        var statusWhileFailing = sut.SaveStatusText;
        items.ShouldFailOnSave = false;

        // Act
        if (restores)
        {
            await sut.RestoreBackupAsync(CreateBackupJsonForRestore());
        }
        else
        {
            await sut.DeleteGroupCommand.ExecuteAsync(null);
        }

        sut.GroupNameText = "休日用";
        await sut.RenameGroupCommand.ExecuteAsync(null);

        // Assert
        Assert.Equal("保存失敗", statusWhileFailing);
        Assert.Equal("保存済み", sut.SaveStatusText);
        Assert.False(sut.IsGroupNameUnsaved);
    }

    /// <summary>
    /// 保存できていないリストが残っている間は、ほかのリストの追加、複製、
    /// 削除、並べ替えができても、「保存済み」と出さないことを確かめます。
    /// </summary>
    /// <param name="commandName">ほかのリストに行う操作のコマンドの名前。</param>
    [Theory]
    [InlineData(nameof(MainViewModel.AddGroupCommand))]
    [InlineData(nameof(MainViewModel.DuplicateGroupCommand))]
    [InlineData(nameof(MainViewModel.DeleteGroupCommand))]
    [InlineData(nameof(MainViewModel.MoveGroupDownCommand))]
    public async Task SaveStatusText_失敗したリストが残っている場合_ほかのリストの操作では保存済みにしない(
        string commandName)
    {
        // Arrange
        var items = new FakeItemRepository { ShouldFailOnSave = true };
        var sut = CreateSut(customRepository: items);
        await sut.InitializeCommand.ExecuteAsync(null);
        sut.GroupNameText = "仕事用";
        await sut.RenameGroupCommand.ExecuteAsync(null);
        items.ShouldFailOnSave = false;
        sut.IsErrorOpen = false;
        sut.SelectedGroup = sut.GroupList[4];
        var before = sut.GroupList.ToList();
        var command = commandName switch
        {
            nameof(MainViewModel.AddGroupCommand) => sut.AddGroupCommand,
            nameof(MainViewModel.DuplicateGroupCommand) =>
                sut.DuplicateGroupCommand,
            nameof(MainViewModel.DeleteGroupCommand) =>
                sut.DeleteGroupCommand,
            _ => sut.MoveGroupDownCommand,
        };

        // Act
        await command.ExecuteAsync(null);
        var statusAfterCommand = sut.SaveStatusText;
        await sut.SavePendingChangesAsync();

        // Assert
        Assert.NotEqual(before, sut.GroupList); // 操作はできている
        Assert.False(sut.IsErrorOpen);
        Assert.Equal("保存失敗", statusAfterCommand);
        Assert.Equal("保存済み", sut.SaveStatusText);
    }

    /// <summary>
    /// 「当たったら除外」の保存に失敗したままなら、閉じる前に保存し直すことを
    /// 確かめます。
    /// </summary>
    [Fact]
    public async Task SavePendingChangesAsync_当たったら除外の保存に失敗したあとの場合_保存し直す()
    {
        // Arrange
        var groups = new FakeGroupRepository
        {
            ItemRepository = new FakeItemRepository { ShouldFailOnSave = true },
        };
        var sut = CreateSut(
            customRepository: groups.ItemRepository,
            customGroupRepository: groups);
        await sut.InitializeCommand.ExecuteAsync(null);
        sut.IsExcludeOnWinEnabled = true;
        await WaitUntilAsync(() => sut.IsErrorOpen);
        var isSavedWhileFailing = await sut.SavePendingChangesAsync();

        // Act
        groups.ItemRepository.ShouldFailOnSave = false;
        var isSaved = await sut.SavePendingChangesAsync();

        // Assert
        Assert.False(isSavedWhileFailing);
        Assert.True(isSaved);
        Assert.True(groups.StoredGroups[0].ExcludeOnWin);
    }

    /// <summary>
    /// 並び順の保存に失敗したままなら、閉じる前に保存し直すことを確かめます。
    /// </summary>
    [Fact]
    public async Task SavePendingChangesAsync_並び順の保存に失敗したあとの場合_保存し直す()
    {
        // Arrange
        var groups = new FakeGroupRepository { ShouldFailOnSaveOrder = true };
        var sut = CreateSut(customGroupRepository: groups);
        await sut.InitializeCommand.ExecuteAsync(null);
        await sut.MoveGroupDownCommand.ExecuteAsync(null);
        var isNotified = sut.IsErrorOpen;

        // Act
        var isSaved = await sut.SavePendingChangesAsync();

        // Assert
        Assert.True(isNotified);
        Assert.True(isSaved);
        Assert.Equal(
            new[] { "Roulette2", "Roulette1", "Roulette3" },
            groups.StoredGroups.Take(3).Select(g => g.DisplayName));
    }

    // ---------------------------------------------------------------
    // エラーの知らせ
    // ---------------------------------------------------------------

    [Fact]
    public async Task ItemsText_自動保存に失敗した場合_利用者に知らせる()
    {
        // Arrange
        var fakeRepo = new FakeItemRepository();
        var sut = CreateSut(customRepository: fakeRepo);
        await sut.InitializeCommand.ExecuteAsync(null);
        fakeRepo.ShouldFailOnSave = true;

        // Act
        sut.ItemsText = "アイテムA";
        await WaitUntilAsync(() => sut.SaveStatusText == "保存失敗");

        // Assert
        Assert.Equal("保存失敗", sut.SaveStatusText);
        Assert.True(sut.IsErrorOpen);
        Assert.Equal("保存できませんでした", sut.ErrorTitle);
        Assert.Contains("「Roulette1」の変更を保存できませんでした", sut.ErrorMessage);
        Assert.Contains("テスト用の保存失敗", sut.ErrorMessage);
    }

    [Fact]
    public async Task ItemsText_自動保存に成功した場合_知らせを出さない()
    {
        // Arrange
        var sut = CreateSut();
        await sut.InitializeCommand.ExecuteAsync(null);

        // Act
        sut.ItemsText = "アイテムA";
        await WaitForAutoSaveAsync(sut);

        // Assert
        Assert.Equal("保存済み", sut.SaveStatusText);
        Assert.False(sut.IsErrorOpen);
    }

    [Fact]
    public async Task AddGroupCommand_保存に失敗した場合_利用者に知らせる()
    {
        // Arrange
        var fakeGroupRepo = new FakeGroupRepository();
        var sut = CreateSut(customGroupRepository: fakeGroupRepo);
        await sut.InitializeCommand.ExecuteAsync(null);
        fakeGroupRepo.ShouldFailOnAdd = true;

        // Act
        await sut.AddGroupCommand.ExecuteAsync(null);

        // Assert
        Assert.Equal("保存失敗", sut.SaveStatusText);
        Assert.True(sut.IsErrorOpen);
        Assert.Contains("リストを追加できませんでした", sut.ErrorMessage);
        Assert.Equal(9, sut.GroupList.Count);
    }

    [Fact]
    public async Task InitializeAsync_読み込みに失敗した場合_落ちずに利用者に知らせる()
    {
        // Arrange
        var fakeGroupRepo = new FakeGroupRepository { ShouldFailOnLoad = true };
        var sut = CreateSut(customGroupRepository: fakeGroupRepo);

        // Act
        await sut.InitializeCommand.ExecuteAsync(null);

        // Assert
        Assert.True(sut.IsErrorOpen);
        Assert.Equal("データを読み込めませんでした", sut.ErrorTitle);
        Assert.Contains("テスト用の読み込み失敗", sut.ErrorMessage);
        Assert.Equal("読み込み失敗", sut.SaveStatusText);
        Assert.Empty(sut.GroupList);
        Assert.Null(sut.SelectedGroup);
    }

    [Fact]
    public void ShowError_閉じた後に別のエラーが起きた場合_新しい内容で表示し直す()
    {
        // Arrange
        var sut = CreateSut();
        sut.ShowError("1 件目", "1 件目の内容");
        sut.IsErrorOpen = false;

        // Act
        sut.ShowError("2 件目", "2 件目の内容");

        // Assert
        Assert.True(sut.IsErrorOpen);
        Assert.Equal("2 件目", sut.ErrorTitle);
        Assert.Equal("2 件目の内容", sut.ErrorMessage);
    }
}
