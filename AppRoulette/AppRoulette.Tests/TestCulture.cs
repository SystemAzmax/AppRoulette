using System.Globalization;
using System.Runtime.CompilerServices;

namespace AppRoulette.Tests;

/// <summary>
/// テストで使う表示言語を決めます。
/// 画面の文字は表示言語で変わるため、テストを動かす PC の言語に左右されないよう、
/// 既定を日本語にそろえます。
/// </summary>
internal static class TestCulture
{
    /// <summary>テストの既定の言語。</summary>
    public const string DEFAULT_CULTURE = "ja-JP";

    /// <summary>英語の表示を確かめるときの言語。</summary>
    public const string ENGLISH_CULTURE = "en-US";

    /// <summary>
    /// テストのアセンブリを読み込んだときに、既定の言語を日本語にします。
    /// </summary>
    // テストのアセンブリなので、読み込み時の初期化を使う
#pragma warning disable CA2255
    [ModuleInitializer]
#pragma warning restore CA2255
    internal static void Initialize()
    {
        var culture = new CultureInfo(DEFAULT_CULTURE);
        CultureInfo.DefaultThreadCurrentCulture = culture;
        CultureInfo.DefaultThreadCurrentUICulture = culture;
        CultureInfo.CurrentCulture = culture;
        CultureInfo.CurrentUICulture = culture;
    }

    /// <summary>
    /// 表示言語を一時的に切り替えます。戻り値を破棄すると元の言語に戻ります。
    /// </summary>
    /// <param name="cultureName">切り替える言語の名前（例: en-US）。</param>
    /// <returns>元の言語に戻すためのオブジェクト。</returns>
    public static IDisposable Use(string cultureName)
    {
        return new Scope(new CultureInfo(cultureName));
    }

    /// <summary>
    /// 切り替える前の言語を覚えておき、破棄したときに戻します。
    /// </summary>
    private sealed class Scope : IDisposable
    {
        /// <summary>切り替える前の書式の言語。</summary>
        private readonly CultureInfo _originalCulture;

        /// <summary>切り替える前の表示言語。</summary>
        private readonly CultureInfo _originalUICulture;

        /// <summary>
        /// 言語を切り替えます。
        /// </summary>
        /// <param name="culture">切り替える言語。</param>
        public Scope(CultureInfo culture)
        {
            _originalCulture = CultureInfo.CurrentCulture;
            _originalUICulture = CultureInfo.CurrentUICulture;
            CultureInfo.CurrentCulture = culture;
            CultureInfo.CurrentUICulture = culture;
        }

        /// <summary>
        /// 元の言語に戻します。
        /// </summary>
        public void Dispose()
        {
            CultureInfo.CurrentCulture = _originalCulture;
            CultureInfo.CurrentUICulture = _originalUICulture;
        }
    }
}
