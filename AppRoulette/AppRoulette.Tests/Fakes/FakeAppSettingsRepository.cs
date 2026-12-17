using AppRoulette.Resources;
using AppRoulette.Services;

namespace AppRoulette.Tests.Fakes;

/// <summary>
/// テスト用の <see cref="IAppSettingsRepository"/> フェイク実装です。
/// </summary>
internal class FakeAppSettingsRepository : IAppSettingsRepository
{
    /// <summary>
    /// 最後に保存されたグループIDを取得または設定します。
    /// </summary>
    public int LastSavedGroupId { get; set; }

    /// <summary>
    /// GetLastSelectedGroupIdAsync() が呼び出された回数を取得します。
    /// </summary>
    public int GetLastSelectedGroupIdCallCount { get; private set; }

    /// <summary>
    /// SaveLastSelectedGroupIdAsync() が呼び出された回数を取得します。
    /// </summary>
    public int SaveLastSelectedGroupIdCallCount { get; private set; }

    /// <summary>
    /// 保存されたグループIDを返します。呼び出し回数をカウントします。
    /// </summary>
    /// <returns><see cref="LastSavedGroupId"/> の値。</returns>
    public Task<int> GetLastSelectedGroupIdAsync()
    {
        GetLastSelectedGroupIdCallCount++;
        return Task.FromResult(LastSavedGroupId);
    }

    /// <summary>
    /// グループIDを記録します。呼び出し回数をカウントします。
    /// </summary>
    /// <param name="groupId">保存するグループID。</param>
    public Task SaveLastSelectedGroupIdAsync(int groupId)
    {
        SaveLastSelectedGroupIdCallCount++;
        LastSavedGroupId = groupId;
        return Task.CompletedTask;
    }

    /// <summary>
    /// 初回のテンプレートを入れるかどうかの判定を済ませたかを取得または設定します。
    /// </summary>
    public bool InitialSetupDone { get; set; }

    /// <summary>
    /// 初回の判定を済ませたかを返します。
    /// </summary>
    /// <returns><see cref="InitialSetupDone"/> の値。</returns>
    public Task<bool> GetInitialSetupDoneAsync() =>
        Task.FromResult(InitialSetupDone);

    /// <summary>
    /// 初回の判定を済ませたことを記録します。
    /// </summary>
    public Task SaveInitialSetupDoneAsync()
    {
        InitialSetupDone = true;
        return Task.CompletedTask;
    }

    /// <summary>
    /// 効果音を鳴らすかの設定を取得または設定します。既定は <c>true</c>。
    /// </summary>
    public bool SoundEffectsEnabled { get; set; } = true;

    /// <summary>
    /// SaveSoundEffectsEnabledAsync() が呼び出された回数を取得します。
    /// </summary>
    public int SaveSoundEffectsEnabledCallCount { get; private set; }

    /// <summary>
    /// 効果音の設定を読むときに失敗させるかを取得または設定します。
    /// </summary>
    public bool ShouldFailOnLoadSoundEffects { get; set; }

    /// <summary>
    /// 効果音を鳴らすかの設定を返します。
    /// </summary>
    /// <returns><see cref="SoundEffectsEnabled"/> の値。</returns>
    public Task<bool> GetSoundEffectsEnabledAsync() =>
        ShouldFailOnLoadSoundEffects
            ? Task.FromException<bool>(new IOException("テスト用の読み込み失敗"))
            : Task.FromResult(SoundEffectsEnabled);

    /// <summary>
    /// 効果音を鳴らすかの設定を記録します。呼び出し回数をカウントします。
    /// </summary>
    /// <param name="isEnabled">鳴らす場合は <c>true</c>。</param>
    public Task SaveSoundEffectsEnabledAsync(bool isEnabled)
    {
        SaveSoundEffectsEnabledCallCount++;
        SoundEffectsEnabled = isEnabled;
        return Task.CompletedTask;
    }

    /// <summary>
    /// 古い版の同期フォルダーのお知らせを出したかを取得または設定します。
    /// </summary>
    public bool LegacySyncNoticeShown { get; set; }

    /// <summary>
    /// 古い版の同期フォルダーのお知らせを出したかを返します。
    /// </summary>
    /// <returns><see cref="LegacySyncNoticeShown"/> の値。</returns>
    public Task<bool> GetLegacySyncNoticeShownAsync() =>
        Task.FromResult(LegacySyncNoticeShown);

    /// <summary>
    /// 古い版の同期フォルダーのお知らせを出したことを記録します。
    /// </summary>
    public Task SaveLegacySyncNoticeShownAsync()
    {
        LegacySyncNoticeShown = true;
        return Task.CompletedTask;
    }

    /// <summary>
    /// 外観（テーマ）を取得または設定します。既定は Windows に合わせる。
    /// </summary>
    public AppTheme Theme { get; set; }

    /// <summary>
    /// SaveThemeAsync() が呼び出された回数を取得します。
    /// </summary>
    public int SaveThemeCallCount { get; private set; }

    /// <summary>
    /// 表示の言語を取得または設定します。既定は Windows に合わせる（null）。
    /// </summary>
    public string? DisplayLanguage { get; set; }

    /// <summary>
    /// SaveDisplayLanguageAsync() が呼び出された回数を取得します。
    /// </summary>
    public int SaveDisplayLanguageCallCount { get; private set; }

    /// <summary>
    /// 外観（テーマ）を返します。
    /// </summary>
    /// <returns><see cref="Theme"/> の値。</returns>
    public Task<AppTheme> GetThemeAsync() => Task.FromResult(Theme);

    /// <summary>
    /// 外観（テーマ）を記録します。呼び出し回数をカウントします。
    /// </summary>
    /// <param name="theme">テーマ。</param>
    public Task SaveThemeAsync(AppTheme theme)
    {
        SaveThemeCallCount++;
        Theme = theme;
        return Task.CompletedTask;
    }

    /// <summary>
    /// 表示の言語を返します。
    /// </summary>
    /// <returns><see cref="DisplayLanguage"/> の値。</returns>
    public Task<string?> GetDisplayLanguageAsync() =>
        Task.FromResult(DisplayLanguage);

    /// <summary>
    /// 表示の言語を記録します。呼び出し回数をカウントします。
    /// </summary>
    /// <param name="language">言語タグ。Windows に合わせる場合は null。</param>
    public Task SaveDisplayLanguageAsync(string? language)
    {
        SaveDisplayLanguageCallCount++;
        DisplayLanguage = language;
        return Task.CompletedTask;
    }
}
