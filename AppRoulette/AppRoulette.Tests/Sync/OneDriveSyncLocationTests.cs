using AppRoulette.Sync;

namespace AppRoulette.Tests.Sync;

/// <summary>
/// <see cref="OneDriveSyncLocation"/> と <see cref="SyncLocationResolver"/> のテスト。
/// OneDrive に見立てた一時フォルダーを使い、本物の OneDrive には触れません。
/// </summary>
public sealed class OneDriveSyncLocationTests : IDisposable
{
    private readonly string _oneDrive = Path.Combine(
        Path.GetTempPath(),
        "AppRouletteTests",
        Guid.NewGuid().ToString("N"));

    /// <summary>OneDrive に見立てた一時フォルダーを作ります。</summary>
    public OneDriveSyncLocationTests() => Directory.CreateDirectory(_oneDrive);

    /// <summary>一時フォルダーを消します。</summary>
    public void Dispose() => Directory.Delete(_oneDrive, recursive: true);

    /// <summary>
    /// 同期のデータがある、アプリのフォルダーを作ります。
    /// </summary>
    /// <param name="parent">OneDrive のすぐ下のフォルダーの名前。</param>
    /// <returns>アプリのフォルダーのパス。</returns>
    private string PutAppFolder(string parent)
    {
        var appFolder = Path.Combine(_oneDrive, parent, "AppRoulette");
        var sync = OneDriveSyncLocation.SyncFolderPath(appFolder);
        Directory.CreateDirectory(sync);
        File.WriteAllBytes(
            Path.Combine(sync, SyncFormat.FORMAT_FILE_NAME),
            SyncFormat.EncodeFolderInfo());
        return appFolder;
    }

    /// <summary>
    /// どこにも同期のデータが無いときは、「Apps」の中に作ることを確かめます。
    /// </summary>
    [Fact]
    public void FindAppFolder_同期のデータが無い場合_Appsを使う()
    {
        Directory.CreateDirectory(Path.Combine(_oneDrive, "写真"));

        var actual = OneDriveSyncLocation.FindAppFolder(_oneDrive, []);

        Assert.Equal(Path.Combine(_oneDrive, "Apps", "AppRoulette"), actual);
    }

    /// <summary>
    /// OneDrive が言語に合わせた名前で作ったフォルダーに同期のデータがあれば、
    /// それを使うことを確かめます。「Apps」にもデータがあるとき（1.4.0 が作ったとき）も同じです。
    /// </summary>
    [Theory]
    [InlineData("アプリ", false)]
    [InlineData("アプリ", true)]
    [InlineData("Apper", false)]
    [InlineData("Apper", true)]
    public void FindAppFolder_別の名前のフォルダーにデータがある場合_それを使う(
        string name,
        bool hasApps)
    {
        var expected = PutAppFolder(name);
        if (hasApps)
        {
            PutAppFolder("Apps");
        }

        var actual = OneDriveSyncLocation.FindAppFolder(_oneDrive, []);

        Assert.Equal(expected, actual);
    }

    /// <summary>
    /// 「Apps」だけにデータがあれば、今までどおり「Apps」を使うことを確かめます。
    /// </summary>
    [Fact]
    public void FindAppFolder_Appsだけにデータがある場合_Appsを使う()
    {
        var expected = PutAppFolder("Apps");
        Directory.CreateDirectory(Path.Combine(_oneDrive, "アプリ", "ほかのアプリ"));

        var actual = OneDriveSyncLocation.FindAppFolder(_oneDrive, []);

        Assert.Equal(expected, actual);
    }

    /// <summary>
    /// 利用者が控えとしてコピーしたフォルダーがあっても、
    /// 「アプリ」があればそれを、無ければ「Apps」を使うことを確かめます。
    /// </summary>
    [Fact]
    public void FindAppFolder_候補が2つ以上ある場合_アプリかAppsを使う()
    {
        PutAppFolder("控え 1");
        PutAppFolder("控え 2");
        var apps = PutAppFolder("Apps");
        Assert.Equal(apps, OneDriveSyncLocation.FindAppFolder(_oneDrive, []));

        var localized = PutAppFolder("アプリ");
        Assert.Equal(localized, OneDriveSyncLocation.FindAppFolder(_oneDrive, []));
    }

    /// <summary>
    /// OneDrive の中に置かれたデスクトップなどは、探す対象にしないことを確かめます。
    /// </summary>
    [Fact]
    public void FindAppFolder_除くフォルダーにデータがある場合_使わない()
    {
        PutAppFolder("デスクトップ");

        var actual = OneDriveSyncLocation.FindAppFolder(
            _oneDrive,
            [Path.Combine(_oneDrive, "デスクトップ") + Path.DirectorySeparatorChar]);

        Assert.Equal(Path.Combine(_oneDrive, "Apps", "AppRoulette"), actual);
    }

    /// <summary>
    /// あとから OneDrive が「アプリ」を届けたら、次に求めたときから替わり、
    /// 名前も伝えることを確かめます。
    /// </summary>
    [Fact]
    public void Resolve_あとからアプリが届いた場合_次から替わる()
    {
        PutAppFolder("Apps");
        var sut = new SyncLocationResolver(() => _oneDrive);
        var before = sut.Resolve(SyncTarget.OneDrive);
        Assert.Same(before.Folder, sut.Resolve(SyncTarget.OneDrive).Folder);

        var localized = PutAppFolder("アプリ");
        var after = sut.Resolve(SyncTarget.OneDrive);

        Assert.Equal("Apps", before.OneDriveFolderName);
        Assert.Equal("アプリ", after.OneDriveFolderName);
        Assert.Equal(
            OneDriveSyncLocation.SyncFolderPath(localized),
            after.Folder!.FolderPath);
    }

    /// <summary>
    /// OneDrive が無いときは、同期フォルダーを返さないことを確かめます。
    /// </summary>
    [Fact]
    public void Resolve_OneDriveが無い場合_わけを返す()
    {
        var missing = Path.Combine(_oneDrive, "無い");

        Assert.Equal(
            SyncLocationIssue.OneDriveNotFound,
            new SyncLocationResolver(() => null).Resolve(SyncTarget.OneDrive).Issue);
        Assert.Equal(
            SyncLocationIssue.OneDriveNotFound,
            new SyncLocationResolver(() => missing).Resolve(SyncTarget.OneDrive).Issue);
    }
}
