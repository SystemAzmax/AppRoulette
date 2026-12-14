using System.Reflection;
using System.Text.Json;
using AppRoulette.Models;
using AppRoulette.Services;
using AppRoulette.Tests.Fakes;
using AppRoulette.ViewModels;

namespace AppRoulette.Tests.Services;

/// <summary>
/// Apple 版と共通のテストケース（TestVectors フォルダの JSON）を、
/// Windows 版のコードで確かめるテスト。
/// 期待値は Windows 版の式で計算されているため、ここで食い違った場合は
/// JSON 側（Apple 版）の期待値が誤っている可能性を先に調べます。
/// </summary>
public class SharedTestVectorTests
{
    /// <summary>扇形の角度の比較で許す誤差（度）。</summary>
    private const double ANGLE_TOLERANCE_DEG = 0.001;

    /// <summary>テストケースの JSON を置くフォルダ名（出力フォルダからの相対パス）。</summary>
    private const string VECTOR_FOLDER = "TestVectors";

    private const string FORMAT_FILE = "roulette-format.json";
    private const string SECTORS_FILE = "sectors.json";
    private const string SELECTION_FILE = "selection.json";
    private const string EXCLUSION_FILE = "exclusion.json";

    /// <summary>
    /// expected.error の値と、<see cref="BackupFormatException"/> のメッセージに含まれる文の対応。
    /// </summary>
    private static readonly IReadOnlyDictionary<string, string> ERROR_MESSAGE_PARTS =
        new Dictionary<string, string>
        {
            ["notAppRouletteBackup"] = "のバックアップファイルではありません",
            ["newerFormatVersion"] = "新しいバージョンの",
            ["invalidFormat"] = "形式が正しくありません",
            ["noGroups"] = "リストがありません",
        };

    public static TheoryData<string> FormatCases => LoadCaseNames(FORMAT_FILE);

    public static TheoryData<string> SectorCases => LoadCaseNames(SECTORS_FILE);

    public static TheoryData<string, int> SelectionCases
    {
        get
        {
            var data = new TheoryData<string, int>();
            foreach (var testCase in LoadCases(SELECTION_FILE))
            {
                foreach (var draw in testCase.GetProperty("expected").EnumerateArray())
                {
                    data.Add(
                        testCase.GetProperty("name").GetString()!,
                        draw.GetProperty("r").GetInt32());
                }
            }

            return data;
        }
    }

    public static TheoryData<string> ExclusionCases => LoadCaseNames(EXCLUSION_FILE);

    // ---------------------------------------------------------------
    // roulette-format.json：バックアップ形式 v1 の読み込み
    // ---------------------------------------------------------------

    /// <summary>
    /// バックアップの JSON を <see cref="BackupSerializer.Deserialize"/> で読み込み、
    /// 期待どおりのリスト一覧になること、または期待どおりの理由で断ることを検証します。
    /// </summary>
    [Theory]
    [MemberData(nameof(FormatCases))]
    public void RouletteFormat_共通ケース_期待どおりに読み込む(string caseName)
    {
        // Arrange
        var testCase = FindCase(FORMAT_FILE, caseName);
        var json = testCase.GetProperty("json").GetRawText();
        var expected = testCase.GetProperty("expected");

        // Act & Assert
        if (expected.TryGetProperty("error", out var error))
        {
            var exception = Assert.Throws<BackupFormatException>(
                () => BackupSerializer.Deserialize(json));
            Assert.Equal(error.GetString(), ClassifyError(exception.Message));
            return;
        }

        var groups = BackupSerializer.Deserialize(json);
        var expectedGroups = expected.GetProperty("groups").EnumerateArray().ToList();
        Assert.Equal(expectedGroups.Count, groups.Count);
        for (var i = 0; i < groups.Count; i++)
        {
            Assert.Equal(
                expectedGroups[i].GetProperty("displayName").GetString(),
                groups[i].DisplayName);
            Assert.Equal(
                expectedGroups[i].GetProperty("excludeOnWin").GetBoolean(),
                groups[i].ExcludeOnWin);
            Assert.Equal(
                ToItemStates(expectedGroups[i].GetProperty("items")),
                ToItemStates(groups[i].Items));
        }
    }

    // ---------------------------------------------------------------
    // sectors.json：扇形の角度
    // ---------------------------------------------------------------

    /// <summary>
    /// 盤面に出す項目（<see cref="MainViewModel.WheelItems"/>）が期待どおりで、
    /// <see cref="MainViewModel.CalcTargetAngle"/> から求めた扇形の真ん中の角度が
    /// centerDeg と一致することを検証します。
    /// 角度は「盤面に出す最初の項目の始まりを 0 度、時計回り」です。
    /// </summary>
    [Theory]
    [MemberData(nameof(SectorCases))]
    public async Task Sectors_共通ケース_扇形の真ん中の角度が一致する(string caseName)
    {
        // Arrange
        var testCase = FindCase(SECTORS_FILE, caseName);
        var expectedSectors = testCase.GetProperty("expected").GetProperty("sectors")
            .EnumerateArray()
            .ToList();
        var sut = await CreateViewModelAsync(new FakeRandomService(0), testCase.GetProperty("items"));

        // Act
        var wheelItems = sut.WheelItems;

        // Assert
        Assert.Equal(
            expectedSectors.Select(sector => sector.GetProperty("name").GetString()),
            wheelItems.Select(item => item.Name));
        for (var i = 0; i < wheelItems.Count; i++)
        {
            var expectedCenter = expectedSectors[i].GetProperty("centerDeg").GetDouble();
            var actualCenter = ToCenterDegrees(MainViewModel.CalcTargetAngle(i, wheelItems));
            Assert.True(
                Math.Abs(expectedCenter - actualCenter) <= ANGLE_TOLERANCE_DEG,
                $"{wheelItems[i].Name}: 期待値 {expectedCenter}, 実際 {actualCenter}");
        }
    }

    // ---------------------------------------------------------------
    // selection.json：重み付き抽選
    // ---------------------------------------------------------------

    /// <summary>
    /// <see cref="RandomService"/> の乱数が r を返したとき、
    /// ルーレットを回した結果の当たりが winner になることを検証します。
    /// 乱数の上限（有効な重みの合計）が totalWeight であることも確かめます。
    /// </summary>
    [Theory]
    [MemberData(nameof(SelectionCases))]
    public async Task Selection_共通ケース_乱数rで期待どおりの項目が当たる(string caseName, int r)
    {
        // Arrange
        var testCase = FindCase(SELECTION_FILE, caseName);
        var expectedWinner = testCase.GetProperty("expected").EnumerateArray()
            .Single(draw => draw.GetProperty("r").GetInt32() == r)
            .GetProperty("winner")
            .GetString();
        var random = new FixedRandom(r);
        var sut = await CreateViewModelAsync(
            CreateRandomService(random),
            testCase.GetProperty("items"));

        // Act
        sut.SpinCommand.Execute(null);

        // Assert
        Assert.Equal(testCase.GetProperty("totalWeight").GetInt32(), random.LastMaxValue);
        Assert.Equal(expectedWinner, sut.WheelItems[sut.SelectedItemIndex].Name);
    }

    // ---------------------------------------------------------------
    // exclusion.json：当たったら除外
    // ---------------------------------------------------------------

    /// <summary>
    /// winner を当てたあと <see cref="MainViewModel.ExcludeWinnerIfNeeded"/> を呼び、
    /// 各項目の有効・無効が期待どおりになることを検証します。
    /// </summary>
    [Theory]
    [MemberData(nameof(ExclusionCases))]
    public async Task Exclusion_共通ケース_当たった項目の有効無効が期待どおりになる(string caseName)
    {
        // Arrange
        var testCase = FindCase(EXCLUSION_FILE, caseName);
        var items = testCase.GetProperty("items");
        var winner = testCase.GetProperty("winner").GetString()!;
        var sut = await CreateViewModelAsync(
            new FakeRandomService(PrecedingEnabledWeight(items, winner)),
            items);
        sut.IsExcludeOnWinEnabled = testCase.GetProperty("excludeOnWin").GetBoolean();
        sut.SpinCommand.Execute(null);
        Assert.Equal(winner, sut.WheelItems[sut.SelectedItemIndex].Name);

        // Act
        sut.ExcludeWinnerIfNeeded();

        // Assert
        var expectedItems = ToItemStates(
            testCase.GetProperty("expected").GetProperty("items"));
        Assert.Equal(expectedItems, ToItemStates(sut.SelectedGroup!.Items));
        Assert.Equal(expectedItems, ToItemStates(sut.EditableItems));
    }

    // ---------------------------------------------------------------
    // 補助
    // ---------------------------------------------------------------

    /// <summary>
    /// テストケースの項目を持つリストを 1 つ目に置いて、<see cref="MainViewModel"/> を初期化します。
    /// </summary>
    private static async Task<MainViewModel> CreateViewModelAsync(
        IRandomService randomService,
        JsonElement items)
    {
        var itemRepository = new FakeItemRepository();
        itemRepository.InitializeWithItems(items.EnumerateArray()
            .Select(item => new Item(
                item.GetProperty("name").GetString()!,
                item.GetProperty("weight").GetInt32(),
                groupId: 1)
            {
                IsEnabled = item.GetProperty("isEnabled").GetBoolean(),
            })
            .ToList());

        var sut = new MainViewModel(
            randomService,
            itemRepository,
            new FakeGroupRepository(),
            new FakeAppSettingsRepository());
        await sut.InitializeCommand.ExecuteAsync(null);

        // テストの前提：読み込んだ項目がテストケースのとおりであること
        Assert.Equal(ToItemStates(items), ToItemStates(sut.SelectedGroup!.Items));
        return sut;
    }

    /// <summary>
    /// 内部の <see cref="Random"/> を差し替えた <see cref="RandomService"/> を作ります。
    /// 製品のコードを変えずに乱数の値を決めるため、リフレクションで private フィールドを置き換えます。
    /// </summary>
    private static RandomService CreateRandomService(Random random)
    {
        var service = new RandomService();
        var field = typeof(RandomService).GetField(
            "_random",
            BindingFlags.Instance | BindingFlags.NonPublic);
        Assert.NotNull(field);
        field.SetValue(service, random);
        return service;
    }

    /// <summary>
    /// 盤面で winner より前にある有効な項目の重みの合計を返します。
    /// 抽選でこの値を引くと winner が当たります。
    /// </summary>
    private static int PrecedingEnabledWeight(JsonElement items, string winner)
    {
        var total = 0;
        foreach (var item in items.EnumerateArray())
        {
            if (item.GetProperty("name").GetString() == winner)
            {
                return total;
            }

            if (item.GetProperty("isEnabled").GetBoolean())
            {
                total += item.GetProperty("weight").GetInt32();
            }
        }

        throw new InvalidOperationException($"winner {winner} が items にありません。");
    }

    /// <summary>
    /// <see cref="MainViewModel.CalcTargetAngle"/> の回転角度（ラジアン）を、
    /// 扇形の真ん中の角度（度、0 以上 360 未満）に直します。
    /// </summary>
    private static double ToCenterDegrees(float targetAngle)
    {
        var degrees = 90.0 - targetAngle * 180.0 / Math.PI;
        degrees %= 360.0;
        return degrees < 0 ? degrees + 360.0 : degrees;
    }

    /// <summary>
    /// <see cref="BackupFormatException"/> のメッセージから、expected.error の種類を判定します。
    /// </summary>
    private static string ClassifyError(string message) =>
        ERROR_MESSAGE_PARTS.Single(pair => message.Contains(pair.Value, StringComparison.Ordinal)).Key;

    private static List<(string Name, int Weight, bool IsEnabled)> ToItemStates(JsonElement items) =>
        items.EnumerateArray()
            .Select(item => (
                item.GetProperty("name").GetString()!,
                item.GetProperty("weight").GetInt32(),
                item.GetProperty("isEnabled").GetBoolean()))
            .ToList();

    private static List<(string Name, int Weight, bool IsEnabled)> ToItemStates(
        IEnumerable<RouletteItem> items) =>
        items.Select(item => (item.Name, item.Weight, item.IsEnabled)).ToList();

    private static TheoryData<string> LoadCaseNames(string fileName)
    {
        var data = new TheoryData<string>();
        foreach (var testCase in LoadCases(fileName))
        {
            data.Add(testCase.GetProperty("name").GetString()!);
        }

        return data;
    }

    private static JsonElement FindCase(string fileName, string caseName) =>
        LoadCases(fileName).Single(testCase => testCase.GetProperty("name").GetString() == caseName);

    private static List<JsonElement> LoadCases(string fileName)
    {
        var path = Path.Combine(AppContext.BaseDirectory, VECTOR_FOLDER, fileName);
        using var document = JsonDocument.Parse(File.ReadAllText(path));
        return document.RootElement.GetProperty("cases")
            .EnumerateArray()
            .Select(testCase => testCase.Clone())
            .ToList();
    }

    /// <summary>
    /// <see cref="Next(int)"/> で常に決まった値を返す <see cref="Random"/>。
    /// 渡された上限も記録します。
    /// </summary>
    private sealed class FixedRandom : Random
    {
        private readonly int _value;

        public FixedRandom(int value)
        {
            _value = value;
        }

        /// <summary>直近の <see cref="Next(int)"/> に渡された上限。</summary>
        public int? LastMaxValue { get; private set; }

        public override int Next(int maxValue)
        {
            LastMaxValue = maxValue;
            return _value;
        }
    }
}
