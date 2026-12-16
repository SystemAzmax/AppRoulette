using AppRoulette.Services;

namespace AppRoulette.Tests.Services;

/// <summary>
/// <see cref="TickThrottle"/> のテスト。
/// </summary>
public class TickThrottleTests
{
    /// <summary>テストで使う最短の間隔。</summary>
    private static readonly TimeSpan INTERVAL = TimeSpan.FromMilliseconds(35);

    /// <summary>
    /// 初めて鳴らすときは、いつでも鳴らせることを確かめます。
    /// </summary>
    [Fact]
    public void TryPass_初めては鳴らせる()
    {
        var sut = new TickThrottle(INTERVAL);
        Assert.True(sut.TryPass(TimeSpan.Zero));
    }

    /// <summary>
    /// 最短の間隔より短いときは鳴らさず、間隔が空いたら鳴らせることを確かめます。
    /// </summary>
    [Fact]
    public void TryPass_最短の間隔より短いときは鳴らさない()
    {
        // Arrange
        var sut = new TickThrottle(INTERVAL);
        var start = TimeSpan.FromSeconds(1);
        sut.TryPass(start);

        // Act & Assert
        Assert.False(sut.TryPass(start + INTERVAL - TimeSpan.FromTicks(1)));
        Assert.True(sut.TryPass(start + INTERVAL));
    }

    /// <summary>
    /// 鳴らさなかったときは、その時刻を覚えないことを確かめます
    /// （間引いた分だけ次が遅れないように）。
    /// </summary>
    [Fact]
    public void TryPass_鳴らさなかった時刻は覚えない()
    {
        // Arrange
        var sut = new TickThrottle(INTERVAL);
        sut.TryPass(TimeSpan.Zero);
        sut.TryPass(INTERVAL / 2);

        // Act & Assert
        Assert.True(sut.TryPass(INTERVAL));
    }

    /// <summary>
    /// Apple 版と同じく、最短の間隔が 35 ミリ秒であることを確かめます。
    /// </summary>
    [Fact]
    public void MINIMUM_TICK_INTERVAL_Apple版と同じ35ミリ秒()
    {
        Assert.Equal(
            TimeSpan.FromMilliseconds(35),
            TickThrottle.MINIMUM_TICK_INTERVAL);
    }
}
