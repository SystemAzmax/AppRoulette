namespace AppRoulette.Sync;

/// <summary>
/// 同期フォルダーのファイルを読み書きする部分。
/// テストや、OneDrive 以外の同期先で差し替えられるようにします。
/// </summary>
public interface ISyncFileSystem
{
    /// <summary>
    /// フォルダーの中のファイル名を取得します。
    /// </summary>
    /// <param name="directory">フォルダーのパス。</param>
    /// <returns>ファイル名。フォルダーが無ければ空。</returns>
    Task<IReadOnlyList<string>> GetFileNamesAsync(string directory);

    /// <summary>
    /// ファイルの中身を読みます。
    /// </summary>
    /// <param name="path">ファイルのパス。</param>
    /// <returns>ファイルの中身。無ければ <c>null</c>。</returns>
    Task<byte[]?> ReadAsync(string path);

    /// <summary>
    /// ファイルを書きます。途中のファイルをほかの端末が読まないよう、
    /// 同じフォルダーに <c>.</c> で始まる一時ファイルを書いてから名前を変えます。
    /// フォルダーが無ければ作ります。
    /// </summary>
    /// <param name="data">ファイルの中身。</param>
    /// <param name="path">ファイルのパス。</param>
    /// <returns>書き終えたときに完了するタスク。</returns>
    Task WriteAsync(byte[] data, string path);

    /// <summary>
    /// ファイルを消します。無ければ何もしません。
    /// </summary>
    /// <param name="path">ファイルのパス。</param>
    /// <returns>消し終えたときに完了するタスク。</returns>
    Task RemoveAsync(string path);
}
