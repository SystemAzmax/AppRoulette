using System.Text.RegularExpressions;
using System.Xml.Linq;

namespace AppRoulette.Tests.Resources;

/// <summary>
/// 日本語と英語のリソースが、同じキーと同じ差し込み位置（{0} など）を持つこと、
/// 画面とコードで使うキーがすべてリソースにあることを確かめるテスト。
/// </summary>
public class LocalizationResourceTests
{
    /// <summary>アプリのプロジェクトのフォルダー名。</summary>
    private const string APP_PROJECT = "AppRoulette";

    /// <summary>共通のライブラリのプロジェクトのフォルダー名。</summary>
    private const string CORE_PROJECT = "AppRoulette.Core";

    /// <summary>リソースのキーの、x:Uid とプロパティを分ける文字。</summary>
    private const char UID_SEPARATOR = '.';

    /// <summary>差し込み位置（{0}、{1:N0} など）の番号を取り出す式。</summary>
    private static readonly Regex PLACEHOLDER = new(@"\{(\d+)(?:[,:][^}]*)?\}");

    /// <summary>XAML の x:Uid を取り出す式。</summary>
    private static readonly Regex XAML_UID = new("x:Uid=\"([^\"]+)\"");

    /// <summary>コードで AppStrings から取り出すキーを取り出す式。</summary>
    private static readonly Regex CODE_KEY =
        new(@"AppStrings\.(?:Get|Format)\(\s*""([^""]+)""");

    /// <summary>XAML のコメントを取り出す式。</summary>
    private static readonly Regex XAML_COMMENT =
        new("<!--.*?-->", RegexOptions.Singleline);

    /// <summary>
    /// XAML の、画面に文字を出すプロパティに直接書かれた英字を見つける式。
    /// 値が <c>{</c> で始まるもの（バインドなど）は除きます。
    /// </summary>
    private static readonly Regex XAML_LITERAL_TEXT = new(
        "\\b(?:Text|Content|Header|Title|PlaceholderText|ToolTip|Label"
        + "|Description|OnContent|OffContent|AutomationProperties\\.Name)"
        + "=\"(?!\\{)[^\"]*[A-Za-z][^\"]*\"");

    /// <summary>ひらがな・カタカナ・漢字を見つける式。</summary>
    private static readonly Regex JAPANESE = new(@"[぀-ヿ一-鿿]");

    /// <summary>
    /// 共通のライブラリの英語と日本語のリソースが、
    /// 同じキーと差し込み位置を持つことを確かめます。
    /// </summary>
    [Fact]
    public void CoreStrings_英語と日本語が同じキーと差し込み位置を持つ()
    {
        // Arrange
        var folder = Path.Combine(SourceRoot(), CORE_PROJECT, "Resources");

        // Act
        var english = LoadResources(
            Path.Combine(folder, "CoreStrings.resx"));
        var japanese = LoadResources(
            Path.Combine(folder, "CoreStrings.ja.resx"));

        // Assert
        AssertSameKeysAndPlaceholders(english, japanese);
    }

    /// <summary>
    /// アプリの英語と日本語のリソースが、
    /// 同じキーと差し込み位置を持つことを確かめます。
    /// </summary>
    [Fact]
    public void AppResources_英語と日本語が同じキーと差し込み位置を持つ()
    {
        // Act
        var english = LoadAppResources("en-US");
        var japanese = LoadAppResources("ja-JP");

        // Assert
        AssertSameKeysAndPlaceholders(english, japanese);
    }

    /// <summary>
    /// 画面の x:Uid がすべてリソースにあり、
    /// 使われていない x:Uid のリソースが無いことを確かめます。
    /// </summary>
    [Fact]
    public void Xaml_x_Uidとリソースが対応している()
    {
        // Arrange
        var uids = SourceFiles("*.xaml")
            .SelectMany(path => XAML_UID.Matches(File.ReadAllText(path)))
            .Select(match => match.Groups[1].Value)
            .ToHashSet();

        // Act
        var resourceUids = LoadAppResources("en-US").Keys
            .Where(key => key.Contains(UID_SEPARATOR))
            .Select(key => key[..key.IndexOf(UID_SEPARATOR)])
            .ToHashSet();

        // Assert
        Assert.NotEmpty(uids);
        Assert.Empty(uids.Except(resourceUids));
        Assert.Empty(resourceUids.Except(uids));
    }

    /// <summary>
    /// コードで AppStrings から取り出すキーが、すべてリソースにあることを確かめます。
    /// </summary>
    [Fact]
    public void AppStrings_コードで使うキーがリソースにある()
    {
        // Arrange
        var resources = LoadAppResources("en-US");

        // Act
        var keys = SourceFiles("*.cs")
            .SelectMany(path => CODE_KEY.Matches(File.ReadAllText(path)))
            .Select(match => match.Groups[1].Value)
            .ToHashSet();

        // Assert
        Assert.NotEmpty(keys);
        Assert.Empty(keys.Except(resources.Keys));
    }

    /// <summary>
    /// 画面の XAML に、リソースに移していない日本語の文字が
    /// 残っていないことを確かめます。
    /// コメントは画面に出ないため除きます。
    /// </summary>
    [Fact]
    public void Xaml_コメントのほかに日本語の文字が無い()
    {
        // Act
        var filesWithJapanese = SourceFiles("*.xaml")
            .Where(path => JAPANESE.IsMatch(
                XAML_COMMENT.Replace(File.ReadAllText(path), string.Empty)))
            .Select(Path.GetFileName);

        // Assert
        Assert.Empty(filesWithJapanese);
    }

    /// <summary>
    /// 画面の XAML に、リソースに移していない英語の文字が
    /// 残っていないことを確かめます。
    /// </summary>
    [Fact]
    public void Xaml_画面に出す文字を直接書いていない()
    {
        // Act
        var literals = SourceFiles("*.xaml")
            .SelectMany(path => XAML_LITERAL_TEXT.Matches(
                XAML_COMMENT.Replace(File.ReadAllText(path), string.Empty)))
            .Select(match => match.Value);

        // Assert
        Assert.Empty(literals);
    }

    /// <summary>
    /// 2 つの言語のリソースが、同じキーと同じ差し込み位置を持つことを確かめます。
    /// </summary>
    /// <param name="english">英語のリソース。</param>
    /// <param name="japanese">日本語のリソース。</param>
    private static void AssertSameKeysAndPlaceholders(
        IReadOnlyDictionary<string, string> english,
        IReadOnlyDictionary<string, string> japanese)
    {
        Assert.NotEmpty(english);
        Assert.Equal(english.Keys.Order(), japanese.Keys.Order());
        foreach (var (key, value) in english)
        {
            Assert.True(
                Placeholders(value).SetEquals(Placeholders(japanese[key])),
                $"{key} の差し込み位置が、英語と日本語で違います。");
            Assert.False(
                string.IsNullOrWhiteSpace(value),
                $"{key} の英語が空です。");
            Assert.False(
                string.IsNullOrWhiteSpace(japanese[key]),
                $"{key} の日本語が空です。");
        }
    }

    /// <summary>
    /// 文字列の差し込み位置の番号を返します。
    /// </summary>
    /// <param name="text">文字列。</param>
    /// <returns>差し込み位置の番号。</returns>
    private static HashSet<string> Placeholders(string text)
    {
        return PLACEHOLDER.Matches(text)
            .Select(match => match.Groups[1].Value)
            .ToHashSet();
    }

    /// <summary>
    /// アプリの、指定した言語のリソース（Resources.resw）を読みます。
    /// </summary>
    /// <param name="language">言語のフォルダー名（例: en-US）。</param>
    /// <returns>キーと文字列。</returns>
    private static Dictionary<string, string> LoadAppResources(string language)
    {
        return LoadResources(
            Path.Combine(
                AppProjectFolder(),
                "Strings",
                language,
                "Resources.resw"));
    }

    /// <summary>
    /// resx・resw の形式のリソースファイルを読みます。
    /// </summary>
    /// <param name="path">リソースファイルのパス。</param>
    /// <returns>キーと文字列。</returns>
    private static Dictionary<string, string> LoadResources(string path)
    {
        return XDocument.Load(path).Root!
            .Elements("data")
            .ToDictionary(
                data => (string)data.Attribute("name")!,
                data => (string?)data.Element("value") ?? string.Empty);
    }

    /// <summary>
    /// アプリのプロジェクトのフォルダーを返します。
    /// </summary>
    /// <returns>フォルダーのパス。</returns>
    private static string AppProjectFolder()
    {
        return Path.Combine(SourceRoot(), APP_PROJECT);
    }

    /// <summary>
    /// アプリのプロジェクトの、ビルドの出力を除いたソースのファイルを返します。
    /// </summary>
    /// <param name="pattern">ファイル名の形（例: *.xaml）。</param>
    /// <returns>ファイルのパス。</returns>
    private static IEnumerable<string> SourceFiles(string pattern)
    {
        return Directory
            .EnumerateFiles(
                AppProjectFolder(),
                pattern,
                SearchOption.AllDirectories)
            .Where(path => !IsBuildOutput(path));
    }

    /// <summary>
    /// ビルドの出力（bin・obj）の中のファイルかどうかを返します。
    /// </summary>
    /// <param name="path">ファイルのパス。</param>
    /// <returns>ビルドの出力の中なら <c>true</c>。</returns>
    private static bool IsBuildOutput(string path)
    {
        var parts = Path.GetRelativePath(AppProjectFolder(), path).Split(
            Path.DirectorySeparatorChar,
            Path.AltDirectorySeparatorChar);
        return parts.Any(part => part is "bin" or "obj");
    }

    /// <summary>
    /// テストの実行フォルダーからさかのぼり、
    /// プロジェクトのフォルダーが並ぶフォルダーを探します。
    /// </summary>
    /// <returns>プロジェクトのフォルダーが並ぶフォルダーのパス。</returns>
    private static string SourceRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null)
        {
            if (Directory.Exists(Path.Combine(directory.FullName, CORE_PROJECT))
                && File.Exists(Path.Combine(
                    directory.FullName, APP_PROJECT, "MainWindow.xaml")))
            {
                return directory.FullName;
            }

            directory = directory.Parent;
        }

        throw new DirectoryNotFoundException(
            "ソースのフォルダーが見つかりません。");
    }
}
