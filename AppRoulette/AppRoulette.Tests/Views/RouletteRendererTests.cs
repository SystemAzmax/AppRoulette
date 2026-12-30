using AppRoulette.Views;

namespace AppRoulette.Tests.Views;

/// <summary>
/// <see cref="RouletteRenderer"/> のユニットテストクラスです。
/// </summary>
public class RouletteRendererTests
{
    [Fact]
    public void SplitTextIntoLines_1行に収まる場合_省略せずにそのまま返す()
    {
        var lines = RouletteRenderer.SplitTextIntoLines("読書", 10, 2);

        Assert.Equal(new[] { "読書" }, lines);
    }

    [Fact]
    public void SplitTextIntoLines_2行に分ければ収まる場合_省略せずに分ける()
    {
        var lines = RouletteRenderer.SplitTextIntoLines("映画を見る", 3, 2);

        Assert.Equal(new[] { "映画を", "見る" }, lines);
    }

    [Fact]
    public void SplitTextIntoLines_最大行数に収まらない場合_最後の行の末尾を省略記号にする()
    {
        var lines = RouletteRenderer.SplitTextIntoLines("カフェでのんびり", 3, 2);

        Assert.Equal(new[] { "カフェ", "で…" }, lines);
    }

    [Fact]
    public void SplitTextIntoLines_空文字の場合_空の1行を返す()
    {
        var lines = RouletteRenderer.SplitTextIntoLines(string.Empty, 3, 2);

        Assert.Equal(new[] { string.Empty }, lines);
    }

    /// <summary>
    /// 絵文字を 1 文字と数え、途中で切らないことを確かめます。
    /// </summary>
    [Fact]
    public void SplitTextIntoLines_絵文字の場合_途中で切らない()
    {
        Assert.Equal(
            ["🍎🍊🍇", "🍓"],
            RouletteRenderer.SplitTextIntoLines("🍎🍊🍇🍓", 3, 2));
        Assert.Equal(
            ["🍎🍊🍇", "🍓…"],
            RouletteRenderer.SplitTextIntoLines("🍎🍊🍇🍓🍑🍒🍋", 3, 2));
    }

    // ---------------------------------------------------------------
    // 扇形に収める
    // ---------------------------------------------------------------

    /// <summary>既定の大きさのウィンドウでの、おおよその円の半径（px）。</summary>
    private const float RADIUS = 248f;

    /// <summary>円の半径に対する、文字の外側の端の位置の割合。</summary>
    private const float TEXT_RADIUS_RATIO = 0.77f;

    /// <summary>円の半径に対する、中心の装飾円の半径の割合。</summary>
    private const float CENTER_CIRCLE_RATIO = 0.08f;

    /// <summary>
    /// 円を同じ大きさに分けた扇形に、全角の名前を収めます。
    /// 全角の 1 文字の幅は、文字の大きさと同じとします。
    /// </summary>
    /// <param name="text">全角の名前。</param>
    /// <param name="itemCount">扇形の数。</param>
    /// <param name="fontSize">文字の大きさ。</param>
    /// <returns>分けた行。</returns>
    private static string[] Fit(string text, int itemCount, float fontSize) =>
        RouletteRenderer.FitTextIntoSector(
            text,
            MathF.PI * 2f / itemCount,
            RADIUS,
            fontSize,
            (line, size) => line.Length * size).Lines;

    /// <summary>
    /// アイテムが少なく、名前が長いときに、文字が中心の円に
    /// 届かない長さで折り返し、名前を最後まで出すことを確かめます。
    /// </summary>
    /// <param name="itemCount">アイテム数。</param>
    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(5)]
    public void FitTextIntoSector_アイテムが少なく名前が長い場合_中心に届かない長さで折り返す(
        int itemCount)
    {
        // Arrange
        const float FONT_SIZE = 16f;
        var text = new string('あ', 18);

        // Act
        var lines = Fit(text, itemCount, FONT_SIZE);

        // Assert
        var maxWidth = RADIUS * (TEXT_RADIUS_RATIO - CENTER_CIRCLE_RATIO);
        Assert.Equal(text, string.Concat(lines));
        Assert.All(
            lines,
            line => Assert.True(line.Length * FONT_SIZE < maxWidth));
    }

    /// <summary>
    /// 2 行に分けても収まらない名前は、隣の扇形に重ならない長さで
    /// 省略することを確かめます。
    /// </summary>
    [Fact]
    public void FitTextIntoSector_2行でも収まらない場合_扇形の幅に収まる長さで省略する()
    {
        // Arrange
        const int ITEM_COUNT = 10;
        const float FONT_SIZE = 13f;

        // Act
        var lines = Fit(new string('あ', 40), ITEM_COUNT, FONT_SIZE);

        // Assert
        Assert.Equal(2, lines.Length);
        Assert.EndsWith("…", lines[1]);

        // 1 行目の内側の端でも、扇形の幅が 2 行分の高さより広い
        var innerRadius = RADIUS * TEXT_RADIUS_RATIO
            - lines[0].Length * FONT_SIZE;
        var sectorWidth =
            2f * innerRadius * MathF.Tan(MathF.PI / ITEM_COUNT);
        Assert.True(sectorWidth > FONT_SIZE * 2f);
    }

    /// <summary>
    /// アイテムが多く、もとから 1 行の文字数が少ないときは、
    /// 出す文字数を減らさないことを確かめます。
    /// </summary>
    /// <param name="itemCount">アイテム数。</param>
    /// <param name="fontSize">文字の大きさ。</param>
    /// <param name="charsPerLine">
    /// 弧の長さから決めた 1 行の文字数。2 行目は、末尾の 2 文字を省略記号にする。
    /// </param>
    [Theory]
    [InlineData(11, 10f, 15)]
    [InlineData(20, 10f, 8)]
    [InlineData(21, 8f, 8)]
    [InlineData(30, 8f, 5)]
    public void FitTextIntoSector_アイテムが多い場合_文字数を減らさない(
        int itemCount,
        float fontSize,
        int charsPerLine)
    {
        var lines = Fit(new string('あ', 40), itemCount, fontSize);

        Assert.InRange(
            string.Concat(lines).Length, charsPerLine * 2 - 1, 40);
    }

    /// <summary>
    /// 一番狭いウィンドウでも、短い名前は 1 行で最後まで出すことを確かめます
    /// （2 行に分けると、中心に近い所の幅が足りず、省略することになります）。
    /// 1 行でも収まらないときは、文字を 1 段小さくします。
    /// </summary>
    /// <param name="text">名前。</param>
    /// <param name="itemCount">アイテム数。</param>
    /// <param name="fontSize">文字の大きさ。</param>
    /// <param name="expectedFontSize">書くときの文字の大きさ。</param>
    [Theory]
    [InlineData("うどん", 22, 8f, 8f)]
    [InlineData("ラーメン", 24, 8f, 8f)]
    [InlineData("カレー", 10, 13f, 13f)]
    [InlineData("オムライス", 10, 13f, 10f)]
    public void FitTextIntoSector_盤面が小さく名前が短い場合_1行で最後まで出す(
        string text,
        int itemCount,
        float fontSize,
        float expectedFontSize)
    {
        // Arrange
        const float SMALL_RADIUS = 92f;

        // Act
        var fitted = RouletteRenderer.FitTextIntoSector(
            text,
            MathF.PI * 2f / itemCount,
            SMALL_RADIUS,
            fontSize,
            (line, size) => line.Length * size);

        // Assert
        Assert.Equal(text, Assert.Single(fitted.Lines));
        Assert.Equal(expectedFontSize, fitted.FontSize);
    }

    /// <summary>
    /// 重みが小さく扇形が狭いとき、2 文字の名前を 1 文字ずつ 2 行に分けて
    /// はみ出させずに、1 行で書くことを確かめます。
    /// </summary>
    /// <param name="totalWeight">重みの合計。名前の重みは 1。</param>
    /// <param name="radius">円の半径。</param>
    /// <param name="fontSize">文字の大きさ。</param>
    /// <param name="expectedFontSize">書くときの文字の大きさ。</param>
    [Theory]
    [InlineData(26, 92f, 13f, 10f)]
    [InlineData(88, RADIUS, 10f, 10f)]
    [InlineData(33, 92f, 8f, 8f)]
    public void FitTextIntoSector_扇形が狭く名前が2文字の場合_1行で書く(
        int totalWeight,
        float radius,
        float fontSize,
        float expectedFontSize)
    {
        var fitted = RouletteRenderer.FitTextIntoSector(
            "寿司",
            MathF.PI * 2f / totalWeight,
            radius,
            fontSize,
            (line, size) => line.Length * size);

        Assert.Equal("寿司", Assert.Single(fitted.Lines));
        Assert.Equal(expectedFontSize, fitted.FontSize);
    }

    /// <summary>
    /// 文字を小さくしても全部は書けない名前は、大きさを変えずに、
    /// 2 行に分けるより多く書ける 1 行にすることを確かめます。
    /// </summary>
    [Fact]
    public void FitTextIntoSector_盤面が小さく名前が長い場合_多く書ける1行にする()
    {
        // Arrange
        const float SMALL_RADIUS = 92f;
        const float FONT_SIZE = 8f;

        // Act
        var fitted = RouletteRenderer.FitTextIntoSector(
            "スパゲッティナポリタン",
            MathF.PI * 2f / 22,
            SMALL_RADIUS,
            FONT_SIZE,
            (line, size) => line.Length * size);

        // Assert
        Assert.Equal("スパゲ…", Assert.Single(fitted.Lines));
        Assert.Equal(FONT_SIZE, fitted.FontSize);
    }

    /// <summary>
    /// とても長い名前でも、幅を測る回数が増えすぎないことを確かめます。
    /// </summary>
    [Fact]
    public void FitTextIntoSector_名前がとても長い場合_測る回数を抑える()
    {
        // Arrange
        const int MAX_MEASURE_COUNT = 60;
        var measureCount = 0;

        // Act
        var fitted = RouletteRenderer.FitTextIntoSector(
            new string('あ', 10_000),
            MathF.PI * 2f / 30,
            RADIUS,
            8f,
            (line, size) =>
            {
                measureCount++;
                return line.Length * size;
            });

        // Assert
        Assert.EndsWith("…", fitted.Lines[^1]);
        Assert.InRange(measureCount, 1, MAX_MEASURE_COUNT);
    }
}
