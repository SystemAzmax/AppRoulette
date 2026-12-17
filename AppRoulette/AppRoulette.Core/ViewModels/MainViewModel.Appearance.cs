using AppRoulette.Resources;
using AppRoulette.Services;

namespace AppRoulette.ViewModels;

/// <summary>
/// 外観（テーマ）と表示の言語の設定。
/// どちらもこの PC の設定として保存し、ほかの端末とは同期しません。
/// </summary>
/// <remarks>
/// テーマはすぐに画面へ反映します（反映は画面の側で行います）。
/// 表示の言語は、途中で切り替えると言語が混ざるため、次の起動から反映します。
/// </remarks>
public partial class MainViewModel
{
    /// <summary>外観（テーマ）。</summary>
    private AppTheme _theme;

    /// <summary>選んだ表示の言語。Windows に合わせるときは <c>null</c>。</summary>
    private string? _displayLanguage;

    /// <summary>
    /// 起動したときに読んだ表示の言語（今の画面に使っている言語）。
    /// </summary>
    private string? _appliedDisplayLanguage;

    /// <summary>外観と表示の言語の設定を読み終えたか。</summary>
    private bool _isAppearanceLoaded;

    /// <summary>
    /// 外観（テーマ）を取得または設定します。変えたときは保存します。
    /// </summary>
    public AppTheme Theme
    {
        get => _theme;
        set
        {
            if (SetProperty(ref _theme, value) && _isAppearanceLoaded)
            {
                _ = SaveThemeSafelyAsync(value);
            }
        }
    }

    /// <summary>
    /// 表示の言語を取得または設定します。変えたときは保存します。
    /// 選べない言語は、Windows の設定に合わせる（<c>null</c>）とみなします。
    /// </summary>
    public string? DisplayLanguage
    {
        get => _displayLanguage;
        set
        {
            var language = AppAppearance.NormalizeLanguage(value);
            if (!SetProperty(ref _displayLanguage, language))
            {
                return;
            }

            OnPropertyChanged(nameof(IsLanguageRestartRequired));
            if (_isAppearanceLoaded)
            {
                _ = SaveDisplayLanguageSafelyAsync(language);
            }
        }
    }

    /// <summary>
    /// 選んだ表示の言語に切り替えるために、再起動が要るかを取得します。
    /// </summary>
    public bool IsLanguageRestartRequired =>
        _isAppearanceLoaded && _displayLanguage != _appliedDisplayLanguage;

    /// <summary>
    /// 外観と表示の言語の設定を読みます。
    /// 読めない場合はログに記録し、Windows の設定に合わせたままにします。
    /// </summary>
    private async Task LoadAppearanceAsync()
    {
        try
        {
            Theme = await _appSettingsRepository.GetThemeAsync();
            var language =
                await _appSettingsRepository.GetDisplayLanguageAsync();
            _appliedDisplayLanguage = language;
            DisplayLanguage = language;
        }
        catch (Exception ex)
        {
            ApplicationLogger.LogError("外観と言語の設定の読み込み", ex);
        }
        finally
        {
            _isAppearanceLoaded = true;
            OnPropertyChanged(nameof(IsLanguageRestartRequired));
        }
    }

    /// <summary>
    /// 外観（テーマ）を保存します。保存できない場合はログに記録します。
    /// </summary>
    /// <param name="theme">テーマ。</param>
    private async Task SaveThemeSafelyAsync(AppTheme theme)
    {
        try
        {
            await _appSettingsRepository.SaveThemeAsync(theme);
        }
        catch (Exception ex)
        {
            ApplicationLogger.LogError("外観の設定の保存", ex);
        }
    }

    /// <summary>
    /// 表示の言語を保存します。保存できない場合はログに記録します。
    /// </summary>
    /// <param name="language">言語タグ。Windows に合わせるときは <c>null</c>。</param>
    private async Task SaveDisplayLanguageSafelyAsync(string? language)
    {
        try
        {
            await _appSettingsRepository.SaveDisplayLanguageAsync(language);
        }
        catch (Exception ex)
        {
            ApplicationLogger.LogError("表示の言語の設定の保存", ex);
        }
    }
}
