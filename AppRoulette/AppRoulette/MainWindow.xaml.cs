using AppRoulette.Models;
using AppRoulette.Resources;
using AppRoulette.Services;
using AppRoulette.Sync;
using AppRoulette.ViewModels;
using AppRoulette.Views;
using Microsoft.Graphics.Canvas.UI.Xaml;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Windows.Graphics;
using Microsoft.UI;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Windowing;
using System.Runtime.InteropServices.WindowsRuntime;
using Windows.ApplicationModel.DataTransfer;

namespace AppRoulette
{
    /// <summary>
    /// アプリケーションのメインウィンドウ。
    /// </summary>
    public sealed partial class MainWindow : Window
    {
        // ---------------------------------------------------------------
        // アニメーション定数
        // ---------------------------------------------------------------

        /// <summary>操作パネルの「操作」タブの位置。</summary>
        private const int OPERATION_TAB_INDEX = 0;

        /// <summary>操作パネルの「データ」タブの位置。</summary>
        private const int DATA_TAB_INDEX = 1;

        /// <summary>操作パネルの「その他」タブの位置。</summary>
        private const int OTHER_TAB_INDEX = 2;

        /// <summary>選んでいないタブのボタンのスタイル（App.xaml）のキー。</summary>
        private const string TAB_BUTTON_STYLE_KEY = "TabButtonStyle";

        /// <summary>選んだタブのボタンのスタイル（App.xaml）のキー。</summary>
        private const string SELECTED_TAB_BUTTON_STYLE_KEY =
            "SelectedTabButtonStyle";

        /// <summary>目立たせるボタンのスタイル（WinUI）のキー。</summary>
        private const string ACCENT_BUTTON_STYLE_KEY = "AccentButtonStyle";

        /// <summary>1フレームのインターバル（ミリ秒）。約60fps。</summary>
        private const int TIMER_INTERVAL_MS = 16;

        /// <summary>
        /// ウィンドウの既定の幅（表示スケール 100% のときのピクセル）。
        /// 実際の幅は表示スケールに合わせて拡大します。
        /// </summary>
        private const int DEFAULT_WINDOW_WIDTH = 1300;

        /// <summary>
        /// ウィンドウの既定の高さ（表示スケール 100% のときのピクセル）。
        /// 実際の高さは表示スケールに合わせて拡大します。
        /// </summary>
        private const int DEFAULT_WINDOW_HEIGHT = 850;

        /// <summary>
        /// ウィンドウの最小の幅（表示スケール 100% のときのピクセル）。
        /// 中央と右の列は幅が決まっているので、これより狭いとルーレットが見えなくなります。
        /// 横 1920 ピクセルの画面の半分に並べられる幅にしています。
        /// </summary>
        private const int MIN_WINDOW_WIDTH = 960;

        /// <summary>
        /// ウィンドウの最小の高さ（表示スケール 100% のときのピクセル）。
        /// </summary>
        private const int MIN_WINDOW_HEIGHT = 500;

        /// <summary>読み込む CSV ファイルの大きさの上限（MB）。</summary>
        private const int MAX_CSV_FILE_MEGABYTES = 5;

        /// <summary>読み込むバックアップファイルの大きさの上限（MB）。</summary>
        private const int MAX_BACKUP_FILE_MEGABYTES = 50;

        /// <summary>1 MB のバイト数。</summary>
        private const ulong BYTES_PER_MEGABYTE = 1024 * 1024;

        /// <summary>表示スケール 100% のときの DPI。</summary>
        private const double DEFAULT_DPI = 96.0;

        /// <summary>
        /// ウィンドウが前面にいる間に、同期フォルダーと合わせる間隔（分）。
        /// ほかの端末の変更を読むため（Apple 版と同じ。sync-format.md 7 章）。
        /// </summary>
        private const int SYNC_INTERVAL_MINUTES = 1;

        /// <summary>
        /// ウィンドウがあるモニターの DPI を取得します。
        /// 失敗した場合は 0 を返します。
        /// </summary>
        /// <param name="hwnd">ウィンドウのハンドル。</param>
        /// <returns>DPI（表示スケール 100% のときは 96）。</returns>
        [System.Runtime.InteropServices.DllImport("user32.dll")]
        private static extern uint GetDpiForWindow(IntPtr hwnd);

        /// <summary>
        /// ウィンドウを最前面に出し、キー入力の対象にします。
        /// </summary>
        /// <param name="hwnd">ウィンドウのハンドル。</param>
        /// <returns>前面に出せたら <c>true</c>。</returns>
        [System.Runtime.InteropServices.DllImport("user32.dll")]
        [return: System.Runtime.InteropServices.MarshalAs(
            System.Runtime.InteropServices.UnmanagedType.Bool)]
        private static extern bool SetForegroundWindow(IntPtr hwnd);

        // ---------------------------------------------------------------
        // アニメーション状態
        // ---------------------------------------------------------------

        /// <summary>フレーム更新用タイマー。</summary>
        private readonly DispatcherTimer _spinTimer;

        /// <summary>
        /// テキストボックスの手動同期中かを示すフラグ。
        /// この間は OnItemsTextBoxTextChanged を無視します。
        /// </summary>
        private bool _isUpdatingTextBox;

        /// <summary>
        /// ユーザー入力中かを示すフラグ。
        /// この間は ItemsText 変更時の TextBox 更新を無視します。
        /// </summary>
        private bool _isUserInput;

        /// <summary>
        /// 回し始めるのを予約して、まだ回っていないかどうか。
        /// </summary>
        private bool _isSpinRequested;

        /// <summary>
        /// 結果を出していて、「当たったら除外」をまだ行っていないかどうか。
        /// </summary>
        private bool _isExclusionPending;

        /// <summary>ウィンドウ位置情報を管理するサービス。</summary>
        private IWindowPositionService? _positionService;

        /// <summary>確認やメッセージのダイアログを表示するサービス。</summary>
        private readonly ContentDialogService _dialogService;

        /// <summary>回すときの効果音を鳴らす部品。</summary>
        private readonly SoundEffectPlayer _soundEffectPlayer = new();

        /// <summary>
        /// ウィンドウが前面にいる間、決まった間隔で同期するタイマー。
        /// </summary>
        private readonly DispatcherTimer _syncTimer = new()
        {
            Interval = TimeSpan.FromMinutes(SYNC_INTERVAL_MINUTES),
        };

        // ---------------------------------------------------------------
        // ViewModel
        // ---------------------------------------------------------------

        /// <summary>
        /// メイン ViewModel を取得します。
        /// x:Bind のデータソースとして使用されます。
        /// </summary>
        public MainViewModel ViewModel { get; }

        // ---------------------------------------------------------------
        // コンストラクター
        // ---------------------------------------------------------------

        /// <summary>
        /// <see cref="MainWindow"/> を初期化します。
        /// </summary>
        public MainWindow()
        {
            InitializeComponent();

            // タイトルバーとタスクバーに出るアプリ名。表示言語に合わせて日本語名と英語名を切り替える
            Title = AppInfoProvider.GetProductName();

            // 起動したときに読んだテーマを、画面が出る前に反映する
            AppAppearanceApplier.ApplyTheme(this, App.StartupAppearance.Theme);

            // 言語の名前は、どちらの言語の画面でもその言語で出す
            JapaneseLanguageItem.Content = AppAppearance.JAPANESE_NAME;
            JapaneseLanguageItem.Language = AppAppearance.JAPANESE;
            EnglishLanguageItem.Content = AppAppearance.ENGLISH_NAME;
            EnglishLanguageItem.Language = AppAppearance.ENGLISH;

            _dialogService = new ContentDialogService(() => Content?.XamlRoot);
            ViewModel = new MainViewModel(
                new RandomService(),
                new SqliteItemRepository(),
                new SqliteGroupRepository(),
                new SqliteAppSettingsRepository(),
                syncFolder: null,
                _dialogService,
                new SqliteBackupRepository(),
                new SyncDeviceStateStore(),
                historyRepository: new SqliteHistoryRepository(),
                syncLocationResolver: new SyncLocationResolver());

            ViewModel.PropertyChanged += (_, e) =>
            {
                try
                {
                    // ルーレット再描画：アイテム数、グループ、盤面アイテム変更時
                    if (e.PropertyName is nameof(ViewModel.ItemCount)
                                       or nameof(ViewModel.SelectedGroup)
                                       or nameof(ViewModel.WheelItems))
                    {
                        RouletteCanvas?.Invalidate();
                    }

                    // ItemsText 変更時もルーレットを再描画
                    if (e.PropertyName == nameof(ViewModel.ItemsText))
                    {
                        RouletteCanvas?.Invalidate();
                        UpdateItemsTextBoxFromViewModel();
                    }

                    // テーマはすぐに反映する
                    if (e.PropertyName == nameof(ViewModel.Theme))
                    {
                        AppAppearanceApplier.ApplyTheme(this, ViewModel.Theme);
                    }
                }
                catch (Exception ex)
                {
                    ApplicationLogger.LogError("PropertyChanged ハンドラ", ex);
                }
            };

            ViewModel.EditableItemsReplacing += OnEditableItemsReplacing;

            _spinTimer = new DispatcherTimer
            {
                Interval = System.TimeSpan.FromMilliseconds(TIMER_INTERVAL_MS),
            };
            _spinTimer.Tick += OnSpinTimerTick;

            // 閉じたら、効果音の部品を片付ける
            Closed += (_, _) => _soundEffectPlayer.Dispose();

            // 前面に戻ったときと、前面にいる間の決まった間隔で同期する
            _syncTimer.Tick += async (_, _) =>
                await ViewModel.SyncInBackgroundAsync();
            Activated += OnActivatedForSync;
            Closed += (_, _) => _syncTimer.Stop();

            Closed += OnClosedSaveAndRelease;

            try
            {
                // 表示スケールに合わせた既定のサイズで、画面の中央に配置
                ExtendsContentIntoTitleBar = false;
                ApplyMinimumWindowSize();
                ApplyDefaultWindowBounds(keepPosition: false);

                // ウィンドウ位置情報を読み込んで、保存されているなら適用
                _positionService = new WindowPositionService();
                var savedPosition = _positionService.GetWindowPosition();

                if (savedPosition != null
                    && IsTitleBarReachable(savedPosition))
                {
                    // 保存された位置・サイズがある場合は、初回の Activated イベント時にのみ適用
                    void OnActivatedForRestore(object sender, WindowActivatedEventArgs args)
                    {
                        if (args.WindowActivationState != WindowActivationState.Deactivated)
                        {
                            AppWindow.MoveAndResize(new RectInt32(
                                savedPosition.X,
                                savedPosition.Y,
                                savedPosition.Width,
                                savedPosition.Height));
                            Activated -= OnActivatedForRestore;
                        }
                    }
                    Activated += OnActivatedForRestore;
                }
            }
            catch (Exception ex)
            {
                ApplicationLogger.LogError("ウィンドウ初期化", ex);
            }
        }

        /// <summary>
        /// 閉じるときに、入力中の重みと、出している結果の除外を確定してから、
        /// 保存を待っている編集とウィンドウの位置を保存し、
        /// そのあとで、次の起動を受け入れられるようにします。
        /// 待っている間にアプリが終わらないよう、どの保存も、呼び出しの中で終わります。
        /// </summary>
        /// <param name="sender">ウィンドウ。</param>
        /// <param name="e">イベント引数。</param>
        private async void OnClosedSaveAndRelease(
            object sender,
            WindowEventArgs e)
        {
            try
            {
                CommitEditingWeight();
                ExcludeShownWinner();
                await ViewModel.SavePendingChangesAsync();
                SaveWindowPosition();
            }
            finally
            {
                SingleInstance.Release();
            }
        }

        /// <summary>
        /// 「詳細」タブの行を作り直す直前に、入力中の重みを確定します。
        /// 確定できなくても、行の作り直し（同期の取り込みなど）は続けます。
        /// </summary>
        /// <param name="sender">ViewModel。</param>
        /// <param name="e">イベント引数。</param>
        private void OnEditableItemsReplacing(object? sender, EventArgs e)
        {
            try
            {
                CommitEditingWeight();
            }
            catch (Exception ex)
            {
                ApplicationLogger.LogError("入力中の重みの確定", ex);
            }
        }

        /// <summary>
        /// 入力中の重みを確定します。
        /// 重みは、フォーカスがほかの部品に移ったときに確定するので、
        /// 移らないままウィンドウを閉じるときと、行を作り直すときに呼びます。
        /// </summary>
        private void CommitEditingWeight()
        {
            if (Content?.XamlRoot is not { } xamlRoot)
            {
                // 画面を読み込む前に閉じた
                return;
            }

            var textBox = FocusManager.GetFocusedElement(xamlRoot) as TextBox;
            DependencyObject? element = textBox;
            while (element is not null and not NumberBox)
            {
                element = VisualTreeHelper.GetParent(element);
            }

            if (element is NumberBox weightBox)
            {
                // 文字を渡すと、NumberBox が範囲に収めて Value に反映する
                weightBox.Text = textBox!.Text;
            }
        }

        /// <summary>
        /// ウィンドウの位置と大きさを保存します。
        /// 最小化しているときなど、画面の外にある位置は保存せず、
        /// 前に保存した位置を残します。
        /// 保存できない場合はログに記録します。
        /// </summary>
        private void SaveWindowPosition()
        {
            try
            {
                var positionService = _positionService;
                if (positionService is null)
                {
                    return;
                }

                var placement = AppWindow.Position;
                var currentPosition = new WindowPositionInfo
                {
                    X = placement.X,
                    Y = placement.Y,
                    Width = AppWindow.Size.Width,
                    Height = AppWindow.Size.Height,
                };
                if (IsTitleBarReachable(currentPosition))
                {
                    positionService.SaveWindowPosition(currentPosition);
                }
            }
            catch (Exception ex)
            {
                ApplicationLogger.LogError("ウィンドウ位置保存", ex);
            }
        }

        /// <summary>
        /// ウィンドウサイズをリセットボタンのクリックイベントを処理します。
        /// ウィンドウのサイズを、表示スケールに合わせた既定のサイズに戻します。
        /// </summary>
        /// <param name="sender">イベント発生元。</param>
        /// <param name="e">イベント引数。</param>
        private void OnResetWindowSizeButtonClick(
            object sender, RoutedEventArgs e)
        {
            try
            {
                ApplyDefaultWindowBounds(keepPosition: true);
            }
            catch (Exception ex)
            {
                ApplicationLogger.LogError("ウィンドウサイズリセット", ex);
            }
        }

        /// <summary>
        /// ウィンドウを、表示スケールに合わせた既定のサイズにします。
        /// 既定のサイズが画面の作業領域より大きい場合は、作業領域に収めます。
        /// </summary>
        /// <param name="keepPosition">
        /// 現在の位置を保つ場合は <c>true</c>（画面からはみ出す場合だけずらす）。
        /// 作業領域の中央に置く場合は <c>false</c>。
        /// </param>
        private void ApplyDefaultWindowBounds(bool keepPosition)
        {
            var bounds = WindowSizeCalculator.CalculateDefaultBounds(
                DEFAULT_WINDOW_WIDTH,
                DEFAULT_WINDOW_HEIGHT,
                GetDisplayScale(),
                GetWorkArea(),
                keepPosition ? AppWindow.Position.X : null,
                keepPosition ? AppWindow.Position.Y : null);

            AppWindow.MoveAndResize(new RectInt32(
                bounds.X,
                bounds.Y,
                bounds.Width,
                bounds.Height));
        }

        /// <summary>
        /// ウィンドウの最小のサイズを、表示スケールに合わせて決めます。
        /// 最小のサイズが画面の作業領域より大きい場合は、作業領域に収めます。
        /// </summary>
        private void ApplyMinimumWindowSize()
        {
            if (AppWindow.Presenter is not OverlappedPresenter presenter)
            {
                return;
            }

            var (width, height) = WindowSizeCalculator.CalculateSize(
                MIN_WINDOW_WIDTH,
                MIN_WINDOW_HEIGHT,
                GetDisplayScale(),
                GetWorkArea());
            if (presenter.PreferredMinimumWidth != width
                || presenter.PreferredMinimumHeight != height)
            {
                presenter.PreferredMinimumWidth = width;
                presenter.PreferredMinimumHeight = height;
            }
        }

        /// <summary>
        /// ウィンドウの大きさや表示スケールが変わったときに、
        /// 最小のサイズを今の画面に合わせ直します（別のモニターに移したときなど）。
        /// </summary>
        /// <param name="sender">ウィンドウの XamlRoot。</param>
        /// <param name="args">イベント引数。</param>
        private void OnXamlRootChanged(
            XamlRoot sender,
            XamlRootChangedEventArgs args)
        {
            try
            {
                ApplyMinimumWindowSize();
            }
            catch (Exception ex)
            {
                ApplicationLogger.LogError("ウィンドウの最小サイズ設定", ex);
            }
        }

        /// <summary>
        /// ウィンドウがあるモニターの表示スケールを返します。
        /// </summary>
        /// <returns>
        /// 倍率（125% なら 1.25）。取得できない場合は 0。
        /// </returns>
        private double GetDisplayScale() =>
            GetDpiForWindow(WinRT.Interop.WindowNative.GetWindowHandle(this))
                / DEFAULT_DPI;

        /// <summary>
        /// ウィンドウがあるモニターの作業領域（タスクバーを除いた領域）を返します。
        /// </summary>
        /// <returns>作業領域の位置とサイズ。</returns>
        private WindowPositionInfo GetWorkArea() =>
            ToPositionInfo(DisplayArea
                .GetFromWindowId(AppWindow.Id, DisplayAreaFallback.Primary)
                .WorkArea);

        /// <summary>
        /// 指定した位置のウィンドウのタイトル バーが、
        /// どれかのモニターの中に出るかどうかを返します。
        /// </summary>
        /// <param name="position">ウィンドウの位置と大きさ。</param>
        /// <returns>つかんで動かせるだけ出る場合は <c>true</c>。</returns>
        private bool IsTitleBarReachable(WindowPositionInfo position)
        {
            var scale = GetDisplayScale();
            var titleBar =
                WindowSizeCalculator.CalculateTitleBar(position, scale);
            var displayArea = DisplayArea.GetFromRect(
                new RectInt32(
                    titleBar.X, titleBar.Y, titleBar.Width, titleBar.Height),
                DisplayAreaFallback.Nearest);
            return WindowSizeCalculator.IsTitleBarReachable(
                titleBar, scale, ToPositionInfo(displayArea.WorkArea));
        }

        /// <summary>
        /// 四角形を、ウィンドウの計算に使う形にします。
        /// </summary>
        /// <param name="rect">四角形。</param>
        /// <returns>位置とサイズ。</returns>
        private static WindowPositionInfo ToPositionInfo(RectInt32 rect) =>
            new()
            {
                X = rect.X,
                Y = rect.Y,
                Width = rect.Width,
                Height = rect.Height,
            };

        /// <summary>
        /// 「常に最前面表示」トグルボタンのクリックイベントを処理します。
        /// ウィンドウを常に最前面に表示するかどうかを切り替えます。
        /// </summary>
        /// <param name="sender">イベント発生元。</param>
        /// <param name="e">イベント引数。</param>
        private void OnAlwaysOnTopToggleButtonClick(
            object sender, RoutedEventArgs e)
        {
            try
            {
                if (AppWindow.Presenter is OverlappedPresenter presenter)
                {
                    presenter.IsAlwaysOnTop = AlwaysOnTopToggleButton.IsChecked == true;
                }
            }
            catch (Exception ex)
            {
                ApplicationLogger.LogError("常に最前面表示切り替え", ex);
            }
        }

        /// <summary>
        /// このウィンドウを手前に出します。最小化していれば元に戻します。
        /// アプリをもう 1 つ起動しようとしたときに呼びます
        /// （<see cref="SingleInstance"/>）。
        /// </summary>
        public void BringToFront()
        {
            if (AppWindow.Presenter is OverlappedPresenter
                {
                    State: OverlappedPresenterState.Minimized,
                } presenter)
            {
                presenter.Restore();
            }

            Activate();
            _ = SetForegroundWindow(
                WinRT.Interop.WindowNative.GetWindowHandle(this));
        }

        /// <summary>
        /// 「このアプリについて」ボタンのクリックイベントを処理します。
        /// アプリ名・バージョン・著作権表記をダイアログで表示します。
        /// </summary>
        /// <param name="sender">イベント発生元。</param>
        /// <param name="e">イベント引数。</param>
        private async void OnAboutButtonClick(object sender, RoutedEventArgs e)
        {
            try
            {
                await _dialogService.ShowMessageAsync(
                    AppStrings.Format(
                        "About_TitleFormat",
                        AppInfoProvider.GetProductName()),
                    AppInfoProvider.CreateAboutMessage());
            }
            catch (Exception ex)
            {
                ApplicationLogger.LogError("バージョン情報表示", ex);
            }
        }

        /// <summary>
        /// 「ライセンス情報」ボタンのクリックイベントを処理します。
        /// 使用しているソフトウェアのライセンス表示のファイルを、既定のアプリで開きます。
        /// </summary>
        /// <param name="sender">イベント発生元。</param>
        /// <param name="e">イベント引数。</param>
        private async void OnThirdPartyNoticesButtonClick(object sender, RoutedEventArgs e)
        {
            var path = AppInfoProvider.ThirdPartyNoticesPath;
            try
            {
                System.Diagnostics.Process.Start(
                    new System.Diagnostics.ProcessStartInfo(path) { UseShellExecute = true });
            }
            catch (Exception ex)
            {
                ApplicationLogger.LogError("ライセンス情報表示", ex);
                await _dialogService.ShowMessageAsync(
                    AppStrings.Get("License_Title"),
                    AppStrings.Format(
                        "Error_FileDetailsFormat",
                        AppStrings.Get("License_OpenFailed"),
                        path,
                        ex.Message));
            }
        }

        /// <summary>
        /// テーマの選択肢の位置を返します（x:Bind の SelectedIndex 用）。
        /// </summary>
        /// <param name="theme">テーマ。</param>
        /// <returns>選択肢の位置。</returns>
        public static int ThemeIndex(AppTheme theme) => (int)theme;

        /// <summary>
        /// 選んだテーマの選択肢を、ViewModel に反映します。
        /// </summary>
        /// <param name="index">選択肢の位置。</param>
        public void SetThemeIndex(int index)
        {
            if (Enum.IsDefined(typeof(AppTheme), index))
            {
                ViewModel.Theme = (AppTheme)index;
            }
        }

        /// <summary>
        /// 同期先の選択肢の位置を返します（x:Bind の SelectedIndex 用）。
        /// </summary>
        /// <param name="target">同期先。</param>
        /// <returns>選択肢の位置。</returns>
        public static int SyncTargetIndex(SyncTarget target) => (int)target;

        /// <summary>
        /// 選んだ同期先を、ViewModel に反映します。
        /// </summary>
        /// <param name="index">選択肢の位置。</param>
        public void SetSyncTargetIndex(int index)
        {
            if (Enum.IsDefined(typeof(SyncTarget), index))
            {
                ViewModel.SyncTarget = (SyncTarget)index;
            }
        }

        /// <summary>
        /// 表示の言語の選択肢の位置を返します（x:Bind の SelectedIndex 用）。
        /// </summary>
        /// <param name="language">言語タグ。Windows に合わせるときは null。</param>
        /// <returns>選択肢の位置。</returns>
        public static int LanguageIndex(string? language) =>
            AppAppearance.LanguageIndex(language);

        /// <summary>
        /// 選んだ表示の言語の選択肢を、ViewModel に反映します。
        /// </summary>
        /// <param name="index">選択肢の位置。</param>
        public void SetLanguageIndex(int index)
        {
            if (index >= 0)
            {
                ViewModel.DisplayLanguage = AppAppearance.LanguageAt(index);
            }
        }

        /// <summary>
        /// 「今すぐ再起動」ボタンのクリックイベントを処理します。
        /// 選んだ表示の言語に切り替えるため、アプリを起動し直します。
        /// 回している間は断り、入力中のリスト名が失われるときは確かめます。
        /// </summary>
        /// <param name="sender">イベント発生元。</param>
        /// <param name="e">イベント引数。</param>
        private async void OnLanguageRestartButtonClick(
            object sender,
            RoutedEventArgs e)
        {
            try
            {
                if (ViewModel.IsSpinning)
                {
                    await _dialogService.ShowMessageAsync(
                        AppStrings.Get("Restart_Title"),
                        AppStrings.Get("Restart_BusyMessage"));
                    return;
                }

                if (ViewModel.IsGroupNameUnsaved
                    && !await _dialogService.ConfirmAsync(
                        AppStrings.Get("Restart_Title"),
                        AppStrings.Get("Restart_UnsavedMessage"),
                        AppStrings.Get("Restart_ConfirmButton")))
                {
                    return;
                }

                // 保存できなかったときは、編集を失わないよう、起動し直さずに知らせる
                if (!await ViewModel.SavePendingChangesAsync())
                {
                    return;
                }

                SaveWindowPosition();

                // 成功すると戻らない。戻ったときは起動し直せなかった
                var reason = AppAppearanceApplier.Restart();
                ApplicationLogger.LogError(
                    "アプリの再起動",
                    new InvalidOperationException(reason));
                await _dialogService.ShowMessageAsync(
                    AppStrings.Get("Restart_Title"),
                    AppStrings.Format("Restart_FailedFormat", reason));
            }
            catch (Exception ex)
            {
                ApplicationLogger.LogError("アプリの再起動", ex);
            }
        }

        /// <summary>
        /// 「使い方」ボタンのクリックイベントを処理します。
        /// 表示言語の使い方ガイドを、既定のブラウザーで開きます。
        /// </summary>
        /// <param name="sender">イベント発生元。</param>
        /// <param name="e">イベント引数。</param>
        private async void OnUserGuideButtonClick(object sender, RoutedEventArgs e)
        {
            await OpenPageAsync(
                AppInfoProvider.UserGuideUrl,
                "使い方ガイド表示",
                AppStrings.Get("UserGuide_Title"),
                AppStrings.Get("UserGuide_OpenFailed"));
        }

        /// <summary>
        /// 「リリースノート」ボタンのクリックイベントを処理します。
        /// 表示言語のリリースノートを、既定のブラウザーで開きます。
        /// </summary>
        /// <param name="sender">イベント発生元。</param>
        /// <param name="e">イベント引数。</param>
        private async void OnReleaseNotesButtonClick(object sender, RoutedEventArgs e)
        {
            await OpenPageAsync(
                AppInfoProvider.ReleaseNotesUrl,
                "リリースノート表示",
                AppStrings.Get("ReleaseNotes_Title"),
                AppStrings.Get("ReleaseNotes_OpenFailed"));
        }

        /// <summary>
        /// 「ほかのアプリ」ボタンのクリックイベントを処理します。
        /// 開発者のほかのアプリを紹介するページを、既定のブラウザーで開きます。
        /// </summary>
        /// <param name="sender">イベント発生元。</param>
        /// <param name="e">イベント引数。</param>
        private async void OnMoreAppsButtonClick(object sender, RoutedEventArgs e)
        {
            await OpenPageAsync(
                AppInfoProvider.MoreAppsUrl,
                "ほかのアプリ表示",
                AppStrings.Get("MoreApps_Title"),
                AppStrings.Get("MoreApps_OpenFailed"));
        }

        /// <summary>
        /// 「アプリを評価する」ボタンのクリックイベントを処理します。
        /// Microsoft Store の、このアプリの評価とレビューの画面を開きます。
        /// </summary>
        /// <param name="sender">イベント発生元。</param>
        /// <param name="e">イベント引数。</param>
        private async void OnRateAppButtonClick(object sender, RoutedEventArgs e)
        {
            await OpenPageAsync(
                AppInfoProvider.StoreReviewUrl,
                "アプリの評価の画面表示",
                AppStrings.Get("RateApp_Title"),
                AppStrings.Get("RateApp_OpenFailed"));
        }

        /// <summary>
        /// ページを、既定のブラウザーか Microsoft Store アプリで開きます。
        /// 開けなかったときは、ログに記録し、メッセージを表示します。
        /// </summary>
        /// <param name="url">開くページの URL。<see cref="AppInfoProvider"/> が作ったものだけを渡します。</param>
        /// <param name="operation">ログに書く操作の名前。</param>
        /// <param name="title">メッセージのタイトル（ボタンの名前）。</param>
        /// <param name="openFailedMessage">開けなかったときのメッセージの 1 行目。</param>
        /// <returns>開き終えるか、メッセージを閉じるまで待つタスク。</returns>
        private async Task OpenPageAsync(
            string url,
            string operation,
            string title,
            string openFailedMessage)
        {
            try
            {
                System.Diagnostics.Process.Start(
                    new System.Diagnostics.ProcessStartInfo(url) { UseShellExecute = true });
            }
            catch (Exception ex)
            {
                ApplicationLogger.LogError(operation, ex);
                await _dialogService.ShowMessageAsync(
                    title,
                    AppStrings.Format(
                        "Error_UrlDetailsFormat",
                        openFailedMessage,
                        url,
                        ex.Message));
            }
        }

        /// <summary>
        /// エラーの知らせにある「ログを開く」ボタンのクリックイベントを処理します。
        /// エラーのログファイルを、既定のアプリで開きます。
        /// </summary>
        /// <param name="sender">イベント発生元。</param>
        /// <param name="e">イベント引数。</param>
        private async void OnOpenErrorLogButtonClick(object sender, RoutedEventArgs e)
        {
            var path = ApplicationLogger.LogFilePath;
            if (path is null)
            {
                return;
            }

            try
            {
                System.Diagnostics.Process.Start(
                    new System.Diagnostics.ProcessStartInfo(path) { UseShellExecute = true });
            }
            catch (Exception ex)
            {
                ApplicationLogger.LogError("ログ表示", ex);
                await _dialogService.ShowMessageAsync(
                    AppStrings.Get("Log_Title"),
                    AppStrings.Format(
                        "Error_FileDetailsFormat",
                        AppStrings.Get("Log_OpenFailed"),
                        path,
                        ex.Message));
            }
        }

        /// <summary>
        /// ViewModel のアイテムテキストを下部テキストボックスに反映します。
        /// </summary>
        private void UpdateItemsTextBoxFromViewModel()
        {
            if (_isUserInput || ItemsTextBox is null)
            {
                return;
            }

            if (ItemsTextBox.Text == ViewModel.ItemsText)
            {
                return;
            }

            _isUpdatingTextBox = true;
            try
            {
                ItemsTextBox.Text = ViewModel.ItemsText;
            }
            finally
            {
                _isUpdatingTextBox = false;
            }
        }

        // ---------------------------------------------------------------
        // 初期化
        // ---------------------------------------------------------------

        /// <summary>
        /// ルート Grid 読み込み完了時にグループデータを初期化します。
        /// </summary>
        /// <param name="sender">イベント発生元。</param>
        /// <param name="e">イベント引数。</param>
        private async void OnRootGridLoaded(object sender, RoutedEventArgs e)
        {
            Content.XamlRoot.Changed += OnXamlRootChanged;
            await ViewModel.InitializeCommand.ExecuteAsync(null);

            // 起動してすぐに、Space や Enter で回せるようにする
            StartButton.Focus(FocusState.Programmatic);
            UpdateItemViewTabVisualState(ItemViewTab.Detail);
            UpdateOperationTabVisualState(OPERATION_TAB_INDEX);
            FillTemplateMenus();
            await _soundEffectPlayer.InitializeAsync();

            // 起動したときは、同期フォルダーと合わせる（sync-format.md 3.4）
            await ViewModel.SyncOnLaunchAsync();
        }

        /// <summary>
        /// ウィンドウが前面に戻ったら同期し、前面にいる間だけ決まった間隔で同期します。
        /// </summary>
        /// <param name="sender">イベント発生元。</param>
        /// <param name="args">イベント引数。</param>
        private async void OnActivatedForSync(
            object sender,
            WindowActivatedEventArgs args)
        {
            if (args.WindowActivationState == WindowActivationState.Deactivated)
            {
                _syncTimer.Stop();
                return;
            }

            if (_syncTimer.IsEnabled)
            {
                return;
            }

            _syncTimer.Start();
            await ViewModel.SyncOnActivatedAsync();
        }

        /// <summary>
        /// 「テンプレート」ボタンのメニューに、テンプレートの名前を並べます。
        /// 選ぶと、そのテンプレートからリストを作ります。
        /// </summary>
        private void FillTemplateMenus()
        {
            var menus = new[] { TemplateGroupMenu, EmptyListsTemplateMenu };
            foreach (var menu in menus)
            {
                menu.Items.Clear();
                foreach (var template in ViewModel.Templates)
                {
                    var item = new MenuFlyoutItem { Text = template.Name };
                    item.Click += async (_, _) =>
                        await ViewModel.AddGroupFromTemplateCommand
                            .ExecuteAsync(template);
                    menu.Items.Add(item);
                }
            }
        }

        /// <summary>
        /// ルートGridのキーダウンイベントハンドラー。
        /// どの部品も選んでいないときに Space または Enter キーを押したら、
        /// ルーレットを回します。ボタンやチェックボックスなどを選んでいるときは、
        /// その部品のキー操作を優先し、何もしません
        /// （スタートボタンを選んでいるときは、ボタンのクリックとして回ります）。
        /// </summary>
        /// <param name="sender">ルートGrid。</param>
        /// <param name="e">キーイベント引数。</param>
        private void OnRootGridKeyDown(object sender, KeyRoutedEventArgs e)
        {
            if (e.Key is not (Windows.System.VirtualKey.Space
                           or Windows.System.VirtualKey.Enter))
            {
                return;
            }

            var focused = FocusManager.GetFocusedElement(
                ((FrameworkElement)Content).XamlRoot);
            if (focused is Control and not ScrollViewer)
            {
                return;
            }

            TryStartSpin();
            e.Handled = true;
        }

        // ---------------------------------------------------------------
        // リスト項目タブ（詳細 / テキスト / 履歴）切り替え
        // ---------------------------------------------------------------

        /// <summary>
        /// 中央列のタブ。
        /// </summary>
        private enum ItemViewTab
        {
            /// <summary>表の形でアイテムを編集する「詳細」タブ。</summary>
            Detail,

            /// <summary>1 行に 1 つずつ入力する「テキスト」タブ。</summary>
            Text,

            /// <summary>選択中のリストの「履歴」タブ。</summary>
            History,
        }

        /// <summary>
        /// 「詳細」タブボタンのクリックイベントハンドラー。
        /// 詳細表パネルを表示し、テキストパネルを非表示にします。
        /// </summary>
        /// <param name="sender">送信元ボタン。</param>
        /// <param name="e">イベント引数。</param>
        private void OnDetailTabButtonClick(object sender, RoutedEventArgs e)
        {
            UpdateItemViewTabVisualState(ItemViewTab.Detail);
        }

        /// <summary>
        /// 「テキスト」タブボタンのクリックイベントハンドラー。
        /// テキストパネルを表示し、ほかのパネルを非表示にします。
        /// </summary>
        /// <param name="sender">送信元ボタン。</param>
        /// <param name="e">イベント引数。</param>
        private void OnTextTabButtonClick(object sender, RoutedEventArgs e)
        {
            UpdateItemViewTabVisualState(ItemViewTab.Text);
        }

        /// <summary>
        /// 「履歴」タブボタンのクリックイベントハンドラー。
        /// 選択中のリストの履歴を表示し、ほかのパネルを非表示にします。
        /// </summary>
        /// <param name="sender">送信元ボタン。</param>
        /// <param name="e">イベント引数。</param>
        private void OnHistoryTabButtonClick(object sender, RoutedEventArgs e)
        {
            UpdateItemViewTabVisualState(ItemViewTab.History);
        }

        /// <summary>
        /// リスト項目タブの表示状態（パネルの表示切り替え・ボタンの選択状態）を
        /// 更新します。
        /// </summary>
        /// <param name="tab">選択状態にするタブ。</param>
        private void UpdateItemViewTabVisualState(ItemViewTab tab)
        {
            if (DetailTabPanel is null || TextTabPanel is null
                || HistoryTabPanel is null || DetailTabButton is null
                || TextTabButton is null || HistoryTabButton is null)
            {
                return;
            }

            // 並びは ItemViewTab の順
            ApplyTabVisualState(
                (int)tab,
                new[] { DetailTabButton, TextTabButton, HistoryTabButton },
                new UIElement[]
                {
                    DetailTabPanel,
                    TextTabPanel,
                    HistoryTabPanel,
                });
        }

        // ---------------------------------------------------------------
        // 操作パネルのタブ（データ / その他）切り替え
        // ---------------------------------------------------------------

        /// <summary>
        /// 「操作」タブボタンのクリックイベントハンドラー。
        /// リストとアイテムの操作を表示します。
        /// </summary>
        /// <param name="sender">送信元ボタン。</param>
        /// <param name="e">イベント引数。</param>
        private void OnOperationTabButtonClick(
            object sender,
            RoutedEventArgs e)
        {
            UpdateOperationTabVisualState(OPERATION_TAB_INDEX);
        }

        /// <summary>
        /// 「データ」タブボタンのクリックイベントハンドラー。
        /// CSV・バックアップ・同期の操作を表示します。
        /// </summary>
        /// <param name="sender">送信元ボタン。</param>
        /// <param name="e">イベント引数。</param>
        private void OnDataTabButtonClick(object sender, RoutedEventArgs e)
        {
            UpdateOperationTabVisualState(DATA_TAB_INDEX);
        }

        /// <summary>
        /// 「その他」タブボタンのクリックイベントハンドラー。
        /// ウィンドウ操作、設定（効果音・外観・表示の言語）、アプリの情報を表示します。
        /// </summary>
        /// <param name="sender">送信元ボタン。</param>
        /// <param name="e">イベント引数。</param>
        private void OnOtherTabButtonClick(object sender, RoutedEventArgs e)
        {
            UpdateOperationTabVisualState(OTHER_TAB_INDEX);
        }

        /// <summary>
        /// 操作パネルのタブの表示状態（パネルの表示切り替え・ボタンの選択状態）を更新します。
        /// </summary>
        /// <param name="selectedIndex">
        /// 選択するタブの位置（<see cref="DATA_TAB_INDEX"/> など）。
        /// </param>
        private void UpdateOperationTabVisualState(int selectedIndex)
        {
            if (OperationTabPanel is null || DataTabPanel is null
                || OtherTabPanel is null || OperationTabButton is null
                || DataTabButton is null || OtherTabButton is null)
            {
                return;
            }

            ApplyTabVisualState(
                selectedIndex,
                new[] { OperationTabButton, DataTabButton, OtherTabButton },
                new UIElement[]
                {
                    OperationTabPanel,
                    DataTabPanel,
                    OtherTabPanel,
                });
        }

        /// <summary>
        /// ボタンで作ったタブについて、選択したタブのパネルだけを表示し、
        /// タブボタンの文字色と太さを選択状態に合わせて更新します。
        /// 文字色はスタイルの ThemeResource で決めるので、
        /// ウィンドウのテーマ（ライト・ダーク）に合った色になります。
        /// </summary>
        /// <param name="selectedIndex">選択したタブの位置。</param>
        /// <param name="buttons">タブのボタン（タブの並び順）。</param>
        /// <param name="panels">
        /// タブのパネル（<paramref name="buttons"/> と同じ順）。
        /// </param>
        private static void ApplyTabVisualState(
            int selectedIndex,
            IReadOnlyList<Button> buttons,
            IReadOnlyList<UIElement> panels)
        {
            var selectedStyle = (Style)Application.Current
                .Resources[SELECTED_TAB_BUTTON_STYLE_KEY];
            var unselectedStyle = (Style)Application.Current
                .Resources[TAB_BUTTON_STYLE_KEY];

            for (var i = 0; i < buttons.Count; i++)
            {
                var isSelected = i == selectedIndex;
                panels[i].Visibility =
                    isSelected ? Visibility.Visible : Visibility.Collapsed;
                buttons[i].Style =
                    isSelected ? selectedStyle : unselectedStyle;
            }
        }

        // ---------------------------------------------------------------
        // グループ選択
        // ---------------------------------------------------------------

        /// <summary>
        /// グループ ComboBox の選択変更イベントハンドラー。
        /// ViewModel を確実に更新します。
        /// </summary>
        /// <param name="sender">ComboBox。</param>
        /// <param name="e">イベント引数。</param>
        private void GroupComboBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (sender is ComboBox comboBox && comboBox.SelectedItem is Models.RouletteGroup group)
            {
                ViewModel.SelectedGroup = group;
            }
        }

        // ---------------------------------------------------------------
        // 描画
        // ---------------------------------------------------------------

        /// <summary>
        /// Win2D CanvasControl の描画イベントハンドラー。
        /// <see cref="RouletteRenderer"/> に描画処理を委譲します。
        /// </summary>
        /// <param name="sender">描画対象の <see cref="CanvasControl"/>。</param>
        /// <param name="args">描画セッションを含む引数。</param>
        private void RouletteCanvas_Draw(
            CanvasControl sender,
            CanvasDrawEventArgs args)
        {
            var size = (float)System.Math.Min(sender.ActualWidth, sender.ActualHeight);
            var cx = (float)(sender.ActualWidth / 2);
            var cy = (float)(sender.ActualHeight / 2);
            var radius = size / 2f * RouletteRenderer.RADIUS_RATIO;

            var items = ViewModel.WheelItems;

            // リストが 1 つも無いときは、盤面の上に別の案内が出る
            var placeholder = ViewModel.HasNoGroups
                ? string.Empty
                : AppStrings.Get("Roulette_Placeholder");

            RouletteRenderer.Draw(
                args.DrawingSession,
                cx, cy, radius,
                items,
                placeholder,
                ViewModel.SpinAnimation.RotationAngle);
        }

        // ---------------------------------------------------------------
        // スピン開始（タップ）
        // ---------------------------------------------------------------

        /// <summary>
        /// スタートボタンのクリックイベントを処理します。
        /// 円盤タップ時と同じ共通処理（結果決定・アニメーション開始）を実行します。
        /// </summary>
        /// <param name="sender">クリックされたボタン。</param>
        /// <param name="e">クリックイベント引数。</param>
        private void OnStartButtonClick(object sender, RoutedEventArgs e)
        {
            TryStartSpin();
        }

        /// <summary>
        /// ルーレット円内をタップし、かつアイテムが存在し回転中でない場合にアニメーションを開始します。
        /// </summary>
        /// <param name="sender">タップされたキャンバス。</param>
        /// <param name="e">タップイベント引数。</param>
        private void RouletteCanvas_Tapped(object sender, TappedRoutedEventArgs e)
        {
            // タップ位置を取得
            var tapPoint = e.GetPosition(sender as UIElement);
            var cx = RouletteCanvas.ActualWidth / 2;
            var cy = RouletteCanvas.ActualHeight / 2;
            var size = (float)System.Math.Min(RouletteCanvas.ActualWidth, RouletteCanvas.ActualHeight);
            var radius = size / 2f * RouletteRenderer.RADIUS_RATIO;

            // タップ位置から円の中心までの距離を計算
            var dx = tapPoint.X - cx;
            var dy = tapPoint.Y - cy;
            var distance = System.Math.Sqrt(dx * dx + dy * dy);

            // 円内のみで反応
            if (distance > radius)
            {
                return;
            }

            TryStartSpin();
        }

        /// <summary>
        /// ルーレットを開始できる場合に、開始を予約します。
        /// 円盤タップとスタートボタンの共通処理です。
        /// </summary>
        private void TryStartSpin()
        {
            if (_isSpinRequested || !ViewModel.SpinCommand.CanExecute(null))
            {
                return;
            }

            // 回っている間は、編集する部品を無効にする。無効にした部品にフォーカスがあると
            // 別の部品に移ってしまうので、先にスタートボタンに移しておく
            StartButton.Focus(FocusState.Programmatic);

            // 入力中の重みは、フォーカスが移ったことが届いてから確定する。
            // それより先に抽選しないよう、届くのを待ってから始める
            _isSpinRequested = DispatcherQueue.TryEnqueue(
                DispatcherQueuePriority.Low,
                StartSpin);
        }

        /// <summary>
        /// ランダムな出目を決定してアニメーションを開始します。
        /// 予約したあとに回せなくなったときは、何もしません。
        /// </summary>
        private void StartSpin()
        {
            _isSpinRequested = false;
            if (!ViewModel.SpinCommand.CanExecute(null))
            {
                return;
            }

            // ランダムな出目を ViewModel に決定させる
            ViewModel.SpinCommand.Execute(null);

            StartSpinAnimation();
        }

        /// <summary>
        /// アニメーション状態を初期化してタイマーを開始します。
        /// </summary>
        private void StartSpinAnimation()
        {
            ViewModel.IsSpinning = true;

            // 目的角度：選択されたアイテムがインジケーター位置に来るように調整
            var targetAngle = MainViewModel.CalcTargetAngle(
                ViewModel.SelectedItemIndex,
                ViewModel.WheelItems);
            ViewModel.SpinAnimation.StartSpin(targetAngle);
            _spinTimer.Start();
        }

        // ---------------------------------------------------------------
        // アニメーションタイマー
        // ---------------------------------------------------------------

        /// <summary>
        /// タイマー Tick ごとにイージングで角度を進め、完了時に結果を表示します。
        /// </summary>
        /// <param name="sender">タイマー。</param>
        /// <param name="e">引数（未使用）。</param>
        private async void OnSpinTimerTick(object? sender, object e)
        {
            var spinAnimation = ViewModel.SpinAnimation;
            var previousAngle = spinAnimation.RotationAngle;
            spinAnimation.AdvanceAnimation(TIMER_INTERVAL_MS);
            PlayTickIfBoundaryPassed(
                previousAngle, spinAnimation.RotationAngle);

            RouletteCanvas.Invalidate();

            if (spinAnimation.IsAnimationComplete)
            {
                _spinTimer.Stop();
                if (ViewModel.IsSoundEffectsEnabled)
                {
                    _soundEffectPlayer.PlayFinish();
                }

                ViewModel.IsSpinning = false;
                await ViewModel.RecordSpinResultAsync();
                await ShowResultDialogAsync();
            }
        }

        /// <summary>
        /// 回転角度が変わる間に扇形の境目がインジケーターを通ったら、
        /// 効果音の設定が ON のときに「カチッ」を鳴らします。
        /// </summary>
        /// <param name="previousAngle">変わる前の回転角度（ラジアン）。</param>
        /// <param name="currentAngle">変わった後の回転角度（ラジアン）。</param>
        private void PlayTickIfBoundaryPassed(
            float previousAngle, float currentAngle)
        {
            if (ViewModel.IsSoundEffectsEnabled
                && WheelBoundaries.CountCrossings(
                    ViewModel.WheelItems, previousAngle, currentAngle) > 0)
            {
                _soundEffectPlayer.PlayTick();
            }
        }

        // ---------------------------------------------------------------
        // 結果ダイアログ
        // ---------------------------------------------------------------

        /// <summary>
        /// 選択結果を <see cref="ContentDialog"/> で表示します。
        /// ほかのダイアログが出ているときは、それが閉じてから表示します。
        /// </summary>
        private async System.Threading.Tasks.Task ShowResultDialogAsync()
        {
            if (ViewModel.LastResult is not { } result)
            {
                return;
            }

            // テキストボックス内でアイテムをハイライト選択
            var textIndex = ViewModel.SelectedGroup?.Items
                .FindIndex(item => item.Uuid == result.ItemId) ?? -1;
            HighlightItemInTextBox(textIndex);

            // ダイアログを閉じると、開く前の部品にフォーカスが戻る。次に回そうとして押した
            // Space や Enter が、ほかの部品を動かさないよう、スタートボタンに戻しておく
            StartButton.Focus(FocusState.Programmatic);

            // ボタンを中央に配置するためのカスタムコンテンツ
            var stackPanel = new StackPanel
            {
                Orientation = Orientation.Vertical,
                Spacing = 16,
                HorizontalAlignment = HorizontalAlignment.Center,
            };

            var textBlock = new TextBlock
            {
                Text = AppStrings.Format("Result_MessageFormat", result.ItemName),
                TextAlignment = TextAlignment.Center,
                TextWrapping = TextWrapping.Wrap,
                FontSize = 16,
            };

            // ダイアログを開くと、TabIndex が一番小さい部品にフォーカスが移る。
            // Space や Enter ですぐに閉じられるよう、左の「コピー」より先にする
            var button = new Button
            {
                Content = AppStrings.Get("Dialog_Ok"),
                TabIndex = 0,
                Width = 120,
                Height = 44,
                HorizontalAlignment = HorizontalAlignment.Center,
                Style = (Style)Application.Current
                    .Resources[ACCENT_BUTTON_STYLE_KEY],
                FontWeight = Microsoft.UI.Text.FontWeights.SemiBold,
                FontSize = 14,
            };

            // 結果を「リスト名：項目名」の 1 行でコピーするボタン。
            // 「当たったら除外」で盤面が変わる前に、コピーする文字を作っておく
            var copyText = ViewModel.CreateResultCopyText();
            var copyButton = new Button
            {
                Content = AppStrings.Get("Result_CopyButton"),
                Width = button.Width,
                Height = button.Height,
                FontSize = button.FontSize,
                TabIndex = button.TabIndex + 1,
                IsEnabled = copyText is not null,
            };
            copyButton.Click += (sender, e) =>
            {
                if (copyText is not null && TryCopyToClipboard(copyText))
                {
                    copyButton.Content = AppStrings.Get("Result_CopiedButton");
                }
            };

            var buttonPanel = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                Spacing = stackPanel.Spacing,
                HorizontalAlignment = HorizontalAlignment.Center,
            };
            buttonPanel.Children.Add(copyButton);
            buttonPanel.Children.Add(button);

            stackPanel.Children.Add(textBlock);
            stackPanel.Children.Add(buttonPanel);

            var dialog = new ContentDialog
            {
                Title = AppStrings.Get("Result_Title"),
                Content = stackPanel,
                XamlRoot = Content.XamlRoot,
                RequestedTheme =
                    AppAppearanceApplier.DialogTheme(Content.XamlRoot),
                CloseButtonText = string.Empty,
            };

            button.Click += (sender, e) =>
            {
                dialog.Hide();
            };

            _isExclusionPending = true;
            try
            {
                await _dialogService.ShowInTurnAsync(dialog);
            }
            catch (Exception ex)
            {
                // 結果は履歴に残っているので、表示できなくても除外は行う
                ApplicationLogger.LogError("結果のダイアログ表示", ex);
            }

            ExcludeShownWinner();
            RouletteCanvas.Invalidate();
        }

        /// <summary>
        /// 出した結果について、「当たったら除外」モードの場合は
        /// 当選アイテムを除外します。
        /// 結果を閉じたときと、結果を出したままウィンドウを閉じるときに呼びます。
        /// 2 回目からは何もしません。
        /// </summary>
        private void ExcludeShownWinner()
        {
            if (!_isExclusionPending)
            {
                return;
            }

            _isExclusionPending = false;
            ViewModel.ExcludeWinnerIfNeeded();
        }

        /// <summary>
        /// 文字をクリップボードにコピーします。
        /// コピーできないときは、ログに記録して <c>false</c> を返します。
        /// </summary>
        /// <param name="text">コピーする文字。</param>
        /// <returns>コピーできたら <c>true</c>。</returns>
        private static bool TryCopyToClipboard(string text)
        {
            try
            {
                var package = new DataPackage();
                package.SetText(text);
                Clipboard.SetContent(package);

                // アプリを閉じたあとも貼り付けられるようにする
                Clipboard.Flush();
                return true;
            }
            catch (Exception ex)
            {
                // ほかのアプリがクリップボードを使っているときなど
                ApplicationLogger.LogError("結果のコピー", ex);
                return false;
            }
        }

        /// <summary>
        /// テキストボックス内で指定インデックスのアイテムを選択状態にします。
        /// フォーカスは移しません。移すと、次に回そうとして押した
        /// Space や Enter が、選択した行を消してしまうためです。
        /// </summary>
        /// <param name="itemIndex">選択するアイテムのインデックス。</param>
        private void HighlightItemInTextBox(int itemIndex)
        {
            if (ItemsTextBox is null)
            {
                return;
            }

            if (MainViewModel.FindItemLine(ItemsTextBox.Text, itemIndex)
                is { } line)
            {
                ItemsTextBox.Select(line.Start, line.Length);
            }
        }

        /// <summary>
        /// 表形式編集 UI の名前入力変更を ViewModel に反映します。
        /// </summary>
        /// <param name="sender">テキストボックス。</param>
        /// <param name="e">イベント引数。</param>
        private void OnEditableItemTextChanged(object sender, TextChangedEventArgs e)
        {
            if (sender is not TextBox textBox || textBox.DataContext is not RouletteItem item)
            {
                return;
            }

            if (item.Name != textBox.Text)
            {
                item.Name = textBox.Text;
            }
        }

        /// <summary>
        /// 表形式編集 UI の Weight 入力変更を ViewModel に反映します。
        /// 空にして確定したときは、数字でない文字のときと同じく、打つ前の値に戻します。
        /// </summary>
        /// <param name="sender">NumberBox。</param>
        /// <param name="e">イベント引数。</param>
        private void OnEditableItemWeightChanged(NumberBox sender, NumberBoxValueChangedEventArgs e)
        {
            if (sender.DataContext is not RouletteItem item)
            {
                return;
            }

            if (double.IsNaN(sender.Value))
            {
                if (double.IsNaN(e.OldValue))
                {
                    return;
                }

                // 戻さないと、バインディングが重みを 1 にし、欄は空のまま残る
                sender.Value = e.OldValue;
            }

            var weight = (int)Math.Round(sender.Value);
            if (item.Weight != weight)
            {
                item.Weight = weight;
            }
        }

        /// <summary>
        /// アイテム入力テキストボックスのテキスト変更イベントハンドラー。
        /// WinUI 3 の TextBox は Enter で \r のみ挿入するため、\n に正規化して ViewModel に通知します。
        /// グループ選択時の自動同期中は無視し、ユーザー入力中は TextBox の再更新を防ぎます。
        /// </summary>
        /// <param name="sender">テキストボックス。</param>
        /// <param name="e">イベント引数。</param>
        private void OnItemsTextBoxTextChanged(object sender, TextChangedEventArgs e)
        {
            // グループ選択時の TextBox 自動更新中は無視
            if (_isUpdatingTextBox)
            {
                return;
            }

            if (sender is TextBox textBox)
            {
                // ユーザー入力中フラグを立てて、PropertyChanged ハンドラーの TextBox 更新を防ぐ
                _isUserInput = true;
                try
                {
                    // \r\n -> \n -> \r の順に正規化（WinUI3 TextBox は \r のみ使用）
                    var normalized = textBox.Text
                        .Replace("\r\n", "\n")
                        .Replace('\r', '\n');
                    ViewModel.ItemsText = normalized;
                }
                finally
                {
                    _isUserInput = false;
                }
            }
        }

        /// <summary>
        /// 選択中グループのアイテム一覧をCSVファイルにエクスポートします。
        /// </summary>
        /// <param name="sender">送信元ボタン。</param>
        /// <param name="e">イベント引数。</param>
        private async void OnExportCsvButtonClick(object sender, RoutedEventArgs e)
        {
            try
            {
                if (ViewModel.SelectedGroup is null)
                {
                    return;
                }

                // ファイルを選んでいる間に、同期で別のリストに移っても、
                // ファイルの名前と中身が食い違わないよう、先に作っておく
                var csv = ViewModel.ExportItemsToCsv();

                var picker = new Windows.Storage.Pickers.FileSavePicker();
                var hwnd = WinRT.Interop.WindowNative.GetWindowHandle(this);
                WinRT.Interop.InitializeWithWindow.Initialize(picker, hwnd);
                picker.SuggestedStartLocation =
                    Windows.Storage.Pickers.PickerLocationId.DocumentsLibrary;
                picker.FileTypeChoices.Add("CSV", new List<string> { ".csv" });
                picker.SuggestedFileName = ViewModel.SelectedGroup.DisplayName;

                var file = await picker.PickSaveFileAsync();
                if (file is null)
                {
                    return;
                }

                await Windows.Storage.FileIO.WriteBytesAsync(
                    file,
                    CsvFileEncoding.Encode(csv));
            }
            catch (Exception ex)
            {
                ApplicationLogger.LogError("CSVエクスポート", ex);
                await _dialogService.ShowMessageAsync(
                    AppStrings.Get("CsvExport_Title"),
                    Text.Format(
                        CoreStrings.Error_DetailsFormat,
                        AppStrings.Get("CsvExport_Failed"),
                        ex.Message));
            }
        }

        /// <summary>
        /// 選んだファイルが上限より大きければ、利用者に知らせます。
        /// 違うファイルを選んだときに、すべて読み込んで止まるのを防ぎます。
        /// </summary>
        /// <param name="file">選んだファイル。</param>
        /// <param name="maxMegabytes">大きさの上限（MB）。</param>
        /// <param name="title">知らせの見出し。</param>
        /// <returns>上限より大きければ <c>true</c>。</returns>
        private async Task<bool> IsFileTooLargeAsync(
            Windows.Storage.StorageFile file,
            int maxMegabytes,
            string title)
        {
            var properties = await file.GetBasicPropertiesAsync();
            if (properties.Size <= (ulong)maxMegabytes * BYTES_PER_MEGABYTE)
            {
                return false;
            }

            await _dialogService.ShowMessageAsync(
                title,
                AppStrings.Format(
                    "Error_FileTooLargeFormat", maxMegabytes, file.Name));
            return true;
        }

        /// <summary>
        /// CSVファイルを読み込み、選択中グループのアイテム一覧にインポートします。
        /// </summary>
        /// <param name="sender">送信元ボタン。</param>
        /// <param name="e">イベント引数。</param>
        private async void OnImportCsvButtonClick(object sender, RoutedEventArgs e)
        {
            try
            {
                if (ViewModel.SelectedGroup is not { } group)
                {
                    return;
                }

                var picker = new Windows.Storage.Pickers.FileOpenPicker();
                var hwnd = WinRT.Interop.WindowNative.GetWindowHandle(this);
                WinRT.Interop.InitializeWithWindow.Initialize(picker, hwnd);
                picker.SuggestedStartLocation =
                    Windows.Storage.Pickers.PickerLocationId.DocumentsLibrary;
                picker.FileTypeFilter.Add(".csv");

                var file = await picker.PickSingleFileAsync();
                if (file is null)
                {
                    return;
                }

                if (await IsFileTooLargeAsync(
                        file,
                        MAX_CSV_FILE_MEGABYTES,
                        AppStrings.Get("CsvImport_Title")))
                {
                    return;
                }

                var buffer = await Windows.Storage.FileIO.ReadBufferAsync(file);
                var content = CsvFileEncoding.Decode(buffer.ToArray());
                await ViewModel.ImportItemsFromCsvAsync(content, group);
            }
            catch (Exception ex)
            {
                ApplicationLogger.LogError("CSVインポート", ex);
                await _dialogService.ShowMessageAsync(
                    AppStrings.Get("CsvImport_Title"),
                    Text.Format(
                        CoreStrings.Error_DetailsFormat,
                        AppStrings.Get("CsvImport_ReadFailed"),
                        ex.Message));
            }
        }

        /// <summary>
        /// 全リストとアイテムをバックアップファイルに保存します。
        /// </summary>
        /// <param name="sender">送信元ボタン。</param>
        /// <param name="e">イベント引数。</param>
        private async void OnSaveBackupButtonClick(object sender, RoutedEventArgs e)
        {
            try
            {
                var picker = new Windows.Storage.Pickers.FileSavePicker();
                var hwnd = WinRT.Interop.WindowNative.GetWindowHandle(this);
                WinRT.Interop.InitializeWithWindow.Initialize(picker, hwnd);
                picker.SuggestedStartLocation =
                    Windows.Storage.Pickers.PickerLocationId.DocumentsLibrary;
                picker.FileTypeChoices.Add(
                    AppStrings.Format(
                        "Backup_FileTypeFormat",
                        AppInfoProvider.GetProductName()),
                    new List<string> { ".json" });
                picker.SuggestedFileName = $"AppRoulette-backup-{DateTime.Now:yyyyMMdd-HHmm}";

                var file = await picker.PickSaveFileAsync();
                if (file is null)
                {
                    return;
                }

                await Windows.Storage.FileIO.WriteTextAsync(file, ViewModel.CreateBackupJson());
            }
            catch (Exception ex)
            {
                ApplicationLogger.LogError("バックアップ保存", ex);
                await _dialogService.ShowMessageAsync(
                    AppStrings.Get("BackupSave_Title"),
                    Text.Format(
                        CoreStrings.Error_DetailsFormat,
                        AppStrings.Get("BackupSave_Failed"),
                        ex.Message));
            }
        }

        /// <summary>
        /// バックアップファイルを読み込み、全リストとアイテムを置き換えます。
        /// </summary>
        /// <param name="sender">送信元ボタン。</param>
        /// <param name="e">イベント引数。</param>
        private async void OnRestoreBackupButtonClick(object sender, RoutedEventArgs e)
        {
            try
            {
                var picker = new Windows.Storage.Pickers.FileOpenPicker();
                var hwnd = WinRT.Interop.WindowNative.GetWindowHandle(this);
                WinRT.Interop.InitializeWithWindow.Initialize(picker, hwnd);
                picker.SuggestedStartLocation =
                    Windows.Storage.Pickers.PickerLocationId.DocumentsLibrary;
                picker.FileTypeFilter.Add(".json");

                var file = await picker.PickSingleFileAsync();
                if (file is null)
                {
                    return;
                }

                if (await IsFileTooLargeAsync(
                        file,
                        MAX_BACKUP_FILE_MEGABYTES,
                        AppStrings.Get("BackupRestore_Title")))
                {
                    return;
                }

                var json = await Windows.Storage.FileIO.ReadTextAsync(file);
                await ViewModel.RestoreBackupAsync(json);
            }
            catch (Exception ex)
            {
                ApplicationLogger.LogError("バックアップから復元", ex);
                await _dialogService.ShowMessageAsync(
                    AppStrings.Get("BackupRestore_Title"),
                    Text.Format(
                        CoreStrings.Error_DetailsFormat,
                        AppStrings.Get("BackupRestore_ReadFailed"),
                        ex.Message));
            }
        }
    }
}
