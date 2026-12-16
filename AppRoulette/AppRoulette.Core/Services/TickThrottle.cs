namespace AppRoulette.Services;

/// <summary>
/// 短い間隔で続けて鳴らさないよう、「カチッ」を間引きます。
/// 回し始めは境目を続けて通るため、決まった間隔より短いときは鳴らしません。
/// </summary>
public sealed class TickThrottle
{
    /// <summary>
    /// 「カチッ」を鳴らす最短の間隔。Apple 版の
    /// <c>PhoneFeedbackPlayer.minimumTickInterval</c>（0.035 秒）と同じ。
    /// </summary>
    public static readonly TimeSpan MINIMUM_TICK_INTERVAL =
        TimeSpan.FromMilliseconds(35);

    private readonly TimeSpan _minimumInterval;

    /// <summary>最後に鳴らした時刻。まだ鳴らしていないときは <c>null</c>。</summary>
    private TimeSpan? _lastTime;

    /// <summary>
    /// 最短の間隔を指定して <see cref="TickThrottle"/> を初期化します。
    /// </summary>
    /// <param name="minimumInterval">鳴らす最短の間隔。</param>
    public TickThrottle(TimeSpan minimumInterval)
    {
        _minimumInterval = minimumInterval;
    }

    /// <summary>
    /// 今鳴らしてよいかを返し、よいときは鳴らした時刻として覚えます。
    /// </summary>
    /// <param name="now">今の時刻（起動からの経過時間など、増え続ける値）。</param>
    /// <returns>鳴らしてよいときは <c>true</c>。</returns>
    public bool TryPass(TimeSpan now)
    {
        if (_lastTime is { } last && now - last < _minimumInterval)
        {
            return false;
        }

        _lastTime = now;
        return true;
    }
}
