using AppRoulette.Resources;
using Microsoft.Windows.ApplicationModel.Resources;

namespace AppRoulette.Services;

/// <summary>
/// 画面の文字（Strings フォルダーの Resources.resw）を読みます。
/// XAML の文字は x:Uid で、画面のコードの文字はこのクラスで読みます。
/// </summary>
internal static class AppStrings
{
    /// <summary>リソースを読むもの。初めて使うときに作ります。</summary>
    private static readonly Lazy<ResourceLoader> LOADER =
        new(() => new ResourceLoader());

    /// <summary>
    /// 画面の文字を取得します。
    /// </summary>
    /// <param name="key">リソースの名前。</param>
    /// <returns>文字。見つからなければ名前そのもの。</returns>
    public static string Get(string key)
    {
        var value = LOADER.Value.GetString(key);
        return string.IsNullOrEmpty(value) ? key : value;
    }

    /// <summary>
    /// 画面の文字に値を埋め込みます。
    /// </summary>
    /// <param name="key">
    /// リソースの名前（<c>{0}</c> などの埋め込み先を含む文字）。
    /// </param>
    /// <param name="args">埋め込む値。</param>
    /// <returns>値を埋め込んだ文字。</returns>
    public static string Format(string key, params object?[] args) =>
        Text.Format(Get(key), args);
}
