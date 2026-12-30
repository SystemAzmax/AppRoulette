using System.Threading;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace AppRoulette.Services
{
    /// <summary>
    /// <see cref="ContentDialog"/> を表示して、利用者への確認やメッセージの表示を行うサービス。
    /// </summary>
    public class ContentDialogService : IDialogService
    {
        /// <summary>ダイアログを表示する XamlRoot を取得する関数。</summary>
        private readonly Func<XamlRoot?> _getXamlRoot;

        /// <summary>選択のダイアログで、本文と選択肢の間を空ける幅。</summary>
        private const double CHOICE_SPACING = 12;

        /// <summary>
        /// ダイアログを 1 つずつ表示するための門。
        /// WinUI では、ダイアログを 2 つ同時に表示すると例外になります。
        /// </summary>
        private readonly SemaphoreSlim _displayGate = new(1, 1);

        /// <summary>
        /// <see cref="ContentDialogService"/> を初期化します。
        /// </summary>
        /// <param name="getXamlRoot">
        /// ダイアログを表示する XamlRoot を取得する関数。
        /// XamlRoot はウィンドウの読み込み後に決まるため、表示のたびに呼び出します。
        /// </param>
        public ContentDialogService(Func<XamlRoot?> getXamlRoot)
        {
            _getXamlRoot = getXamlRoot;
        }

        /// <summary>
        /// ダイアログを表示し、閉じるまで待ちます。
        /// ほかのダイアログが出ているときは、それが閉じてから表示します。
        /// </summary>
        /// <param name="dialog">表示するダイアログ。</param>
        /// <returns>押したボタン。</returns>
        public async Task<ContentDialogResult> ShowInTurnAsync(
            ContentDialog dialog)
        {
            await _displayGate.WaitAsync();
            try
            {
                return await dialog.ShowAsync();
            }
            finally
            {
                _displayGate.Release();
            }
        }

        /// <inheritdoc />
        public async Task<bool> ConfirmAsync(
            string title,
            string message,
            string confirmButtonText)
        {
            var dialog = CreateDialog(title, message);
            if (dialog is null)
            {
                // ダイアログを表示できない場合は、安全のため実行しない
                return false;
            }

            dialog.PrimaryButtonText = confirmButtonText;
            dialog.CloseButtonText = AppStrings.Get("Dialog_Cancel");
            // Enter キーで誤って実行しないよう、既定のボタンはキャンセルにする
            dialog.DefaultButton = ContentDialogButton.Close;

            try
            {
                var result = await ShowInTurnAsync(dialog);
                return result == ContentDialogResult.Primary;
            }
            catch (Exception ex)
            {
                // 表示できない場合は、安全のため実行しない
                ApplicationLogger.LogError("確認ダイアログ表示", ex);
                return false;
            }
        }

        /// <inheritdoc />
        public async Task ShowMessageAsync(string title, string message)
        {
            var dialog = CreateDialog(title, message);
            if (dialog is null)
            {
                return;
            }

            dialog.CloseButtonText = AppStrings.Get("Dialog_Ok");
            dialog.DefaultButton = ContentDialogButton.Close;

            try
            {
                await ShowInTurnAsync(dialog);
            }
            catch (Exception ex)
            {
                ApplicationLogger.LogError("メッセージダイアログ表示", ex);
            }
        }

        /// <inheritdoc />
        public async Task<int?> ChooseAsync(
            string title,
            string message,
            IReadOnlyList<string> choices,
            string confirmButtonText,
            string cancelButtonText)
        {
            var dialog = CreateDialog(title, message)
                ?? throw new InvalidOperationException(
                    "選択ダイアログを表示する場所がありません。");

            var radioButtons = new RadioButtons
            {
                ItemsSource = choices,
                SelectedIndex = 0,
            };
            var messageText = dialog.Content;
            var panel = new StackPanel { Spacing = CHOICE_SPACING };
            panel.Children.Add((UIElement)messageText);
            panel.Children.Add(radioButtons);
            dialog.Content = panel;
            dialog.PrimaryButtonText = confirmButtonText;
            dialog.CloseButtonText = cancelButtonText;
            dialog.DefaultButton = ContentDialogButton.Primary;

            try
            {
                var result = await ShowInTurnAsync(dialog);
                return result == ContentDialogResult.Primary
                    && radioButtons.SelectedIndex >= 0
                        ? radioButtons.SelectedIndex
                        : null;
            }
            catch (Exception ex)
            {
                // 表示できない場合は、選ばなかったこととは分ける
                ApplicationLogger.LogError("選択ダイアログ表示", ex);
                throw new InvalidOperationException(
                    "選択ダイアログを表示できませんでした。", ex);
            }
        }

        /// <summary>
        /// タイトルと本文を設定したダイアログを作成します。
        /// </summary>
        /// <param name="title">ダイアログのタイトル。</param>
        /// <param name="message">ダイアログの本文。</param>
        /// <returns>作成したダイアログ。表示先が無い場合は null。</returns>
        private ContentDialog? CreateDialog(string title, string message)
        {
            var xamlRoot = _getXamlRoot();
            if (xamlRoot is null)
            {
                return null;
            }

            return new ContentDialog
            {
                Title = title,
                Content = new TextBlock
                {
                    Text = message,
                    TextWrapping = TextWrapping.Wrap,
                },
                XamlRoot = xamlRoot,
                RequestedTheme = AppAppearanceApplier.DialogTheme(xamlRoot),
            };
        }
    }
}
