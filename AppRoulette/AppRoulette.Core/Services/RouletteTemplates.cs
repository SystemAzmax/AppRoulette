using System.Globalization;
using System.Text.Json;
using AppRoulette.Models;

namespace AppRoulette.Services;

/// <summary>
/// リストのひな形（テンプレート）の 1 つの項目。
/// </summary>
/// <param name="Name">項目の名前（表示する言語のもの）。</param>
/// <param name="Weight">重み（1〜5）。</param>
public sealed record RouletteTemplateItem(string Name, int Weight);

/// <summary>
/// リストのひな形（テンプレート）。
/// </summary>
/// <param name="Id">テンプレートの ID（<c>lunch</c> など）。</param>
/// <param name="Name">リストの名前（表示する言語のもの）。</param>
/// <param name="Items">項目の一覧。</param>
public sealed record RouletteTemplate(
    string Id,
    string Name,
    IReadOnlyList<RouletteTemplateItem> Items)
{
    /// <summary>
    /// このテンプレートの項目から、ルーレットのアイテムを作ります。
    /// 項目には新しい UUID を付けます。
    /// </summary>
    /// <returns>
    /// アイテムの一覧（最大 <see cref="RouletteGroup.MAX_ITEM_COUNT"/> 件）。
    /// </returns>
    public List<RouletteItem> CreateItems() =>
        Items
            .Take(RouletteGroup.MAX_ITEM_COUNT)
            .Select(item => new RouletteItem(item.Name)
            {
                Weight = item.Weight,
            })
            .ToList();
}

/// <summary>
/// アプリに入れてあるテンプレート（Apple 版と共通の <c>shared/templates.json</c> の写し）を読みます。
/// </summary>
public static class RouletteTemplates
{
    /// <summary>埋め込んだテンプレートのファイルの名前（論理名）。</summary>
    public const string RESOURCE_NAME = "AppRoulette.Resources.templates.json";

    /// <summary>日本語を表す言語コード。</summary>
    private const string JAPANESE = "ja";

    /// <summary>日本語以外のときに使う、英語を表す言語コード。</summary>
    private const string ENGLISH = "en";

    /// <summary>この版で読めるテンプレートのファイルの形式の版。</summary>
    private const int SUPPORTED_VERSION = 1;

    /// <summary>
    /// 今の画面の言語（<see cref="CultureInfo.CurrentUICulture"/>）でテンプレートを読みます。
    /// </summary>
    /// <returns>テンプレートの一覧（ファイルの順）。</returns>
    public static IReadOnlyList<RouletteTemplate> LoadBundled() =>
        LoadBundled(CultureInfo.CurrentUICulture);

    /// <summary>
    /// 指定した言語でテンプレートを読みます。
    /// 日本語の環境では日本語、それ以外では英語の名前を使います。
    /// </summary>
    /// <param name="culture">表示する言語。</param>
    /// <returns>テンプレートの一覧（ファイルの順）。</returns>
    public static IReadOnlyList<RouletteTemplate> LoadBundled(
        CultureInfo culture)
    {
        using var stream = typeof(RouletteTemplates).Assembly
            .GetManifestResourceStream(RESOURCE_NAME)
            ?? throw new InvalidOperationException(
                $"テンプレートのファイル {RESOURCE_NAME} がありません。");
        using var document = JsonDocument.Parse(stream);
        return Parse(document.RootElement, LanguageOf(culture));
    }

    /// <summary>
    /// テンプレートに使う言語コードを決めます。
    /// </summary>
    /// <param name="culture">表示する言語。</param>
    /// <returns>日本語なら <c>ja</c>、それ以外は <c>en</c>。</returns>
    public static string LanguageOf(CultureInfo culture) =>
        culture.TwoLetterISOLanguageName == JAPANESE ? JAPANESE : ENGLISH;

    /// <summary>
    /// テンプレートのファイルの中身を読みます。
    /// </summary>
    /// <param name="root">ファイルの一番外側の JSON。</param>
    /// <param name="language">使う言語コード（<c>ja</c> か <c>en</c>）。</param>
    /// <returns>テンプレートの一覧。</returns>
    private static List<RouletteTemplate> Parse(
        JsonElement root,
        string language)
    {
        var version = root.GetProperty("version").GetInt32();
        if (version != SUPPORTED_VERSION)
        {
            throw new InvalidOperationException(
                $"テンプレートのファイルの版 {version} は読めません。");
        }

        return root.GetProperty("templates")
            .EnumerateArray()
            .Select(template => new RouletteTemplate(
                template.GetProperty("id").GetString()!,
                LocalizedText(template.GetProperty("name"), language),
                template.GetProperty("items")
                    .EnumerateArray()
                    .Select(item => new RouletteTemplateItem(
                        LocalizedText(item.GetProperty("name"), language),
                        item.GetProperty("weight").GetInt32()))
                    .ToList()))
            .ToList();
    }

    /// <summary>
    /// 言語ごとの文字列から、指定した言語のものを取り出します。
    /// 無い場合は英語のものを使います。
    /// </summary>
    /// <param name="names">言語コードと文字列の組。</param>
    /// <param name="language">使う言語コード。</param>
    /// <returns>文字列。</returns>
    private static string LocalizedText(JsonElement names, string language) =>
        (names.TryGetProperty(language, out var text)
            ? text
            : names.GetProperty(ENGLISH)).GetString()!;
}
