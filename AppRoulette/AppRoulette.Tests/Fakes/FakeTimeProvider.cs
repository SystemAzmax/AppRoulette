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
}
