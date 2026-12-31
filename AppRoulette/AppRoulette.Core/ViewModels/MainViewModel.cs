using AppRoulette.Models;
using AppRoulette.Resources;
using AppRoulette.Services;
using AppRoulette.Sync;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using System.Collections.Specialized;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Globalization;
using System.Text.RegularExpressions;
using System.Threading;

namespace AppRoulette.ViewModels;

/// <summary>
/// メイン画面の ViewModel。
/// グループ管理・アイテム管理・ルーレット選択ロジックを担います。
/// </summary>
public partial class MainViewModel : ObservableObject
{
    private const int SAVE_DEBOUNCE_MS = 50;

    /// <summary>テキストの行の区切り。</summary>
    private static readonly char[] LINE_BREAKS = ['\r', '\n'];

    /// <summary>
    /// CSV の、引用符で囲んだ名前の中の改行を、つなげて読む行数の上限。
    /// </summary>
    private const int MAX_QUOTED_CSV_LINES = 20;

    /// <summary>CSV の見出しとして認める言語（日本語と英語）。</summary>
    private static readonly CultureInfo[] CSV_HEADER_CULTURES =
    [
        CultureInfo.GetCultureInfo(AppLanguage.JAPANESE_TAG),
        CultureInfo.GetCultureInfo(AppLanguage.ENGLISH_TAG),
    ];

    private readonly IRandomService _randomService;
    private readonly IItemRepository _itemRepository;
    private readonly IGroupRepository _groupRepository;
    private readonly IAppSettingsRepository _appSettingsRepository;
    private readonly IDialogService? _dialogService;
    private readonly IBackupRepository? _backupRepository;
    private readonly ISyncDeviceStateStore? _deviceStateStore;
    private readonly TimeProvider _timeProvider;
    private readonly Func<IReadOnlyList<RouletteTemplate>> _templateProvider;

    private readonly Dictionary<int, CancellationTokenSource> _saveDebounceTokens =
        new();

    /// <summary>
    /// グループごとの、最後に保存したアイテムの内容（<see cref="ItemsKey"/>）。
    /// 内容が変わっていないのに保存して、更新日時を進めないようにするために使います。
    /// </summary>
    private readonly Dictionary<int, string> _savedItemsKeys = new();

    /// <summary>
    /// 変えた日時（更新日時）を付けたあと、まだ保存できていないグループの、
    /// 日時を付けたときのアイテムの内容（<see cref="ItemsKey"/>）。
    /// 名前や並び順だけを変えたグループも入ります。
    /// 保存に失敗したものを保存し直し、そのときに更新日時を進めないために使います。
    /// </summary>
    private readonly Dictionary<int, string> _unsavedItemsKeys = new();

    /// <summary>
    /// 表示名を変えたあと、まだ保存できていないグループの識別子。
    /// リスト名の「未保存」の印を、保存できるまで出しておくために使います。
    /// </summary>
    private readonly HashSet<int> _unsavedNameIds = new();

    /// <summary>
    /// この端末の ID。<see cref="InitializeAsync"/> で覚えている ID に置き換えます。
    /// </summary>
    private Guid _deviceId = Guid.NewGuid();

    /// <summary>ルーレットアニメーション状態を管理する ViewModel。</summary>
    private SpinAnimationViewModel _spinAnimationViewModel = new();

    /// <summary>直前の <see cref="ItemsText"/> の値（改行増加検出に使用）。</summary>
    private string _previousItemsText = string.Empty;

    private ObservableCollection<RouletteGroup> _groupList =
        new();

    private ObservableCollection<RouletteItem> _editableItems =
        new();

    private RouletteGroup? _selectedGroup;

    private RouletteItem? _selectedEditableItem;

    private string _itemsText = string.Empty;

    private string _groupNameText = string.Empty;

    private int _itemCount;

    private bool _isSpinning;

    /// <summary>回すときの効果音を鳴らすか。</summary>
    private bool _isSoundEffectsEnabled = true;

    private int _selectedItemIndex = -1;

    private string _saveStatusText = CoreStrings.SaveStatus_Saved;

    private string _itemEditStatusText = string.Empty;

    private bool _isGroupNameUnsaved;

    private bool _isSyncingItemsText;

    /// <summary>
    /// テキストからアイテムを作り直すときに、同じ名前のアイテムの有効・無効を引き継ぐかどうか。
    /// CSV インポートの置き換えでは引き継がない。
    /// </summary>
    private bool _carriesOverEnabledState = true;

    /// <summary>
    /// 画面の選択が外れても、すぐに選び直すリスト。選び直していないときは <c>null</c>。
    /// 選び直す間は、変わっていない入力欄に触らないようにします。
    /// </summary>
    private RouletteGroup? _reselectingGroup;

    /// <summary>
    /// 選んでいるリストが変わっても、リスト名の入力欄を変えないかどうか。
    /// 同じリストを選び直す間だけ、「変更」を押す前の文字を残すために使います。
    /// </summary>
    private bool _keepsGroupNameText;

    private bool _isSyncingEditableItems;

    private string _syncStatusText = CoreStrings.SyncStatus_Ready;

    private string _errorTitle = string.Empty;

    private string _errorMessage = string.Empty;

    private bool _isErrorOpen;

    /// <summary>
    /// 履歴にまだ記録していないスピンの結果。記録したら <c>null</c> に戻します。
    /// </summary>
    private SpinResult? _unrecordedResult;

    /// <summary>
    /// 回転が止まったことを知らせるもの。回っていないときは <c>null</c>。
    /// </summary>
    private TaskCompletionSource? _spinCompletion;

    /// <summary>
    /// リストを作れるテンプレート。
    /// 初めて <see cref="Templates"/> を読んだときに読みます。
    /// </summary>
    private IReadOnlyList<RouletteTemplate>? _templates;

    /// <summary>
    /// ComboBox に表示するグループ一覧を取得します。
    /// </summary>
    public ObservableCollection<RouletteGroup> GroupList
    {
        get => _groupList;
        private set
        {
            if (SetProperty(ref _groupList, value))
            {
                OnPropertyChanged(nameof(SelectedGroupPositionText));
                OnPropertyChanged(nameof(HasNoGroups));
            }
        }
    }

    /// <summary>
    /// リストが 1 つも無いかどうかを取得します。
    /// すべてのリストを削除したときに、「リストがありません」を表示するのに使います。
    /// </summary>
    public bool HasNoGroups => GroupList.Count == 0;

    /// <summary>
    /// この端末の ID（リストを変えた端末として記録するもの）を取得します。
    /// </summary>
    public Guid DeviceId => _deviceId;

    /// <summary>
    /// 表形式編集 UI に表示するアイテム一覧を取得します。
    /// </summary>
    public ObservableCollection<RouletteItem> EditableItems
    {
        get => _editableItems;
        private set => SetProperty(ref _editableItems, value);
    }

    /// <summary>
    /// <see cref="EditableItems"/> の行を作り直す直前に発生します。
    /// 画面は、打っている途中の重みを、ここで今の行に確定します。
    /// 確定しないまま行を作り直すと、入力欄が使い回されて、
    /// 打った値が別のアイテムに入るためです。
    /// </summary>
    public event EventHandler? EditableItemsReplacing;

    /// <summary>
    /// 現在選択中のグループを取得または設定します。
    /// </summary>
    public RouletteGroup? SelectedGroup
    {
        get => _selectedGroup;
        set
        {
            if (SetProperty(ref _selectedGroup, value))
            {
                SpinCommand.NotifyCanExecuteChanged();
                RenameGroupCommand.NotifyCanExecuteChanged();
                ResetGroupNameCommand.NotifyCanExecuteChanged();
                DuplicateGroupCommand.NotifyCanExecuteChanged();
                DeleteGroupCommand.NotifyCanExecuteChanged();
                MoveGroupUpCommand.NotifyCanExecuteChanged();
                MoveGroupDownCommand.NotifyCanExecuteChanged();
                OnPropertyChanged(nameof(SelectedGroupPositionText));
                OnSelectedGroupChanged(value);
            }
        }
    }

    /// <summary>
    /// 選択中グループがグループ一覧内の何番目かを取得します。
    /// </summary>
    public string SelectedGroupPositionText
    {
        get
        {
            if (SelectedGroup is null)
            {
                return string.Empty;
            }

            var index = GroupList.IndexOf(SelectedGroup);
            return index >= 0 ? $"{index + 1}/{GroupList.Count}" : string.Empty;
        }
    }

    /// <summary>
    /// 表形式編集 UI で選択中のアイテムを取得または設定します。
    /// </summary>
    public RouletteItem? SelectedEditableItem
    {
        get => _selectedEditableItem;
        set
        {
            if (SetProperty(ref _selectedEditableItem, value))
            {
                UpdateItemEditCommandStates();
            }
        }
    }

    /// <summary>
    /// 選択中グループの編集用表示名を取得または設定します。
    /// </summary>
    public string GroupNameText
    {
        get => _groupNameText;
        set
        {
            if (SetProperty(ref _groupNameText, value))
            {
                RenameGroupCommand.NotifyCanExecuteChanged();
                UpdateGroupNameUnsavedState();
            }
        }
    }

    /// <summary>
    /// テキストエリアに表示するアイテムテキスト（1行1アイテム）を取得または設定します。
    /// </summary>
    public string ItemsText
    {
        get => _itemsText;
        set
        {
            if (SetProperty(ref _itemsText, value))
            {
                OnItemsTextChanged(value);
            }
        }
    }

    /// <summary>
    /// 現在のグループのアイテム数を取得します。
    /// ComboBox 右隣に表示します。
    /// </summary>
    public int ItemCount
    {
        get => _itemCount;
        private set
        {
            if (SetProperty(ref _itemCount, value))
            {
                SpinCommand.NotifyCanExecuteChanged();
                OnPropertyChanged(nameof(CanSpinNow));
                OnPropertyChanged(nameof(ItemCountStatusText));
            }
        }
    }

    /// <summary>
    /// 現在のアイテム数と最大値を「現在数/最大値」で取得します。
    /// </summary>
    public string ItemCountStatusText =>
        $"{ItemCount}/{RouletteGroup.MAX_ITEM_COUNT}";

    /// <summary>
    /// ルーレットが回転中かどうかを取得または設定します。
    /// フェーズ6のアニメーションから変更されます。
    /// </summary>
    public bool IsSpinning
    {
        get => _isSpinning;
        set
        {
            if (SetProperty(ref _isSpinning, value))
            {
                if (value)
                {
                    _spinCompletion = new TaskCompletionSource(
                        TaskCreationOptions.RunContinuationsAsynchronously);
                }
                else
                {
                    _spinCompletion?.TrySetResult();
                    _spinCompletion = null;
                }

                SpinCommand.NotifyCanExecuteChanged();
                ClearHistoryCommand.NotifyCanExecuteChanged();
                OnPropertyChanged(nameof(CanSpinNow));
                OnPropertyChanged(nameof(IsNotSpinning));
            }
        }
    }

    /// <summary>
    /// ルーレットが回転中でないかどうかを取得します。
    /// 回っている間に編集やほかの操作をできないようにするため、
    /// 部品の活性状態のバインディングに使用します。
    /// </summary>
    public bool IsNotSpinning => !IsSpinning;

    /// <summary>
    /// ルーレットを開始できるかどうかを取得します。
    /// UI 側のボタン等の活性状態バインディングに使用します。
    /// </summary>
    public bool CanSpinNow => SpinCommand.CanExecute(null);

    /// <summary>
    /// ルーレット盤面・抽選の対象となる有効なアイテム一覧を取得します。
    /// IsEnabled が false のアイテムは除外されます。
    /// </summary>
    public IReadOnlyList<RouletteItem> WheelItems =>
        SelectedGroup?.Items.Where(item => item.IsEnabled).ToList()
        ?? (IReadOnlyList<RouletteItem>)Array.Empty<RouletteItem>();

    /// <summary>
    /// 選択中グループの「当たったら除外」モードを取得または設定します。
    /// 設定変更時は SQLite に永続化します。
    /// </summary>
    public bool IsExcludeOnWinEnabled
    {
        get => SelectedGroup?.ExcludeOnWin ?? false;
        set
        {
            if (SelectedGroup is null || SelectedGroup.ExcludeOnWin == value)
            {
                return;
            }

            SelectedGroup.ExcludeOnWin = value;
            Stamp(SelectedGroup, Now());
            MarkUnsaved(SelectedGroup);
            OnPropertyChanged();
            _ = SaveExcludeOnWinSafelyAsync(SelectedGroup);
        }
    }

    /// <summary>
    /// 回すときの効果音（境目の「カチッ」と止まったときの「ポーン」）を
    /// 鳴らすかを取得または設定します。変えたときは保存します。
    /// </summary>
    public bool IsSoundEffectsEnabled
    {
        get => _isSoundEffectsEnabled;
        set
        {
            if (SetProperty(ref _isSoundEffectsEnabled, value))
            {
                _ = SaveSoundEffectsEnabledSafelyAsync(value);
            }
        }
    }

    /// <summary>
    /// 選択中グループで、除外中（「有効」を外した）のアイテムの数を取得します。
    /// </summary>
    public int ExcludedItemCount =>
        SelectedGroup?.Items.Count(item => !item.IsEnabled) ?? 0;

    /// <summary>
    /// 除外中のアイテムの数とすべてのアイテムの数を「除外中：2 / 6」の形で取得します。
    /// </summary>
    public string ExclusionStatusText =>
        Text.Format(
            CoreStrings.Exclusion_StatusFormat,
            ExcludedItemCount,
            SelectedGroup?.Items.Count ?? 0);

    /// <summary>
    /// 「除外中」の表示を出すかどうかを取得します。
    /// 「当たったら除外」が ON のときか、除外中のアイテムがあるときに出します。
    /// </summary>
    public bool IsExclusionStatusVisible =>
        SelectedGroup is not null
        && (SelectedGroup.ExcludeOnWin || ExcludedItemCount > 0);

    /// <summary>
    /// ルーレットの出目アイテムインデックス（0 始まり）を取得します。
    /// -1 は未選択を示します。
    /// </summary>
    public int SelectedItemIndex
    {
        get => _selectedItemIndex;
        private set => SetProperty(ref _selectedItemIndex, value);
    }

    /// <summary>
    /// 直近のスピンの結果を取得します。
    /// まだ回していないとき、当たったアイテムを除外したあと、
    /// 除外したアイテムを戻したあとは <c>null</c> です。
    /// </summary>
    public SpinResult? LastResult { get; private set; }

    /// <summary>
    /// 現在の保存状態の表示テキストを取得します。
    /// </summary>
    public string SaveStatusText
    {
        get => _saveStatusText;
        private set => SetProperty(ref _saveStatusText, value);
    }

    /// <summary>
    /// 表形式編集 UI の入力状態や警告メッセージを取得します。
    /// </summary>
    public string ItemEditStatusText
    {
        get => _itemEditStatusText;
        private set => SetProperty(ref _itemEditStatusText, value);
    }

    /// <summary>
    /// 選択中グループが未保存の変更があるかどうかを取得します。
    /// </summary>
    public bool IsGroupNameUnsaved
    {
        get => _isGroupNameUnsaved;
        private set => SetProperty(ref _isGroupNameUnsaved, value);
    }

    /// <summary>
    /// ルーレットアニメーション状態を管理する ViewModel を取得します。
    /// </summary>
    public SpinAnimationViewModel SpinAnimation
    {
        get => _spinAnimationViewModel;
    }

    /// <summary>グループデータを読み込み初期状態に設定するコマンド。</summary>
    public IAsyncRelayCommand InitializeCommand { get; }

    /// <summary>
    /// ルーレットを回してアイテムをランダムに選択するコマンド。
    /// アイテムが 1 件以上存在し、かつ回転中でない場合に実行可能。
    /// </summary>
    public IRelayCommand SpinCommand { get; }

    /// <summary>
    /// 利用者に確認したうえで、選択中のグループの全アイテムをクリアするコマンド。
    /// </summary>
    public IAsyncRelayCommand ClearItemsCommand { get; }

    /// <summary>
    /// 選択中のグループ名を変更するコマンド。
    /// </summary>
    public IAsyncRelayCommand RenameGroupCommand { get; }

    /// <summary>
    /// 選択中のグループ名を既定形式でリセットするコマンド。
    /// </summary>
    public IAsyncRelayCommand ResetGroupNameCommand { get; }

    /// <summary>
    /// 新しいグループを追加するコマンド。
    /// </summary>
    public IAsyncRelayCommand AddGroupCommand { get; }

    /// <summary>
    /// 選択中のグループを複製するコマンド。
    /// </summary>
    public IAsyncRelayCommand DuplicateGroupCommand { get; }

    /// <summary>
    /// 選択中のグループを削除するコマンド。
    /// </summary>
    public IAsyncRelayCommand DeleteGroupCommand { get; }

    /// <summary>
    /// 選択中のグループを1つ上へ移動するコマンド。
    /// </summary>
    public IAsyncRelayCommand MoveGroupUpCommand { get; }

    /// <summary>
    /// 選択中のグループを1つ下へ移動するコマンド。
    /// </summary>
    public IAsyncRelayCommand MoveGroupDownCommand { get; }

    /// <summary>表形式編集 UI に新しいアイテム行を追加するコマンド。</summary>
    public IRelayCommand AddItemRowCommand { get; }

    /// <summary>表形式編集 UI の選択行を削除するコマンド。</summary>
    public IRelayCommand DeleteSelectedItemRowCommand { get; }

    /// <summary>表形式編集 UI の選択行を1つ上へ移動するコマンド。</summary>
    public IRelayCommand MoveItemRowUpCommand { get; }

    /// <summary>表形式編集 UI の選択行を1つ下へ移動するコマンド。</summary>
    public IRelayCommand MoveItemRowDownCommand { get; }

    /// <summary>表形式編集 UI のアイテムを名前順に並び替えるコマンド。</summary>
    public IRelayCommand SortItemsCommand { get; }

    /// <summary>表形式編集 UI のアイテムをシャッフルするコマンド。</summary>
    public IRelayCommand ShuffleItemsCommand { get; }

    /// <summary>全グループを OneDrive フォルダーと手動同期するコマンド。</summary>
    public IAsyncRelayCommand SyncAllCommand { get; }

    /// <summary>
    /// 利用者に確認したうえで、すべてのリストの履歴を消去するコマンド。
    /// </summary>
    public IAsyncRelayCommand ClearHistoryCommand { get; }

    /// <summary>
    /// 確認のあと、選択中グループの除外したアイテムをすべて有効に戻すコマンドを取得します。
    /// </summary>
    public IAsyncRelayCommand RestoreExcludedItemsCommand { get; }

    /// <summary>
    /// 履歴の画面の状態を取得します。
    /// </summary>
    public HistoryViewModel History { get; }

    /// <summary>
    /// テンプレートからリストを作って選択するコマンド。
    /// 引数は作る元の <see cref="RouletteTemplate"/> です。
    /// </summary>
    public IAsyncRelayCommand<RouletteTemplate> AddGroupFromTemplateCommand
    {
        get;
    }

    /// <summary>
    /// リストを作れるテンプレート（名前は表示言語のもの）を取得します。
    /// 読めない場合はログに記録し、空の一覧を返します。
    /// </summary>
    public IReadOnlyList<RouletteTemplate> Templates =>
        _templates ??= LoadTemplatesSafely();

    /// <summary>
    /// テンプレートからリストを作れるかどうかを取得します。
    /// </summary>
    public bool HasTemplates => Templates.Count > 0;

    /// <summary>
    /// 同期状態の表示テキストを取得します。
    /// </summary>
    public string SyncStatusText
    {
        get => _syncStatusText;
        private set => SetProperty(ref _syncStatusText, value);
    }

    /// <summary>
    /// 利用者に知らせるエラーの見出しを取得します。
    /// </summary>
    public string ErrorTitle
    {
        get => _errorTitle;
        private set => SetProperty(ref _errorTitle, value);
    }

    /// <summary>
    /// 利用者に知らせるエラーの内容を取得します。
    /// </summary>
    public string ErrorMessage
    {
        get => _errorMessage;
        private set => SetProperty(ref _errorMessage, value);
    }

    /// <summary>
    /// エラーの知らせを表示しているかどうかを取得または設定します。
    /// 利用者が知らせを閉じると false になります。
    /// </summary>
    public bool IsErrorOpen
    {
        get => _isErrorOpen;
        set => SetProperty(ref _isErrorOpen, value);
    }

    /// <summary>
    /// <see cref="MainViewModel"/> を初期化します。
    /// </summary>
    /// <param name="randomService">ランダム生成サービス。</param>
    /// <param name="itemRepository">SQLite Item リポジトリ。</param>
    /// <param name="groupRepository">SQLite Group リポジトリ。</param>
    /// <param name="appSettingsRepository">アプリ設定リポジトリ。</param>
    /// <param name="syncFolder">
    /// 同期フォルダー。null の場合は、<paramref name="syncLocationResolver"/> を
    /// 渡さない限り同期しません。
    /// </param>
    /// <param name="dialogService">
    /// 確認やメッセージを表示するサービス。
    /// null の場合は確認せずに実行し、メッセージも表示しません。
    /// </param>
    /// <param name="backupRepository">
    /// バックアップからの復元で全データを置き換えるリポジトリ。null の場合は復元できません。
    /// </param>
    /// <param name="deviceStateStore">
    /// 端末の ID を覚えておく場所。null の場合は、起動のたびに新しい ID を使います。
    /// </param>
    /// <param name="timeProvider">
    /// 今の日時を返すもの。null の場合は <see cref="TimeProvider.System"/>。
    /// </param>
    /// <param name="templateProvider">
    /// 初めて起動したときに入れるテンプレートを返す処理。
    /// null の場合は <see cref="RouletteTemplates.LoadBundled()"/>。
    /// </param>
    /// <param name="historyRepository">
    /// 回した結果（履歴）を保存する場所。null の場合は保存しません。
    /// </param>
    /// <param name="syncLocationResolver">
    /// 同期先から同期フォルダーを求める処理。渡すと、同期先（OneDrive・iCloud Drive）を
    /// 選べるようになり、<paramref name="syncFolder"/> の代わりに同期のたびに求めます。
    /// </param>
    public MainViewModel(
        IRandomService randomService,
        IItemRepository itemRepository,
        IGroupRepository groupRepository,
        IAppSettingsRepository appSettingsRepository,
        SyncFolder? syncFolder = null,
        IDialogService? dialogService = null,
        IBackupRepository? backupRepository = null,
        ISyncDeviceStateStore? deviceStateStore = null,
        TimeProvider? timeProvider = null,
        Func<IReadOnlyList<RouletteTemplate>>? templateProvider = null,
        IHistoryRepository? historyRepository = null,
        ISyncLocationResolver? syncLocationResolver = null)
    {
        _randomService = randomService;
        _itemRepository = itemRepository;
        _groupRepository = groupRepository;
        _appSettingsRepository = appSettingsRepository;
        _syncFolder = syncFolder;
        _syncLocationResolver = syncLocationResolver;
        _dialogService = dialogService;
        _backupRepository = backupRepository;
        _deviceStateStore = deviceStateStore;
        _timeProvider = timeProvider ?? TimeProvider.System;
        _templateProvider = templateProvider ?? RouletteTemplates.LoadBundled;
        History = new HistoryViewModel(historyRepository, _timeProvider);
        InitializeCommand = new AsyncRelayCommand(InitializeAsync);
        SpinCommand = new RelayCommand(Spin, CanSpin);
        ClearItemsCommand = new AsyncRelayCommand(ClearItemsAsync);
        RenameGroupCommand = new AsyncRelayCommand(RenameGroupAsync, CanRenameGroup);
        ResetGroupNameCommand = new AsyncRelayCommand(
            ResetGroupNameAsync,
            CanResetGroupName);
        AddGroupCommand = new AsyncRelayCommand(AddGroupAsync);
        DuplicateGroupCommand = new AsyncRelayCommand(DuplicateGroupAsync, CanDuplicateGroup);
        DeleteGroupCommand = new AsyncRelayCommand(DeleteGroupAsync, CanDeleteGroup);
        MoveGroupUpCommand = new AsyncRelayCommand(MoveGroupUpAsync, CanMoveGroupUp);
        MoveGroupDownCommand = new AsyncRelayCommand(MoveGroupDownAsync, CanMoveGroupDown);
        AddItemRowCommand = new RelayCommand(AddItemRow, CanAddItemRow);
        DeleteSelectedItemRowCommand = new RelayCommand(DeleteSelectedItemRow, CanDeleteSelectedItemRow);
        MoveItemRowUpCommand = new RelayCommand(MoveItemRowUp, CanMoveItemRowUp);
        MoveItemRowDownCommand = new RelayCommand(MoveItemRowDown, CanMoveItemRowDown);
        SortItemsCommand = new RelayCommand(SortItems, CanReorderItems);
        ShuffleItemsCommand = new RelayCommand(ShuffleItems, CanReorderItems);
        SyncAllCommand = new AsyncRelayCommand(
            SyncAllAsync,
            () => IsSyncAvailable);
        ClearHistoryCommand = new AsyncRelayCommand(
            ClearHistoryAsync,
            () => IsNotSpinning);
        RestoreExcludedItemsCommand = new AsyncRelayCommand(
            RestoreExcludedItemsAsync, CanRestoreExcludedItems);
        AddGroupFromTemplateCommand =
            new AsyncRelayCommand<RouletteTemplate>(AddGroupFromTemplateAsync);

        EditableItems.CollectionChanged += EditableItems_CollectionChanged;
    }

    /// <summary>
    /// 端末の ID を読み、グループとアイテムを SQLite から読み込みます。
    /// 初めて起動したときは、テンプレートからリストを作ります。
    /// 前回起動時に選択されたグループを復元します。
    /// 読み込めない場合は、利用者に知らせます。
    /// </summary>
    private async Task InitializeAsync()
    {
        await LoadDeviceIdAsync();
        await LoadSoundEffectsEnabledAsync();
        await LoadAppearanceAsync();

        List<RouletteGroup> groups;
        int lastSelectedGroupId;
        try
        {
            groups = await LoadGroupsAsync();
            lastSelectedGroupId = await _appSettingsRepository.GetLastSelectedGroupIdAsync();
        }
        catch (Exception ex)
        {
            // データベースを開けないなどで読み込めない場合も、アプリを落とさずに知らせる
            ApplicationLogger.LogError("データ読み込み", ex);
            SaveStatusText = CoreStrings.SaveStatus_LoadFailed;
            ShowError(
                CoreStrings.Error_LoadFailedTitle,
                Text.Format(
                    CoreStrings.Error_DetailsFormat,
                    CoreStrings.Error_LoadFailedMessage,
                    ex.Message));
            return;
        }

        await LoadHistorySafelyAsync();
        GroupList = new ObservableCollection<RouletteGroup>(groups);

        // 前回起動時に選択されたグループを復元
        var selectedGroup = groups.FirstOrDefault(g => g.Id == lastSelectedGroupId)
            ?? (GroupList.Count > 0 ? GroupList[0] : null);
        SelectedGroup = selectedGroup;
        UpdateGroupCommandStates();

        // 起動したときの同期は、画面の準備が済んでから呼ぶ側で行う
        // （初めての同期では、合わせ方を選ぶダイアログを出すため）
        _isLoaded = true;
    }

    /// <summary>
    /// 効果音を鳴らすかの設定を読みます。
    /// 読めない場合はログに記録し、鳴らす設定のままにします。
    /// </summary>
    private async Task LoadSoundEffectsEnabledAsync()
    {
        try
        {
            // 読んだ値を保存し直さないよう、フィールドに入れて知らせる
            _isSoundEffectsEnabled =
                await _appSettingsRepository.GetSoundEffectsEnabledAsync();
            OnPropertyChanged(nameof(IsSoundEffectsEnabled));
        }
        catch (Exception ex)
        {
            ApplicationLogger.LogError("効果音の設定の読み込み", ex);
        }
    }

    /// <summary>
    /// 効果音を鳴らすかの設定を保存します。
    /// 保存できない場合はログに記録します（この起動の間は変えた設定で動きます）。
    /// </summary>
    /// <param name="isEnabled">鳴らす場合は <c>true</c>。</param>
    private async Task SaveSoundEffectsEnabledSafelyAsync(bool isEnabled)
    {
        try
        {
            await _appSettingsRepository
                .SaveSoundEffectsEnabledAsync(isEnabled);
        }
        catch (Exception ex)
        {
            ApplicationLogger.LogError("効果音の設定の保存", ex);
        }
    }

    /// <summary>
    /// 覚えている端末の ID を読みます。
    /// 読めない場合はログに記録し、この起動のあいだだけ使う新しい ID のままにします。
    /// </summary>
    private async Task LoadDeviceIdAsync()
    {
        if (_deviceStateStore is null)
        {
            return;
        }

        try
        {
            var state = await _deviceStateStore.LoadAsync();
            _deviceId = state.DeviceId;
            _syncState = state;
            OnPropertyChanged(nameof(DeviceId));
            OnPropertyChanged(nameof(SyncTarget));
        }
        catch (Exception ex)
        {
            ApplicationLogger.LogError("端末の ID の読み込み", ex);
        }
    }

    /// <summary>
    /// 全グループとそのアイテムを SQLite から読み込みます。
    /// 初めて起動したとき（リストも削除の記録も無く、初回の準備が済んでいないとき）は、
    /// テンプレートからリストを作ります。すべて削除したあとは作り直しません。
    /// </summary>
    /// <returns>表示順に並んだグループ一覧。</returns>
    private async Task<List<RouletteGroup>> LoadGroupsAsync()
    {
        var groups = (await _groupRepository.GetGroupsAsync()).ToList();
        if (!await _appSettingsRepository.GetInitialSetupDoneAsync())
        {
            if (groups.Count == 0
                && (await _groupRepository.GetDeletedGroupsAsync()).Count == 0)
            {
                await AddTemplateGroupsAsync();
                groups = (await _groupRepository.GetGroupsAsync()).ToList();
            }

            await _appSettingsRepository.SaveInitialSetupDoneAsync();
        }

        // SQLite から各グループのアイテムを読み込み、グループに充填
        foreach (var group in groups)
        {
            var dbItems = await _itemRepository.GetItemsByGroupAsync(group.Id);
            group.Items = dbItems
                .Select(item => new RouletteItem(item.Label)
                {
                    Uuid = item.Uuid,
                    Weight = item.Weight,
                    IsEnabled = item.IsEnabled,
                })
                .ToList();
            MarkSaved(group.Id, ItemsKey(group.Items));
        }

        return groups;
    }

    /// <summary>
    /// テンプレートから、初めて起動したときのリストを作って保存します。
    /// </summary>
    private async Task AddTemplateGroupsAsync()
    {
        var now = Now();
        var templates = _templateProvider();
        for (var i = 0; i < templates.Count; i++)
        {
            var group = CreateNewGroup(templates[i].Name, sortOrder: i, now);
            group.Items = templates[i].CreateItems();
            await _groupRepository.SaveGroupWithItemsAsync(group, group.Items);
        }
    }

    /// <summary>
    /// 今の日時を、同期で使う精度（ミリ秒まで）で返します。
    /// </summary>
    /// <returns>今の日時（UTC）。</returns>
    private DateTimeOffset Now() =>
        SyncTimestamp.Truncate(_timeProvider.GetUtcNow());

    /// <summary>
    /// グループを、この端末が指定した日時に変えたものとして記録します。
    /// </summary>
    /// <param name="group">変えたグループ。</param>
    /// <param name="now">変えた日時。</param>
    private void Stamp(RouletteGroup group, DateTimeOffset now)
    {
        group.UpdatedAt = now;
        group.UpdatedBy = _deviceId;

        // 変えたリストを、少し待ってから同期フォルダーに書く（3.4）
        RequestSync();
    }

    /// <summary>
    /// この端末で作る新しいグループを用意します（まだ保存しません）。
    /// 少し待ってから同期フォルダーに書くよう、同期を予約します。
    /// </summary>
    /// <param name="displayName">表示名。</param>
    /// <param name="sortOrder">並び順。</param>
    /// <param name="now">作った日時。</param>
    /// <returns>新しいグループ。</returns>
    private RouletteGroup CreateNewGroup(
        string displayName,
        long sortOrder,
        DateTimeOffset now)
    {
        RequestSync();
        return new RouletteGroup
        {
            DisplayName = displayName,
            SortOrder = sortOrder,
            CreatedAt = now,
            UpdatedAt = now,
            UpdatedBy = _deviceId,
        };
    }

    /// <summary>
    /// 新しく追加するグループの並び順を返します。
    /// 今あるグループの最大値の次で、グループが無いときは 0 です。
    /// </summary>
    /// <returns>並び順。</returns>
    private long NextSortOrder() =>
        GroupList.Count == 0 ? 0 : GroupList.Max(group => group.SortOrder) + 1;

    /// <summary>
    /// アイテムの内容（ID、重み、有効・無効、名前の並び）を 1 つの文字列にします。
    /// 保存した内容と変わったかどうかを比べるのに使います。
    /// </summary>
    /// <param name="items">アイテムの一覧。</param>
    /// <returns>内容を表す文字列。</returns>
    private static string ItemsKey(IEnumerable<RouletteItem> items) =>
        string.Join('\n', items.Select(item =>
            $"{SyncFormat.IdText(item.Uuid)}|{item.Weight}"
            + $"|{(item.IsEnabled ? 1 : 0)}|{item.Name}"));

    /// <summary>
    /// 変えた日時（更新日時）を付けたグループを、まだ保存できていないものとして
    /// 覚えます。<see cref="MarkSaved"/> を呼ぶまで、保存し直す対象になります。
    /// </summary>
    /// <param name="group">変えたグループ。</param>
    private void MarkUnsaved(RouletteGroup group) =>
        _unsavedItemsKeys.TryAdd(
            group.Id,
            _savedItemsKeys.GetValueOrDefault(group.Id, string.Empty));

    /// <summary>
    /// グループを、アイテムも含めて保存できたものとして覚えます。
    /// </summary>
    /// <param name="groupId">グループの識別子。</param>
    /// <param name="itemsKey">
    /// 保存したアイテムの内容（<see cref="ItemsKey"/>）。
    /// </param>
    private void MarkSaved(int groupId, string itemsKey)
    {
        _savedItemsKeys[groupId] = itemsKey;
        _unsavedItemsKeys.Remove(groupId);
        _unsavedNameIds.Remove(groupId);
    }

    /// <summary>
    /// 消したグループの、保存した内容の記録を消します。
    /// </summary>
    /// <param name="groupId">グループの識別子。</param>
    private void ForgetSaveState(int groupId)
    {
        _savedItemsKeys.Remove(groupId);
        _unsavedItemsKeys.Remove(groupId);
        _unsavedNameIds.Remove(groupId);
    }

    /// <summary>
    /// 保存できたことを表示します。
    /// 保存できていないグループがほかに残っている間は、失敗の表示のままにします。
    /// </summary>
    private void ShowSavedStatus() =>
        SaveStatusText = _unsavedItemsKeys.Count == 0
            ? CoreStrings.SaveStatus_Saved
            : CoreStrings.SaveStatus_Failed;

    /// <summary>
    /// エラーを利用者に知らせます。
    /// 前の知らせを表示している場合は、新しい内容に置き換えます。
    /// </summary>
    /// <param name="title">知らせの見出し。</param>
    /// <param name="message">知らせの内容。</param>
    public void ShowError(string title, string message)
    {
        ErrorTitle = title;
        ErrorMessage = message;
        IsErrorOpen = true;
    }

    /// <summary>
    /// 保存の失敗をログに記録し、保存状態の表示を「保存失敗」にして利用者に知らせます。
    /// </summary>
    /// <param name="context">ログに記録する処理の説明。</param>
    /// <param name="message">利用者に知らせる、保存できなかった内容。</param>
    /// <param name="exception">発生した例外。</param>
    private void ReportSaveFailure(string context, string message, Exception exception)
    {
        SaveStatusText = CoreStrings.SaveStatus_Failed;
        ApplicationLogger.LogError(context, exception);
        ShowError(
            CoreStrings.Error_SaveFailedTitle,
            Text.Format(
                CoreStrings.Error_DetailsFormat,
                message,
                exception.Message));
    }

    /// <summary>
    /// ルーレットを回してアイテムをランダムに選択します。
    /// 各アイテムの Weight 値に基づいて確率的に選択されます。
    /// </summary>
    private void Spin()
    {
        var wheelItems = WheelItems;
        if (wheelItems.Count == 0)
        {
            return;
        }

        var selectedItem = _randomService.SelectByWeight(wheelItems);
        if (selectedItem is not null && SelectedGroup is not null)
        {
            LastResult = new SpinResult(
                SelectedGroup.Uuid,
                SelectedGroup.DisplayName,
                selectedItem.Uuid,
                selectedItem.Name);
            _unrecordedResult = LastResult;
            SelectedItemIndex = wheelItems.ToList().IndexOf(selectedItem);
        }
    }

    /// <summary>
    /// 出ている結果を、クリップボードにコピーする 1 行
    /// 「リスト名：項目名」にして返します。
    /// </summary>
    /// <returns>コピーする文字。結果が出ていないときは <c>null</c>。</returns>
    public string? CreateResultCopyText() =>
        LastResult is { } result
            ? Text.Format(
                CoreStrings.Result_CopyTextFormat,
                result.ListName,
                result.ItemName)
            : null;

    /// <summary>
    /// 直近のスピンの結果を履歴に記録します。
    /// 回転のアニメーションが止まったとき（結果を出す前）に呼びます。
    /// 保存できなかった場合は、利用者に知らせます。
    /// </summary>
    public async Task RecordSpinResultAsync()
    {
        if (_unrecordedResult is not { } spin)
        {
            return;
        }

        _unrecordedResult = null;
        var result = new SyncSpinResult(
            Guid.NewGuid(),
            spin.ListId,
            spin.ItemId,
            spin.ItemName,
            Now());
        try
        {
            await History.AddAsync(result, LiveRouletteIds());
        }
        catch (Exception ex)
        {
            ReportSaveFailure(
                "履歴の保存",
                CoreStrings.Error_SaveHistoryFailed,
                ex);
        }

        RefreshHistory();

        // 自分の履歴ファイルを、少し待ってから同期フォルダーに書く（3.4）
        RequestSync();
    }

    /// <summary>
    /// 履歴を読みます。読めない場合は、利用者に知らせて、空の履歴で続けます。
    /// </summary>
    private async Task LoadHistorySafelyAsync()
    {
        try
        {
            await History.LoadAsync();
        }
        catch (Exception ex)
        {
            ApplicationLogger.LogError("履歴の読み込み", ex);
            ShowError(
                CoreStrings.Error_LoadFailedTitle,
                Text.Format(
                    CoreStrings.Error_DetailsFormat,
                    CoreStrings.Error_LoadHistoryFailed,
                    ex.Message));
        }
    }

    /// <summary>
    /// 削除したリストの、この端末の履歴を消します。
    /// 消せなかった場合は、利用者に知らせます。
    /// </summary>
    /// <param name="rouletteId">削除したリストの ID。</param>
    private async Task RemoveHistoryOfSafelyAsync(Guid rouletteId)
    {
        try
        {
            await History.RemoveRouletteAsync(rouletteId);
        }
        catch (Exception ex)
        {
            ReportSaveFailure(
                "削除したリストの履歴の削除",
                CoreStrings.Error_DeleteHistoryFailed,
                ex);
        }

        RefreshHistory();
    }

    /// <summary>
    /// 利用者に確認したうえで、すべてのリストの履歴を消去します。
    /// </summary>
    private async Task ClearHistoryAsync()
    {
        if (!History.HasAnyResults)
        {
            return;
        }

        if (!await ConfirmAsync(
                CoreStrings.ClearHistory_Title,
                DeletesOnAllDevices
                    ? CoreStrings.ClearHistory_SyncedMessage
                    : CoreStrings.ClearHistory_Message,
                CoreStrings.ClearHistory_ConfirmButton))
        {
            return;
        }

        await ClearHistorySafelyAsync();
    }

    /// <summary>
    /// すべてのリストの履歴を、今の日時で消去します。
    /// 消せなかった場合は、利用者に知らせます。
    /// </summary>
    private async Task ClearHistorySafelyAsync()
    {
        try
        {
            await History.ClearAsync(Now());
        }
        catch (Exception ex)
        {
            ReportSaveFailure(
                "履歴の消去",
                CoreStrings.Error_ClearHistoryFailed,
                ex);
        }

        RefreshHistory();

        // 消した日時と空の履歴ファイルを、ほかの端末にも伝える（2.4）
        RequestSync();
    }

    /// <summary>
    /// 選択中のリストに合わせて、画面に出す履歴を作り直します。
    /// </summary>
    private void RefreshHistory() =>
        History.Refresh(SelectedGroup?.Uuid, LiveRouletteIds(), _deviceId);

    /// <summary>
    /// 端末の中にあるリストの ID を返します。
    /// </summary>
    /// <returns>リストの ID。</returns>
    private HashSet<Guid> LiveRouletteIds() =>
        GroupList.Select(group => group.Uuid).ToHashSet();

    /// <summary>
    /// 「当たったら除外」モードが有効な場合、
    /// 直近の当選アイテムを抽選対象から除外して保存します。
    /// 有効なアイテムが残り1件の場合は除外しません。
    /// </summary>
    public void ExcludeWinnerIfNeeded()
    {
        if (LastResult is not { } result
            || SelectedGroup is null
            || SelectedGroup.Uuid != result.ListId
            || !SelectedGroup.ExcludeOnWin)
        {
            return;
        }

        if (SelectedGroup.Items.Count(item => item.IsEnabled) <= 1)
        {
            return;
        }

        // 結果を出している間に同期でリストが新しくなることがあるので、ID で探す
        var winner = SelectedGroup.Items
            .FirstOrDefault(item => item.Uuid == result.ItemId);
        if (winner is null)
        {
            return;
        }

        // 編集UIには名前が空の行もあり、位置がリストとずれるため、ID で探す
        var editableItem = EditableItems
            .FirstOrDefault(item => item.Uuid == result.ItemId);
        winner.IsEnabled = false;
        LastResult = null;
        SelectedItemIndex = -1;

        if (editableItem is not null)
        {
            // 編集UIのクローンにも反映し、保存処理を発火させる
            editableItem.IsEnabled = false;
        }
        else
        {
            ScheduleItemsSave(SelectedGroup);
        }

        OnPropertyChanged(nameof(WheelItems));
        SpinCommand.NotifyCanExecuteChanged();
        OnPropertyChanged(nameof(CanSpinNow));
    }

    /// <summary>
    /// 「当たったら除外」設定を保存し、失敗時は利用者に知らせます。
    /// </summary>
    /// <param name="group">保存対象のグループ。</param>
    private async Task SaveExcludeOnWinSafelyAsync(RouletteGroup group)
    {
        try
        {
            await SavePendingItemsAsync(group);
        }
        catch (Exception ex)
        {
            ReportSaveFailure(
                "当たったら除外設定保存",
                CoreStrings.Error_ExcludeOnWinSaveFailed,
                ex);
        }
    }

    /// <summary>
    /// 除外したアイテムを戻せるかどうかを返します。
    /// 回転中でなく、除外中のアイテムがある場合に <c>true</c>。
    /// </summary>
    private bool CanRestoreExcludedItems() =>
        !IsSpinning && ExcludedItemCount > 0;

    /// <summary>
    /// 確認のあと、選択中グループのアイテムをすべて有効に戻します。
    /// </summary>
    private async Task RestoreExcludedItemsAsync()
    {
        if (!CanRestoreExcludedItems())
        {
            return;
        }

        var group = SelectedGroup!;
        if (!await ConfirmAsync(
                CoreStrings.RestoreExcluded_Title,
                Text.Format(
                    CoreStrings.RestoreExcluded_MessageFormat,
                    group.DisplayName,
                    ExcludedItemCount),
                CoreStrings.RestoreExcluded_ConfirmButton))
        {
            return;
        }

        // 確認の間にリストを切り替えたり、回し始めたりしたときは戻さない
        if (!ReferenceEquals(group, SelectedGroup)
            || !CanRestoreExcludedItems())
        {
            return;
        }

        RestoreExcludedItems();
    }

    /// <summary>
    /// 選択中グループのアイテムをすべて有効に戻し、保存を予約します。
    /// 当選の表示も消し、戻した盤面で次の回を始めます。
    /// </summary>
    private void RestoreExcludedItems()
    {
        LastResult = null;

        // 1 件ずつ反映すると保存の予約が重なるため、まとめて反映する
        _isSyncingEditableItems = true;
        try
        {
            foreach (var item in EditableItems)
            {
                item.IsEnabled = true;
            }
        }
        finally
        {
            _isSyncingEditableItems = false;
        }

        UpdateCanUncheckedForAllItems();
        ApplyEditableItemsToSelectedGroup();
    }

    /// <summary>
    /// プロパティの変更を知らせます。
    /// 盤面のアイテム、選択中グループ、「当たったら除外」、回転中かどうかが
    /// 変わったときは、「除外中」の表示とリセットの可否の変更も知らせます。
    /// </summary>
    /// <param name="e">変更されたプロパティの情報。</param>
    protected override void OnPropertyChanged(PropertyChangedEventArgs e)
    {
        base.OnPropertyChanged(e);
        if (e.PropertyName is nameof(WheelItems)
            or nameof(ItemCount)
            or nameof(SelectedGroup)
            or nameof(IsExcludeOnWinEnabled)
            or nameof(IsSpinning))
        {
            OnPropertyChanged(nameof(ExcludedItemCount));
            OnPropertyChanged(nameof(ExclusionStatusText));
            OnPropertyChanged(nameof(IsExclusionStatusVisible));

            // コンストラクターでコマンドを作る前にも呼ばれる
            RestoreExcludedItemsCommand?.NotifyCanExecuteChanged();
        }
    }

    /// <summary>
    /// ルーレットを開始できるかどうかを返します。
    /// 有効なアイテムが 1 件以上存在し、かつ回転中でない場合に <c>true</c>。
    /// </summary>
    private bool CanSpin() =>
        !IsSpinning
        && SelectedGroup is not null
        && SelectedGroup.Items.Any(item => item.IsEnabled);

    /// <summary>
    /// 選択中グループの表示名を変更して保存します。
    /// </summary>
    private async Task RenameGroupAsync()
    {
        if (SelectedGroup is null)
        {
            return;
        }

        var displayName = GroupNameText.Trim();
        if (string.IsNullOrWhiteSpace(displayName))
        {
            return;
        }

        var group = SelectedGroup;
        var isRenamed = displayName != group.DisplayName;
        if (!isRenamed && !_unsavedItemsKeys.ContainsKey(group.Id))
        {
            // 変わっていなければ、更新日時を進めない
            UpdateGroupNameUnsavedState();
            return;
        }

        try
        {
            SaveStatusText = CoreStrings.SaveStatus_Saving;
            if (isRenamed)
            {
                group.DisplayName = displayName;
                Stamp(group, Now());
                MarkUnsaved(group);
                _unsavedNameIds.Add(group.Id);
                OnPropertyChanged(nameof(GroupList));
            }

            await SavePendingItemsAsync(group);
        }
        catch (Exception ex)
        {
            ReportSaveFailure(
                "グループ名保存",
                Text.Format(CoreStrings.Error_RenameFailedFormat, displayName),
                ex);
        }
    }

    /// <summary>
    /// 選択中グループの表示名を変更できるかどうかを返します。
    /// </summary>
    /// <returns>変更可能な場合は <c>true</c>。</returns>
    private bool CanRenameGroup() =>
        SelectedGroup is not null && !string.IsNullOrWhiteSpace(GroupNameText);

    /// <summary>
    /// 選択中グループ名の入力欄を既定名へリセットします。
    /// </summary>
    private Task ResetGroupNameAsync()
    {
        if (SelectedGroup is null)
        {
            return Task.CompletedTask;
        }

        GroupNameText = CoreStrings.NewGroupName;
        return Task.CompletedTask;
    }

    /// <summary>
    /// 選択中グループ名をリセットできるかどうかを返します。
    /// </summary>
    /// <returns>リセット可能な場合は <c>true</c>。</returns>
    private bool CanResetGroupName() => SelectedGroup is not null;

    /// <summary>
    /// 選択中グループを複製できるかどうかを返します。
    /// </summary>
    /// <returns>複製可能な場合は <c>true</c>。</returns>
    private bool CanDuplicateGroup() => SelectedGroup is not null;

    /// <summary>
    /// グループ名入力欄の未保存状態を更新します。
    /// 変更を保存できていない間は、入力欄が今の名前と同じでも未保存とします。
    /// </summary>
    private void UpdateGroupNameUnsavedState()
    {
        IsGroupNameUnsaved = SelectedGroup is not null
            && (IsTypingGroupName()
                || _unsavedNameIds.Contains(SelectedGroup.Id));
    }

    /// <summary>
    /// リスト名の入力欄に、「変更」を押す前の文字があるかどうかを返します。
    /// </summary>
    /// <returns>今の名前と違う文字がある場合は <c>true</c>。</returns>
    private bool IsTypingGroupName() =>
        SelectedGroup is not null
        && GroupNameText.Trim() != SelectedGroup.DisplayName;

    /// <summary>
    /// 新しいグループを追加して選択します。
    /// </summary>
    private Task AddGroupAsync() =>
        AddNewGroupAsync(CoreStrings.NewGroupName, new List<RouletteItem>());

    /// <summary>
    /// テンプレートの名前とアイテムで新しいグループを作って保存し、選択します。
    /// </summary>
    /// <param name="template">作る元のテンプレート。</param>
    private Task AddGroupFromTemplateAsync(RouletteTemplate? template) =>
        template is null
            ? Task.CompletedTask
            : AddNewGroupAsync(template.Name, template.CreateItems());

    /// <summary>
    /// テンプレートを読みます。読めない場合はログに記録し、空の一覧を返します。
    /// </summary>
    /// <returns>テンプレートの一覧。</returns>
    private IReadOnlyList<RouletteTemplate> LoadTemplatesSafely()
    {
        try
        {
            return _templateProvider();
        }
        catch (Exception ex)
        {
            ApplicationLogger.LogError("テンプレートの読み込み", ex);
            return Array.Empty<RouletteTemplate>();
        }
    }

    /// <summary>
    /// 新しいグループを一覧の最後に追加して保存し、選択します。
    /// 保存できなかった場合は、利用者に知らせます。
    /// </summary>
    /// <param name="displayName">グループの表示名。</param>
    /// <param name="items">グループのアイテム。</param>
    private async Task AddNewGroupAsync(
        string displayName,
        List<RouletteItem> items)
    {
        try
        {
            SaveStatusText = CoreStrings.SaveStatus_Saving;
            var group = CreateNewGroup(displayName, NextSortOrder(), Now());
            group.Items = items;
            await _groupRepository.SaveGroupWithItemsAsync(group, items);
            MarkSaved(group.Id, ItemsKey(group.Items));

            GroupList.Add(group);
            SelectedGroup = group;
            ShowSavedStatus();
            UpdateGroupCommandStates();
        }
        catch (Exception ex)
        {
            ReportSaveFailure(
                "グループ追加",
                CoreStrings.Error_AddGroupFailed,
                ex);
        }
    }

    /// <summary>
    /// 選択中のグループを複製して選択します。
    /// アイテムの有効・無効と「当たったら除外」の設定も引き継ぎます。
    /// </summary>
    private async Task DuplicateGroupAsync()
    {
        if (SelectedGroup is null)
        {
            return;
        }

        try
        {
            SaveStatusText = CoreStrings.SaveStatus_Saving;
            var sourceGroup = SelectedGroup;
            var displayName = Text.Format(
                CoreStrings.DuplicateGroupNameFormat,
                sourceGroup.DisplayName);

            // 複製したリストの項目は別の項目なので、新しい ID を付ける
            var copiedItems = sourceGroup.Items
                .Select(CloneItem)
                .ToList();
            foreach (var item in copiedItems)
            {
                item.Uuid = Guid.NewGuid();
            }

            var group = CreateNewGroup(displayName, NextSortOrder(), Now());
            group.ExcludeOnWin = sourceGroup.ExcludeOnWin;
            group.Items = copiedItems;
            await _groupRepository.SaveGroupWithItemsAsync(group, copiedItems);
            MarkSaved(group.Id, ItemsKey(copiedItems));

            GroupList.Add(group);
            SelectedGroup = group;
            ShowSavedStatus();
            UpdateGroupCommandStates();
        }
        catch (Exception ex)
        {
            ReportSaveFailure(
                "グループ複製",
                CoreStrings.Error_DuplicateGroupFailed,
                ex);
        }
    }

    /// <summary>
    /// 利用者に確認したうえで、選択中のグループを削除します。
    /// </summary>
    private async Task DeleteGroupAsync()
    {
        if (!CanDeleteGroup() || SelectedGroup is null)
        {
            return;
        }

        var group = SelectedGroup;
        var message = group.Items.Count > 0
            ? Text.Format(
                DeletesOnAllDevices
                    ? CoreStrings.DeleteGroup_WithItemsSyncedMessageFormat
                    : CoreStrings.DeleteGroup_WithItemsMessageFormat,
                group.DisplayName,
                group.Items.Count)
            : Text.Format(
                DeletesOnAllDevices
                    ? CoreStrings.DeleteGroup_SyncedMessageFormat
                    : CoreStrings.DeleteGroup_MessageFormat,
                group.DisplayName);
        if (!await ConfirmDeleteAsync(CoreStrings.DeleteGroup_Title, message))
        {
            return;
        }

        // 確認の間に、同期でリストが消えたときは、もう削除するものが無い
        if (!GroupList.Contains(group))
        {
            return;
        }

        try
        {
            SaveStatusText = CoreStrings.SaveStatus_Saving;
            var currentIndex = GroupList.IndexOf(group);

            // 保存待ちのアイテムが、削除したリストに書き込まれないようにする
            CancelPendingItemSave(group.Id);

            // 削除の記録にしてアイテムも消す。ほかのリストの並び順は振り直さない
            await _groupRepository.DeleteGroupAsync(group.Id, Now(), _deviceId);
            RequestSync();
            ForgetSaveState(group.Id);
            GroupList.Remove(group);

            SelectedGroup = GroupList.Count == 0
                ? null
                : GroupList[Math.Min(currentIndex, GroupList.Count - 1)];
            ShowSavedStatus();
            UpdateGroupCommandStates();
        }
        catch (Exception ex)
        {
            ReportSaveFailure(
                "グループ削除",
                CoreStrings.Error_DeleteGroupFailed,
                ex);
            return;
        }

        await RemoveHistoryOfSafelyAsync(group.Uuid);
    }

    /// <summary>
    /// 選択中のグループを1つ上へ移動します。
    /// </summary>
    private async Task MoveGroupUpAsync()
    {
        if (!CanMoveGroupUp())
        {
            return;
        }

        await MoveSelectedGroupAsync(-1);
    }

    /// <summary>
    /// 選択中のグループを1つ下へ移動します。
    /// </summary>
    private async Task MoveGroupDownAsync()
    {
        if (!CanMoveGroupDown())
        {
            return;
        }

        await MoveSelectedGroupAsync(1);
    }

    /// <summary>
    /// 選択中のグループを指定方向へ移動して表示順を保存します。
    /// </summary>
    /// <param name="direction">移動方向。上へは -1、下へは 1。</param>
    private async Task MoveSelectedGroupAsync(int direction)
    {
        if (SelectedGroup is null)
        {
            return;
        }

        var changedGroups = new List<RouletteGroup>();
        try
        {
            SaveStatusText = CoreStrings.SaveStatus_Saving;
            var selectedGroup = SelectedGroup;
            var oldIndex = GroupList.IndexOf(selectedGroup);
            var newIndex = oldIndex + direction;
            RunWhileReselecting(selectedGroup, IsTypingGroupName(), () =>
            {
                GroupList.Move(oldIndex, newIndex);
                changedGroups = RenumberGroups();

                // 順番を入れ替えると、画面のリストの選択が外れる。
                // 保存できなくても同じリストを選んだままにするため、
                // 保存の前に選び直す
                SelectedGroup = selectedGroup;
            });
            UpdateGroupCommandStates();

            // 並び順と一緒に更新日時も書くので、アイテムを保存できていない
            // リストは先に保存し、古いアイテムに新しい日時が付かないようにする
            foreach (var group in GetUnsavedGroups()
                .Intersect(changedGroups))
            {
                await SavePendingItemsAsync(group);
            }

            await _groupRepository.SaveGroupOrderAsync(changedGroups);
            ShowSavedStatus();
        }
        catch (Exception ex)
        {
            changedGroups.ForEach(MarkUnsaved);
            ReportSaveFailure(
                "グループ並び替え",
                CoreStrings.Error_MoveGroupFailed,
                ex);
        }
    }

    /// <summary>
    /// 画面の選択が外れることがある処理を行い、その中で同じリストを選び直します。
    /// その間は、入力欄の打っている途中の文字を残します。
    /// </summary>
    /// <param name="group">
    /// 選び直すリスト。別のリストに移るときは <c>null</c>。
    /// </param>
    /// <param name="isTypingName">
    /// リスト名の入力欄に、「変更」を押す前の文字があるかどうか。
    /// </param>
    /// <param name="action">一覧を変え、リストを選び直す処理。</param>
    private void RunWhileReselecting(
        RouletteGroup? group,
        bool isTypingName,
        Action action)
    {
        _reselectingGroup = group;
        _keepsGroupNameText = group is not null && isTypingName;
        try
        {
            action();
        }
        finally
        {
            _reselectingGroup = null;
            _keepsGroupNameText = false;
        }
    }

    /// <summary>
    /// 並べ替えたあとのグループに、表示順の並び順（0 から）を振り直します。
    /// 値が変わったグループだけを、この端末が今変えたものとして記録します。
    /// </summary>
    /// <returns>並び順が変わったグループの一覧。</returns>
    private List<RouletteGroup> RenumberGroups()
    {
        var now = Now();
        var changed = new List<RouletteGroup>();
        for (var i = 0; i < GroupList.Count; i++)
        {
            var group = GroupList[i];
            if (group.SortOrder == i)
            {
                continue;
            }

            group.SortOrder = i;
            Stamp(group, now);
            changed.Add(group);
        }

        return changed;
    }

    /// <summary>
    /// 選択中のグループを削除できるかどうかを返します。
    /// 最後の 1 つのリストも削除できます。
    /// </summary>
    /// <returns>削除可能な場合は <c>true</c>。</returns>
    private bool CanDeleteGroup() => SelectedGroup is not null;

    /// <summary>
    /// 選択中のグループを上へ移動できるかどうかを返します。
    /// </summary>
    /// <returns>上へ移動可能な場合は <c>true</c>。</returns>
    private bool CanMoveGroupUp() =>
        SelectedGroup is not null && GroupList.IndexOf(SelectedGroup) > 0;

    /// <summary>
    /// 選択中のグループを下へ移動できるかどうかを返します。
    /// </summary>
    /// <returns>下へ移動可能な場合は <c>true</c>。</returns>
    private bool CanMoveGroupDown() =>
        SelectedGroup is not null
        && GroupList.IndexOf(SelectedGroup) >= 0
        && GroupList.IndexOf(SelectedGroup) < GroupList.Count - 1;

    /// <summary>
    /// グループ操作コマンドの実行可否を更新します。
    /// </summary>
    private void UpdateGroupCommandStates()
    {
        RenameGroupCommand.NotifyCanExecuteChanged();
        ResetGroupNameCommand.NotifyCanExecuteChanged();
        DuplicateGroupCommand.NotifyCanExecuteChanged();
        DeleteGroupCommand.NotifyCanExecuteChanged();
        MoveGroupUpCommand.NotifyCanExecuteChanged();
        MoveGroupDownCommand.NotifyCanExecuteChanged();
        OnPropertyChanged(nameof(HasNoGroups));
        OnPropertyChanged(nameof(SelectedGroupPositionText));
    }

    /// <summary>
    /// 表形式編集 UI に新しいアイテム行を追加します。
    /// </summary>
    private void AddItemRow()
    {
        if (!CanAddItemRow())
        {
            return;
        }

        var item = new RouletteItem(CreateNewItemName());
        item.PropertyChanged += EditableItem_PropertyChanged;
        EditableItems.Add(item);
        SelectedEditableItem = item;
        ApplyEditableItemsToSelectedGroup();
    }

    /// <summary>
    /// 表形式編集 UI にアイテム行を追加できるかどうかを返します。
    /// </summary>
    private bool CanAddItemRow() =>
        SelectedGroup is not null && EditableItems.Count < RouletteGroup.MAX_ITEM_COUNT;

    /// <summary>
    /// 選択中のアイテム行を削除します。
    /// </summary>
    private void DeleteSelectedItemRow()
    {
        if (SelectedEditableItem is null)
        {
            return;
        }

        var index = EditableItems.IndexOf(SelectedEditableItem);
        EditableItems.Remove(SelectedEditableItem);
        SelectedEditableItem = EditableItems.Count == 0
            ? null
            : EditableItems[Math.Min(index, EditableItems.Count - 1)];
        ApplyEditableItemsToSelectedGroup();
    }

    /// <summary>
    /// 選択中のアイテム行を削除できるかどうかを返します。
    /// </summary>
    private bool CanDeleteSelectedItemRow() => SelectedEditableItem is not null;

    /// <summary>
    /// 選択中のアイテム行を1つ上へ移動します。
    /// </summary>
    private void MoveItemRowUp()
    {
        MoveSelectedItemRow(-1);
    }

    /// <summary>
    /// 選択中のアイテム行を1つ下へ移動します。
    /// </summary>
    private void MoveItemRowDown()
    {
        MoveSelectedItemRow(1);
    }

    /// <summary>
    /// 選択中のアイテム行を指定方向へ移動します。
    /// </summary>
    /// <param name="direction">移動方向。上へは -1、下へは 1。</param>
    private void MoveSelectedItemRow(int direction)
    {
        var selectedRow = SelectedEditableItem;
        if (selectedRow is null)
        {
            return;
        }

        var oldIndex = EditableItems.IndexOf(selectedRow);
        var newIndex = oldIndex + direction;
        if (oldIndex < 0 || newIndex < 0 || newIndex >= EditableItems.Count)
        {
            return;
        }

        EditableItems.Move(oldIndex, newIndex);

        // 行を動かすと、画面の一覧の選択が外れる
        SelectedEditableItem = selectedRow;
        ApplyEditableItemsToSelectedGroup();
    }

    /// <summary>
    /// 選択中のアイテム行を上へ移動できるかどうかを返します。
    /// </summary>
    private bool CanMoveItemRowUp() =>
        SelectedEditableItem is not null && EditableItems.IndexOf(SelectedEditableItem) > 0;

    /// <summary>
    /// 選択中のアイテム行を下へ移動できるかどうかを返します。
    /// </summary>
    private bool CanMoveItemRowDown() =>
        SelectedEditableItem is not null
        && EditableItems.IndexOf(SelectedEditableItem) >= 0
        && EditableItems.IndexOf(SelectedEditableItem) < EditableItems.Count - 1;

    /// <summary>
    /// アイテムを名前順に並び替えます。
    /// </summary>
    private void SortItems()
    {
        var sortedItems = EditableItems
            .OrderBy(item => item.Name, StringComparer.CurrentCultureIgnoreCase)
            .Select(CloneItem)
            .ToList();
        ReplaceEditableItems(sortedItems);
        SelectedEditableItem = EditableItems.FirstOrDefault();
        ApplyEditableItemsToSelectedGroup();
    }

    /// <summary>
    /// アイテムをランダム順に並び替えます。
    /// </summary>
    private void ShuffleItems()
    {
        var selectedRow = SelectedEditableItem;

        // 残り（0～i）から 1 つ選んで i に置くことを、後ろから順にくり返す。
        // Move(i, j) にすると、出ない並びができる
        for (var i = EditableItems.Count - 1; i > 0; i--)
        {
            var j = _randomService.Next(i + 1);
            EditableItems.Move(j, i);
        }

        // 行を動かすと、画面の一覧の選択が外れる
        SelectedEditableItem = selectedRow;
        ApplyEditableItemsToSelectedGroup();
    }

    /// <summary>
    /// アイテムの並び替え操作が可能かどうかを返します。
    /// </summary>
    private bool CanReorderItems() => EditableItems.Count > 1;

    /// <summary>
    /// 表形式編集 UI の各コマンドの実行可否を更新します。
    /// </summary>
    private void UpdateItemEditCommandStates()
    {
        AddItemRowCommand.NotifyCanExecuteChanged();
        DeleteSelectedItemRowCommand.NotifyCanExecuteChanged();
        MoveItemRowUpCommand.NotifyCanExecuteChanged();
        MoveItemRowDownCommand.NotifyCanExecuteChanged();
        SortItemsCommand.NotifyCanExecuteChanged();
        ShuffleItemsCommand.NotifyCanExecuteChanged();
    }

    /// <summary>
    /// 表形式編集 UI の状態表示とコマンド状態を更新します。
    /// </summary>
    private void UpdateItemEditState()
    {
        var duplicateNames = EditableItems
            .Select(item => item.Name.Trim())
            .Where(name => !string.IsNullOrWhiteSpace(name))
            .GroupBy(name => name, StringComparer.CurrentCultureIgnoreCase)
            .Where(group => group.Count() > 1)
            .Select(group => group.Key)
            .Take(3)
            .ToList();

        var messages = new List<string>();
        if (EditableItems.Count >= RouletteGroup.MAX_ITEM_COUNT)
        {
            messages.Add(Text.Format(
                CoreStrings.ItemEdit_MaxFormat,
                RouletteGroup.MAX_ITEM_COUNT));
        }

        if (duplicateNames.Count > 0)
        {
            messages.Add(Text.Format(
                CoreStrings.ItemEdit_DuplicatesFormat,
                string.Join(", ", duplicateNames)));
        }

        ItemEditStatusText = string.Join(" / ", messages);
        UpdateItemEditCommandStates();
    }

    /// <summary>
    /// 表形式編集 UI の内容を選択中グループ、テキスト、保存処理へ反映します。
    /// </summary>
    private void ApplyEditableItemsToSelectedGroup()
    {
        if (_isSyncingEditableItems || SelectedGroup is null)
        {
            return;
        }

        var items = CreateItemsFromRows();
        SelectedGroup.Items = items;
        ItemCount = items.Count;
        SelectedItemIndex = -1;
        SetItemsTextWithoutParsing(items);
        UpdateItemEditState();
        ScheduleItemsSave(SelectedGroup);
        OnPropertyChanged(nameof(WheelItems));
        SpinCommand.NotifyCanExecuteChanged();
        OnPropertyChanged(nameof(CanSpinNow));
    }

    /// <summary>
    /// 編集UIの行から、リストに入れるアイテムの一覧を作ります。
    /// 名前が空の行は入れません。
    /// </summary>
    /// <returns>リストに入れるアイテムの一覧。</returns>
    private List<RouletteItem> CreateItemsFromRows() =>
        EditableItems
            .Where(item => !string.IsNullOrWhiteSpace(item.Name))
            .Take(RouletteGroup.MAX_ITEM_COUNT)
            .Select(CreateItemFromRow)
            .ToList();

    /// <summary>
    /// アイテム一覧を表形式編集 UI へ反映します。
    /// 画面で打っている途中の重みは、作り直す前の行に確定します。
    /// </summary>
    /// <param name="items">反映するアイテム一覧。</param>
    /// <returns>
    /// 確定して重みが変わった、作り直す前の行。無ければ <c>null</c>。
    /// </returns>
    private RouletteItem? ReplaceEditableItems(IEnumerable<RouletteItem> items)
    {
        RouletteItem? committedRow;
        _isSyncingEditableItems = true;
        try
        {
            committedRow = CommitTypedWeight();
            foreach (var item in EditableItems)
            {
                item.PropertyChanged -= EditableItem_PropertyChanged;
            }

            EditableItems.Clear();
            foreach (var item in items.Take(RouletteGroup.MAX_ITEM_COUNT).Select(CloneItem))
            {
                item.PropertyChanged += EditableItem_PropertyChanged;
                EditableItems.Add(item);
            }
        }
        finally
        {
            _isSyncingEditableItems = false;
        }

        SelectedEditableItem = EditableItems.FirstOrDefault();
        UpdateItemEditState();
        UpdateCanUncheckedForAllItems();
        return committedRow;
    }

    /// <summary>
    /// 画面で打っている途中の重みを、今の行に確定してもらいます。
    /// </summary>
    /// <returns>確定して重みが変わった行。無ければ <c>null</c>。</returns>
    private RouletteItem? CommitTypedWeight()
    {
        var weights = EditableItems
            .Select(row => (Row: row, row.Weight))
            .ToList();
        EditableItemsReplacing?.Invoke(this, EventArgs.Empty);
        return weights
            .FirstOrDefault(before => before.Row.Weight != before.Weight)
            .Row;
    }

    /// <summary>
    /// 選んでいるリストのアイテムを、「詳細」タブの行とテキストに出します。
    /// 同じリストを選び直したときは、アイテムが変わっていなければ触らず、
    /// 変わっていれば、打っている途中だった重みを同じアイテムに入れます。
    /// </summary>
    /// <param name="group">選んでいるリスト。</param>
    private void ShowItems(RouletteGroup group)
    {
        var isReselected = ReferenceEquals(group, _reselectingGroup);
        if (isReselected
            && ItemsKey(CreateItemsFromRows()) == ItemsKey(group.Items))
        {
            return;
        }

        var committedRow = ReplaceEditableItems(group.Items);

        // テキストから作り直すと、アイテムの ID や有効・無効が変わることがある
        SetItemsTextWithoutParsing(group.Items);
        ItemCount = group.Items.Count;
        if (isReselected
            && committedRow is not null
            && EditableItems.FirstOrDefault(
                row => row.Uuid == committedRow.Uuid) is { } sameRow)
        {
            // 届いた内容を残したまま、この端末の新しい編集として保存する
            sameRow.Weight = committedRow.Weight;
        }
    }

    /// <summary>
    /// テキスト入力の再解析を行わずに <see cref="ItemsText"/> を更新します。
    /// </summary>
    /// <param name="items">テキスト化するアイテム一覧。</param>
    private void SetItemsTextWithoutParsing(IEnumerable<RouletteItem> items)
    {
        var text = FormatItems(items);
        _isSyncingItemsText = true;
        try
        {
            ItemsText = text;
        }
        finally
        {
            _isSyncingItemsText = false;
        }

        _previousItemsText = text;
    }

    /// <summary>
    /// 編集用アイテムコレクションの変更を処理します。
     /// </summary>
     private void EditableItems_CollectionChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        if (e.OldItems is not null)
        {
            foreach (RouletteItem item in e.OldItems)
            {
                item.PropertyChanged -= EditableItem_PropertyChanged;
            }
        }

        if (e.NewItems is not null)
        {
            foreach (RouletteItem item in e.NewItems)
            {
                item.PropertyChanged -= EditableItem_PropertyChanged;
                item.PropertyChanged += EditableItem_PropertyChanged;
            }
        }

        if (!_isSyncingEditableItems)
        {
            UpdateItemEditState();
            UpdateCanUncheckedForAllItems();
        }
    }

    /// <summary>
    /// 表形式編集 UI の行プロパティ変更を処理します。
    /// 名前か重みが変わったら、「選択削除」などが今変えた行に効くように、
    /// その行を選びます。画面の入力欄の変更で選ぶと、行を作り直すたびに、
    /// 最初の値が入っただけの行を選んでしまうので、ここで選びます。
    /// </summary>
    private void EditableItem_PropertyChanged(object? sender, PropertyChangedEventArgs e)
       {
           // チェックを外せるかどうかは画面だけの値なので、編集とみなさない
           // （リストを選んだだけで保存しないようにするため）
           if (_isSyncingEditableItems
               || e.PropertyName == nameof(RouletteItem.CanUnchecked))
           {
               return;
           }

           if (e.PropertyName == nameof(RouletteItem.IsEnabled))
           {
               // 有効状態が変わった場合、すべてのアイテムのCanUncheckedを更新
               UpdateCanUncheckedForAllItems();
           }
           else
           {
               SelectedEditableItem = sender as RouletteItem;
           }

           ApplyEditableItemsToSelectedGroup();
       }

       /// <summary>
       /// すべてのアイテムの「チェック外し可能」フラグを更新します。
       /// 有効なアイテムが2個以下の場合、有効なアイテムはチェック外し不可になります。
       /// </summary>
       private void UpdateCanUncheckedForAllItems()
       {
           var enabledCount = EditableItems.Count(item => item.IsEnabled);
           foreach (var item in EditableItems)
           {
               // 有効なアイテムが2個以下で、かつこのアイテムが有効な場合は外せない
               item.CanUnchecked = !(enabledCount <= 2 && item.IsEnabled);
           }
       }

    /// <summary>
    /// 新規アイテム行の重複しない既定名を作成します。
    /// </summary>
    private string CreateNewItemName()
    {
        if (EditableItems.All(item => !string.Equals(
                item.Name,
                CoreStrings.NewItemName,
                StringComparison.CurrentCultureIgnoreCase)))
        {
            return CoreStrings.NewItemName;
        }

        for (var i = 2; i <= RouletteGroup.MAX_ITEM_COUNT; i++)
        {
            var name = Text.Format(
                CoreStrings.NewItemNumberedNameFormat,
                CoreStrings.NewItemName,
                i);
            if (EditableItems.All(item => !string.Equals(
                    item.Name,
                    name,
                    StringComparison.CurrentCultureIgnoreCase)))
            {
                return name;
            }
        }

        return CoreStrings.NewItemName;
    }

    /// <summary>
    /// アイテムの編集用コピーを作成します。ID（UUID）も同じにします。
    /// </summary>
    /// <param name="item">コピー元アイテム。</param>
    /// <returns>コピーされたアイテム。</returns>
    private static RouletteItem CloneItem(RouletteItem item) =>
       new(item.Name)
       {
           Uuid = item.Uuid,
           Weight = item.Weight,
           IsEnabled = item.IsEnabled,
           CanUnchecked = item.CanUnchecked,
       };

    /// <summary>
    /// 編集UIの行から、リストに入れるアイテムを作ります。
    /// 名前の前後の空白は、テキストの読み込みや同期と同じく取ります。
    /// 行の名前は、「Big Apple」の「Big 」のような入力の途中かもしれないため、変えません。
    /// </summary>
    /// <param name="row">編集UIの行。</param>
    /// <returns>リストに入れるアイテム。</returns>
    private static RouletteItem CreateItemFromRow(RouletteItem row)
    {
        var item = CloneItem(row);
        item.Name = row.Name.Trim();
        return item;
    }

    /// <summary>
    /// 利用者に確認したうえで、選択中のグループの全アイテムをクリアします。
    /// アイテムが無い場合は確認しません。
    /// </summary>
    private async Task ClearItemsAsync()
    {
        if (SelectedGroup is null)
        {
            return;
        }

        var group = SelectedGroup;
        if (group.Items.Count > 0
            && !await ConfirmDeleteAsync(
                CoreStrings.ClearItems_Title,
                Text.Format(
                    CoreStrings.ClearItems_MessageFormat,
                    group.DisplayName,
                    group.Items.Count)))
        {
            return;
        }

        // 確認の間に、同期でリストが消えて選択が移ったときは、別のリストを空にしない
        if (!ReferenceEquals(group, SelectedGroup))
        {
            return;
        }

        ClearItems();
    }

    /// <summary>
    /// 削除操作の実行を利用者に確認します。
    /// ダイアログサービスが無い場合は、確認せずに実行を許可します。
    /// </summary>
    /// <param name="title">確認のタイトル。</param>
    /// <param name="message">確認の本文。</param>
    /// <returns>削除を実行する場合は <c>true</c>。</returns>
    private Task<bool> ConfirmDeleteAsync(string title, string message) =>
        ConfirmAsync(title, message, CoreStrings.Button_Delete);

    /// <summary>
    /// 操作の実行を利用者に確認します。
    /// ダイアログサービスが無い場合は、確認せずに実行を許可します。
    /// </summary>
    /// <param name="title">確認のタイトル。</param>
    /// <param name="message">確認の本文。</param>
    /// <param name="confirmButtonText">実行ボタンの表示テキスト。</param>
    /// <returns>操作を実行する場合は <c>true</c>。</returns>
    private Task<bool> ConfirmAsync(string title, string message, string confirmButtonText) =>
        _dialogService?.ConfirmAsync(title, message, confirmButtonText)
        ?? Task.FromResult(true);

    /// <summary>
    /// 利用者にメッセージを表示します。
    /// ダイアログサービスが無い場合は何もしません。
    /// </summary>
    /// <param name="title">メッセージのタイトル。</param>
    /// <param name="message">メッセージの本文。</param>
    private Task ShowMessageAsync(string title, string message) =>
        _dialogService?.ShowMessageAsync(title, message)
        ?? Task.CompletedTask;

    /// <summary>
    /// 選択中のグループの全アイテムをクリアします。
    /// アイテムをクリアした後、SQLite にも同期します。
    /// </summary>
    private void ClearItems()
    {
        if (SelectedGroup is null)
        {
            return;
        }

        SelectedGroup.Items.Clear();
        ItemsText = string.Empty;
        ReplaceEditableItems(Array.Empty<RouletteItem>());
        ItemCount = 0;
        SelectedItemIndex = -1;

        ScheduleItemsSave(SelectedGroup);
    }

    /// <summary>
    /// テキストから作り直したアイテムに、作り直す前のアイテムのうち
    /// 同じ名前のものの ID（UUID）と、指定した場合は有効・無効を引き継ぎます。
    /// テキストから作ると名前の前後の空白が取れるため、空白を除いて比べます。
    /// 同じ名前のアイテムが複数ある場合は、出てくる順に対応させます。
    /// ID を引き継ぐのは、履歴が指す項目を変えないためです。
    /// </summary>
    /// <param name="previousItems">作り直す前のアイテム。</param>
    /// <param name="items">作り直したアイテム。</param>
    /// <param name="carriesOverEnabledState">有効・無効も引き継ぐ場合は <c>true</c>。</param>
    private static void CarryOverItemState(
        IEnumerable<RouletteItem> previousItems,
        IEnumerable<RouletteItem> items,
        bool carriesOverEnabledState)
    {
        var remaining = previousItems.ToList();
        foreach (var item in items)
        {
            var previous = remaining.FirstOrDefault(
                candidate => candidate.Name.Trim() == item.Name);
            if (previous is null)
            {
                continue;
            }

            item.Uuid = previous.Uuid;
            if (carriesOverEnabledState)
            {
                item.IsEnabled = previous.IsEnabled;
            }

            remaining.Remove(previous);
        }
    }

    /// <summary>
    /// <see cref="ItemsText"/> 変更時にアイテムリストとアイテム数を更新し、
    /// テキストが変わった場合は非同期で SQLite に保存します。
    /// 同じ名前のアイテムの有効・無効は引き継ぎます（CSV インポートの置き換えを除く）。
    /// </summary>
    /// <param name="value">変更後のテキスト。</param>
    private void OnItemsTextChanged(string value)
    {
        if (_isSyncingItemsText)
        {
            return;
        }

        if (SelectedGroup is null)
        {
            return;
        }

        var parsedItems = ParseItems(value);
        var items = parsedItems
            .Take(RouletteGroup.MAX_ITEM_COUNT)
            .ToList();
        // テキストには ID と有効・無効を書かないため、そのままでは
        // 全部が新しい項目になり、「有効」に戻ってしまう
        CarryOverItemState(
            SelectedGroup.Items,
            items,
            _carriesOverEnabledState);

        SelectedGroup.Items = items;
        ReplaceEditableItems(items);
        ItemCount = items.Count;
        SelectedItemIndex = -1;
        OnPropertyChanged(nameof(WheelItems));
        SpinCommand.NotifyCanExecuteChanged();
        OnPropertyChanged(nameof(CanSpinNow));

        if (value != _previousItemsText)
        {
            ScheduleItemsSave(SelectedGroup);
        }

        _previousItemsText = value;
    }

    /// <summary>
    /// 指定されたグループのアイテム保存をデバウンス付きで予約します。
    /// </summary>
    /// <param name="group">保存対象のグループ。</param>
    private void ScheduleItemsSave(RouletteGroup group)
    {
        if (_saveDebounceTokens.TryGetValue(group.Id, out var currentCts))
        {
            currentCts.Cancel();
        }

        var cts = new CancellationTokenSource();
        _saveDebounceTokens[group.Id] = cts;
        SaveStatusText = CoreStrings.SaveStatus_Saving;

        _ = SaveItemsAfterDebounceAsync(group, cts);
    }

    /// <summary>
    /// デバウンス時間の経過後に指定グループのアイテムを保存します。
    /// </summary>
    /// <param name="group">保存対象のグループ。</param>
    /// <param name="cts">キャンセル制御用トークンソース。</param>
    private async Task SaveItemsAfterDebounceAsync(
        RouletteGroup group,
        CancellationTokenSource cts)
    {
        try
        {
            await Task.Delay(SAVE_DEBOUNCE_MS, cts.Token);
            await SaveItemsAsync(group, cts.Token);
        }
        catch (OperationCanceledException)
        {
        }
        catch (Exception ex)
        {
            ReportSaveFailure(
                "アイテム保存",
                Text.Format(
                    CoreStrings.Error_SaveItemsFailedFormat,
                    group.DisplayName),
                ex);
        }
        finally
        {
            if (_saveDebounceTokens.TryGetValue(group.Id, out var currentCts)
                && ReferenceEquals(currentCts, cts))
            {
                _saveDebounceTokens.Remove(group.Id);
            }

            cts.Dispose();
        }
    }

    /// <summary>
    /// 指定グループを、アイテムと一緒に SQLite に保存します。
    /// 最後に保存した内容と同じ場合は、保存せず、更新日時も進めません
    /// （リストを選んだだけで、ほかの端末の変更より新しく見えないようにするため）。
    /// 失敗したものを保存し直すだけのときも、更新日時は進めません。
    /// </summary>
    /// <param name="group">保存対象のグループ。</param>
    /// <param name="cancellationToken">キャンセルトークン。</param>
    private async Task SaveItemsAsync(
        RouletteGroup group,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var itemsSnapshot = group.Items
            .Select(CloneItem)
            .ToList();
        var key = ItemsKey(itemsSnapshot);
        var isUnsaved =
            _unsavedItemsKeys.TryGetValue(group.Id, out var stampedKey);
        if (!isUnsaved)
        {
            stampedKey = _savedItemsKeys.GetValueOrDefault(group.Id);
        }

        if (stampedKey != key)
        {
            Stamp(group, Now());
        }
        else if (!isUnsaved)
        {
            ShowSavedStatus();
            return;
        }

        _unsavedItemsKeys[group.Id] = key;
        await _groupRepository.SaveGroupWithItemsAsync(group, itemsSnapshot);
        MarkSaved(group.Id, key);
        if (ReferenceEquals(group, SelectedGroup))
        {
            UpdateGroupNameUnsavedState();
        }

        cancellationToken.ThrowIfCancellationRequested();
        ShowSavedStatus();
    }

    /// <summary>
    /// まだ保存していない変更を、待たずに保存します。
    /// アプリを閉じるときと、起動し直す前に呼びます。
    /// 保存できなかった場合は、利用者に知らせます。
    /// </summary>
    /// <returns>すべて保存できたら <c>true</c>。</returns>
    public async Task<bool> SavePendingChangesAsync()
    {
        var isSaved = true;
        foreach (var group in GetUnsavedGroups())
        {
            try
            {
                await SavePendingItemsAsync(group);
            }
            catch (Exception ex)
            {
                isSaved = false;
                ReportPendingSaveFailure(group, ex);
            }
        }

        return isSaved;
    }

    /// <summary>
    /// まだ保存していない変更があるグループを返します。
    /// 保存を待っているもののほかに、保存に失敗したままのものも含めます。
    /// </summary>
    /// <returns>保存が要るグループ。</returns>
    private List<RouletteGroup> GetUnsavedGroups() =>
        GroupList
            .Where(group => _saveDebounceTokens.ContainsKey(group.Id)
                || _unsavedItemsKeys.ContainsKey(group.Id)
                || _savedItemsKeys.GetValueOrDefault(group.Id)
                    != ItemsKey(group.Items))
            .ToList();

    /// <summary>
    /// まだ保存していない変更を保存できなかったことを、利用者に知らせます。
    /// </summary>
    /// <param name="group">保存できなかったグループ。</param>
    /// <param name="exception">発生した例外。</param>
    private void ReportPendingSaveFailure(
        RouletteGroup group,
        Exception exception) =>
        ReportSaveFailure(
            "保存待ちのリストの保存",
            Text.Format(
                CoreStrings.Error_SaveItemsFailedFormat,
                group.DisplayName),
            exception);

    /// <summary>
    /// 指定したグループの保存待ちを取り消し、代わりに今すぐ保存します。
    /// </summary>
    /// <param name="group">保存対象のグループ。</param>
    private async Task SavePendingItemsAsync(RouletteGroup group)
    {
        CancelPendingItemSave(group.Id);
        await SaveItemsAsync(group, CancellationToken.None);
    }

    /// <summary>
    /// <see cref="SelectedGroup"/> が変わったときに、リスト名の入力欄、
    /// アイテム、履歴の表示を更新し、選択されたグループIDを永続化します。
    /// 同じリストを選び直すとき（<see cref="RunWhileReselecting"/>）は、
    /// 打っている途中のリスト名と、変わっていないアイテムには触りません。
    /// </summary>
    /// <param name="value">変更後のグループ。</param>
    private void OnSelectedGroupChanged(RouletteGroup? value)
    {
        if (value is null && _reselectingGroup is not null)
        {
            // 選択が外れただけで、すぐに同じリストを選び直す
            return;
        }

        if (!_keepsGroupNameText)
        {
            GroupNameText = value?.DisplayName ?? string.Empty;
        }

        if (value is null)
        {
            _previousItemsText = string.Empty;
            ItemsText = string.Empty;
            ReplaceEditableItems(Array.Empty<RouletteItem>());
            UpdateGroupNameUnsavedState();
            ItemCount = 0;
            RefreshHistory();
            return;
        }

        UpdateGroupNameUnsavedState();
        ShowItems(value);
        SelectedItemIndex = -1;
        OnPropertyChanged(nameof(IsExcludeOnWinEnabled));
        OnPropertyChanged(nameof(WheelItems));
        SpinCommand.NotifyCanExecuteChanged();
        OnPropertyChanged(nameof(CanSpinNow));
        RefreshHistory();

        _ = SaveLastSelectedGroupIdSafelyAsync(value.Id);
    }

    /// <summary>
    /// 最後に選択されたグループIDを保存し、失敗時はログに記録します。
    /// </summary>
    /// <param name="groupId">保存するグループID。</param>
    private async Task SaveLastSelectedGroupIdSafelyAsync(int groupId)
    {
        try
        {
            await _appSettingsRepository.SaveLastSelectedGroupIdAsync(groupId);
        }
        catch (Exception ex)
        {
            ApplicationLogger.LogError("選択グループID保存", ex);
        }
    }

    /// <summary>
    /// 改行区切りのテキストをアイテムリストに変換します。
    /// 空の行は飛ばし、各行を「アイテム名,Weight」の形式として読みます。
    /// 読み方は <see cref="ParseItemLine"/> を参照してください。
    /// </summary>
    /// <param name="text">変換元テキスト。</param>
    /// <returns>アイテムリスト。</returns>
    public static List<RouletteItem> ParseItems(string text) =>
        text.Split('\n', StringSplitOptions.RemoveEmptyEntries)
            .Select(line => line.Trim())
            .Where(line => line.Length > 0)
            .Select(ParseItemLine)
            .ToList();

    /// <summary>
    /// テキストの中で、指定した番号のアイテムが書かれている行を探します。
    /// <see cref="ParseItems"/> と同じく、空の行と空白だけの行は数えません。
    /// </summary>
    /// <param name="text">アイテムのテキスト。改行は CR、LF、CRLF のどれでもよい。</param>
    /// <param name="itemIndex">アイテムの番号（0 から）。</param>
    /// <returns>行の始まりの位置と長さ。その行が無いときは <c>null</c>。</returns>
    public static (int Start, int Length)? FindItemLine(
        string text,
        int itemIndex)
    {
        var lineIndex = 0;
        var start = 0;
        while (start < text.Length)
        {
            var end = text.IndexOfAny(LINE_BREAKS, start);
            if (end < 0)
            {
                end = text.Length;
            }

            if (!string.IsNullOrWhiteSpace(text[start..end]))
            {
                if (lineIndex == itemIndex)
                {
                    return (start, end - start);
                }

                lineIndex++;
            }

            start = end + 1;
        }

        return null;
    }

    /// <summary>
    /// 1 行をアイテムに変換します。
    /// 名前にカンマがあっても壊れないよう、最後のカンマのあとが
    /// 整数のときだけ Weight として読み、1～5 に収めます。
    /// 整数でなければ、行全体を名前、Weight を 1 とします。
    /// カンマで終わる行は、Weight の書きかけとみなします。
    ///
    /// 形式例：
    /// - "アイテムA" → Weight=1
    /// - "アイテムA,5" → Weight=5
    /// - "1,000円,3" → 名前は "1,000円"、Weight=3
    /// - "Tokyo, Japan" → 名前は "Tokyo, Japan"、Weight=1
    /// - "アイテムA," → 名前は "アイテムA"、Weight=1
    /// </summary>
    /// <param name="line">前後の空白を除いた、空でない行。</param>
    /// <returns>変換したアイテム。</returns>
    private static RouletteItem ParseItemLine(string line)
    {
        var comma = line.LastIndexOf(',');
        var weight = comma < 0 ? null : ParseWeight(line[(comma + 1)..]);
        return weight is null
            ? new RouletteItem(line)
            : new RouletteItem(line[..comma].Trim()) { Weight = weight.Value };
    }

    /// <summary>
    /// CSV の 1 行をアイテムに変換します。
    /// Excel などが、カンマのある名前を引用符で囲んで
    /// 「"1,000円",3」と保存した行は、引用符を外して読みます。
    /// 引用符で囲んだ名前の次の列が整数でも空でもない行と、
    /// 引用符で囲んでいない行は、<see cref="ParseItemLine"/> で読みます。
    /// </summary>
    /// <param name="line">余った列を除いた、空でない行。</param>
    /// <returns>変換したアイテム。</returns>
    private static RouletteItem ParseCsvLine(string line)
    {
        var match = QuotedCsvLineRegex().Match(line);
        var weight = match.Success
            ? ParseWeight(match.Groups["weight"].Value.Trim().Trim('"'))
            : null;
        if (weight is null)
        {
            return ParseItemLine(line);
        }

        var name = match.Groups["name"].Value.Replace("\"\"", "\"").Trim();
        return new RouletteItem(name) { Weight = weight.Value };
    }

    /// <summary>
    /// CSV の行から、前後の空白と、行末の余った空の列を除きます。
    /// Excel などは、列の数をそろえるために「a,3,」のように
    /// カンマを足して保存することがあります。
    /// </summary>
    /// <param name="line">CSV の行。</param>
    /// <returns>余った列を除いた行。</returns>
    private static string TrimCsvLine(string line)
    {
        var text = line.Trim();
        while (text.EndsWith(','))
        {
            text = text[..^1].TrimEnd();
        }

        return text;
    }

    /// <summary>
    /// 文字列を Weight として読みます。
    /// 空や、32 ビットに収まらない整数は、既定の 1 とします。
    /// 1～5 に収めるのは <see cref="RouletteItem.Weight"/> が行います。
    /// </summary>
    /// <param name="text">Weight の文字列。</param>
    /// <returns>読んだ値。整数でも空でもなければ <c>null</c>。</returns>
    private static int? ParseWeight(string text)
    {
        var weightText = text.Trim();
        if (!WeightTextRegex().IsMatch(weightText))
        {
            return null;
        }

        return int.TryParse(
            weightText,
            NumberStyles.AllowLeadingSign,
            CultureInfo.InvariantCulture,
            out var weight) ? weight : 1;
    }

    /// <summary>
    /// Weight として読む文字列（整数か空）に一致する正規表現を返します。
    /// </summary>
    /// <returns>正規表現。</returns>
    [GeneratedRegex(@"\A([+-]?[0-9]+)?\z")]
    private static partial Regex WeightTextRegex();

    /// <summary>
    /// 名前を引用符で囲んだ CSV の行に一致する正規表現を返します。
    /// 名前の中の引用符は、2 つ重ねて書かれているものとします。
    /// </summary>
    /// <returns>正規表現。</returns>
    [GeneratedRegex(
        "\\A\"(?<name>(?:[^\"]|\"\")*)\"\\s*(?:,(?<weight>[^,]*).*)?\\z")]
    private static partial Regex QuotedCsvLineRegex();

    /// <summary>
    /// アイテムリストを改行区切りのCSV形式テキストに変換します。
    /// 各行は「アイテム名,Weight」の形式となります。
    /// </summary>
    /// <param name="items">変換元アイテムリスト。</param>
    /// <returns>改行区切りのCSV形式テキスト。</returns>
    public static string FormatItems(IEnumerable<RouletteItem> items) =>
        string.Join('\n', items.Select(i => $"{i.Name},{i.Weight}"));

    /// <summary>
    /// 選択中グループのアイテム一覧をCSV形式のテキストに変換します。
    /// 先頭行には、表示言語の見出し（<see cref="CoreStrings.Csv_Header"/>）を
    /// 付与します。読み込むと元のアイテムに戻る形にします。
    /// </summary>
    /// <returns>CSV形式のテキスト。選択中グループがない場合はヘッダーのみを返します。</returns>
    public string ExportItemsToCsv()
    {
        var items = SelectedGroup?.Items ?? new List<RouletteItem>();
        return CoreStrings.Csv_Header + "\n"
            + string.Join('\n', items.Select(FormatCsvLine));
    }

    /// <summary>
    /// アイテムを CSV の 1 行にします。
    /// 引用符で始まる名前は、そのまま書くと、読み込むときに
    /// 名前を囲む引用符と区別できないため、引用符で囲みます。
    /// 改行のある名前も、1 つの名前として読めるように囲みます。
    /// </summary>
    /// <param name="item">アイテム。</param>
    /// <returns>CSV の行。</returns>
    private static string FormatCsvLine(RouletteItem item)
    {
        var needsQuotes = item.Name.TrimStart().StartsWith('"')
            || item.Name.IndexOfAny(LINE_BREAKS) >= 0;
        var name = needsQuotes
            ? $"\"{item.Name.Replace("\"", "\"\"")}\""
            : item.Name;
        return $"{name},{item.Weight}";
    }

    /// <summary>
    /// CSV の行のうち、引用符で囲んだ名前の中で改行しているものを、
    /// 改行を空白にして 1 行にまとめます。
    /// </summary>
    /// <param name="lines">前後の空白を除いた CSV の行。</param>
    /// <returns>1 つのアイテムを 1 行にした CSV の行。</returns>
    private static List<string> JoinQuotedCsvLines(IReadOnlyList<string> lines)
    {
        var joinedLines = new List<string>();
        var index = 0;
        while (index < lines.Count)
        {
            var (line, lineCount) = JoinQuotedCsvLine(lines, index);
            joinedLines.Add(line);
            index += lineCount;
        }

        return joinedLines;
    }

    /// <summary>
    /// 引用符で始まり、その行で閉じていない名前を、閉じる行までつなげます。
    /// 閉じる行が無いときや、つなげても引用符で囲んだ行の形にならないときは、
    /// ただの引用符とみなして、つなげません。
    /// </summary>
    /// <param name="lines">前後の空白を除いた CSV の行。</param>
    /// <param name="start">読み始める行の位置。</param>
    /// <returns>つなげた行と、使った行の数。</returns>
    private static (string Line, int LineCount) JoinQuotedCsvLine(
        IReadOnlyList<string> lines,
        int start)
    {
        var text = lines[start];
        if (!text.StartsWith('"') || HasClosedQuotes(text))
        {
            return (text, 1);
        }

        var end = Math.Min(lines.Count, start + MAX_QUOTED_CSV_LINES);
        for (var i = start + 1; i < end; i++)
        {
            if (lines[i].Length == 0)
            {
                continue;
            }

            text += " " + lines[i];
            if (HasClosedQuotes(text))
            {
                return QuotedCsvLineRegex().IsMatch(text)
                    ? (text, i - start + 1)
                    : (lines[start], 1);
            }
        }

        return (lines[start], 1);
    }

    /// <summary>
    /// 引用符がすべて閉じている（偶数個ある）かどうかを返します。
    /// 名前の中の引用符は 2 つ重ねて書くので、数を変えません。
    /// </summary>
    /// <param name="text">CSV の行。</param>
    /// <returns>閉じていれば <c>true</c>。</returns>
    private static bool HasClosedQuotes(string text) =>
        text.Count(c => c == '"') % 2 == 0;

    /// <summary>
    /// CSV の行が、見出しの行かどうかを返します。
    /// 別の言語の画面で書き出したファイルも読めるよう、
    /// 日本語と英語の見出しを両方認めます。
    /// </summary>
    /// <param name="line">CSV の行。</param>
    /// <returns>見出しの行なら <c>true</c>。</returns>
    private static bool IsCsvHeader(string line)
    {
        var text = line.Trim();
        return CSV_HEADER_CULTURES.Any(culture => string.Equals(
            text,
            CoreStrings.ResourceManager.GetString(
                nameof(CoreStrings.Csv_Header),
                culture),
            StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>
    /// CSV形式のテキストを解析し、選択中グループのアイテム一覧を置き換えます。
    /// 先頭行が見出し（日本語と英語のどちらでも）と一致する場合は、
    /// 見出しとして除外します。
    /// 既存のアイテムがある場合は置き換える前に利用者に確認し、
    /// 読み込めるアイテムが無い場合や最大件数を超えた場合は利用者に知らせます。
    /// </summary>
    /// <param name="csvContent">インポートするCSV形式のテキスト。</param>
    /// <param name="expectedGroup">
    /// ファイルを選び始めたときに選んでいたグループ。選んでいる間に、同期で
    /// 選択が移っていたら読み込みません。null の場合は確かめません。
    /// </param>
    public async Task ImportItemsFromCsvAsync(
        string csvContent,
        RouletteGroup? expectedGroup = null)
    {
        if (SelectedGroup is null || csvContent is null)
        {
            return;
        }

        if (expectedGroup is not null
            && !ReferenceEquals(expectedGroup, SelectedGroup))
        {
            return;
        }

        var normalized = csvContent
            .TrimStart('﻿')
            .Replace("\r\n", "\n")
            .Replace("\r", "\n");
        var trimmedLines = normalized
            .Split('\n')
            .Select(line => line.Trim())
            .ToList();
        var lines = JoinQuotedCsvLines(trimmedLines)
            .Select(TrimCsvLine)
            .ToList();
        var startIndex = IsCsvHeader(lines[0]) ? 1 : 0;
        var parsedItems = lines
            .Skip(startIndex)
            .Where(line => line.Length > 0)
            .Select(ParseCsvLine)
            .ToList();

        if (parsedItems.Count == 0)
        {
            await ShowMessageAsync(
                CoreStrings.CsvImport_Title,
                CoreStrings.CsvImport_NoItems);
            return;
        }

        var group = SelectedGroup;
        var items = parsedItems.Take(RouletteGroup.MAX_ITEM_COUNT).ToList();
        var skippedCount = parsedItems.Count - items.Count;
        var needsConfirm = group.Items.Count > 0;

        if (needsConfirm)
        {
            var skippedText = skippedCount > 0
                ? Text.Format(
                    CoreStrings.CsvImport_SkipFormat,
                    RouletteGroup.MAX_ITEM_COUNT,
                    RouletteGroup.MAX_ITEM_COUNT + 1,
                    skippedCount)
                : string.Empty;
            if (!await ConfirmAsync(
                    CoreStrings.CsvImport_ConfirmTitle,
                    Text.Format(
                        CoreStrings.CsvImport_ConfirmMessageFormat,
                        group.DisplayName,
                        group.Items.Count,
                        items.Count,
                        skippedText),
                    CoreStrings.CsvImport_ConfirmButton))
            {
                return;
            }

            // 確認の間に、同期でリストが消えて選択が移ったときは、
            // 別のリストを置き換えない
            if (!ReferenceEquals(group, SelectedGroup))
            {
                return;
            }
        }

        // 置き換えなので、元のアイテムの有効・無効は引き継がず、すべて有効で読み込む
        var text = FormatItems(items);
        _carriesOverEnabledState = false;
        try
        {
            if (ItemsText == text)
            {
                // 名前と重みが今と同じでも、除外したアイテムを有効に戻す
                OnItemsTextChanged(text);
                ScheduleItemsSave(group);
            }
            else
            {
                ItemsText = text;
            }
        }
        finally
        {
            _carriesOverEnabledState = true;
        }

        // 確認で知らせていない場合は、読み込まなかった件数をここで知らせる
        if (!needsConfirm && skippedCount > 0)
        {
            await ShowMessageAsync(
                CoreStrings.CsvImport_Title,
                Text.Format(
                    CoreStrings.CsvImport_SkippedFormat,
                    RouletteGroup.MAX_ITEM_COUNT,
                    RouletteGroup.MAX_ITEM_COUNT + 1,
                    skippedCount));
        }
    }

    /// <summary>
    /// 全リストとアイテムのバックアップファイルの内容を作成します。
    /// まだ保存されていない直前の編集も含めます。
    /// </summary>
    /// <returns>バックアップファイルの内容（JSON）。</returns>
    public string CreateBackupJson() =>
        BackupSerializer.Serialize(GroupList, DateTime.UtcNow);

    /// <summary>
    /// バックアップファイルの内容で、全リストとアイテムを置き換えます。
    /// 置き換える前に利用者に確認し、内容が正しくない場合や保存に失敗した場合は
    /// 利用者に知らせて、データを変更しません。
    /// </summary>
    /// <param name="json">バックアップファイルの内容（JSON）。</param>
    public async Task RestoreBackupAsync(string json)
    {
        if (_backupRepository is null)
        {
            return;
        }

        List<RouletteGroup> groups;
        try
        {
            groups = BackupSerializer.Deserialize(json);
        }
        catch (BackupFormatException ex)
        {
            await ShowMessageAsync(CoreStrings.BackupRestore_Title, ex.Message);
            return;
        }

        var itemCount = groups.Sum(group => group.Items.Count);
        if (!await ConfirmAsync(
                CoreStrings.BackupRestore_ConfirmTitle,
                Text.Format(
                    DeletesOnAllDevices
                        ? CoreStrings.BackupRestore_ConfirmSyncedMessageFormat
                        : CoreStrings.BackupRestore_ConfirmMessageFormat,
                    GroupList.Count,
                    groups.Count,
                    itemCount),
                CoreStrings.BackupRestore_ConfirmButton))
        {
            return;
        }

        // 保存待ちの古い内容が、復元後のデータに書き込まれないようにする
        CancelPendingItemSaves();

        try
        {
            SaveStatusText = CoreStrings.SaveStatus_Saving;

            // 復元したリストは、この端末で今作ったリストとして扱う（読んだ順に並べる）
            var now = Now();
            for (var i = 0; i < groups.Count; i++)
            {
                var group = groups[i];
                group.SortOrder = i;
                group.CreatedAt = now;
                Stamp(group, now);
            }

            await _backupRepository.ReplaceAllAsync(groups, now, _deviceId);
            SaveStatusText = CoreStrings.SaveStatus_Saved;
        }
        catch (Exception ex)
        {
            SaveStatusText = CoreStrings.SaveStatus_Failed;
            ApplicationLogger.LogError("バックアップから復元", ex);
            await ShowMessageAsync(
                CoreStrings.BackupRestore_Title,
                Text.Format(
                    CoreStrings.Error_DetailsFormat,
                    CoreStrings.BackupRestore_Failed,
                    ex.Message));
            return;
        }

        try
        {
            _savedItemsKeys.Clear();
            _unsavedItemsKeys.Clear();
            _unsavedNameIds.Clear();
            foreach (var group in groups)
            {
                MarkSaved(group.Id, ItemsKey(group.Items));
            }

            GroupList = new ObservableCollection<RouletteGroup>(groups);
            SelectedGroup = GroupList[0];
            UpdateGroupCommandStates();
        }
        catch (Exception ex)
        {
            // 置き換えは済んでいるので、「変更されていません」とは出さない
            ApplicationLogger.LogError("復元したリストの表示", ex);
            await ShowMessageAsync(
                CoreStrings.BackupRestore_Title,
                Text.Format(
                    CoreStrings.Error_DetailsFormat,
                    CoreStrings.BackupRestore_ShowFailed,
                    ex.Message));
            return;
        }

        // 復元はすべて置き換えるので、履歴も消す（shared/sync-format.md 2.4）
        await ClearHistorySafelyAsync();

        // 復元した内容と、置き換えたリストの削除の記録を、ほかの端末にも伝える
        RequestSync();

        await ShowMessageAsync(
            CoreStrings.BackupRestore_Title,
            Text.Format(
                CoreStrings.BackupRestore_DoneFormat,
                groups.Count,
                itemCount));
    }

    /// <summary>
    /// デバウンス中で保存待ちのアイテム保存をすべて取り消します。
    /// </summary>
    private void CancelPendingItemSaves()
    {
        // 取り消しで保存処理が終わると辞書から削除されるため、コピーに対して取り消す
        foreach (var cts in _saveDebounceTokens.Values.ToList())
        {
            cts.Cancel();
        }
    }

    /// <summary>
    /// 指定したグループの、デバウンス中で保存待ちのアイテム保存を取り消します。
    /// </summary>
    /// <param name="groupId">グループの識別子。</param>
    private void CancelPendingItemSave(int groupId)
    {
        if (_saveDebounceTokens.TryGetValue(groupId, out var cts))
        {
            cts.Cancel();
        }
    }

    /// <summary>
    /// テキストの行数を返します。空文字は 0 を返します。
    /// </summary>
    /// <param name="text">対象テキスト。</param>
    /// <returns>行数。</returns>
    public static int CountLines(string text) =>
        string.IsNullOrEmpty(text)
            ? 0
            : text.Split('\n').Length;

    /// <summary>
    /// 指定されたアイテムのインデックスが、ルーレット上でインジケーター位置に来るような
    /// ルーレットの回転角度（ラジアン）を計算します。
    /// </summary>
    /// <param name="selectedIndex">アイテムのインデックス（0 始まり）。</param>
    /// <param name="items">アイテムリスト。</param>
    /// <returns>目標回転角度（ラジアン）。</returns>
    public static float CalcTargetAngle(
        int selectedIndex,
        IReadOnlyList<RouletteItem>? items)
    {
        if (items is null || selectedIndex < 0 || selectedIndex >= items.Count)
        {
            return 0f;
        }

        var totalWeight = 0;
        var precedingWeight = 0;
        for (var i = 0; i < items.Count; i++)
        {
            var weight = Math.Max(0, items[i].Weight);
            totalWeight += weight;

            if (i < selectedIndex)
            {
                precedingWeight += weight;
            }
        }

        var selectedWeight = Math.Max(0, items[selectedIndex].Weight);
        if (totalWeight <= 0 || selectedWeight <= 0)
        {
            return 0f;
        }

        var selectedCenterWeight = precedingWeight + selectedWeight / 2f;

        // Draw では startAngle = rotationAngle - π/2 + 累積Weight角度。
        // インジケーターは 3時方向（角度 0）なので、選択扇形の中心が
        // 角度 0 を向くように targetAngle を決定する。
        return MathF.PI / 2f
            - MathF.PI * 2f * selectedCenterWeight / totalWeight;
    }
}
