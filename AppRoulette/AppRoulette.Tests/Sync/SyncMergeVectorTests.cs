using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using AppRoulette.Sync;

namespace AppRoulette.Tests.Sync;

/// <summary>
/// Apple 版と共通のテストケース <c>sync-merge.json</c>
/// （<c>shared/sync-format.md</c> 5 章）を読み込み、Windows 版の同期のロジックで
/// 同じ結果になることを確かめるテスト。
/// JSON は Apple 版のリポジトリの <c>shared/test-vectors/</c> から写したもので、手で直さない。
/// 期待値は Apple 版の <c>shared/tools/sync_reference.py</c>（参照用の実装）で計算したもの。
/// </summary>
public class SyncMergeVectorTests
{
    /// <summary>テストケースの JSON を置くフォルダ名（出力フォルダからの相対パス）。</summary>
    private const string VECTOR_FOLDER = "TestVectors";

    /// <summary>テストケースのファイル名。</summary>
    private const string FILE_NAME = "sync-merge.json";

    /// <summary>ケースの数の下限（ファイルを読めていることの確認用）。</summary>
    private const int MIN_CASE_COUNT = 30;

    /// <summary>テストケースの <c>mode</c> と、3.3 の合わせ方の対応。</summary>
    private static readonly IReadOnlyDictionary<string, SyncStartMode> START_MODES =
        new Dictionary<string, SyncStartMode>
        {
            ["merge"] = SyncStartMode.Merge,
            ["useRemote"] = SyncStartMode.UseRemote,
            ["useLocal"] = SyncStartMode.UseLocal,
        };

    /// <summary>テストケースの <c>decisions</c> の値と、3.5 の選択の対応。</summary>
    private static readonly IReadOnlyDictionary<string, PendingDecision> DECISIONS =
        new Dictionary<string, PendingDecision>
        {
            ["delete"] = PendingDecision.Delete,
            ["restore"] = PendingDecision.Restore,
        };

    /// <summary>読めない理由の種類と、テストケースの <c>expected.result</c> の対応。</summary>
    private static readonly IReadOnlyDictionary<SyncReadErrorKind, string> FORMAT_RESULTS =
        new Dictionary<SyncReadErrorKind, string>
        {
            [SyncReadErrorKind.NewerFormatVersion] = "newerFormatVersion",
            [SyncReadErrorKind.NotAppRouletteFolder] = "notAppRouletteFolder",
            [SyncReadErrorKind.InvalidFormat] = "invalidFormat",
        };

    public static TheoryData<string> CaseNames
    {
        get
        {
            var data = new TheoryData<string>();
            foreach (var testCase in LoadCases())
            {
                data.Add(testCase.GetProperty("name").GetString()!);
            }

            return data;
        }
    }

    /// <summary>
    /// テストケースのファイルを読めて、名前の重ならないケースがあることを検証します。
    /// </summary>
    [Fact]
    public void SyncMerge_ファイル_読めてケースがある()
    {
        // Arrange
        using var document = JsonDocument.Parse(File.ReadAllText(VectorPath()));
        var names = LoadCases()
            .Select(testCase => testCase.GetProperty("name").GetString())
            .ToList();

        // Assert
        Assert.Equal(1, document.RootElement.GetProperty("version").GetInt32());
        Assert.True(names.Count >= MIN_CASE_COUNT);
        Assert.Equal(names.Count, names.Distinct().Count());
    }

    /// <summary>
    /// ケースの種類（<c>kind</c>）ごとに同期のロジックを動かし、
    /// 期待値と同じ結果になることを検証します。
    /// </summary>
    [Theory]
    [MemberData(nameof(CaseNames))]
    public async Task SyncMerge_共通ケース_期待どおりに合わせる(string caseName)
    {
        var testCase = LoadCases()
            .Single(c => c.GetProperty("name").GetString() == caseName);
        var kind = testCase.GetProperty("kind").GetString();
        switch (kind)
        {
            case "merge":
            case "start":
                await RunMergeAsync(testCase);
                break;
            case "resolve":
                RunResolve(testCase);
                break;
            case "history":
                RunHistory(testCase);
                break;
            case "format":
                RunFormat(testCase);
                break;
            default:
                Assert.Fail($"知らない kind: {kind}");
                break;
        }
    }

    // ---------------------------------------------------------------
    // merge・start（3.1、3.3）
    // ---------------------------------------------------------------

    /// <summary>
    /// <c>remoteFiles</c> を一時フォルダーの <c>roulettes/</c> に書いて同期フォルダーとして読み、
    /// 端末の中と合わせた結果を期待値と比べます。
    /// </summary>
    /// <param name="testCase">テストケース。</param>
    /// <returns>確かめ終えたときに完了するタスク。</returns>
    private static async Task RunMergeAsync(JsonElement testCase)
    {
        var folderPath = Path.Combine(
            Path.GetTempPath(),
            "AppRouletteTests",
            Guid.NewGuid().ToString("N"));
        try
        {
            // Arrange
            var roulettesPath = Path.Combine(
                folderPath,
                SyncFormat.ROULETTES_DIRECTORY_NAME);
            Directory.CreateDirectory(roulettesPath);
            foreach (var file in testCase.GetProperty("remoteFiles").EnumerateObject())
            {
                await File.WriteAllBytesAsync(
                    Path.Combine(roulettesPath, file.Name),
                    Encoding.UTF8.GetBytes(file.Value.GetString()!));
            }

            var remote = await new SyncFolder(folderPath).ReadRoulettesAsync();
            var library = ReadLibrary(testCase.GetProperty("local"));
            var deviceId = ReadGuid(testCase.GetProperty("deviceID"));
            var now = ReadTime(testCase.GetProperty("now"));

            // Act
            SyncMergeResult result;
            if (testCase.GetProperty("kind").GetString() == "start")
            {
                var mode = START_MODES[testCase.GetProperty("mode").GetString()!];
                result = SyncMerge.StartSync(mode, library, remote, deviceId, now);
            }
            else
            {
                var bookkeeping = new SyncBookkeeping
                {
                    SeenIds = ReadGuids(testCase.GetProperty("seenIDs")).ToHashSet(),
                    PendingIds = ReadGuids(testCase.GetProperty("pendingIDs"))
                        .ToHashSet(),
                };
                result = SyncMerge.MergeRoulettes(
                    library, remote, bookkeeping, deviceId, now);
            }

            // Assert
            var expected = testCase.GetProperty("expected");
            AssertResult(expected, result);
            Assert.Equal(
                ReadStrings(expected.GetProperty("seenIDs")),
                IdTexts(result.Bookkeeping.SeenIds));
            Assert.Equal(
                ReadStrings(expected.GetProperty("pendingIDs")),
                IdTexts(result.Bookkeeping.PendingIds));
        }
        finally
        {
            if (Directory.Exists(folderPath))
            {
                Directory.Delete(folderPath, recursive: true);
            }
        }
    }

    // ---------------------------------------------------------------
    // resolve（3.5）
    // ---------------------------------------------------------------

    /// <summary>
    /// 利用者が選んだ結果を反映し、期待値と比べます。
    /// </summary>
    /// <param name="testCase">テストケース。</param>
    private static void RunResolve(JsonElement testCase)
    {
        // Arrange
        var decisions = testCase.GetProperty("decisions")
            .EnumerateObject()
            .ToDictionary(
                property => Guid.Parse(property.Name),
                property => DECISIONS[property.Value.GetString()!]);
        var bookkeeping = new SyncBookkeeping
        {
            PendingIds = ReadGuids(testCase.GetProperty("pendingIDs")).ToHashSet(),
        };

        // Act
        var result = SyncMerge.ResolvePending(
            decisions,
            ReadLibrary(testCase.GetProperty("local")),
            bookkeeping,
            ReadGuid(testCase.GetProperty("deviceID")),
            ReadTime(testCase.GetProperty("now")));

        // Assert
        var expected = testCase.GetProperty("expected");
        AssertResult(expected, result);
        Assert.Equal(
            ReadStrings(expected.GetProperty("pendingIDs")),
            IdTexts(result.Bookkeeping.PendingIds));
    }

    // ---------------------------------------------------------------
    // history（2.3、3.2）
    // ---------------------------------------------------------------

    /// <summary>
    /// 自分の結果とほかの端末の履歴ファイルをまとめ、画面に出す履歴と
    /// 自分の履歴ファイルに書く結果を期待値と比べます。
    /// </summary>
    /// <param name="testCase">テストケース。</param>
    private static void RunHistory(JsonElement testCase)
    {
        // Arrange
        var deviceId = ReadGuid(testCase.GetProperty("deviceID"));
        var own = testCase.GetProperty("ownResults")
            .EnumerateArray()
            .Select(result => new SyncSpinResult(
                ReadGuid(result.GetProperty("id")),
                ReadGuid(result.GetProperty("rouletteID")),
                ReadGuid(result.GetProperty("itemID")),
                result.GetProperty("label").GetString() ?? string.Empty,
                ReadTime(result.GetProperty("spunAt"))))
            .ToList();
        var files = new List<SyncHistoryFile>();
        foreach (var text in testCase.GetProperty("historyFiles").EnumerateArray())
        {
            try
            {
                files.Add(SyncFormat.DecodeHistory(
                    Encoding.UTF8.GetBytes(text.GetString()!)));
            }
            catch (SyncFormatException)
            {
                // 読めない履歴ファイルは飛ばす
            }
        }

        var clearedElement = testCase.GetProperty("clearedAt");
        DateTimeOffset? clearedAt = clearedElement.ValueKind == JsonValueKind.Null
            ? null
            : ReadTime(clearedElement);
        var live = ReadGuids(testCase.GetProperty("liveRouletteIDs")).ToHashSet();
        var expected = testCase.GetProperty("expected");

        // Act
        var merged = SyncMerge.MergedHistory(own, files, deviceId, clearedAt, live);
        var toWrite = SyncMerge.OwnHistoryToWrite(own, clearedAt, live);

        // Assert
        Assert.Equal(
            ReadStrings(expected.GetProperty("merged")),
            merged.Select(result => SyncFormat.IdText(result.Id)).ToList());
        Assert.Equal(
            ReadStrings(expected.GetProperty("ownToWrite")),
            toWrite.Select(result => SyncFormat.IdText(result.Id)).ToList());
    }

    // ---------------------------------------------------------------
    // format（format.json）
    // ---------------------------------------------------------------

    /// <summary>
    /// <c>format.json</c> を読み、同期フォルダーとして使えるかの判定を期待値と比べます。
    /// </summary>
    /// <param name="testCase">テストケース。</param>
    private static void RunFormat(JsonElement testCase)
    {
        // Arrange
        var data = Encoding.UTF8.GetBytes(testCase.GetProperty("text").GetString()!);
        var expected = testCase.GetProperty("expected")
            .GetProperty("result")
            .GetString();

        // Act
        string actual;
        try
        {
            SyncFormat.DecodeFolderInfo(data);
            actual = "ok";
        }
        catch (SyncFormatException ex)
        {
            actual = FORMAT_RESULTS[ex.Kind];
        }

        // Assert
        Assert.Equal(expected, actual);
    }

    // ---------------------------------------------------------------
    // 比べる
    // ---------------------------------------------------------------

    /// <summary>
    /// 合わせた結果のうち、ルーレット、削除の記録、書くファイル、消すファイル、
    /// 端末の中から消した ID を期待値と比べます。
    /// ルーレットは、期待値を 2.8 の決まりで読んだ内容で比べます。
    /// 書くファイルは、書いた中身（キー名、小文字の UUID、ミリ秒までの日時）も比べます。
    /// </summary>
    /// <param name="expected">期待値。</param>
    /// <param name="result">合わせた結果。</param>
    private static void AssertResult(JsonElement expected, SyncMergeResult result)
    {
        Assert.Equal(
            ReadRecordTexts(expected.GetProperty("localRoulettes")),
            EncodeTexts(result.Library.Roulettes));
        Assert.Equal(
            ReadRecordTexts(expected.GetProperty("localDeleted")),
            EncodeTexts(result.Library.DeletedRoulettes));

        var expectedWrites = expected.GetProperty("writes");
        Assert.Equal(ReadRecordTexts(expectedWrites), EncodeTexts(result.Writes));
        var wantedFiles = expectedWrites.EnumerateArray().ToList();
        Assert.Equal(wantedFiles.Count, result.Writes.Count);
        for (var i = 0; i < wantedFiles.Count; i++)
        {
            var written = JsonNode.Parse(SyncFormat.EncodeRoulette(result.Writes[i]));
            var wanted = JsonNode.Parse(wantedFiles[i].GetRawText());
            Assert.True(
                JsonNode.DeepEquals(written, wanted),
                $"書いた中身が違う: {written?.ToJsonString()} と {wanted?.ToJsonString()}");
        }

        Assert.Equal(
            ReadStrings(expected.GetProperty("removals")),
            result.Removals.Select(SyncFormat.IdText).ToList());
        Assert.Equal(
            ReadStrings(expected.GetProperty("removedRouletteIDs")),
            IdTexts(result.RemovedRouletteIds));
    }

    // ---------------------------------------------------------------
    // 読み取り
    // ---------------------------------------------------------------

    /// <summary>
    /// 同期のファイルと同じ形のオブジェクトの一覧を読み、端末の中のものにします。
    /// </summary>
    /// <param name="value">オブジェクトの一覧。</param>
    /// <returns>ルーレットと削除の記録。</returns>
    private static SyncLibrary ReadLibrary(JsonElement value)
    {
        var library = new SyncLibrary();
        foreach (var element in value.EnumerateArray())
        {
            switch (DecodeRecord(element))
            {
                case SyncRoulette roulette:
                    library.Roulettes.Add(roulette);
                    break;
                case SyncDeletedRoulette deleted:
                    library.DeletedRoulettes.Add(deleted);
                    break;
            }
        }

        return library;
    }

    /// <summary>
    /// 期待値のオブジェクトの一覧を 2.8 の決まりで読み、書いたときの中身にします。
    /// </summary>
    /// <param name="value">オブジェクトの一覧。</param>
    /// <returns>書いたときの中身の一覧。</returns>
    private static List<string> ReadRecordTexts(JsonElement value) =>
        EncodeTexts(value.EnumerateArray().Select(DecodeRecord));

    /// <summary>
    /// ルーレットか削除の記録の一覧を、書いたときの中身にします。
    /// </summary>
    /// <param name="records">ルーレットか削除の記録。</param>
    /// <returns>書いたときの中身の一覧。</returns>
    private static List<string> EncodeTexts(IEnumerable<SyncRouletteRecord> records) =>
        records
            .Select(record => Encoding.UTF8.GetString(SyncFormat.EncodeRoulette(record)))
            .ToList();

    /// <summary>
    /// 同期のファイルと同じ形のオブジェクトを読みます。
    /// </summary>
    /// <param name="element">オブジェクト。</param>
    /// <returns>ルーレットか削除の記録。</returns>
    private static SyncRouletteRecord DecodeRecord(JsonElement element) =>
        SyncFormat.DecodeRoulette(Encoding.UTF8.GetBytes(element.GetRawText()));

    /// <summary>
    /// UUID を読みます。
    /// </summary>
    /// <param name="value">UUID の文字列。</param>
    /// <returns>UUID。</returns>
    private static Guid ReadGuid(JsonElement value) => Guid.Parse(value.GetString()!);

    /// <summary>
    /// UUID の一覧を読みます。
    /// </summary>
    /// <param name="value">UUID の文字列の一覧。</param>
    /// <returns>UUID の一覧。</returns>
    private static List<Guid> ReadGuids(JsonElement value) =>
        value.EnumerateArray().Select(ReadGuid).ToList();

    /// <summary>
    /// 日時を読みます。
    /// </summary>
    /// <param name="value">日時の文字列。</param>
    /// <returns>日時。</returns>
    private static DateTimeOffset ReadTime(JsonElement value)
    {
        Assert.True(SyncTimestamp.TryParse(value.GetString(), out var time));
        return time;
    }

    /// <summary>
    /// 文字列の一覧を読みます。
    /// </summary>
    /// <param name="value">文字列の一覧。</param>
    /// <returns>文字列の一覧。</returns>
    private static List<string> ReadStrings(JsonElement value) =>
        value.EnumerateArray().Select(element => element.GetString()!).ToList();

    /// <summary>
    /// ID の集まりを、小文字の文字列の順に並べた一覧にします。
    /// </summary>
    /// <param name="ids">ID の集まり。</param>
    /// <returns>小文字の文字列の一覧。</returns>
    private static List<string> IdTexts(IEnumerable<Guid> ids) =>
        ids.Select(SyncFormat.IdText).OrderBy(id => id, StringComparer.Ordinal).ToList();

    /// <summary>
    /// テストケースのファイルのパスを取得します。
    /// </summary>
    /// <returns>ファイルのパス。</returns>
    private static string VectorPath() =>
        Path.Combine(AppContext.BaseDirectory, VECTOR_FOLDER, FILE_NAME);

    /// <summary>
    /// テストケースの一覧を読みます。
    /// </summary>
    /// <returns>テストケースの一覧。</returns>
    private static List<JsonElement> LoadCases()
    {
        using var document = JsonDocument.Parse(File.ReadAllText(VectorPath()));
        return document.RootElement.GetProperty("cases")
            .EnumerateArray()
            .Select(testCase => testCase.Clone())
            .ToList();
    }
}
