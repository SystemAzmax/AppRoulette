using AppRoulette.Models;
using AppRoulette.Services;

namespace AppRoulette.Tests.Services;

/// <summary>
/// <see cref="WheelBoundaries"/> のテスト。
/// </summary>
public class WheelBoundariesTests
{
    /// <summary>1 周の角度（ラジアン）。</summary>
    private const float FULL_TURN = MathF.PI * 2f;

    /// <summary>
    /// 指定した Weight のアイテムを作ります。
    /// </summary>
    /// <param name="weights">アイテムごとの Weight。</param>
    /// <returns>アイテム。</returns>
    private static List<RouletteItem> Items(params int[] weights) =>
        weights
            .Select((weight, i) => new RouletteItem($"アイテム{i}")
            {
                Weight = weight,
            })
            .ToList();

    /// <summary>
    /// インジケーターが Weight の単位で <paramref name="position"/> を指すときの
    /// 回転角度を返します。
    /// </summary>
    /// <param name="position">指す位置（Weight の単位）。</param>
    /// <param name="totalWeight">Weight の合計。</param>
    /// <returns>回転角度（ラジアン）。</returns>
    private static float AngleAt(float position, float totalWeight) =>
        MathF.PI / 2f - position * FULL_TURN / totalWeight;

    /// <summary>
    /// アイテムが無いときは 0 を返すことを確かめます。
    /// </summary>
    [Fact]
    public void CountCrossings_アイテムが無いときは0()
    {
        Assert.Equal(
            0,
            WheelBoundaries.CountCrossings(Items(), 0f, FULL_TURN));
    }

    /// <summary>
    /// 1 つの扇形の中だけで動いたときは 0 を返すことを確かめます。
    /// </summary>
    [Fact]
    public void CountCrossings_扇形の中だけで動いたときは0()
    {
        // Arrange：Weight 3 と 1。境目は 0 と 3 の位置
        var items = Items(3, 1);

        // Act：2.5 から 1.5 へ（Weight 3 の扇形の中）
        var count = WheelBoundaries.CountCrossings(
            items, AngleAt(2.5f, 4f), AngleAt(1.5f, 4f));

        // Assert
        Assert.Equal(0, count);
    }

    /// <summary>
    /// 境目を 1 つ通ったときは 1 を返すことを確かめます。
    /// Weight の違う扇形の境目の位置でも数えます。
    /// </summary>
    /// <param name="from">動く前に指す位置。</param>
    /// <param name="to">動いた後に指す位置。</param>
    [Theory]
    [InlineData(0.5f, -0.5f)]
    [InlineData(3.5f, 2.5f)]
    [InlineData(2.5f, 3.5f)]
    public void CountCrossings_境目を1つ通ったときは1(float from, float to)
    {
        // Arrange：Weight 3 と 1。境目は 0 と 3 の位置
        var items = Items(3, 1);

        // Act
        var count = WheelBoundaries.CountCrossings(
            items, AngleAt(from, 4f), AngleAt(to, 4f));

        // Assert
        Assert.Equal(1, count);
    }

    /// <summary>
    /// 何周も回ったときは、周の数とアイテムの数をかけた数を返すことを確かめます。
    /// 逆に回ったときも同じ数を返します。
    /// </summary>
    [Fact]
    public void CountCrossings_何周も回ったときは周とアイテムの数をかけた数()
    {
        // Arrange
        var items = Items(1, 2, 1);
        var from = AngleAt(0.5f, 4f);
        var to = from + FULL_TURN * 4f;

        // Act & Assert
        Assert.Equal(12, WheelBoundaries.CountCrossings(items, from, to));
        Assert.Equal(12, WheelBoundaries.CountCrossings(items, to, from));
    }

    /// <summary>
    /// 角度が変わらないときは 0 を返すことを確かめます。
    /// </summary>
    [Fact]
    public void CountCrossings_角度が変わらないときは0()
    {
        var angle = AngleAt(0f, 2f);
        Assert.Equal(
            0,
            WheelBoundaries.CountCrossings(Items(1, 1), angle, angle));
    }
}
