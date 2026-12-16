using AppRoulette.Models;

namespace AppRoulette.Services;

/// <summary>
/// ルーレットの扇形の境目が、インジケーターの位置を通った数を数えます。
/// 境目を通るたびの「カチッ」を鳴らすかを決めるのに使います。
/// </summary>
/// <remarks>
/// 盤面の描き方は <c>MainViewModel.CalcTargetAngle</c> と同じです。
/// アイテム i の扇形は、回転角度 θ のとき
/// θ - π/2 + 2π × (i より前の Weight の合計) / (Weight の合計) から始まり、
/// インジケーターは角度 0（3 時の方向）にあります。
/// </remarks>
public static class WheelBoundaries
{
    /// <summary>1 周の角度（ラジアン）。</summary>
    private const double FULL_TURN_RADIANS = Math.PI * 2;

    /// <summary>
    /// 回転角度が <paramref name="fromAngle"/> から <paramref name="toAngle"/> に
    /// 変わる間に、扇形の境目がインジケーターを通った数を返します。
    /// 開始の位置にある境目は数えず、終わりの位置にある境目は数えます。
    /// </summary>
    /// <param name="items">盤面のアイテム（有効なアイテムだけ）。</param>
    /// <param name="fromAngle">変わる前の回転角度（ラジアン）。</param>
    /// <param name="toAngle">変わった後の回転角度（ラジアン）。</param>
    /// <returns>境目が通った数。アイテムが無いときは 0。</returns>
    public static int CountCrossings(
        IReadOnlyList<RouletteItem> items,
        float fromAngle,
        float toAngle)
    {
        var starts = SegmentStarts(items, out var totalWeight);
        if (starts.Count == 0 || fromAngle == toAngle)
        {
            return 0;
        }

        // インジケーターが指している位置を、Weight の単位で表す。
        // 回転角度が増えると、指す位置は減る
        var fromPosition = PointerPosition(fromAngle, totalWeight);
        var toPosition = PointerPosition(toAngle, totalWeight);

        var count = 0;
        foreach (var start in starts)
        {
            // 境目は start + n × totalWeight の位置にある。
            // n を数えるため、境目が整数の位置に来るように直す
            var from = (fromPosition - start) / totalWeight;
            var to = (toPosition - start) / totalWeight;
            count += fromPosition < toPosition
                // (from, to] にある整数の数
                ? (int)(Math.Floor(to) - Math.Floor(from))
                // [to, from) にある整数の数
                : (int)(Math.Ceiling(from) - Math.Ceiling(to));
        }

        return count;
    }

    /// <summary>
    /// 各扇形の始まりの位置を、Weight の単位で返します。
    /// Weight が 0 以下のアイテムは扇形を持たないため除きます。
    /// </summary>
    /// <param name="items">盤面のアイテム。</param>
    /// <param name="totalWeight">Weight の合計。</param>
    /// <returns>扇形の始まりの位置。</returns>
    private static List<double> SegmentStarts(
        IReadOnlyList<RouletteItem> items,
        out double totalWeight)
    {
        var starts = new List<double>();
        totalWeight = 0;
        foreach (var item in items)
        {
            if (item.Weight <= 0)
            {
                continue;
            }

            starts.Add(totalWeight);
            totalWeight += item.Weight;
        }

        return starts;
    }

    /// <summary>
    /// 回転角度のとき、インジケーターが指す位置を Weight の単位で返します。
    /// 1 周で Weight の合計だけ変わり、周回は折り返しません。
    /// </summary>
    /// <param name="angle">回転角度（ラジアン）。</param>
    /// <param name="totalWeight">Weight の合計。</param>
    /// <returns>指す位置。</returns>
    private static double PointerPosition(float angle, double totalWeight) =>
        (Math.PI / 2 - angle) / FULL_TURN_RADIANS * totalWeight;
}
