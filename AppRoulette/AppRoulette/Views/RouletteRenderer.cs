using System.Collections.Generic;
using System.Globalization;
using System.Numerics;
using AppRoulette.Models;
using Microsoft.Graphics.Canvas;
using Microsoft.Graphics.Canvas.Geometry;
using Microsoft.Graphics.Canvas.Text;

namespace AppRoulette.Views;

/// <summary>
/// Win2D を使用してルーレット円を描画するユーティリティクラスです。
/// </summary>
internal static class RouletteRenderer
{
    /// <summary>円の半径比率（CanvasControl サイズに対する割合）。</summary>
    internal const float RADIUS_RATIO = 0.92f;

    /// <summary>テキスト配置半径比率（外縁部の中央）。</summary>
    private const float TEXT_RADIUS_RATIO = 0.77f;

    /// <summary>中心装飾円の半径比率。</summary>
    private const float CENTER_CIRCLE_RATIO = 0.08f;

    /// <summary>インジケーター（三角形）の高さ（px）。</summary>
    private const float INDICATOR_HEIGHT = 48f;

    /// <summary>インジケーター（三角形）の幅（px）。</summary>
    private const float INDICATOR_WIDTH = 40f;

    /// <summary>インジケーターの色。</summary>
    private static readonly Windows.UI.Color INDICATOR_COLOR =
        Windows.UI.Color.FromArgb(255, 220, 30, 30);

    /// <summary>扇形の境界線の太さ。</summary>
    private const float BORDER_STROKE_WIDTH = 1.5f;

    /// <summary>ルーレット外周線の太さ。</summary>
    private const float OUTER_STROKE_WIDTH = 2f;

    /// <summary>弧を近似する分割数（多いほど滑らか）。</summary>
    private const int ARC_SEGMENTS = 60;

    /// <summary>テキストの最大文字数計算に使う1文字あたりの推定幅（px）。</summary>
    private const float TEXT_CHAR_WIDTH_ESTIMATE = 7f;

    /// <summary>省略記号に置き換える、行の末尾の文字数。</summary>
    private const int ELLIPSIS_REPLACED_CHARS = 2;

    /// <summary>名前を表示する最大の行数。</summary>
    private const int MAX_TEXT_LINES = 2;

    /// <summary>文字の大きさに対する行の高さの割合（行間を少し空ける）。</summary>
    private const float LINE_HEIGHT_RATIO = 1.2f;

    /// <summary>文字の内側の端と中心の装飾円の間を空ける幅（px）。</summary>
    private const float TEXT_CENTER_GAP = 4f;

    /// <summary>0 件のときの案内を書く範囲の、円の直径に対する割合。</summary>
    private const float PLACEHOLDER_TEXT_RATIO = 0.7f;

    /// <summary>行に分けた結果を覚えておく最大の数。</summary>
    private const int MAX_CACHED_LINES = 200;

    /// <summary>
    /// 名前を行に分けた結果。回っている間は毎回同じ結果になるので、
    /// 1 フレームごとに文字の幅を測り直さないように覚えておきます。
    /// </summary>
    private static readonly Dictionary<
        (string Text, float SweepAngle, float Radius, float FontSize),
        (string[] Lines, float FontSize)> _linesCache = [];

    /// <summary>扇形に使用するカラーパレット（最大30件分）。</summary>
    private static readonly Windows.UI.Color[] SECTOR_COLORS =
    {
        Windows.UI.Color.FromArgb(255, 255,  99,  71),  // tomato
        Windows.UI.Color.FromArgb(255, 255, 165,   0),  // orange
        Windows.UI.Color.FromArgb(255, 255, 215,   0),  // gold
        Windows.UI.Color.FromArgb(255, 144, 238, 144),  // lightgreen
        Windows.UI.Color.FromArgb(255, 135, 206, 235),  // skyblue
        Windows.UI.Color.FromArgb(255, 147, 112, 219),  // mediumpurple
        Windows.UI.Color.FromArgb(255, 255, 182, 193),  // lightpink
        Windows.UI.Color.FromArgb(255,  64, 224, 208),  // turquoise
        Windows.UI.Color.FromArgb(255, 255, 140,   0),  // darkorange
        Windows.UI.Color.FromArgb(255,   0, 180,   0),  // green
        Windows.UI.Color.FromArgb(255,  30, 144, 255),  // dodgerblue
        Windows.UI.Color.FromArgb(255, 220,  20,  60),  // crimson
        Windows.UI.Color.FromArgb(255, 123, 104, 238),  // mediumslateblue
        Windows.UI.Color.FromArgb(255,  50, 205,  50),  // limegreen
        Windows.UI.Color.FromArgb(255, 255, 105, 180),  // hotpink
        Windows.UI.Color.FromArgb(255,  70, 130, 180),  // steelblue
        Windows.UI.Color.FromArgb(255, 240, 128, 128),  // lightcoral
        Windows.UI.Color.FromArgb(255, 154, 205,  50),  // yellowgreen
        Windows.UI.Color.FromArgb(255, 218, 112, 214),  // orchid
        Windows.UI.Color.FromArgb(255,  32, 178, 170),  // lightseagreen
        Windows.UI.Color.FromArgb(255, 255, 160, 122),  // lightsalmon
        Windows.UI.Color.FromArgb(255, 100, 149, 237),  // cornflowerblue
        Windows.UI.Color.FromArgb(255, 189, 183, 107),  // darkkhaki
        Windows.UI.Color.FromArgb(255, 199,  21, 133),  // mediumvioletred
        Windows.UI.Color.FromArgb(255,  60, 179, 113),  // mediumseagreen
        Windows.UI.Color.FromArgb(255, 255, 127,  80),  // coral
        Windows.UI.Color.FromArgb(255,  72, 209, 204),  // mediumturquoise
        Windows.UI.Color.FromArgb(255, 186,  85, 211),  // mediumorchid
        Windows.UI.Color.FromArgb(255, 107, 142,  35),  // olivedrab
        Windows.UI.Color.FromArgb(255, 255,  69,   0),  // orangered
    };

    private static readonly Windows.UI.Color BORDER_COLOR =
        Windows.UI.Color.FromArgb(255, 80, 80, 80);

    private static readonly Windows.UI.Color TEXT_COLOR =
        Windows.UI.Color.FromArgb(255, 20, 20, 20);

    private static readonly Windows.UI.Color PLACEHOLDER_FILL =
        Windows.UI.Color.FromArgb(255, 200, 200, 200);

    private static readonly Windows.UI.Color PLACEHOLDER_BORDER =
        Windows.UI.Color.FromArgb(255, 120, 120, 120);

    private static readonly Windows.UI.Color PLACEHOLDER_TEXT =
        Windows.UI.Color.FromArgb(255, 80, 80, 80);

    private static readonly Windows.UI.Color CENTER_CIRCLE_COLOR =
        Windows.UI.Color.FromArgb(255, 60, 60, 60);

    // ---------------------------------------------------------------
    // 公開 API
    // ---------------------------------------------------------------

    /// <summary>
    /// ルーレット円全体を描画します。
    /// アイテムが 0 件の場合はプレースホルダーを表示します。
    /// </summary>
    /// <param name="session">Win2D 描画セッション。</param>
    /// <param name="cx">円の中心 X 座標（px）。</param>
    /// <param name="cy">円の中心 Y 座標（px）。</param>
    /// <param name="radius">円の半径（px）。</param>
    /// <param name="items">描画するアイテム一覧。</param>
    /// <param name="placeholder">
    /// アイテムが 0 件のときに盤面に書く案内。書かないときは空。
    /// </param>
    /// <param name="rotationAngle">
    /// 現在の回転角度（ラジアン）。フェーズ6のアニメーション用。
    /// </param>
    public static void Draw(
        CanvasDrawingSession session,
        float cx,
        float cy,
        float radius,
        IReadOnlyList<RouletteItem> items,
        string placeholder,
        float rotationAngle = 0f)
    {
        if (items.Count == 0)
        {
            DrawPlaceholder(session, cx, cy, radius, placeholder);
            DrawIndicator(session, cx, cy, radius);
            return;
        }

        var fontSize = CalcFontSize(items.Count);

        // 全Weight合計を計算
        int totalWeight = 0;
        foreach (var item in items)
        {
            totalWeight += item.Weight;
        }

        // 各アイテムのsweepAngleを計算（Weight比率ベース）
        var currentAngle = rotationAngle - MathF.PI / 2f;

        for (var i = 0; i < items.Count; i++)
        {
            // 現在のアイテムの角度（Weight比率から計算）
            var sweepAngle = (2f * MathF.PI * items[i].Weight) / totalWeight;
            var startAngle = currentAngle;
            var color = SECTOR_COLORS[i % SECTOR_COLORS.Length];

            DrawSector(session, cx, cy, radius, startAngle, sweepAngle, color);
            DrawSectorText(
                session,
                cx, cy, radius,
                startAngle, sweepAngle,
                items[i].Name,
                fontSize);

            // 次のアイテムの開始角度を設定
            currentAngle += sweepAngle;
        }

        // 中心の装飾円
        session.FillCircle(
            cx, cy, radius * CENTER_CIRCLE_RATIO, CENTER_CIRCLE_COLOR);

        // ルーレット外周線
        session.DrawCircle(cx, cy, radius, BORDER_COLOR, OUTER_STROKE_WIDTH);

        // インジケーター（3時方向・円の外側から円にかかる赤い三角）
        DrawIndicator(session, cx, cy, radius);
    }

    // ---------------------------------------------------------------
    // 内部メソッド
    // ---------------------------------------------------------------

    /// <summary>
    /// 1 つの扇形を多角形近似で塗りつぶし描画します。
    /// </summary>
    /// <param name="session">描画セッション。</param>
    /// <param name="cx">円の中心 X 座標。</param>
    /// <param name="cy">円の中心 Y 座標。</param>
    /// <param name="radius">半径。</param>
    /// <param name="startAngle">開始角度（ラジアン）。</param>
    /// <param name="sweepAngle">掃引角度（ラジアン）。</param>
    /// <param name="color">塗りつぶし色。</param>
    private static void DrawSector(
        CanvasDrawingSession session,
        float cx,
        float cy,
        float radius,
        float startAngle,
        float sweepAngle,
        Windows.UI.Color color)
    {
        using var pathBuilder = new CanvasPathBuilder(session);

        pathBuilder.BeginFigure(cx, cy);

        for (var s = 0; s <= ARC_SEGMENTS; s++)
        {
            var angle = startAngle + sweepAngle * (float)s / ARC_SEGMENTS;
            pathBuilder.AddLine(
                cx + radius * MathF.Cos(angle),
                cy + radius * MathF.Sin(angle));
        }

        pathBuilder.EndFigure(CanvasFigureLoop.Closed);

        using var geometry = CanvasGeometry.CreatePath(pathBuilder);
        session.FillGeometry(geometry, color);
        session.DrawGeometry(geometry, BORDER_COLOR, BORDER_STROKE_WIDTH);
    }

    /// <summary>
    /// 扇形中央にアイテム名を回転テキストで描画します。
    /// </summary>
    /// <param name="session">描画セッション。</param>
    /// <param name="cx">円の中心 X 座標。</param>
    /// <param name="cy">円の中心 Y 座標。</param>
    /// <param name="radius">円の半径。</param>
    /// <param name="startAngle">扇形の開始角度（ラジアン）。</param>
    /// <param name="sweepAngle">扇形の掃引角度（ラジアン）。</param>
    /// <param name="text">表示するテキスト。</param>
    /// <param name="fontSize">フォントサイズ（pt）。</param>
    private static void DrawSectorText(
        CanvasDrawingSession session,
        float cx,
        float cy,
        float radius,
        float startAngle,
        float sweepAngle,
        string text,
        float fontSize)
    {
        var (lines, fittedFontSize) = GetSectorLines(
            session, text, sweepAngle, radius, fontSize);

        var textRadius = radius * TEXT_RADIUS_RATIO;
        var midAngle = startAngle + sweepAngle / 2f;
        var textX = cx + textRadius * MathF.Cos(midAngle);
        var textY = cy + textRadius * MathF.Sin(midAngle);

        // テキストを扇形の放射方向に沿って左に90°回転
        // 元の放射方向: midAngle + π/2
        // 左に90°回転: -π/2 を追加
        var rotateAngle = midAngle + MathF.PI / 2f - MathF.PI / 2f;  // = midAngle
        var oldTransform = session.Transform;
        session.Transform = Matrix3x2.CreateRotation(
            rotateAngle,
            new Vector2(textX, textY));

        using var textFormat = CreateSectorTextFormat(fittedFontSize);

        // 扇形の中心の線をはさんで、上下が同じ幅になるように並べる
        var lineHeight = fittedFontSize * LINE_HEIGHT_RATIO;
        var startY = textY - lineHeight * (lines.Length - 1) / 2f;

        for (var i = 0; i < lines.Length; i++)
        {
            var lineY = startY + i * lineHeight;
            session.DrawText(lines[i], textX, lineY, TEXT_COLOR, textFormat);
        }

        session.Transform = oldTransform;
    }

    /// <summary>
    /// 扇形に名前を書くときの、文字の書式を作ります。
    /// </summary>
    /// <param name="fontSize">フォントサイズ（pt）。</param>
    /// <returns>文字の書式。</returns>
    private static CanvasTextFormat CreateSectorTextFormat(float fontSize) =>
        new()
        {
            FontSize = fontSize,
            HorizontalAlignment = CanvasHorizontalAlignment.Right,
            VerticalAlignment = CanvasVerticalAlignment.Center,
            WordWrapping = CanvasWordWrapping.NoWrap,
        };

    /// <summary>
    /// 扇形に書く名前の行とフォントサイズを返します。
    /// 同じ条件で求めた結果があれば、それを使います。
    /// </summary>
    /// <param name="session">描画セッション（文字の幅を測るのに使う）。</param>
    /// <param name="text">名前。</param>
    /// <param name="sweepAngle">扇形の掃引角度（ラジアン）。</param>
    /// <param name="radius">円の半径。</param>
    /// <param name="fontSize">フォントサイズ（pt）。</param>
    /// <returns>書く行と、書くフォントサイズ。</returns>
    private static (string[] Lines, float FontSize) GetSectorLines(
        CanvasDrawingSession session,
        string text,
        float sweepAngle,
        float radius,
        float fontSize)
    {
        var key = (text, sweepAngle, radius, fontSize);
        if (_linesCache.TryGetValue(key, out var cachedLines))
        {
            return cachedLines;
        }

        var fitted = FitTextIntoSector(
            text,
            sweepAngle,
            radius,
            fontSize,
            (line, size) =>
            {
                using var textFormat = CreateSectorTextFormat(size);
                using var layout = new CanvasTextLayout(
                    session, line, textFormat, 0f, 0f);
                return (float)layout.LayoutBounds.Width;
            });
        if (_linesCache.Count >= MAX_CACHED_LINES)
        {
            _linesCache.Clear();
        }

        _linesCache[key] = fitted;
        return fitted;
    }

    /// <summary>
    /// 名前を、扇形からはみ出さずに書ける行に分けます。
    /// 文字は外側から中心に向かって書くので、中心の装飾円や、
    /// 中心に近づいて狭くなった隣の扇形に重なる手前まで、1 行の文字数を減らします。
    /// 省略するか、はみ出すことになるときは、行を減らすか、文字を 1 段小さくすれば
    /// 全部書けないかを調べ、書けなければ、多く書けるほうの行にします
    /// （文字の高さの合計が小さいほど、中心に近い狭い所まで書けるため）。
    /// </summary>
    /// <param name="text">名前。</param>
    /// <param name="sweepAngle">扇形の掃引角度（ラジアン）。</param>
    /// <param name="radius">円の半径。</param>
    /// <param name="fontSize">フォントサイズ（pt）。</param>
    /// <param name="measureWidth">
    /// 1 行の幅（px）を測る処理。引数は、書く文字列とフォントサイズ。
    /// </param>
    /// <returns>書く行と、書くフォントサイズ。</returns>
    internal static (string[] Lines, float FontSize) FitTextIntoSector(
        string text,
        float sweepAngle,
        float radius,
        float fontSize,
        Func<string, float, float> measureWidth)
    {
        bool Fits(string[] lines, float size)
        {
            var maxWidth = CalcMaxTextWidth(
                sweepAngle,
                radius,
                lines.Length * size * LINE_HEIGHT_RATIO);
            return lines.All(line => measureWidth(line, size) <= maxWidth);
        }

        var maxChars = CalcMaxChars(sweepAngle, radius * TEXT_RADIUS_RATIO);
        var lines = FitIntoLines(
            text, maxChars, candidate => Fits(candidate, fontSize));
        var shownText = string.Concat(lines);
        if (shownText == text && Fits(lines, fontSize))
        {
            return (lines, fontSize);
        }

        foreach (var size in new[] { fontSize, CalcSmallerFontSize(fontSize) })
        {
            if (FitWholeText(text, candidate => Fits(candidate, size))
                is { } wholeLines)
            {
                return (wholeLines, size);
            }
        }

        var longerLine = FitIntoLongerLine(
            text, shownText, candidate => Fits(candidate, fontSize));
        return (longerLine ?? lines, fontSize);
    }

    /// <summary>
    /// 名前を行に分け、扇形に収まるまで 1 行の文字数を減らします。
    /// 1 行を 1 文字にしても収まらないときは、収まらないまま返します。
    /// </summary>
    /// <param name="text">名前。</param>
    /// <param name="maxChars">1 行の文字数の上限。</param>
    /// <param name="fits">行が扇形に収まるかを調べる処理。</param>
    /// <returns>書く行。</returns>
    private static string[] FitIntoLines(
        string text,
        int maxChars,
        Func<string[], bool> fits)
    {
        var charsPerLine = Math.Min(maxChars, Math.Max(1, text.Length));
        while (true)
        {
            var lines = SplitTextIntoLines(text, charsPerLine, MAX_TEXT_LINES);
            if (charsPerLine == 1 || fits(lines))
            {
                return lines;
            }

            charsPerLine--;
        }
    }

    /// <summary>
    /// 名前を省略せずに、なるべく少ない行で扇形に収めます。
    /// </summary>
    /// <param name="text">名前。</param>
    /// <param name="fits">行が扇形に収まるかを調べる処理。</param>
    /// <returns>書く行。収まらないときは <c>null</c>。</returns>
    private static string[]? FitWholeText(
        string text,
        Func<string[], bool> fits)
    {
        var charCount = CountChars(text);
        for (var lineCount = 1; lineCount <= MAX_TEXT_LINES; lineCount++)
        {
            var charsPerLine = (charCount + lineCount - 1) / lineCount;
            var lines = SplitTextIntoLines(text, charsPerLine, lineCount);
            if (fits(lines))
            {
                return lines;
            }
        }

        return null;
    }

    /// <summary>
    /// 名前を 1 行で、行に分けたときより多く書ければ、その行を返します。
    /// </summary>
    /// <param name="text">名前。</param>
    /// <param name="shownText">行に分けたときに書ける文字列。</param>
    /// <param name="fits">行が扇形に収まるかを調べる処理。</param>
    /// <returns>書く行。多く書けないときは <c>null</c>。</returns>
    private static string[]? FitIntoLongerLine(
        string text,
        string shownText,
        Func<string[], bool> fits)
    {
        string[]? longest = null;
        var charCount = CountChars(text);

        // 分けたときより 1 文字多く書ける文字数から、収まらなくなるまで増やす
        for (var charsPerLine = CountChars(shownText) + ELLIPSIS_REPLACED_CHARS;
            charsPerLine <= charCount;
            charsPerLine++)
        {
            var line = SplitTextIntoLines(text, charsPerLine, 1);
            if (!fits(line))
            {
                break;
            }

            longest = line;
        }

        return longest;
    }

    /// <summary>
    /// 文字数を数えます。絵文字のように 2 つ以上の値で表す文字も
    /// 1 文字と数えます。
    /// </summary>
    /// <param name="text">数える文字列。</param>
    /// <returns>文字数。</returns>
    private static int CountChars(string text) =>
        StringInfo.ParseCombiningCharacters(text).Length;

    /// <summary>
    /// 扇形の中で、文字を書き始める位置から中心に向かって使える長さを求めます。
    /// </summary>
    /// <param name="sweepAngle">扇形の掃引角度（ラジアン）。</param>
    /// <param name="radius">円の半径。</param>
    /// <param name="textHeight">文字の高さ（すべての行の合計）。</param>
    /// <returns>使える長さ（px）。</returns>
    private static float CalcMaxTextWidth(
        float sweepAngle,
        float radius,
        float textHeight)
    {
        var innerRadius = radius * CENTER_CIRCLE_RATIO + TEXT_CENTER_GAP;

        // 半円より狭い扇形は、中心に近いほど狭い。文字の高さより狭くなる所で止める
        if (sweepAngle < MathF.PI)
        {
            innerRadius = Math.Max(
                innerRadius,
                textHeight / (2f * MathF.Tan(sweepAngle / 2f)));
        }

        return radius * TEXT_RADIUS_RATIO - innerRadius;
    }

    /// <summary>
    /// テキストを複数行に分割します。
    /// 最大行数に収まらない場合は、最後の行の末尾を省略記号にします。
    /// 絵文字のように 2 つ以上の値で表す文字も 1 文字と数え、途中で切りません。
    /// </summary>
    /// <param name="text">元のテキスト。</param>
    /// <param name="charsPerLine">1行あたりの最大文字数。</param>
    /// <param name="maxLines">最大行数。</param>
    /// <returns>分割されたテキストの行配列。</returns>
    internal static string[] SplitTextIntoLines(string text, int charsPerLine, int maxLines)
    {
        if (string.IsNullOrEmpty(text))
            return new[] { "" };

        // 1 文字ごとの始まりの位置
        var starts = StringInfo.ParseCombiningCharacters(text);
        string Slice(int start, int count) =>
            start + count < starts.Length
                ? text[starts[start]..starts[start + count]]
                : text[starts[start]..];

        var lines = new List<string>();
        for (var start = 0;
            lines.Count < maxLines && start < starts.Length;
            start += charsPerLine)
        {
            lines.Add(Slice(start, charsPerLine));
        }

        // 全部を表示できないときは、最後の行の末尾を省略記号にする
        if (starts.Length > charsPerLine * maxLines)
        {
            var lastStart = charsPerLine * (maxLines - 1);
            var keptCount = charsPerLine - ELLIPSIS_REPLACED_CHARS;
            lines[^1] = keptCount > 0
                ? Slice(lastStart, keptCount) + "…"
                : "…";
        }

        return lines.ToArray();
    }

    /// <summary>
    /// 当たりの位置を示す三角形の針を、円の右側に描画します。
    /// </summary>
    /// <param name="session">描画セッション。</param>
    /// <param name="cx">円の中心 X 座標。</param>
    /// <param name="cy">円の中心 Y 座標。</param>
    /// <param name="radius">半径。</param>
    private static void DrawIndicator(
        CanvasDrawingSession session,
        float cx,
        float cy,
        float radius)
    {
        // 3時方向（右）の円の外縁にかかる三角形を描画
        // 三角形の頂点（右向き）：先端が円の内側、底辺が円の外側
        var tipX = cx + radius - INDICATOR_WIDTH * 0.5f;
        var baseX = cx + radius + INDICATOR_HEIGHT * 0.5f;
        var halfH = INDICATOR_HEIGHT / 2f;

        var p0 = new Vector2(tipX, cy);               // 先端（左・円内側）
        var p1 = new Vector2(baseX, cy - halfH);      // 右上
        var p2 = new Vector2(baseX, cy + halfH);      // 右下

        using var pathBuilder = new CanvasPathBuilder(session);
        pathBuilder.BeginFigure(p0);
        pathBuilder.AddLine(p1);
        pathBuilder.AddLine(p2);
        pathBuilder.EndFigure(CanvasFigureLoop.Closed);

        using var geometry = CanvasGeometry.CreatePath(pathBuilder);
        session.FillGeometry(geometry, INDICATOR_COLOR);
    }

    /// <summary>
    /// アイテム未登録時のプレースホルダー円を描画します。
    /// </summary>
    /// <param name="session">描画セッション。</param>
    /// <param name="cx">円の中心 X 座標。</param>
    /// <param name="cy">円の中心 Y 座標。</param>
    /// <param name="radius">半径。</param>
    /// <param name="text">盤面に書く案内。書かないときは空。</param>
    private static void DrawPlaceholder(
        CanvasDrawingSession session,
        float cx,
        float cy,
        float radius,
        string text)
    {
        session.FillCircle(cx, cy, radius, PLACEHOLDER_FILL);
        session.DrawCircle(cx, cy, radius, PLACEHOLDER_BORDER, OUTER_STROKE_WIDTH);

        using var textFormat = new CanvasTextFormat
        {
            FontSize = 18,
            HorizontalAlignment = CanvasHorizontalAlignment.Center,
            VerticalAlignment = CanvasVerticalAlignment.Center,
        };

        // 盤面が小さいときも円からはみ出さないよう、折り返して書く
        var size = radius * 2f * PLACEHOLDER_TEXT_RATIO;
        session.DrawText(
            text,
            new Windows.Foundation.Rect(
                cx - size / 2f, cy - size / 2f, size, size),
            PLACEHOLDER_TEXT,
            textFormat);
    }

    /// <summary>
    /// アイテム数に応じたフォントサイズを返します。
    /// </summary>
    /// <param name="itemCount">アイテム数。</param>
    /// <returns>フォントサイズ（pt）。</returns>
    private static float CalcFontSize(int itemCount) =>
        itemCount <= 5  ? 16f :
        itemCount <= 10 ? 13f :
        itemCount <= 20 ? 10f : 8f;

    /// <summary>
    /// 名前が収まらないときに使う、1 段小さいフォントサイズを返します。
    /// </summary>
    /// <param name="fontSize">アイテム数に応じたフォントサイズ（pt）。</param>
    /// <returns>1 段小さいフォントサイズ（pt）。一番小さいときは同じ値。</returns>
    private static float CalcSmallerFontSize(float fontSize) =>
        fontSize > 13f ? 13f :
        fontSize > 10f ? 10f : 8f;

    /// <summary>
    /// 扇形の弧長から表示可能な最大文字数を推定します。
    /// </summary>
    /// <param name="sweepAngle">掃引角度（ラジアン）。</param>
    /// <param name="textRadius">テキスト配置半径。</param>
    /// <returns>最大文字数（最低1文字）。</returns>
    private static int CalcMaxChars(float sweepAngle, float textRadius)
    {
        var arcLength = sweepAngle * textRadius;
        return Math.Max(1, (int)(arcLength / TEXT_CHAR_WIDTH_ESTIMATE));
    }
}
