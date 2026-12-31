using AppRoulette.Services;
using AppRoulette.Sync;

namespace AppRoulette.Tests.Fakes;

/// <summary>
/// テスト用の、メモリーに履歴を置く <see cref="IHistoryRepository"/> です。
/// </summary>
internal sealed class FakeHistoryRepository : IHistoryRepository
{
    /// <summary>保存している結果を取得します。</summary>
    public List<SyncSpinResult> StoredResults { get; } = new();

    /// <summary>保存している、履歴を消した日時を取得または設定します。</summary>
    public DateTimeOffset? StoredClearedAt { get; set; }

    /// <summary>
    /// 保存の処理で例外を投げるかどうかを取得または設定します。
    /// </summary>
    public bool ShouldFailOnSave { get; set; }

    /// <summary>
    /// 読み込みで例外を投げるかどうかを取得または設定します。
    /// </summary>
    public bool ShouldFailOnLoad { get; set; }

    /// <inheritdoc />
    public Task<IReadOnlyList<SyncSpinResult>> GetResultsAsync()
    {
        ThrowIf(ShouldFailOnLoad);
        return Task.FromResult<IReadOnlyList<SyncSpinResult>>(
            StoredResults.ToList());
    }

    /// <inheritdoc />
    public Task AddResultAsync(SyncSpinResult result)
    {
        ThrowIf(ShouldFailOnSave);
        StoredResults.Add(result);
        return Task.CompletedTask;
    }

    /// <inheritdoc />
    public Task DeleteResultsAsync(IReadOnlyCollection<Guid> ids)
    {
        ThrowIf(ShouldFailOnSave);
        StoredResults.RemoveAll(result => ids.Contains(result.Id));
        return Task.CompletedTask;
    }

    /// <inheritdoc />
    public Task<DateTimeOffset?> GetClearedAtAsync()
    {
        ThrowIf(ShouldFailOnLoad);
        return Task.FromResult(StoredClearedAt);
    }

    /// <inheritdoc />
    public Task ClearAsync(DateTimeOffset clearedAt)
    {
        ThrowIf(ShouldFailOnSave);
        StoredResults.Clear();
        StoredClearedAt = SyncMerge.LatestClearedAt(StoredClearedAt, clearedAt);
        return Task.CompletedTask;
    }

    /// <inheritdoc />
    public Task SaveClearedAtAsync(DateTimeOffset clearedAt)
    {
        ThrowIf(ShouldFailOnSave);
        StoredClearedAt = SyncMerge.LatestClearedAt(StoredClearedAt, clearedAt);
        return Task.CompletedTask;
    }

    /// <inheritdoc />
    public Task ForgetClearedAtAsync()
    {
        ThrowIf(ShouldFailOnSave);
        StoredClearedAt = null;
        return Task.CompletedTask;
    }

    /// <summary>
    /// 指定したときに、保存や読み込みの失敗の代わりの例外を投げます。
    /// </summary>
    /// <param name="shouldFail">例外を投げるかどうか。</param>
    private static void ThrowIf(bool shouldFail)
    {
        if (shouldFail)
        {
            throw new IOException("テスト用の失敗");
        }
    }
}
