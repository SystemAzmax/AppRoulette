using AppRoulette.Sync;
using AppRoulette.Tests.Fakes;
using AppRoulette.ViewModels;

namespace AppRoulette.Tests.ViewModels;

/// <summary>
/// <see cref="HistoryViewModel"/> のテスト。
/// </summary>
public class HistoryViewModelTests
{
    /// <summary>テストの基準の日時（UTC）。</summary>
    private static readonly DateTimeOffset TIME =
        new(2026, 12, 16, 9, 30, 0, 0, TimeSpan.Zero);

    /// <summary>テストで使う端末の ID。</summary>
    private static readonly Guid DEVICE_ID =
        Guid.Parse("11111111-2222-4333-8444-555555555555");

    /// <summary>テストで使うリスト A の ID。</summary>
    private static readonly Guid LIST_A =
        Guid.Parse("aaaaaaaa-0000-4000-8000-000000000001");

    /// <summary>テストで使うリスト B の ID。</summary>
    private static readonly Guid LIST_B =
        Guid.Parse("bbbbbbbb-0000-4000-8000-000000000002");

    /// <summary>端末の中にあるリスト（A と B）。</summary>
    private static readonly HashSet<Guid> LIVE = new() { LIST_A, LIST_B };

    /// <summary>
    /// 日本の時間帯（UTC+9）。PC の設定に左右されないよう自分で作る。
    /// </summary>
    private static readonly TimeZoneInfo JAPAN =
        TimeZoneInfo.CreateCustomTimeZone(
            "Test Japan",
            TimeSpan.FromHours(9),
            "Test Japan",
            "Test Japan");

    private readonly FakeHistoryRepository _repository = new();
    private readonly FakeTimeProvider _time = new(TIME);

    /// <summary>
    /// SUT を作ります。
    /// </summary>
    /// <returns>SUT。</returns>
    private HistoryViewModel CreateSut() => new(_repository, _time);

    /// <summary>
    /// 回した結果を 1 件作ります。
    /// </summary>
    /// <param name="rouletteId">回したリストの ID。</param>
    /// <param name="minutes">基準の日時から進める分。</param>
    /// <param name="label">当たった項目名。</param>
    /// <returns>回した結果。</returns>
    private static SyncSpinResult Result(
        Guid rouletteId,
        int minutes,
        string label = "カレー") =>
        new(
            Guid.NewGuid(),
            rouletteId,
            Guid.NewGuid(),
            label,
            TIME.AddMinutes(minutes));

    /// <summary>
    /// 選択中のリストの結果だけを、新しい順に並べることを確かめます。
    /// </summary>
    [Fact]
    public async Task Refresh_選択中のリストの結果だけを新しい順に並べる()
    {
        // Arrange
        var sut = CreateSut();
        var older = Result(LIST_A, 0, "古い");
        var other = Result(LIST_B, 1, "別のリスト");
        var newer = Result(LIST_A, 2, "新しい");
        foreach (var result in new[] { older, other, newer })
        {
            await sut.AddAsync(result, LIVE);
        }

        // Act
        sut.Refresh(LIST_A, LIVE, DEVICE_ID);

        // Assert
        Assert.Equal(
            new[] { "新しい", "古い" },
            sut.Entries.Select(entry => entry.Label));
        Assert.True(sut.HasEntries);
        Assert.True(sut.HasAnyResults);
    }

    /// <summary>
    /// 選択中のリストに結果が無くても、ほかのリストにあれば、
    /// 「履歴を消去」を使えるようにすることを確かめます。
    /// </summary>
    [Fact]
    public async Task Refresh_ほかのリストにだけ結果がある場合_消去は使える()
    {
        // Arrange
        var sut = CreateSut();
        await sut.AddAsync(Result(LIST_B, 0), LIVE);

        // Act
        sut.Refresh(LIST_A, LIVE, DEVICE_ID);

        // Assert
        Assert.True(sut.HasNoEntries);
        Assert.True(sut.HasAnyResults);
    }

    /// <summary>
    /// 画面に出す履歴は、すべてのリストを合わせて新しい順に 100 件までとし、
    /// そこから選択中のリストの結果を選ぶことを確かめます（2.3）。
    /// </summary>
    [Fact]
    public async Task Refresh_すべてのリストを合わせて100件を超える場合_古い結果は出さない()
    {
        // Arrange
        var sut = CreateSut();
        await sut.AddAsync(Result(LIST_A, 0), LIVE);
        for (var i = 1; i <= SyncMerge.MAX_MERGED_HISTORY_COUNT; i++)
        {
            await sut.AddAsync(Result(LIST_B, i), LIVE);
        }

        // Act
        sut.Refresh(LIST_A, LIVE, DEVICE_ID);

        // Assert
        Assert.Empty(sut.Entries);
    }

    /// <summary>
    /// 回した日時を、この PC の時刻にして、表示言語の書き方で表すことを確かめます。
    /// </summary>
    /// <param name="cultureName">表示言語。</param>
    /// <param name="expected">期待する表示。</param>
    [Theory]
    [InlineData("ja-JP", "12/16 18:30")]
    [InlineData("en-US", "Dec 16, 6:30 PM")]
    public async Task Refresh_回した日時をこのPCの時刻で表示言語の書き方にする(
        string cultureName,
        string expected)
    {
        // Arrange
        using var culture = TestCulture.Use(cultureName);
        _time.TimeZone = JAPAN;
        var sut = CreateSut();
        await sut.AddAsync(Result(LIST_A, 0), LIVE);

        // Act
        sut.Refresh(LIST_A, LIVE, DEVICE_ID);

        // Assert
        Assert.Equal(expected, Assert.Single(sut.Entries).SpunAtText);
    }

    /// <summary>
    /// 回した端末を、この PC の結果は「この PC」、ほかの端末の結果は
    /// 端末の種類で表すことを確かめます。
    /// </summary>
    /// <param name="cultureName">表示言語。</param>
    /// <param name="expected">期待する表示（新しい順）。</param>
    [Theory]
    [InlineData("ja-JP", "Mac|Web|Apple TV|Apple Watch|Windows|iPad|iPhone|この PC")]
    [InlineData("en-US", "Mac|Web|Apple TV|Apple Watch|Windows|iPad|iPhone|This PC")]
    public async Task Refresh_回した端末を表す(
        string cultureName,
        string expected)
    {
        // Arrange
        using var culture = TestCulture.Use(cultureName);
        var sut = CreateSut();
        await sut.AddAsync(Result(LIST_A, 0), LIVE);
        sut.SetOtherDeviceFiles(new[]
        {
            new SyncHistoryFile(
                Guid.NewGuid(), SyncDeviceKind.Phone, new[] { Result(LIST_A, 1) }),
            new SyncHistoryFile(
                Guid.NewGuid(), SyncDeviceKind.Pad, new[] { Result(LIST_A, 2) }),
            new SyncHistoryFile(
                Guid.NewGuid(), SyncDeviceKind.Windows, new[] { Result(LIST_A, 3) }),
            new SyncHistoryFile(
                Guid.NewGuid(), SyncDeviceKind.Watch, new[] { Result(LIST_A, 4) }),
            new SyncHistoryFile(
                Guid.NewGuid(), SyncDeviceKind.Tv, new[] { Result(LIST_A, 5) }),
            new SyncHistoryFile(
                Guid.NewGuid(), SyncDeviceKind.Web, new[] { Result(LIST_A, 6) }),
            new SyncHistoryFile(
                Guid.NewGuid(), SyncDeviceKind.Mac, new[] { Result(LIST_A, 7) }),
        });

        // Act
        sut.Refresh(LIST_A, LIVE, DEVICE_ID);

        // Assert
        Assert.Equal(
            expected.Split('|'),
            sut.Entries.Select(entry => entry.DeviceText));
    }

    /// <summary>
    /// この端末の結果は 100 件までにし、古いものから消すことを確かめます。
    /// </summary>
    [Fact]
    public async Task AddAsync_100件を超える場合_古いものから消す()
    {
        // Arrange
        var sut = CreateSut();
        var oldest = Result(LIST_A, 0);
        await sut.AddAsync(oldest, LIVE);
        for (var i = 1; i < SyncFormat.MAX_HISTORY_RESULTS_PER_DEVICE; i++)
        {
            await sut.AddAsync(Result(LIST_A, i), LIVE);
        }

        // Act
        var newest = Result(LIST_A, SyncFormat.MAX_HISTORY_RESULTS_PER_DEVICE);
        await sut.AddAsync(newest, LIVE);

        // Assert
        Assert.Equal(
            SyncFormat.MAX_HISTORY_RESULTS_PER_DEVICE,
            sut.OwnResults.Count);
        Assert.DoesNotContain(oldest, sut.OwnResults);
        Assert.Equal(newest, sut.OwnResults[^1]);
        Assert.Equal(sut.OwnResults, _repository.StoredResults.OrderBy(
            result => result.SpunAt));
    }

    /// <summary>
    /// 削除したリストの結果は、次に追加したときに保存からも消すことを確かめます
    /// （3.2 の 3）。
    /// </summary>
    [Fact]
    public async Task AddAsync_削除したリストの結果がある場合_保存からも消す()
    {
        // Arrange
        var sut = CreateSut();
        var removed = Result(LIST_B, 0);
        await sut.AddAsync(removed, LIVE);

        // Act
        await sut.AddAsync(Result(LIST_A, 1), new HashSet<Guid> { LIST_A });

        // Assert
        Assert.DoesNotContain(removed, sut.OwnResults);
        Assert.DoesNotContain(removed, _repository.StoredResults);
    }

    /// <summary>
    /// 削除したリストの結果だけを、この端末の履歴から消すことを確かめます。
    /// </summary>
    [Fact]
    public async Task RemoveRouletteAsync_そのリストの結果だけを消す()
    {
        // Arrange
        var sut = CreateSut();
        var kept = Result(LIST_A, 0);
        await sut.AddAsync(kept, LIVE);
        await sut.AddAsync(Result(LIST_B, 1), LIVE);

        // Act
        await sut.RemoveRouletteAsync(LIST_B);

        // Assert
        Assert.Equal(new[] { kept }, sut.OwnResults);
        Assert.Equal(new[] { kept }, _repository.StoredResults);
    }

    /// <summary>
    /// 消去すると、この端末の結果をすべて消し、消した日時を覚えることを確かめます。
    /// </summary>
    [Fact]
    public async Task ClearAsync_結果を消して消した日時を覚える()
    {
        // Arrange
        var sut = CreateSut();
        await sut.AddAsync(Result(LIST_A, 0), LIVE);
        var clearedAt = TIME.AddHours(1);

        // Act
        await sut.ClearAsync(clearedAt);
        sut.Refresh(LIST_A, LIVE, DEVICE_ID);

        // Assert
        Assert.Empty(sut.OwnResults);
        Assert.Equal(clearedAt, sut.ClearedAt);
        Assert.Equal(clearedAt, _repository.StoredClearedAt);
        Assert.False(sut.HasAnyResults);
    }

    /// <summary>
    /// 保存している結果と、履歴を消した日時を読むことを確かめます。
    /// 消した日時より前の結果は出しません。
    /// </summary>
    [Fact]
    public async Task LoadAsync_保存している結果と消した日時を読む()
    {
        // Arrange
        var beforeClear = Result(LIST_A, 0, "消す前");
        var afterClear = Result(LIST_A, 10, "消した後");
        _repository.StoredResults.AddRange(new[] { beforeClear, afterClear });
        _repository.StoredClearedAt = TIME.AddMinutes(5);
        var sut = CreateSut();

        // Act
        await sut.LoadAsync();
        sut.Refresh(LIST_A, LIVE, DEVICE_ID);

        // Assert
        Assert.Equal(
            new[] { "消した後" },
            sut.Entries.Select(entry => entry.Label));
    }
}
