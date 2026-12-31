using AppRoulette.Resources;
using AppRoulette.Services;
using AppRoulette.Sync;
using CommunityToolkit.Mvvm.ComponentModel;
using System.Collections.ObjectModel;
using System.Globalization;

namespace AppRoulette.ViewModels;

/// <summary>
/// 履歴の 1 行（画面に出すもの）。
/// </summary>
/// <param name="Id">回した結果の ID。</param>
/// <param name="Label">当たった項目名（回したときのもの）。</param>
/// <param name="SpunAtText">
/// 回した日時（この PC の時刻で、表示言語の書き方）。
/// </param>
/// <param name="DeviceText">
/// 回した端末（「この PC」「iPhone」「Windows」など）。
/// 同期の履歴ファイルにあるのは端末の種類だけで、名前は無い。
/// </param>
public sealed record HistoryEntry(
    Guid Id,
    string Label,
    string SpunAtText,
    string DeviceText)
{
    /// <summary>
    /// 画面の行に出している文字を、出している順に並べて返します。
    /// 画面の一覧で、行の読み上げの名前に使われます。
    /// </summary>
    /// <returns>項目名、端末、日時。</returns>
    public override string ToString() =>
        $"{Label}, {DeviceText}, {SpunAtText}";
}

/// <summary>
/// 履歴の画面の状態を持つ ViewModel。
/// この端末で回した結果と、履歴を消した日時を覚え、選択中のリストの履歴を
/// 新しい順に並べます（<c>shared/sync-format.md</c> 2.3、2.4、3.2）。
/// </summary>
public class HistoryViewModel : ObservableObject
{
    private readonly IHistoryRepository? _repository;
    private readonly TimeProvider _timeProvider;

    /// <summary>この端末で回した結果（古い順）。</summary>
    private List<SyncSpinResult> _ownResults = new();

    /// <summary>履歴を消した日時。一度も消していなければ <c>null</c>。</summary>
    private DateTimeOffset? _clearedAt;

    /// <summary>同期フォルダーから読んだ、ほかの端末の履歴ファイル。</summary>
    private IReadOnlyList<SyncHistoryFile> _otherDeviceFiles =
        Array.Empty<SyncHistoryFile>();

    private ObservableCollection<HistoryEntry> _entries = new();

    private bool _hasAnyResults;

    /// <summary>
    /// <see cref="HistoryViewModel"/> を初期化します。
    /// </summary>
    /// <param name="repository">
    /// 履歴を保存する場所。null の場合は保存せず、アプリを閉じると消えます。
    /// </param>
    /// <param name="timeProvider">日時を表示する時間帯を返すもの。</param>
    public HistoryViewModel(
        IHistoryRepository? repository,
        TimeProvider timeProvider)
    {
        _repository = repository;
        _timeProvider = timeProvider;
    }

    /// <summary>
    /// 選択中のリストの履歴（新しい順）を取得します。
    /// </summary>
    public ObservableCollection<HistoryEntry> Entries
    {
        get => _entries;
        private set
        {
            if (SetProperty(ref _entries, value))
            {
                OnPropertyChanged(nameof(HasEntries));
                OnPropertyChanged(nameof(HasNoEntries));
            }
        }
    }

    /// <summary>
    /// 選択中のリストに履歴があるかどうかを取得します。
    /// </summary>
    public bool HasEntries => Entries.Count > 0;

    /// <summary>
    /// 選択中のリストに履歴が無いかどうかを取得します
    /// （「履歴はありません」を出すのに使います）。
    /// </summary>
    public bool HasNoEntries => !HasEntries;

    /// <summary>
    /// どれかのリストに履歴があるかどうかを取得します
    /// （「履歴を消去」はすべてのリストの履歴を消すため、これで使えるかを決めます）。
    /// </summary>
    public bool HasAnyResults
    {
        get => _hasAnyResults;
        private set => SetProperty(ref _hasAnyResults, value);
    }

    /// <summary>
    /// 履歴の件数の決まりを説明する文を取得します。
    /// </summary>
    public string FootnoteText => Text.Format(
        CoreStrings.History_FootnoteFormat,
        SyncMerge.MAX_MERGED_HISTORY_COUNT);

    /// <summary>
    /// この端末で回した結果（古い順）を取得します。
    /// </summary>
    public IReadOnlyList<SyncSpinResult> OwnResults => _ownResults;

    /// <summary>
    /// 履歴を消した日時を取得します。一度も消していなければ <c>null</c>。
    /// </summary>
    public DateTimeOffset? ClearedAt => _clearedAt;

    /// <summary>
    /// この端末で回した結果と、履歴を消した日時を読みます。
    /// </summary>
    public async Task LoadAsync()
    {
        if (_repository is null)
        {
            return;
        }

        _ownResults = (await _repository.GetResultsAsync()).ToList();
        _clearedAt = await _repository.GetClearedAtAsync();
    }

    /// <summary>
    /// 回した結果を追加して保存します。
    /// 自分の結果は 100 件までにし、それより古いものと、
    /// 消したリストの結果は消します（3.2 の 1、3）。
    /// </summary>
    /// <param name="result">回した結果。</param>
    /// <param name="liveRouletteIds">端末の中にあるリストの ID。</param>
    public async Task AddAsync(
        SyncSpinResult result,
        IReadOnlySet<Guid> liveRouletteIds)
    {
        var kept = SyncMerge.OwnHistoryToWrite(
            _ownResults.Append(result),
            _clearedAt,
            liveRouletteIds);
        var keptIds = kept.Select(keptResult => keptResult.Id).ToHashSet();
        var removedIds = _ownResults
            .Select(own => own.Id)
            .Where(id => !keptIds.Contains(id))
            .ToList();

        if (_repository is not null)
        {
            if (keptIds.Contains(result.Id))
            {
                await _repository.AddResultAsync(result);
            }

            await _repository.DeleteResultsAsync(removedIds);
        }

        _ownResults = kept.ToList();
    }

    /// <summary>
    /// 削除したリストの、この端末の結果を消します（3.2 の 3）。
    /// ほかの端末の結果は、画面に出さないだけにします。
    /// </summary>
    /// <param name="rouletteId">削除したリストの ID。</param>
    public async Task RemoveRouletteAsync(Guid rouletteId)
    {
        var removedIds = _ownResults
            .Where(result => result.RouletteId == rouletteId)
            .Select(result => result.Id)
            .ToList();
        if (removedIds.Count == 0)
        {
            return;
        }

        if (_repository is not null)
        {
            await _repository.DeleteResultsAsync(removedIds);
        }

        _ownResults = _ownResults
            .Where(result => result.RouletteId != rouletteId)
            .ToList();
    }

    /// <summary>
    /// すべてのリストの履歴を消します（2.4）。
    /// この端末の結果を消し、履歴を消した日時を覚えます
    /// （同期では、この日時より前のほかの端末の結果も出さなくなります）。
    /// </summary>
    /// <param name="clearedAt">履歴を消した日時。</param>
    public async Task ClearAsync(DateTimeOffset clearedAt)
    {
        if (_repository is not null)
        {
            await _repository.ClearAsync(clearedAt);
        }

        _ownResults = new List<SyncSpinResult>();
        _clearedAt = SyncMerge.LatestClearedAt(_clearedAt, clearedAt);
    }

    /// <summary>
    /// 同期フォルダーから読んだ、ほかの端末の履歴ファイルを覚えます
    /// （画面に出す履歴は <see cref="Refresh"/> で作り直します）。
    /// </summary>
    /// <param name="files">履歴ファイル（自分の ID のファイルが混じっていてもよい）。</param>
    /// <param name="unreadableIds">
    /// 今回だけ開けなかったファイルの、端末の ID。その端末の結果が画面から消えないように、
    /// 前に読んだものを残します。
    /// </param>
    public void SetOtherDeviceFiles(
        IReadOnlyList<SyncHistoryFile> files,
        IReadOnlySet<Guid>? unreadableIds = null)
    {
        _otherDeviceFiles = unreadableIds is null
            ? files
            : files
                .Concat(_otherDeviceFiles
                    .Where(file => unreadableIds.Contains(file.DeviceId)))
                .ToList();
    }

    /// <summary>
    /// 同期フォルダーの、履歴を消した日時を取り込みます（2.4、3.2 の 1）。
    /// 端末の中の日時より新しければ覚え、それより前のこの端末の結果を消します
    /// （同じ時刻の結果は残します）。
    /// </summary>
    /// <param name="clearedAt">同期フォルダーの日時。無ければ <c>null</c>。</param>
    /// <param name="liveRouletteIds">端末の中にあるリストの ID。</param>
    public async Task ApplyClearedAtAsync(
        DateTimeOffset? clearedAt,
        IReadOnlySet<Guid> liveRouletteIds)
    {
        var latest = SyncMerge.LatestClearedAt(_clearedAt, clearedAt);
        if (latest is null
            || (_clearedAt is { } current
                && SyncTimestamp.ToMilliseconds(current)
                    == SyncTimestamp.ToMilliseconds(latest.Value)))
        {
            return;
        }

        var keptIds = SyncMerge
            .OwnHistoryToWrite(_ownResults, latest, liveRouletteIds)
            .Select(result => result.Id)
            .ToHashSet();
        var removed = _ownResults
            .Where(result => !keptIds.Contains(result.Id))
            .ToList();
        if (_repository is not null)
        {
            await _repository.SaveClearedAtAsync(latest.Value);
            await _repository.DeleteResultsAsync(
                removed.Select(result => result.Id).ToList());
        }

        _clearedAt = latest;
        _ownResults = _ownResults.Except(removed).ToList();
    }

    /// <summary>
    /// 履歴を消した日時を忘れます（3.3 の、同期を始めるとき）。
    /// 同期していない間や、前の同期先で消した日時を引き継ぐと、
    /// ほかの端末の履歴まで消してしまうためです。
    /// このあと <see cref="ApplyClearedAtAsync"/> で、同期フォルダーの日時を取り込みます。
    /// </summary>
    public async Task ForgetClearedAtAsync()
    {
        if (_repository is not null)
        {
            await _repository.ForgetClearedAtAsync();
        }

        _clearedAt = null;
    }

    /// <summary>
    /// この端末の結果をすべて捨てます（3.3 の「同期先のデータを使う」）。
    /// 履歴を消した日時は変えません（ほかの端末の履歴は消さないため）。
    /// </summary>
    public async Task DiscardOwnResultsAsync()
    {
        if (_repository is not null)
        {
            await _repository.DeleteResultsAsync(
                _ownResults.Select(result => result.Id).ToList());
        }

        _ownResults = new List<SyncSpinResult>();
    }

    /// <summary>
    /// 同期フォルダーに書く、この端末の履歴ファイルを作ります（3.2 の 1）。
    /// </summary>
    /// <param name="ownDeviceId">この端末の ID。</param>
    /// <param name="liveRouletteIds">端末の中にあるリストの ID。</param>
    /// <returns>この端末の履歴ファイル（結果は古い順、100 件まで）。</returns>
    public SyncHistoryFile CreateOwnFile(
        Guid ownDeviceId,
        IReadOnlySet<Guid> liveRouletteIds) =>
        new(
            ownDeviceId,
            SyncDeviceKind.Windows,
            SyncMerge.OwnHistoryToWrite(
                _ownResults, _clearedAt, liveRouletteIds));

    /// <summary>
    /// 画面に出す履歴を作り直します。
    /// すべてのリストを合わせて新しい順に 100 件までとし（2.3）、
    /// そのうち選択中のリストの結果を並べます。
    /// </summary>
    /// <param name="selectedRouletteId">
    /// 選択中のリストの ID。無ければ <c>null</c>。
    /// </param>
    /// <param name="liveRouletteIds">端末の中にあるリストの ID。</param>
    /// <param name="ownDeviceId">この端末の ID。</param>
    public void Refresh(
        Guid? selectedRouletteId,
        IReadOnlySet<Guid> liveRouletteIds,
        Guid ownDeviceId)
    {
        var merged = SyncMerge.MergedHistory(
            _ownResults,
            _otherDeviceFiles,
            ownDeviceId,
            _clearedAt,
            liveRouletteIds);
        HasAnyResults = merged.Count > 0;

        // 結果の ID から、回した端末の種類を引けるようにする（自分の結果は入れない）
        var otherKinds = new Dictionary<Guid, SyncDeviceKind>();
        foreach (var file in _otherDeviceFiles
            .Where(file => file.DeviceId != ownDeviceId))
        {
            foreach (var result in file.Results)
            {
                otherKinds.TryAdd(result.Id, file.DeviceKind);
            }
        }

        var ownIds = _ownResults.Select(result => result.Id).ToHashSet();
        var culture = CultureInfo.GetCultureInfo(
            AppLanguage.ResourceLanguageTag());
        Entries = new ObservableCollection<HistoryEntry>(merged
            .Where(result => result.RouletteId == selectedRouletteId)
            .Select(result => new HistoryEntry(
                result.Id,
                result.Label,
                FormatSpunAt(result.SpunAt, culture),
                DeviceText(
                    !ownIds.Contains(result.Id)
                    && otherKinds.TryGetValue(result.Id, out var kind)
                        ? kind
                        : null))));
    }

    /// <summary>
    /// 回した端末の名前を返します。
    /// </summary>
    /// <param name="kind">
    /// ほかの端末の種類。この PC で回した結果は <c>null</c>。
    /// </param>
    /// <returns>表示する端末の名前。</returns>
    private static string DeviceText(SyncDeviceKind? kind) => kind switch
    {
        null => CoreStrings.History_Device_ThisPC,
        SyncDeviceKind.Phone => CoreStrings.History_Device_Phone,
        SyncDeviceKind.Pad => CoreStrings.History_Device_Pad,
        SyncDeviceKind.Watch => CoreStrings.History_Device_Watch,
        SyncDeviceKind.Tv => CoreStrings.History_Device_Tv,
        SyncDeviceKind.Web => CoreStrings.History_Device_Web,
        SyncDeviceKind.Mac => CoreStrings.History_Device_Mac,
        _ => CoreStrings.History_Device_Windows,
    };

    /// <summary>
    /// 回した日時を、この PC の時刻にして、表示言語の書き方で表します。
    /// </summary>
    /// <param name="spunAt">回した日時（UTC）。</param>
    /// <param name="culture">表示言語。</param>
    /// <returns>表示する文字列。</returns>
    private string FormatSpunAt(DateTimeOffset spunAt, CultureInfo culture) =>
        TimeZoneInfo.ConvertTime(spunAt, _timeProvider.LocalTimeZone)
            .ToString(CoreStrings.History_TimeFormat, culture);
}
