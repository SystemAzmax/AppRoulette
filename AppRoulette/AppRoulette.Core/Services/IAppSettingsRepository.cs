using AppRoulette.Resources;

namespace AppRoulette.Services;

/// <summary>
/// アプリケーション設定値へのデータアクセスを定義するインターフェースです。
/// 外観（テーマ）と表示の言語も、この PC の設定として保存します（同期しません）。
/// </summary>
public interface IAppSettingsRepository : IAppearanceSettingsStore
{
    /// <summary>
    /// 最後に選択されたグループ ID を非同期で取得します。
    /// </summary>
    /// <returns>グループ ID。未保存の場合は 0。</returns>
    Task<int> GetLastSelectedGroupIdAsync();

    /// <summary>
    /// 最後に選択されたグループ ID を非同期で保存します。
    /// </summary>
    /// <param name="groupId">保存するグループ ID。</param>
    Task SaveLastSelectedGroupIdAsync(int groupId);

    /// <summary>
    /// 初回のテンプレートを入れるかどうかの判定を済ませたかを非同期で取得します。
    /// </summary>
    /// <returns>済ませていれば <c>true</c>。</returns>
    Task<bool> GetInitialSetupDoneAsync();

    /// <summary>
    /// 初回のテンプレートを入れるかどうかの判定を済ませたことを非同期で保存します。
    /// </summary>
    Task SaveInitialSetupDoneAsync();

    /// <summary>
    /// 回すときの効果音を鳴らすかを非同期で取得します。
    /// </summary>
    /// <returns>鳴らす場合は <c>true</c>。保存していない場合も <c>true</c>。</returns>
    Task<bool> GetSoundEffectsEnabledAsync();

    /// <summary>
    /// 回すときの効果音を鳴らすかを非同期で保存します。
    /// </summary>
    /// <param name="isEnabled">鳴らす場合は <c>true</c>。</param>
    Task SaveSoundEffectsEnabledAsync(bool isEnabled);

    /// <summary>
    /// 古い版の同期フォルダー（<c>groups</c>）のお知らせを出したかを非同期で取得します。
    /// </summary>
    /// <returns>出した場合は <c>true</c>。保存していない場合は <c>false</c>。</returns>
    Task<bool> GetLegacySyncNoticeShownAsync();

    /// <summary>
    /// 古い版の同期フォルダー（<c>groups</c>）のお知らせを出したことを非同期で保存します。
    /// </summary>
    Task SaveLegacySyncNoticeShownAsync();
}
