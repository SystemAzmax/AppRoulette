using AppRoulette.Services;

namespace AppRoulette.Tests.Fakes;

/// <summary>
/// テスト用の <see cref="IRandomService"/> フェイク実装。
/// 指定した値を、呼ばれた順に返します。
/// </summary>
internal class SequenceRandomService : IRandomService
{
    private readonly Queue<int> _values;

    /// <summary>
    /// 返す値を指定して <see cref="SequenceRandomService"/> を初期化します。
    /// </summary>
    /// <param name="values">返す値（呼ばれる順）。</param>
    public SequenceRandomService(params int[] values)
    {
        _values = new Queue<int>(values);
    }

    /// <summary>
    /// 次の値を返します。
    /// </summary>
    /// <param name="maxValue">上限値（この値自体は含まれない）。</param>
    /// <returns>次の値。</returns>
    public int Next(int maxValue)
    {
        var value = _values.Dequeue();
        Assert.InRange(value, 0, maxValue - 1);
        return value;
    }

    /// <summary>
    /// 重み付けの抽選には対応していません。
    /// </summary>
    /// <param name="items">Weight を持つアイテムの一覧。</param>
    /// <typeparam name="T">アイテムの種類。</typeparam>
    /// <returns>返りません。</returns>
    public T? SelectByWeight<T>(IReadOnlyList<T> items)
        where T : class, IWeighted =>
        throw new NotSupportedException();
}
