using AppRoulette.Models;
using AppRoulette.Sync;
using AppRoulette.Tests.Fakes;
using AppRoulette.ViewModels;

namespace AppRoulette.Tests.ViewModels;

/// <summary>
/// 同期フォルダー（<c>sync\</c>）との同期について、
/// <see cref="MainViewModel"/> を確かめるテスト。
/// 同期フォルダーには、テストごとの一時フォルダーを使います。
/// </summary>
public sealed partial class MainViewModelSyncTests : IDisposable
{
    /// <summary>テストで使う端末の ID。</summary>
    private static readonly Guid DEVICE_ID =
        Guid.Parse("11111111-2222-4333-8444-555555555555");

    /// <summary>ほかの端末の ID。</summary>
    private static readonly Guid OTHER_DEVICE_ID =
        Guid.Parse("66666666-7777-4888-8999-aaaaaaaaaaaa");

    /// <summary>テストの「今」の日時。</summary>
    private static readonly DateTimeOffset NOW =
        new(2026, 12, 17, 10, 0, 0, 0, TimeSpan.Zero);

    /// <summary>ほかの端末が変えた日時（「今」より新しい）。</summary>
    private static readonly DateTimeOffset LATER = NOW.AddMinutes(1);

    /// <summary>
    /// 自動保存の待ち時間（50 ミリ秒）より長く待つ時間。
    /// 取り込んだあとに、保存が動かないことを確かめるために待ちます。
    /// </summary>
    private static readonly TimeSpan SETTLE_DELAY =
        TimeSpan.FromMilliseconds(300);

    /// <summary>既定で持っているリストの数。</summary>
    private const int LOCAL_COUNT = FakeGroupRepository.DEFAULT_GROUP_COUNT;

    private readonly string _folderPath = Path.Combine(
        Path.GetTempPath(),
        "AppRouletteTests",
        Guid.NewGuid().ToString(),
        OneDriveSyncLocation.SYNC_FOLDER_NAME);

    private readonly FakeGroupRepository _groups;
    private readonly FakeItemRepository _items = new();
    private readonly FakeHistoryRepository _history = new();
    private readonly FakeAppSettingsRepository _settings = new();
    private readonly FakeTimeProvider _time = new(NOW);
    private readonly FakeSyncDeviceStateStore _state = new(DEVICE_ID);
    private readonly FakeDialogService _dialog = new(confirmResult: true);
    private readonly CountingFileSystem _fileSystem = new();

    /// <summary>
    /// 空のリスト Roulette1〜9 で始め、Roulette1 にアイテムを 1 つ入れます。
    /// </summary>
    public MainViewModelSyncTests()
    {
        _groups = new FakeGroupRepository { ItemRepository = _items };
        _items.InitializeWithItems(new List<Item>
        {
            new("カレー", weight: 1, groupId: 1),
        });
    }

    /// <summary>
    /// 一時フォルダーを消します。
    /// </summary>
    public void Dispose()
    {
        var root = Path.GetDirectoryName(_folderPath)!;
        if (Directory.Exists(root))
        {
            Directory.Delete(root, recursive: true);
        }
    }

    /// <summary>
    /// SUT を作り、初期化します。
    /// </summary>
    /// <param name="withFolder">同期フォルダーを渡すかどうか。</param>
    /// <param name="dialog">
    /// ダイアログのフェイク。省略すると、確認で「はい」を選ぶ共通のもの。
    /// </param>
    /// <returns>初期化した SUT。</returns>
    private async Task<MainViewModel> CreateSutAsync(
        bool withFolder = true,
        FakeDialogService? dialog = null)
    {
        var sut = new MainViewModel(
            new FakeRandomService(0),
            _items,
            _groups,
            _settings,
            withFolder ? new SyncFolder(_folderPath, _fileSystem) : null,
            dialog ?? _dialog,
            new FakeBackupRepository(_groups, _items),
            _state,
            _time,
            historyRepository: _history);
        await sut.InitializeCommand.ExecuteAsync(null);
        return sut;
    }

    /// <summary>
    /// 同期フォルダーを、ほかの端末から見たように読み書きするものを作ります。
    /// </summary>
    private SyncFolder OtherDevice() => new(_folderPath);

    /// <summary>
    /// 同期フォルダーのルーレットを読みます。
    /// </summary>
    private async Task<SyncRemoteRoulettes> ReadRemoteAsync()
    {
        var folder = OtherDevice();
        await folder.PrepareAsync();
        return await folder.ReadRoulettesAsync();
    }

    /// <summary>
    /// ほかの端末で作ったルーレットを、同期フォルダーに置きます。
    /// </summary>
    /// <param name="name">ルーレットの名前。</param>
    /// <returns>置いたルーレット。</returns>
    private async Task<SyncRoulette> PutRemoteRouletteAsync(string name)
    {
        var roulette = new SyncRoulette
        {
            Id = Guid.NewGuid(),
            Name = name,
            SortOrder = LOCAL_COUNT,
            CreatedAt = LATER,
            UpdatedAt = LATER,
            UpdatedBy = OTHER_DEVICE_ID,
            Items =
            [
                new SyncRouletteItem(Guid.NewGuid(), "グー", 1, true),
                new SyncRouletteItem(Guid.NewGuid(), "パー", 2, true),
            ],
        };
        var folder = OtherDevice();
        await folder.PrepareAsync();
        await folder.WriteRouletteAsync(roulette);
        return roulette;
    }

    /// <summary>
    /// 同期フォルダーに形式の版のファイルを置きます。
    /// </summary>
    /// <param name="json">ファイルの中身。</param>
    private void PutFormatFile(string json)
    {
        Directory.CreateDirectory(_folderPath);
        File.WriteAllText(
            Path.Combine(_folderPath, SyncFormat.FORMAT_FILE_NAME),
            json);
    }

    // ---------------------------------------------------------------
    // 同期できるかどうか
    // ---------------------------------------------------------------

    /// <summary>
    /// OneDrive が無く同期フォルダーを渡さないときは、同期できないことを確かめます。
    /// </summary>
    [Fact]
    public async Task IsSyncAvailable_同期フォルダーが無い場合_同期できない()
    {
        // Act
        var sut = await CreateSutAsync(withFolder: false);

        // Assert
        Assert.False(sut.IsSyncAvailable);
        Assert.False(sut.SyncAllCommand.CanExecute(null));
        Assert.Equal("同期待機", sut.SyncStatusText);
    }

    /// <summary>
    /// 同期フォルダーを渡したときは、同期できること、
    /// 読み込んだだけでは同期しない（画面の準備のあとに呼ぶ側が同期する）ことを確かめます。
    /// </summary>
    [Fact]
    public async Task IsSyncAvailable_同期フォルダーがある場合_同期できる()
    {
        // Act
        var sut = await CreateSutAsync();

        // Assert
        Assert.True(sut.IsSyncAvailable);
        Assert.True(sut.SyncAllCommand.CanExecute(null));
        Assert.False(Directory.Exists(_folderPath));
    }

    // ---------------------------------------------------------------
    // リストの同期
    // ---------------------------------------------------------------

    /// <summary>
    /// 同期フォルダーが空なら、聞かずにすべてのリストを書き、
    /// 同期した日時を覚えることを確かめます。
    /// 見た ID は、合わせる前に同期フォルダーにあったもの（ここでは無し）です。
    /// </summary>
    [Fact]
    public async Task SyncInBackgroundAsync_同期フォルダーが空の場合_すべてのリストを書く()
    {
        // Arrange
        var sut = await CreateSutAsync();

        // Act
        await sut.SyncInBackgroundAsync();

        // Assert
        var remote = await ReadRemoteAsync();
        Assert.Equal(
            sut.GroupList.Select(g => g.Uuid).Order(),
            remote.Records.Keys.Order());
        var first = Assert.IsType<SyncRoulette>(
            remote.Records[sut.GroupList[0].Uuid]);
        Assert.Equal("カレー", Assert.Single(first.Items).Label);
        Assert.Equal(0, _dialog.ChooseCallCount);
        Assert.Equal("同期済み", sut.SyncStatusText);
        Assert.Equal(NOW, _state.State.LastSyncedAt);
        Assert.Empty(_state.State.Bookkeeping.SeenIds);
    }

    /// <summary>
    /// 何も変わっていなければ、2 回目の同期ではファイルを書かないことを確かめます
    /// （iPhone は、変わったファイルをすべて読み直すため）。
    /// </summary>
    [Fact]
    public async Task SyncAllCommand_何も変わっていない場合_ファイルを書かない()
    {
        // Arrange
        var sut = await CreateSutAsync();
        await sut.SyncAllCommand.ExecuteAsync(null);
        var writeCount = _fileSystem.WriteCount;

        // Act
        await sut.SyncAllCommand.ExecuteAsync(null);

        // Assert
        Assert.Equal(writeCount, _fileSystem.WriteCount);
        Assert.Equal("同期済み", sut.SyncStatusText);
    }

    /// <summary>
    /// ほかの端末で足したリストを、一覧の最後に足して保存することを確かめます。
    /// </summary>
    [Fact]
    public async Task SyncAllCommand_ほかの端末で足したリストがある場合_一覧に足す()
    {
        // Arrange
        var sut = await CreateSutAsync();
        await sut.SyncAllCommand.ExecuteAsync(null);
        var remote = await PutRemoteRouletteAsync("じゃんけん");

        // Act
        await sut.SyncAllCommand.ExecuteAsync(null);

        // Assert
        var added = sut.GroupList[^1];
        Assert.Equal(remote.Id, added.Uuid);
        Assert.Equal("じゃんけん", added.DisplayName);
        Assert.Equal(["グー", "パー"], added.Items.Select(i => i.Name));
        Assert.Equal(LOCAL_COUNT + 1, _groups.StoredGroups.Count);
        var stored = _groups.StoredGroups.Single(g => g.Uuid == remote.Id);
        Assert.Equal(2, (await _items.GetItemsByGroupAsync(stored.Id)).Count);
    }

    /// <summary>
    /// ほかの端末で名前を変えたリストを取り込むこと、
    /// 選んでいるリストならそのまま選び続けることを確かめます。
    /// </summary>
    [Fact]
    public async Task SyncAllCommand_ほかの端末で変えた場合_この端末のリストに取り込む()
    {
        // Arrange
        var sut = await CreateSutAsync();
        await sut.SyncAllCommand.ExecuteAsync(null);
        var selected = sut.SelectedGroup!;
        var remote = Assert.IsType<SyncRoulette>(
            (await ReadRemoteAsync()).Records[selected.Uuid]);
        await OtherDevice().WriteRouletteAsync(remote with
        {
            Name = "今日のランチ",
            UpdatedAt = LATER,
            UpdatedBy = OTHER_DEVICE_ID,
        });

        // Act
        await sut.SyncAllCommand.ExecuteAsync(null);

        // Assert
        Assert.Same(selected, sut.SelectedGroup);
        Assert.Equal("今日のランチ", selected.DisplayName);
        Assert.Equal(OTHER_DEVICE_ID, selected.UpdatedBy);
        Assert.Equal(
            "今日のランチ",
            _groups.StoredGroups.Single(g => g.Uuid == selected.Uuid)
                .DisplayName);
    }

    /// <summary>
    /// 選んでいるリストの項目をほかの端末で変えたら、画面の項目も変えること、
    /// 取り込んだだけでは、この端末の変更として更新日時を付け直さないことを確かめます
    /// （付け直すと、同期のたびに書き直しが続くため）。
    /// </summary>
    [Fact]
    public async Task SyncAllCommand_選んでいるリストの項目が変わった場合_付け直さずに画面に出す()
    {
        // Arrange
        var sut = await CreateSutAsync();
        await sut.SyncAllCommand.ExecuteAsync(null);
        var selected = sut.SelectedGroup!;
        var remote = Assert.IsType<SyncRoulette>(
            (await ReadRemoteAsync()).Records[selected.Uuid]);
        await OtherDevice().WriteRouletteAsync(remote with
        {
            Items =
            [
                remote.Items[0] with { Label = "カツカレー" },
                new SyncRouletteItem(Guid.NewGuid(), "うどん", 3, true),
            ],
            UpdatedAt = LATER,
            UpdatedBy = OTHER_DEVICE_ID,
        });

        // Act
        await sut.SyncAllCommand.ExecuteAsync(null);
        await Task.Delay(SETTLE_DELAY);
        var writeCount = _fileSystem.WriteCount;
        await sut.SyncAllCommand.ExecuteAsync(null);

        // Assert
        Assert.Equal(
            ["カツカレー", "うどん"],
            sut.EditableItems.Select(i => i.Name));
        Assert.Equal(OTHER_DEVICE_ID, selected.UpdatedBy);
        Assert.Equal(LATER, selected.UpdatedAt);
        Assert.Equal(writeCount, _fileSystem.WriteCount);
    }

    /// <summary>
    /// ほかの端末で削除したリストを、この端末からも消し、
    /// 削除の記録を残すことを確かめます。
    /// </summary>
    [Fact]
    public async Task SyncAllCommand_ほかの端末で削除した場合_この端末からも消す()
    {
        // Arrange
        var sut = await CreateSutAsync();
        await sut.SyncAllCommand.ExecuteAsync(null);
        var target = sut.GroupList[1];
        await OtherDevice().WriteRouletteAsync(new SyncDeletedRoulette
        {
            Id = target.Uuid,
            UpdatedAt = LATER,
            UpdatedBy = OTHER_DEVICE_ID,
        });

        // Act
        await sut.SyncAllCommand.ExecuteAsync(null);

        // Assert
        Assert.DoesNotContain(target, sut.GroupList);
        Assert.Equal(LOCAL_COUNT - 1, _groups.StoredGroups.Count);
        var deleted = Assert.Single(_groups.DeletedGroups);
        Assert.Equal(target.Uuid, deleted.Id);
        Assert.Equal(LATER, deleted.DeletedAt);
    }

    /// <summary>
    /// 選んでいるリストがほかの端末で削除されたら、隣のリストを選ぶことを確かめます。
    /// </summary>
    [Fact]
    public async Task SyncAllCommand_選んでいるリストが削除された場合_隣のリストを選ぶ()
    {
        // Arrange
        var sut = await CreateSutAsync();
        await sut.SyncAllCommand.ExecuteAsync(null);
        var selected = sut.SelectedGroup!;
        var next = sut.GroupList[1];
        await OtherDevice().WriteRouletteAsync(new SyncDeletedRoulette
        {
            Id = selected.Uuid,
            UpdatedAt = LATER,
            UpdatedBy = OTHER_DEVICE_ID,
        });

        // Act
        await sut.SyncAllCommand.ExecuteAsync(null);

        // Assert
        Assert.Same(next, sut.SelectedGroup);
    }

    /// <summary>
    /// この端末で削除したリストは、削除の記録を同期フォルダーに書くことを確かめます。
    /// </summary>
    [Fact]
    public async Task SyncAllCommand_この端末で削除した場合_削除の記録を書く()
    {
        // Arrange
        var sut = await CreateSutAsync();
        await sut.SyncAllCommand.ExecuteAsync(null);
        var target = sut.SelectedGroup!;
        await sut.DeleteGroupCommand.ExecuteAsync(null);

        // Act
        await sut.SyncAllCommand.ExecuteAsync(null);

        // Assert
        var record = (await ReadRemoteAsync()).Records[target.Uuid];
        Assert.True(record.IsDeleted);
        Assert.Equal(DEVICE_ID, record.UpdatedBy);
    }

    // ---------------------------------------------------------------
    // 初めての同期（3.3）
    // ---------------------------------------------------------------

    /// <summary>
    /// 両方にリストがあるとき、「あとで」を選んだら同期せず、
    /// 自動の同期でも聞かないこと、「今すぐ同期」でまた聞くことを確かめます。
    /// </summary>
    [Fact]
    public async Task SyncAllCommand_初めての同期であとでを選んだ場合_今すぐ同期まで聞かない()
    {
        // Arrange
        await PutRemoteRouletteAsync("じゃんけん");
        var sut = await CreateSutAsync();
        _dialog.ChooseResults.Enqueue(null);

        // Act
        await sut.SyncAllCommand.ExecuteAsync(null);
        await sut.SyncInBackgroundAsync();

        // Assert
        Assert.Equal(1, _dialog.ChooseCallCount);
        Assert.Equal(
            ["合わせる", "同期先のデータを使う", "この PC のデータを使う"],
            _dialog.LastChoices);
        Assert.Contains("この PC（9 件）", _dialog.LastChooseMessage);
        Assert.Contains("同期フォルダー（1 件）", _dialog.LastChooseMessage);
        Assert.Equal("同期待機", sut.SyncStatusText);
        Assert.Single((await ReadRemoteAsync()).Records);
        Assert.Null(_state.State.LastSyncedAt);

        // Act（「今すぐ同期」でまた聞く）
        _dialog.ChooseResults.Enqueue(0);
        await sut.SyncAllCommand.ExecuteAsync(null);

        // Assert
        Assert.Equal(2, _dialog.ChooseCallCount);
        Assert.Equal("同期済み", sut.SyncStatusText);
    }

    /// <summary>
    /// 「合わせる」を選んだら、両方のリストを残すことを確かめます。
    /// </summary>
    [Fact]
    public async Task SyncAllCommand_初めての同期で合わせるを選んだ場合_両方のリストを残す()
    {
        // Arrange
        var remote = await PutRemoteRouletteAsync("じゃんけん");
        var sut = await CreateSutAsync();
        _dialog.ChooseResults.Enqueue(0);

        // Act
        await sut.SyncAllCommand.ExecuteAsync(null);

        // Assert
        Assert.Equal(LOCAL_COUNT + 1, sut.GroupList.Count);
        Assert.Contains(sut.GroupList, g => g.Uuid == remote.Id);
        Assert.Equal(LOCAL_COUNT + 1, (await ReadRemoteAsync()).Records.Count);
        Assert.Equal(0, _dialog.ConfirmCallCount);
    }

    /// <summary>
    /// 「同期先のデータを使う」を確かめて選んだら、
    /// この PC のリストと履歴を同期フォルダーの内容に置き換えることを確かめます。
    /// </summary>
    [Fact]
    public async Task SyncAllCommand_初めての同期で同期先のデータを使う場合_この端末を置き換える()
    {
        // Arrange
        var remote = await PutRemoteRouletteAsync("じゃんけん");
        var sut = await CreateSutAsync();
        sut.SpinCommand.Execute(null);
        await sut.RecordSpinResultAsync();
        _dialog.ChooseResults.Enqueue(1);

        // Act
        await sut.SyncAllCommand.ExecuteAsync(null);

        // Assert
        Assert.Equal(1, _dialog.ConfirmCallCount);
        Assert.Contains("この PC のリスト（9 件）", _dialog.LastConfirmMessage);
        var group = Assert.Single(sut.GroupList);
        Assert.Equal(remote.Id, group.Uuid);
        Assert.Same(group, sut.SelectedGroup);
        Assert.Single(_groups.StoredGroups);
        Assert.Empty(_history.StoredResults);
        Assert.False(Directory.Exists(
            Path.Combine(_folderPath, SyncFormat.HISTORY_DIRECTORY_NAME)));
    }

    /// <summary>
    /// 「同期先のデータを使う」の確認でやめたら、選び直せることを確かめます。
    /// </summary>
    [Fact]
    public async Task SyncAllCommand_初めての同期で置き換えの確認をやめた場合_選び直す()
    {
        // Arrange
        await PutRemoteRouletteAsync("じゃんけん");
        var dialog = new FakeDialogService(confirmResult: false);
        dialog.ChooseResults.Enqueue(1);
        dialog.ChooseResults.Enqueue(null);
        var sut = await CreateSutAsync(dialog: dialog);

        // Act
        await sut.SyncAllCommand.ExecuteAsync(null);

        // Assert
        Assert.Equal(1, dialog.ConfirmCallCount);
        Assert.Equal(2, dialog.ChooseCallCount);
        Assert.Equal(LOCAL_COUNT, sut.GroupList.Count);
        Assert.Equal("同期待機", sut.SyncStatusText);
    }

    /// <summary>
    /// 「この PC のデータを使う」を選んだら、同期フォルダーのリストを
    /// 削除の記録にし、この PC のリストを書くことを確かめます。
    /// </summary>
    [Fact]
    public async Task SyncAllCommand_初めての同期でこの端末のデータを使う場合_同期先を削除の記録にする()
    {
        // Arrange
        var remote = await PutRemoteRouletteAsync("じゃんけん");
        var sut = await CreateSutAsync();
        _dialog.ChooseResults.Enqueue(2);

        // Act
        await sut.SyncAllCommand.ExecuteAsync(null);

        // Assert
        Assert.Equal(LOCAL_COUNT, sut.GroupList.Count);
        var records = (await ReadRemoteAsync()).Records;
        Assert.True(records[remote.Id].IsDeleted);
        Assert.Equal(LOCAL_COUNT, records.Values.Count(r => !r.IsDeleted));
    }

    // ---------------------------------------------------------------
    // 同期フォルダーを使えないとき
    // ---------------------------------------------------------------

    /// <summary>
    /// 新しい版で作られた同期フォルダーなら、アプリの更新を求めて何も書かないことを確かめます。
    /// </summary>
    [Fact]
    public async Task SyncAllCommand_新しい版の同期フォルダーの場合_アプリの更新を求める()
    {
        // Arrange
        PutFormatFile("{\"app\":\"AppRoulette\",\"formatVersion\":99}");
        var sut = await CreateSutAsync();

        // Act
        await sut.SyncAllCommand.ExecuteAsync(null);

        // Assert
        Assert.Contains("アプリを更新してください", sut.SyncStatusText);
        Assert.Equal(0, _fileSystem.WriteCount);
    }

    /// <summary>
    /// ほかのアプリが作ったフォルダーなら、そう知らせて何も書かないことを確かめます。
    /// </summary>
    [Fact]
    public async Task SyncAllCommand_ほかのアプリのフォルダーの場合_そう知らせる()
    {
        // Arrange
        PutFormatFile("{\"app\":\"OtherApp\",\"formatVersion\":1}");
        var sut = await CreateSutAsync();

        // Act
        await sut.SyncAllCommand.ExecuteAsync(null);

        // Assert
        Assert.Contains("ほかのアプリ", sut.SyncStatusText);
        Assert.Equal(0, _fileSystem.WriteCount);
    }

    // ---------------------------------------------------------------
    // 履歴の同期
    // ---------------------------------------------------------------

    /// <summary>
    /// この端末の結果を自分の履歴ファイルに書き、
    /// ほかの端末の結果を履歴に出すことを確かめます。
    /// </summary>
    [Fact]
    public async Task SyncAllCommand_履歴がある場合_自分のファイルを書きほかの端末の結果を出す()
    {
        // Arrange
        var sut = await CreateSutAsync();
        sut.SpinCommand.Execute(null);
        await sut.RecordSpinResultAsync();
        var group = sut.SelectedGroup!;
        var folder = OtherDevice();
        await folder.PrepareAsync();
        await folder.WriteHistoryAsync(new SyncHistoryFile(
            OTHER_DEVICE_ID,
            SyncDeviceKind.Phone,
            [
                new SyncSpinResult(
                    Guid.NewGuid(),
                    group.Uuid,
                    group.Items[0].Uuid,
                    "iPhone のカレー",
                    LATER),
            ]));

        // Act
        await sut.SyncAllCommand.ExecuteAsync(null);

        // Assert
        var files = (await OtherDevice().ReadHistoryFilesAsync()).Files;
        var own = Assert.Single(files, f => f.DeviceId == DEVICE_ID);
        Assert.Equal(SyncDeviceKind.Windows, own.DeviceKind);
        Assert.Equal("カレー", Assert.Single(own.Results).Label);
        Assert.Equal(
            ["iPhone のカレー", "カレー"],
            sut.History.Entries.Select(e => e.Label));
    }

    /// <summary>
    /// ほかの端末で履歴を消していれば、その日時より前のこの端末の結果を消すことを確かめます。
    /// </summary>
    [Fact]
    public async Task SyncAllCommand_ほかの端末で履歴を消した場合_この端末の結果も消す()
    {
        // Arrange
        var sut = await CreateSutAsync();
        sut.SpinCommand.Execute(null);
        await sut.RecordSpinResultAsync();
        var folder = OtherDevice();
        await folder.PrepareAsync();
        await folder.WriteHistoryClearedAsync(LATER);

        // Act
        await sut.SyncAllCommand.ExecuteAsync(null);

        // Assert
        Assert.Empty(_history.StoredResults);
        Assert.Equal(LATER, _history.StoredClearedAt);
        Assert.Empty(sut.History.Entries);
    }

    /// <summary>
    /// 同期を始めたあとにこの端末で履歴を消したら、
    /// 消した日時を同期フォルダーに書くことを確かめます。
    /// </summary>
    [Fact]
    public async Task SyncAllCommand_同期を始めたあとに履歴を消した場合_消した日時を書く()
    {
        // Arrange
        var sut = await CreateSutAsync();
        await sut.SyncAllCommand.ExecuteAsync(null);
        sut.SpinCommand.Execute(null);
        await sut.RecordSpinResultAsync();
        await sut.ClearHistoryCommand.ExecuteAsync(null);

        // Act
        await sut.SyncAllCommand.ExecuteAsync(null);

        // Assert
        Assert.Equal(NOW, (await OtherDevice().ReadHistoryClearedAsync()).ClearedAt);
    }

    /// <summary>
    /// 書いた回数を数える、同期フォルダーの読み書き。
    /// </summary>
    private sealed class CountingFileSystem : ISyncFileSystem
    {
        private readonly PlainSyncFileSystem _inner = new();

        /// <summary>ファイルを書いた回数。</summary>
        public int WriteCount { get; private set; }

        /// <summary>
        /// ファイルを読む直前に呼ぶ処理。引数は、読むファイルのパス。
        /// </summary>
        public Action<string>? Reading { get; set; }

        /// <summary>
        /// ファイルを書く直前に呼ぶ処理。引数は、書くファイルのパス。
        /// </summary>
        public Action<string>? Writing { get; set; }

        /// <inheritdoc />
        public Task<IReadOnlyList<string>> GetFileNamesAsync(
            string directory) => _inner.GetFileNamesAsync(directory);

        /// <inheritdoc />
        public Task<byte[]?> ReadAsync(string path)
        {
            Reading?.Invoke(path);
            return _inner.ReadAsync(path);
        }

        /// <inheritdoc />
        public Task WriteAsync(byte[] data, string path)
        {
            WriteCount++;
            Writing?.Invoke(path);
            return _inner.WriteAsync(data, path);
        }

        /// <inheritdoc />
        public Task RemoveAsync(string path) => _inner.RemoveAsync(path);
    }
}
