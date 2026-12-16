namespace AppRoulette.Sync;

/// <summary>
/// 同期フォルダーのファイルを読めない理由の種類。
/// </summary>
public enum SyncReadErrorKind
{
    /// <summary>
    /// JSON として読めない、または決まりに合わない
    /// （必要なキーが無い、ID や日時が読めない）。
    /// </summary>
    InvalidFormat,

    /// <summary>
    /// 形式の版が新しい（アプリの更新が必要。読まず、上書きもしない）。
    /// </summary>
    NewerFormatVersion,

    /// <summary>
    /// <c>format.json</c> の <c>app</c> が <c>AppRoulette</c> でない
    /// （同期フォルダーとして使わない）。
    /// </summary>
    NotAppRouletteFolder,
}

/// <summary>
/// 同期フォルダーのファイルを読めなかったことを表す例外です。
/// </summary>
public sealed class SyncFormatException : Exception
{
    /// <summary>
    /// 読めない理由を指定して初期化します。
    /// </summary>
    /// <param name="kind">読めない理由の種類。</param>
    /// <param name="message">理由の説明（ログ用）。</param>
    public SyncFormatException(SyncReadErrorKind kind, string message)
        : base(message)
    {
        Kind = kind;
    }

    /// <summary>読めない理由の種類。</summary>
    public SyncReadErrorKind Kind { get; }
}
