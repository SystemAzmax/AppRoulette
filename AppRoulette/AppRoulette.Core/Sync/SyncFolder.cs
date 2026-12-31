namespace AppRoulette.Sync;

/// <summary>
/// 同期フォルダー（<c>shared/sync-format.md</c> 2 章）を読み書きします。
/// 決まった名前に合わないファイル（一時ファイル、競合のコピーなど）は読まずに飛ばし、
/// 消しもしません。読めなかったルーレットのファイルは
/// <see cref="SyncRemoteRoulettes.UnreadableIds"/> に入れます（3.1 の 1）。
/// 1 つの同期フォルダーは、同時に 1 か所からだけ使ってください。
/// </summary>
public sealed class SyncFolder
{
    private readonly ISyncFileSystem _fileSystem;

    /// <summary>
    /// 最後に読んだときの、ルーレットの ID ごとのファイル名
    /// （大文字の名前のファイルを書き換える・消すときのため）。
    /// </summary>
    private readonly Dictionary<Guid, string> _rouletteFileNames = new();

    /// <summary>
    /// 同期フォルダーの場所を指定して初期化します。
    /// </summary>
    /// <param name="path">同期フォルダーのパス。</param>
    /// <param name="fileSystem">
    /// ファイルを読み書きする部分。省略するとふつうのフォルダーとして読み書きします。
    /// </param>
    public SyncFolder(string path, ISyncFileSystem? fileSystem = null)
    {
        FolderPath = path;
        _fileSystem = fileSystem ?? new PlainSyncFileSystem();
    }

    /// <summary>同期フォルダーのパス。</summary>
    public string FolderPath { get; }

    private string RoulettesDirectory =>
        Path.Combine(FolderPath, SyncFormat.ROULETTES_DIRECTORY_NAME);

    private string HistoryDirectory =>
        Path.Combine(FolderPath, SyncFormat.HISTORY_DIRECTORY_NAME);

    // ---------------------------------------------------------------
    // format.json（2.1）
    // ---------------------------------------------------------------

    /// <summary>
    /// 同期を始める前に、同期フォルダーとして使えるかを確かめます。
    /// <c>format.json</c> が無ければ作ります。
    /// </summary>
    /// <returns>確かめ終えたときに完了するタスク。</returns>
    /// <exception cref="SyncFormatException">
    /// ほかのアプリのフォルダー、アプリの更新が必要な版、
    /// または <c>format.json</c> が壊れている場合（上書きしない）。
    /// </exception>
    public async Task PrepareAsync()
    {
        var formatPath = Path.Combine(FolderPath, SyncFormat.FORMAT_FILE_NAME);
        var data = await _fileSystem.ReadAsync(formatPath)
            .ConfigureAwait(false);
        if (data is not null)
        {
            SyncFormat.DecodeFolderInfo(data);
            return;
        }

        await _fileSystem.WriteAsync(SyncFormat.EncodeFolderInfo(), formatPath)
            .ConfigureAwait(false);
    }

    // ---------------------------------------------------------------
    // ルーレット（2.2）
    // ---------------------------------------------------------------

    /// <summary>
    /// <c>roulettes/</c> を全部読みます。
    /// </summary>
    /// <returns>読めたものと、読めなかったファイルの ID。</returns>
    /// <exception cref="IOException">フォルダーの中を一覧できない場合。</exception>
    public async Task<SyncRemoteRoulettes> ReadRoulettesAsync()
    {
        var records = new Dictionary<Guid, SyncRouletteRecord>();
        var unreadable = new HashSet<Guid>();
        _rouletteFileNames.Clear();

        var names = (await _fileSystem.GetFileNamesAsync(RoulettesDirectory)
            .ConfigureAwait(false)).ToList();
        names.Sort(StringComparer.Ordinal);
        foreach (var name in names)
        {
            if (SyncFormat.IdFromFileName(name) is not { } id)
            {
                continue;
            }

            _rouletteFileNames.TryAdd(id, name);
            var record = await TryReadRouletteAsync(name).ConfigureAwait(false);
            if (record is null || record.Id != id)
            {
                unreadable.Add(id);
                continue;
            }

            // 大文字・小文字だけが違う名前のファイルが 2 つあれば、新しいほうを読む
            if (records.TryGetValue(id, out var existing)
                && !SyncMerge.PrefersRemote(existing, record))
            {
                continue;
            }

            records[id] = record;
        }

        return new SyncRemoteRoulettes(records.Values, unreadable);
    }

    /// <summary>
    /// ルーレットか削除の記録を書きます。
    /// </summary>
    /// <param name="record">書くもの。</param>
    /// <returns>書き終えたときに完了するタスク。</returns>
    public async Task WriteRouletteAsync(SyncRouletteRecord record)
    {
        var name = RouletteFileName(record.Id);
        await _fileSystem.WriteAsync(
                SyncFormat.EncodeRoulette(record),
                Path.Combine(RoulettesDirectory, name))
            .ConfigureAwait(false);
        _rouletteFileNames[record.Id] = name;
    }

    /// <summary>
    /// ルーレットのファイルを消します（90 日たった削除の記録）。
    /// </summary>
    /// <param name="id">ルーレットの ID。</param>
    /// <returns>消し終えたときに完了するタスク。</returns>
    public async Task RemoveRouletteAsync(Guid id)
    {
        var name = RouletteFileName(id);
        await _fileSystem.RemoveAsync(
                Path.Combine(RoulettesDirectory, name))
            .ConfigureAwait(false);
        _rouletteFileNames.Remove(id);
    }

    // ---------------------------------------------------------------
    // 履歴（2.3、2.4）
    // ---------------------------------------------------------------

    /// <summary>
    /// <c>history/</c> の履歴ファイルを読みます。
    /// 壊れているファイルと、ファイル名と中の端末の ID が違うファイルは飛ばします。
    /// </summary>
    /// <returns>読めた履歴ファイルと、開けなかったファイルの端末の ID。</returns>
    /// <exception cref="IOException">フォルダーの中を一覧できない場合。</exception>
    public async Task<SyncRemoteHistory> ReadHistoryFilesAsync()
    {
        var files = new List<SyncHistoryFile>();
        var unreadable = new HashSet<Guid>();
        var names = (await _fileSystem.GetFileNamesAsync(HistoryDirectory)
            .ConfigureAwait(false)).ToList();
        names.Sort(StringComparer.Ordinal);
        foreach (var name in names)
        {
            if (SyncFormat.IdFromFileName(name) is not { } id)
            {
                continue;
            }

            var (data, isFailed) = await TryReadAsync(
                Path.Combine(HistoryDirectory, name)).ConfigureAwait(false);
            if (isFailed)
            {
                unreadable.Add(id);
            }

            if (data is null)
            {
                continue;
            }

            try
            {
                var file = SyncFormat.DecodeHistory(data);
                if (file.DeviceId == id)
                {
                    files.Add(file);
                }
            }
            catch (SyncFormatException)
            {
                // 壊れている履歴ファイルは飛ばす
            }
        }

        return new SyncRemoteHistory(files, unreadable);
    }

    /// <summary>
    /// 自分の履歴ファイルを書きます。
    /// </summary>
    /// <param name="file">自分の履歴（結果は古い順）。</param>
    /// <returns>書き終えたときに完了するタスク。</returns>
    public Task WriteHistoryAsync(SyncHistoryFile file) =>
        _fileSystem.WriteAsync(
            SyncFormat.EncodeHistory(file),
            Path.Combine(
                HistoryDirectory,
                SyncFormat.FileName(file.DeviceId)));

    /// <summary>
    /// 履歴を消した日時を読みます。
    /// </summary>
    /// <returns>履歴を消した日時と、ファイルを開けたか。</returns>
    public async Task<SyncHistoryCleared> ReadHistoryClearedAsync()
    {
        var (data, isFailed) = await TryReadAsync(
            Path.Combine(FolderPath, SyncFormat.HISTORY_CLEARED_FILE_NAME))
            .ConfigureAwait(false);
        if (data is null)
        {
            return new SyncHistoryCleared(null, IsReadable: !isFailed);
        }

        try
        {
            return new SyncHistoryCleared(
                SyncFormat.DecodeHistoryCleared(data), IsReadable: true);
        }
        catch (SyncFormatException)
        {
            return new SyncHistoryCleared(null, IsReadable: true);
        }
    }

    /// <summary>
    /// 履歴を消した日時を書きます。
    /// </summary>
    /// <param name="clearedAt">履歴を消した日時。</param>
    /// <returns>書き終えたときに完了するタスク。</returns>
    public Task WriteHistoryClearedAsync(DateTimeOffset clearedAt) =>
        _fileSystem.WriteAsync(
            SyncFormat.EncodeHistoryCleared(clearedAt),
            Path.Combine(FolderPath, SyncFormat.HISTORY_CLEARED_FILE_NAME));

    // ---------------------------------------------------------------
    // 内部
    // ---------------------------------------------------------------

    /// <summary>
    /// ルーレットのファイル名を取得します。読んだファイルがあれば、その名前を使います。
    /// </summary>
    /// <param name="id">ルーレットの ID。</param>
    /// <returns>ファイル名。</returns>
    private string RouletteFileName(Guid id) =>
        _rouletteFileNames.TryGetValue(id, out var name)
            ? name
            : SyncFormat.FileName(id);

    /// <summary>
    /// <c>roulettes/</c> のファイルを 1 つ読みます。
    /// </summary>
    /// <param name="name">ファイル名。</param>
    /// <returns>読めたもの。読めなければ <c>null</c>。</returns>
    private async Task<SyncRouletteRecord?> TryReadRouletteAsync(string name)
    {
        var (data, _) = await TryReadAsync(
            Path.Combine(RoulettesDirectory, name)).ConfigureAwait(false);
        if (data is null)
        {
            return null;
        }

        try
        {
            return SyncFormat.DecodeRoulette(data);
        }
        catch (SyncFormatException)
        {
            return null;
        }
    }

    /// <summary>
    /// ファイルを読みます。開けない（同期中など）ときも、例外にせずに知らせます。
    /// </summary>
    /// <param name="path">ファイルのパス。</param>
    /// <returns>
    /// ファイルの中身（無い・開けなければ <c>null</c>）と、開けなかったか。
    /// </returns>
    private async Task<(byte[]? Data, bool IsFailed)> TryReadAsync(string path)
    {
        try
        {
            return (
                await _fileSystem.ReadAsync(path).ConfigureAwait(false),
                false);
        }
        catch (IOException)
        {
            return (null, true);
        }
        catch (UnauthorizedAccessException)
        {
            return (null, true);
        }
    }
}
