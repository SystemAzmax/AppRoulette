using System.Text;
using AppRoulette.Sync;

namespace AppRoulette.Tests.Sync;

/// <summary>
/// 同期形式 v1 のファイルの読み書き（<see cref="SyncFormat"/>、<see cref="SyncTimestamp"/>）
/// のうち、共通テストケースで確かめていない細かい決まり（2.7、2.8）のテスト。
/// </summary>
public class SyncFormatTests
{
    private const string ROULETTE_ID = "5f0c3b8e-2a41-4c7e-9a43-0e1f7f6d2b10";
    private const string ITEM_ID_1 = "b0c1d2e3-f405-4617-8829-3a4b5c6d7e8f";
    private const string ITEM_ID_2 = "c0c1d2e3-f405-4617-8829-3a4b5c6d7e8f";
    private const string DEVICE_ID = "9d3e0a52-71b4-4f1e-8c55-2c6f0b9a1e37";

    /// <summary>
    /// 日時の小数の秒が無い・3 桁より多い・時差が付いているときも読み、
    /// ミリ秒より細かい値は切り捨てることを検証します。
    /// </summary>
    [Theory]
    [InlineData("2026-12-16T03:00:00Z", "2026-12-16T03:00:00.000Z")]
    [InlineData("2026-12-16T03:00:00.1Z", "2026-12-16T03:00:00.100Z")]
    [InlineData("2026-12-16T03:00:00.123987Z", "2026-12-16T03:00:00.123Z")]
    [InlineData("2026-12-16T12:00:00.500+09:00", "2026-12-16T03:00:00.500Z")]
    [InlineData("2026-12-15T22:30:00-04:30", "2026-12-16T03:00:00.000Z")]
    public void TryParse_いろいろな書き方_ミリ秒までのUTCで読む(
        string text,
        string expected)
    {
        // Act
        var parsed = SyncTimestamp.TryParse(text, out var time);

        // Assert
        Assert.True(parsed);
        Assert.Equal(expected, SyncTimestamp.Format(time));
    }

    /// <summary>
    /// 日時として正しくない文字列は読めないことを検証します。
    /// </summary>
    [Theory]
    [InlineData("2026-13-01T00:00:00.000Z")]
    [InlineData("2026-12-16 03:00:00Z")]
    [InlineData("2026-12-16T03:00:00")]
    [InlineData("")]
    public void TryParse_正しくない日時_読めない(string text)
    {
        // Act & Assert
        Assert.False(SyncTimestamp.TryParse(text, out _));
    }

    /// <summary>
    /// ルーレットを書くと、UTF-8（BOM なし）、LF の改行で、
    /// 小文字の UUID とミリ秒までの日時になり、日本語をエスケープしないことを検証します。
    /// </summary>
    [Fact]
    public void EncodeRoulette_書いた中身_決まりどおりの形()
    {
        // Arrange
        var roulette = new SyncRoulette
        {
            Id = Guid.Parse(ROULETTE_ID.ToUpperInvariant()),
            Name = "今日のランチ",
            Items = new[] { new SyncRouletteItem(Guid.Parse(ITEM_ID_1), "カレー", 3, true) },
            CreatedAt = DateTimeOffset.Parse("2026-12-16T03:00:00.1239Z"),
            UpdatedAt = DateTimeOffset.Parse("2026-12-16T03:10:00Z"),
            UpdatedBy = Guid.Parse(DEVICE_ID),
        };

        // Act
        var data = SyncFormat.EncodeRoulette(roulette);
        var text = Encoding.UTF8.GetString(data);

        // Assert
        Assert.False(data.AsSpan().StartsWith(new byte[] { 0xEF, 0xBB, 0xBF }));
        Assert.DoesNotContain("\r", text);
        Assert.EndsWith("}\n", text);
        Assert.Contains($"\"id\": \"{ROULETTE_ID}\"", text);
        Assert.Contains("\"name\": \"今日のランチ\"", text);
        Assert.Contains("\"createdAt\": \"2026-12-16T03:00:00.123Z\"", text);
        Assert.Contains("\"deletedAt\": null", text);
    }

    /// <summary>
    /// BOM と大文字のキー・UUID があっても読み、項目の重みの小数・範囲外、
    /// 空の項目、同じ ID の項目を決まりどおりに扱うことを検証します。
    /// </summary>
    [Fact]
    public void DecodeRoulette_細かい決まり_決まりどおりに読む()
    {
        // Arrange
        var json = $$"""
            {
              "FormatVersion": 1, "ID": "{{ROULETTE_ID.ToUpperInvariant()}}",
              "Name": "  ", "UpdatedAt": "2026-12-16T03:10:00.000Z",
              "Items": [
                { "id": "{{ITEM_ID_1}}", "label": " A ", "weight": 2.7 },
                { "id": "{{ITEM_ID_1}}", "label": "同じ ID", "weight": 1 },
                { "id": "{{ITEM_ID_2}}", "label": "B", "weight": 9, "isEnabled": false },
                { "label": "   " }
              ]
            }
            """;
        var data = new byte[] { 0xEF, 0xBB, 0xBF }
            .Concat(Encoding.UTF8.GetBytes(json))
            .ToArray();

        // Act
        var roulette = Assert.IsType<SyncRoulette>(SyncFormat.DecodeRoulette(data));

        // Assert
        Assert.Equal(Guid.Parse(ROULETTE_ID), roulette.Id);
        Assert.Equal(SyncFormat.DEFAULT_ROULETTE_NAME, roulette.Name);
        Assert.Equal(roulette.UpdatedAt, roulette.CreatedAt);
        Assert.Null(roulette.UpdatedBy);
        Assert.Equal(
            [("A", 2, true), ("B", 5, false)],
            roulette.Items.Select(i => (i.Label, i.Weight, i.IsEnabled)).ToList());
    }

    /// <summary>
    /// 項目の ID が無いファイルと、形式の版が新しいファイルは読めないことを検証します。
    /// </summary>
    [Theory]
    [InlineData(
        "{ \"formatVersion\": 1, \"id\": \"" + ROULETTE_ID + "\", "
            + "\"updatedAt\": \"2026-12-16T03:10:00.000Z\", "
            + "\"items\": [ { \"label\": \"A\" } ] }",
        SyncReadErrorKind.InvalidFormat)]
    [InlineData(
        "{ \"formatVersion\": 2, \"id\": \"" + ROULETTE_ID + "\", "
            + "\"updatedAt\": \"2026-12-16T03:10:00.000Z\" }",
        SyncReadErrorKind.NewerFormatVersion)]
    [InlineData("[]", SyncReadErrorKind.InvalidFormat)]
    public void DecodeRoulette_読めないファイル_理由を付けて断る(
        string json,
        SyncReadErrorKind expected)
    {
        // Act
        var ex = Assert.Throws<SyncFormatException>(
            () => SyncFormat.DecodeRoulette(Encoding.UTF8.GetBytes(json)));

        // Assert
        Assert.Equal(expected, ex.Kind);
    }

    /// <summary>
    /// 履歴ファイルの <c>deviceKind</c> を端末の種類として読み、
    /// 知らない値（今後足す <c>mac</c> など）や無い値は <c>phone</c> として読むことを検証します（2.3）。
    /// </summary>
    /// <param name="kindJson">ファイルに書く <c>deviceKind</c> の値（JSON）。無い場合は <c>null</c>。</param>
    /// <param name="expected">期待する端末の種類。</param>
    [Theory]
    [InlineData("\"phone\"", SyncDeviceKind.Phone)]
    [InlineData("\"pad\"", SyncDeviceKind.Pad)]
    [InlineData("\"watch\"", SyncDeviceKind.Watch)]
    [InlineData("\"tv\"", SyncDeviceKind.Tv)]
    [InlineData("\"windows\"", SyncDeviceKind.Windows)]
    [InlineData("\"web\"", SyncDeviceKind.Web)]
    [InlineData("\"mac\"", SyncDeviceKind.Mac)]
    [InlineData("\"TV\"", SyncDeviceKind.Tv)]
    [InlineData("\"car\"", SyncDeviceKind.Phone)]
    [InlineData("\"\"", SyncDeviceKind.Phone)]
    [InlineData(null, SyncDeviceKind.Phone)]
    public void DecodeHistory_deviceKind_端末の種類として読む(
        string? kindJson,
        SyncDeviceKind expected)
    {
        // Arrange
        var kindMember = kindJson is null ? string.Empty : $"\"deviceKind\": {kindJson}, ";
        var json = $$"""
            {
              "formatVersion": 1, "deviceID": "{{DEVICE_ID}}", {{kindMember}}
              "results": [
                { "id": "{{ITEM_ID_2}}", "rouletteID": "{{ROULETTE_ID}}",
                  "itemID": "{{ITEM_ID_1}}", "label": "A",
                  "spunAt": "2026-12-21T12:33:35.947Z" }
              ]
            }
            """;

        // Act
        var file = SyncFormat.DecodeHistory(Encoding.UTF8.GetBytes(json));

        // Assert
        Assert.Equal(Guid.Parse(DEVICE_ID), file.DeviceId);
        Assert.Equal(expected, file.DeviceKind);
        Assert.Single(file.Results);
    }

    /// <summary>
    /// 決まった名前（UUID.json）のファイルだけ ID を返し、
    /// 一時ファイルや競合のコピーは飛ばすことを検証します。
    /// </summary>
    [Theory]
    [InlineData(ROULETTE_ID + ".json", true)]
    [InlineData("5F0C3B8E-2A41-4C7E-9A43-0E1F7F6D2B10.JSON", true)]
    [InlineData("." + ROULETTE_ID + ".json.0123.tmp", false)]
    [InlineData(ROULETTE_ID + "-DESKTOP-PC.json", false)]
    [InlineData("readme.txt", false)]
    public void IdFromFileName_ファイル名_決まった名前だけ読む(
        string name,
        bool expected)
    {
        // Act
        var id = SyncFormat.IdFromFileName(name);

        // Assert
        Assert.Equal(expected, id == Guid.Parse(ROULETTE_ID));
    }
}
