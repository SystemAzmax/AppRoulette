using System.Reflection;
using System.Xml.Linq;
using AppRoulette.Services;

namespace AppRoulette.Tests.Services;

/// <summary>
/// <see cref="AppInfoProvider"/> のテスト。
/// テストはパッケージなしで実行されるため、パッケージが無くても動くことを検証します。
/// </summary>
public class AppInfoProviderTests
{
    /// <summary>
    /// パッケージなしで実行した場合は、例外にならず、
    /// アセンブリのバージョンを返すことを検証します。
    /// </summary>
    [Fact]
    public void GetVersion_パッケージなしで実行した場合_アセンブリのバージョンを返す()
    {
        // Act
        var version = AppInfoProvider.GetVersion();

        // Assert
        Assert.Equal(
            typeof(AppInfoProvider).Assembly.GetName().Version,
            version);
    }

    /// <summary>
    /// 本文に、表示言語に合ったアプリ名とバージョンと、
    /// AppRoulette.csproj で設定した著作権表記が入ることを検証します。
    /// </summary>
    /// <param name="cultureName">表示言語。</param>
    /// <param name="expectedName">期待するアプリ名。</param>
    /// <param name="expectedVersionLabel">期待するバージョンの見出し。</param>
    [Theory]
    [InlineData("ja-JP", "かんたんルーレット", "バージョン")]
    [InlineData("en-US", "AppRoulette", "Version")]
    public void CreateAboutMessage_パッケージなしで実行した場合_アプリ名とバージョンと著作権表記を含む(
        string cultureName,
        string expectedName,
        string expectedVersionLabel)
    {
        // Arrange
        var copyright = typeof(AppInfoProvider).Assembly
            .GetCustomAttribute<AssemblyCopyrightAttribute>()?.Copyright;
        using var culture = TestCulture.Use(cultureName);

        // Act
        var message = AppInfoProvider.CreateAboutMessage();

        // Assert
        var version = AppAboutInfo.FormatVersion(
            AppInfoProvider.GetVersion());
        Assert.False(string.IsNullOrWhiteSpace(copyright));
        Assert.Equal(
            $"{expectedName}\n{expectedVersionLabel} {version}\n\n{copyright}",
            message);
    }

    /// <summary>
    /// ライセンス表示のファイルが、アプリと同じフォルダーに出力されていることを検証します。
    /// </summary>
    [Fact]
    public void ThirdPartyNoticesPath_ビルド出力_ライセンス表示のファイルがある()
    {
        // Act
        var path = AppInfoProvider.ThirdPartyNoticesPath;

        // Assert
        Assert.True(File.Exists(path), $"ファイルがありません: {path}");
        Assert.Contains("SQLitePCLRaw", File.ReadAllText(path));
    }

    /// <summary>
    /// 使い方ガイドの URL が、このアプリのリポジトリの docs フォルダーのガイドを指すことを検証します。
    /// 日本語版と英語版のどちらになるかは、テストを実行する PC の表示言語によります。
    /// </summary>
    [Fact]
    public void UserGuideUrl_リポジトリのdocsフォルダー_使い方ガイドを指す()
    {
        // Act
        var url = AppInfoProvider.UserGuideUrl;

        // Assert
        Assert.StartsWith("https://github.com/SystemAzmax/AppRoulette/blob/", url);
        Assert.Matches(@"/docs/UserGuide(_ja)?\.md$", url);
    }

    /// <summary>
    /// リリースノートの URL が、このアプリのリポジトリの docs フォルダーの、
    /// 表示言語に合ったファイルを指すことを検証します。
    /// </summary>
    /// <param name="cultureName">表示言語。</param>
    /// <param name="expected">期待する URL。</param>
    [Theory]
    [InlineData("ja-JP", "https://github.com/SystemAzmax/AppRoulette/blob/main/docs/ReleaseNotes_ja.md")]
    [InlineData("en-US", "https://github.com/SystemAzmax/AppRoulette/blob/main/docs/ReleaseNotes.md")]
    public void ReleaseNotesUrl_表示言語_リポジトリのリリースノートを指す(
        string cultureName,
        string expected)
    {
        // Arrange
        using var culture = TestCulture.Use(cultureName);

        // Act
        var url = AppInfoProvider.ReleaseNotesUrl;

        // Assert
        Assert.Equal(expected, url);
    }

    /// <summary>
    /// ほかのアプリの URL が、日本語なら開発者のサイト、
    /// それ以外ならストアの発行元の一覧になることを検証します。
    /// </summary>
    /// <param name="cultureName">表示言語。</param>
    /// <param name="expected">期待する URL。</param>
    [Theory]
    [InlineData("ja-JP", "https://systemazmax.com/apps/")]
    [InlineData("en-US", "https://apps.microsoft.com/search/publisher?name=%E3%81%82%E3%81%9A%E3%81%BE%E5%B1%8B")]
    public void MoreAppsUrl_表示言語_日本語なら開発者のサイトでそれ以外はストアの一覧を指す(
        string cultureName,
        string expected)
    {
        // Arrange
        using var culture = TestCulture.Use(cultureName);

        // Act
        var url = AppInfoProvider.MoreAppsUrl;

        // Assert
        Assert.Equal(expected, url);
    }

    /// <summary>
    /// ストアの一覧の URL の発行元の名前が、Package.appxmanifest の発行元の表示名と
    /// 同じことを検証します。違っていると、アプリの一覧が空になります。
    /// </summary>
    [Fact]
    public void MoreAppsUrl_発行元の名前_マニフェストの発行元の表示名と同じ()
    {
        // Arrange
        using var culture = TestCulture.Use(TestCulture.ENGLISH_CULTURE);
        var publisherName = XDocument.Load(ManifestPath())
            .Descendants()
            .Single(element => element.Name.LocalName == "PublisherDisplayName")
            .Value;

        // Act
        var url = AppInfoProvider.MoreAppsUrl;

        // Assert
        Assert.EndsWith($"?name={Uri.EscapeDataString(publisherName)}", url);
    }

    /// <summary>
    /// 評価の画面の URL が、このアプリのストア ID を指すことを検証します。
    /// </summary>
    [Fact]
    public void StoreReviewUrl_ストアID_このアプリの評価の画面を指す()
    {
        // Act
        var url = AppInfoProvider.StoreReviewUrl;

        // Assert
        Assert.Equal("ms-windows-store://review/?ProductId=9P4KMLNJF8QF", url);
    }

    /// <summary>
    /// テストの実行フォルダーからさかのぼり、パッケージのマニフェストを探します。
    /// </summary>
    /// <returns>Package.appxmanifest のパス。</returns>
    private static string ManifestPath()
    {
        for (var directory = new DirectoryInfo(AppContext.BaseDirectory);
            directory is not null;
            directory = directory.Parent)
        {
            var path = Path.Combine(
                directory.FullName, "AppRoulette (Package)", "Package.appxmanifest");
            if (File.Exists(path))
            {
                return path;
            }
        }

        throw new FileNotFoundException("Package.appxmanifest が見つかりません。");
    }
}
