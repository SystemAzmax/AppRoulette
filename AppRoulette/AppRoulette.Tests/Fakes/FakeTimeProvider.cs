using System.Threading;

namespace AppRoulette.Tests.Fakes;

/// <summary>
/// テスト用の、今の日時を決めておける <see cref="TimeProvider"/> です。
/// </summary>
internal sealed class FakeTimeProvider : TimeProvider
{
    /// <summary>
    /// 指定した日時で始めます。
    /// </summary>
    /// <param name="utcNow">今の日時（UTC）。</param>
    public FakeTimeProvider(DateTimeOffset utcNow)
    {
        UtcNow = utcNow;
    }

    /// <summary>
    /// 作ったタイマーの数を取得します。
    /// この時計で待つ処理が始まったかどうかを、テストで確かめるためです。
    /// </summary>
    public int CreatedTimerCount { get; private set; }

    /// <summary>今の日時（UTC）を取得または設定します。</summary>
    public DateTimeOffset UtcNow { get; set; }

    /// <summary>
    /// 今の日時を進めます。
    /// </summary>
    /// <param name="duration">進める時間。</param>
    public void Advance(TimeSpan duration) => UtcNow += duration;

    /// <summary>
    /// この PC の時間帯を取得または設定します。既定は UTC（テストを PC の設定に
    /// 左右されないようにするため）。
    /// </summary>
    public TimeZoneInfo TimeZone { get; set; } = TimeZoneInfo.Utc;

    /// <inheritdoc />
    public override DateTimeOffset GetUtcNow() => UtcNow;

    /// <inheritdoc />
    public override TimeZoneInfo LocalTimeZone => TimeZone;

    /// <summary>
    /// 時間がたっても動かないタイマーを作ります。
    /// この時計で待つ処理（変更のあとの同期など）は、テストの中では終わりません。
    /// テストが終わったあとに、待っていた処理が動かないようにするためです。
    /// </summary>
    /// <inheritdoc />
    public override ITimer CreateTimer(
        TimerCallback callback,
        object? state,
        TimeSpan dueTime,
        TimeSpan period)
    {
        CreatedTimerCount++;
        return new StoppedTimer();
    }

    /// <summary>
    /// 動かないタイマー。
    /// </summary>
    private sealed class StoppedTimer : ITimer
    {
        /// <inheritdoc />
        public bool Change(TimeSpan dueTime, TimeSpan period) => true;

        /// <inheritdoc />
        public void Dispose()
        {
        }

        /// <inheritdoc />
        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }
}
