namespace AppRoulette.Sync;

/// <summary>
/// ふつうのフォルダー（OneDrive が同期するフォルダーなど）を読み書きします。
/// </summary>
public sealed class PlainSyncFileSystem : ISyncFileSystem
{
    /// <summary>一時ファイルの名前の先頭（ほかの端末が読まずに飛ばす）。</summary>
    private const string TEMPORARY_PREFIX = ".";

    /// <summary>一時ファイルの名前の末尾。</summary>
    private const string TEMPORARY_SUFFIX = ".tmp";

    /// <summary>
    /// フォルダーの中のファイル名を取得します。
    /// </summary>
    /// <param name="directory">フォルダーのパス。</param>
    /// <returns>ファイル名。フォルダーが無ければ空。</returns>
    public Task<IReadOnlyList<string>> GetFileNamesAsync(string directory)
    {
        if (!Directory.Exists(directory))
        {
            return Task.FromResult<IReadOnlyList<string>>([]);
        }

        IReadOnlyList<string> names = Directory
            .EnumerateFiles(directory)
            .Select(Path.GetFileName)
            .OfType<string>()
            .ToList();
        return Task.FromResult(names);
    }

    /// <summary>
    /// ファイルの中身を読みます。
    /// </summary>
    /// <param name="path">ファイルのパス。</param>
    /// <returns>ファイルの中身。無ければ <c>null</c>。</returns>
    public async Task<byte[]?> ReadAsync(string path)
    {
        if (!File.Exists(path))
        {
            return null;
        }

        return await File.ReadAllBytesAsync(path).ConfigureAwait(false);
    }

    /// <summary>
    /// 一時ファイルに書いてから名前を変えて、ファイルを書きます。
    /// </summary>
    /// <param name="data">ファイルの中身。</param>
    /// <param name="path">ファイルのパス。</param>
    /// <returns>書き終えたときに完了するタスク。</returns>
    public async Task WriteAsync(byte[] data, string path)
    {
        var directory = Path.GetDirectoryName(path)
            ?? throw new ArgumentException("フォルダーが分からないパスです。", nameof(path));
        Directory.CreateDirectory(directory);

        var temporary = Path.Combine(
            directory,
            TEMPORARY_PREFIX
                + Path.GetFileName(path)
                + "."
                + Guid.NewGuid().ToString("N")
                + TEMPORARY_SUFFIX);
        try
        {
            await File.WriteAllBytesAsync(temporary, data)
                .ConfigureAwait(false);
            File.Move(temporary, path, overwrite: true);
        }
        catch
        {
            TryDelete(temporary);
            throw;
        }
    }

    /// <summary>
    /// ファイルを消します。無ければ何もしません。
    /// </summary>
    /// <param name="path">ファイルのパス。</param>
    /// <returns>完了したタスク。</returns>
    public Task RemoveAsync(string path)
    {
        if (File.Exists(path))
        {
            File.Delete(path);
        }

        return Task.CompletedTask;
    }

    /// <summary>
    /// 書きかけの一時ファイルを、できれば消します。
    /// </summary>
    /// <param name="path">一時ファイルのパス。</param>
    private static void TryDelete(string path)
    {
        try
        {
            File.Delete(path);
        }
        catch (IOException)
        {
            // 消せなくても、名前が決まりに合わないので読まれない
        }
        catch (UnauthorizedAccessException)
        {
            // 同上
        }
    }
}
