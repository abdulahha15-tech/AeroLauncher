using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Reflection;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace BlueLauncher
{
    public class AeroMainWindow : Window
    {
        private MainViewModel _vm;
        private Grid _root;
        private readonly string _gameDir;
        private readonly string _assetsDir;
        private readonly string _selfTestShot;
        private readonly string _zoomSelfTestShot;
        private readonly Dictionary<string, FrameworkElement> _pages = new Dictionary<string, FrameworkElement>();
        private readonly Dictionary<string, Button> _nav = new Dictionary<string, Button>();
        private string _tab = "home";

        // overlays & common
        private Border _accountOverlay, _launchOverlay, _toastBorder;
        private ListBox _accountList, _verList, _quickList, _modCatalogList, _modsList;
        private ItemsControl _buildsList;
        private ComboBox _modLoaderBox, _modKindBox, _buildLoaderBox, _buildVersionBox;
        private TextBox _modVersionBox, _accountNameBox, _verSearch, _modSearchBox, _skinNickBox, _buildNameBox, _setGameDir, _setJava, _setWidth, _setHeight, _setJvm;
        private TextBox _signedCodeBox;
        private StackPanel _signedBox;
        private TextBlock _signedError;
        private Button _btnSignedOpen, _btnSignedPaste, _btnSignedLogin, _btnSignedCancel, _btnSignedSignIn;
        private bool _signedBusy;
        private TextBlock _accountError, _accountTitle, _accountNamePlaceholder, _accountEmpty, _homeGreeting, _homeAccountInit, _homeAccountText, _homeAccountSub, _homeVersionText, _homeVersionSub, _homePlayHint;
        private TextBlock _verLoading, _verDetailTitle, _verDetailMeta, _verDetailDesc, _modsCountText, _modsSelectedVersion, _modEmptyText, _modSearchStatus, _fabricHint, _buildsEmpty, _buildError, _skinStatus, _skinInfo, _skinCaption, _skinSub, _skinEmpty;
        private TextBlock _ovTitle, _ovSub, _ovDetail, _ovPercent, _toastText;
        private Button _homePlayBtn, _verPlayBtn, _overlayHide, _overlayDone, _btnAccountSave, _accountClose, _verFilterAll, _verFilterRelease, _verFilterFabric, _btnCreateBuild, _setSave;
        private double _setMemoryMin, _setMemoryMax;
        private Slider _setMemory;
        private CheckBox _setFullscreen, _setMinimize, _setSounds;
        private TextBlock _devNewsCount, _devNewsStatus, _buildsCount, _setCurrentVersion, _setUpdateStatus, _settingsBuildsEmpty, _updateStatus, _updateVersionText, _updateNotes, _updateTitle;
        private Button _setTestSound;
        private ItemsControl _devNewsList, _settingsBuildsList;
        private StackPanel _devNewsEmpty;
        private Button _updateChip;
        private TextBlock _updateChipText;
        private Border _updateCard;
        private ProgressBar _updateBar;
        private Button _updateDownloadBtn, _updateInstallBtn;
        private TextBox _setUpdateFeed;
        private DispatcherTimer _updateChipTimer;
        private Image _skinPreview, _skinFace;
        private ProgressBar _ovBar;
        private DispatcherTimer _toastTimer;
        private bool _accSuppress, _catalogStarted;
        private string _catalogVersion;
        private Canvas _fx;
        private Storyboard _fxStory;
        private bool _fxOn;
        private int _lastOverlayPct = -1;
        private Canvas _cloudCanvas, _raysCanvas;
        private System.Windows.Shapes.Ellipse _playGlow;
        private Border _paletteOverlay, _navNewsBadge;
        private TextBox _paletteSearch;
        private TextBlock _palettePlaceholder, _paletteEmpty, _titleClock, _navNewsBadgeText, _homeDateText, _homeTipText, _homeStatVersions, _homeStatMods, _homeStatBuilds;
        private ItemsControl _homeNewsList;
        private Button _homeNewsMoreBtn;
        private List<PaletteItem> _paletteItems = new List<PaletteItem>();
        private TextBlock _actLaunches, _actInstalled, _actMods, _actBuilds, _actCatalog, _actLastLaunch, _actLogText, _actAchCount;
        private ListBox _achList, _paletteList;
        private DispatcherTimer _clockTimer, _tipTimer, _toastFadeTimer;
        private bool _newsLoaded, _tipAuto;
        private ScaleTransform _winScale;
        private TranslateTransform _winSlide;
        private double _winScaleCur = 1.0;
        private bool _closingAnimated;

        // photo zoom
        private Border _zoomOverlay;
        private Image _zoomImage;
        private Canvas _zoomCanvas;
        private ScaleTransform _zoomScale;
        private TranslateTransform _zoomTranslate;
        private TextBlock _zoomTitle, _zoomPercent;
        private bool _zoomOpen, _zoomDragging, _zoomAnimating;
        private Point _zoomDragStart;
        private double _zoomTx, _zoomTy, _zoomBaseW, _zoomBaseH;
        private const double ZoomMin = 0.15, ZoomMax = 8.0, ZoomStep = 1.35;

        // chat
        private Style _chatRowStyle, _chatGhostStyle, _chatBtnStyle, _chatAttachStyle;
        private ChatService _chat;
        private TextBox _chatNickBox, _chatMessageBox;
        private Button _chatAddBtn, _chatSendBtn, _chatRefreshBtn, _chatAttachBtn;
        private Border _chatAttachOverlay;
        private Border _chatAttachMenuPopup;
        private Button _chatAttachImageBtn, _chatAttachVideoBtn, _chatAttachFileBtn;
        private int _chatPrevMsgCount;
        private string _lastChatNick;
        private readonly Dictionary<string, int> _uploadPct = new Dictionary<string, int>();
        private readonly Dictionary<string, DateTime> _downloadTried = new Dictionary<string, DateTime>();
        private TextBlock _chatAddStatus, _chatMeText, _chatDialogNick, _chatDialogSub, _chatRequestsTitle, _chatContactsEmpty, _navChatBadgeText, _chatFavoritesTitle, _chatFavoritesEmpty, _chatOthersTitle;
        private ItemsControl _chatFavoritesList;
        private Border _chatDialogHeader, _navChatBadge;
        private Image _chatDialogAvatar;
        private FrameworkElement _chatDialogEmpty, _chatComposer;
        private ScrollViewer _chatMessagesScroll;
        private ItemsControl _chatRequestsList, _chatContactsList, _chatMessagesList, _chatAeroList;
        private bool _chatUiHooked;
        // chat settings
        private Button _chatSettingsBtn, _chatSettingsClose, _chatSettingsReset, _chatSettingsDone, _chatSetTestSound, _chatSetClearFav, _chatSetReset, _chatSetConfirmYes, _chatSetConfirmNo;
        private Border _chatSettingsOverlay, _chatSetConfirm;
        private CheckBox _chatSetSound, _chatSetBanner, _chatSetTime, _chatSetSample, _chatSetAuto;
        private TextBlock _chatSetConfirmText;
        private string _chatPendingClear;
        private bool _chatSuppress;

        public AeroMainWindow()
        {
            Title = "AeroLauncher";
            WindowStyle = WindowStyle.None;
            AllowsTransparency = true;
            Background = Brushes.Transparent;
            ResizeMode = ResizeMode.NoResize;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            Width = 1180; Height = 720; MinWidth = 1180; MinHeight = 720;
            Opacity = 0;
            ShowInTaskbar = true;
            UseLayoutRounding = true;
            SnapsToDevicePixels = true;
            RenderOptions.SetBitmapScalingMode(this, BitmapScalingMode.Linear);
            _gameDir = Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location);
            _assetsDir = Path.Combine(_gameDir, "Assets");
            string[] args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++) if (args[i] == "--screenshot") _selfTestShot = args[i + 1];
            for (int i = 0; i < args.Length - 1; i++) if (args[i] == "--zoomshot") _zoomSelfTestShot = args[i + 1];
            try { string ico = Path.Combine(_assetsDir, "logo.ico"); if (File.Exists(ico)) Icon = new BitmapImage(new Uri(ico)); } catch { }
            BuildUi();
        }

        private string _lastElem;
        private void BuildUi()
        {
            try { BuildUiCore(); }
            catch (NullReferenceException) { throw new NullReferenceException("missing element: " + _lastElem); }
        }

        private void BuildUiCore()
        {
                string xaml = File.ReadAllText(Path.Combine(_assetsDir, "UI", "Aero.xaml"), System.Text.Encoding.UTF8);
                UserControl shell = null;
                Exception firstErr = null;
                try
                {
                    using (MemoryStream ms = new MemoryStream(System.Text.Encoding.UTF8.GetBytes(xaml)))
                        shell = (UserControl)System.Windows.Markup.XamlReader.Load(ms);
                }
                catch (Exception ex) { firstErr = ex; }
                if (shell == null)
                {
                    // Запасной вариант: интерфейс в ресурсах exe (если Assets\UI\Aero.xaml от старой версии не загрузился).
                    try
                    {
                        using (Stream es = System.Reflection.Assembly.GetExecutingAssembly().GetManifestResourceStream("AeroLauncher.Aero.xaml"))
                        {
                            if (es != null) shell = (UserControl)System.Windows.Markup.XamlReader.Load(es);
                        }
                    }
                    catch { }
                    if (shell == null) throw firstErr ?? new InvalidOperationException("Не удалось загрузить интерфейс лаунчера (Assets\\UI\\Aero.xaml).");
                }
            _vm = new MainViewModel();
            _vm.OverlayChanged += OnOverlayChanged;
            _vm.ToastRequested += OnToast;
            _vm.AccountRequested += () => Dispatcher.BeginInvoke(new Action(() => { if (!_vm.HasAccount) OpenAccounts(false); }), DispatcherPriority.ApplicationIdle);
            _vm.PropertyChanged += OnVmProp;
            _root = (Grid)shell.Content;
            _root.DataContext = _vm;
            _chatRowStyle = shell.TryFindResource("ChatRow") as Style;
            _chatGhostStyle = shell.TryFindResource("GhostBtn") as Style;
            _chatBtnStyle = shell.TryFindResource("AeroBtn") as Style;
            _chatAttachStyle = shell.TryFindResource("ChatAttachCard") as Style;
            shell.Content = null;
            Content = _root;

            _fx = F<Canvas>("FxCanvas");
            _cloudCanvas = F<Canvas>("CloudCanvas");
            _raysCanvas = F<Canvas>("SunRaysCanvas");
            _playGlow = F<System.Windows.Shapes.Ellipse>("PlayGlow");
            _paletteOverlay = F<Border>("PaletteOverlay");
            _paletteSearch = F<TextBox>("PaletteSearch");
            _palettePlaceholder = F<TextBlock>("PalettePlaceholder");
            _paletteList = F<ListBox>("PaletteList");
            _paletteEmpty = F<TextBlock>("PaletteEmpty");
            _titleClock = F<TextBlock>("TitleClock");
            _navNewsBadge = F<Border>("NavNewsBadge");
            _navNewsBadgeText = F<TextBlock>("NavNewsBadgeText");
            _homeDateText = F<TextBlock>("HomeDateText");
            _homeTipText = F<TextBlock>("HomeTipText");
            _homeNewsList = F<ItemsControl>("HomeNewsList");
            _homeStatVersions = F<TextBlock>("HomeStatVersions");
            _homeStatMods = F<TextBlock>("HomeStatMods");
            _homeStatBuilds = F<TextBlock>("HomeStatBuilds");
            _homeNewsMoreBtn = F<Button>("HomeNewsMoreBtn");
            Border titleLogo = F<Border>("TitleLogo");
            F<Button>("BtnPalette").Click += (s, e) => OpenPalette();
            F<Button>("HomeTipBtn").Click += (s, e) => { _vm.NextTip(false); UpdateHome(); Toast("Совет обновлён"); };
            _homeNewsMoreBtn.Click += (s, e) => Switch("news");
            ImageBrush logo = Crop("aero-logo-a.jpg", new Rect(0.13, 0.09, 0.74, 0.82));
            if (logo != null && titleLogo != null) titleLogo.Background = logo;
            F<Button>("BtnMin").Click += (s, e) => WindowState = WindowState.Minimized;
            F<Button>("BtnClose").Click += (s, e) => Close();
            _root.MouseLeftButtonDown += (s, e) => { if (!IsClickable(e.OriginalSource as DependencyObject)) { try { DragMove(); } catch { } } };

            _pages["home"] = F<FrameworkElement>("PageHome");
            _pages["versions"] = F<FrameworkElement>("PageVersions");
            _pages["skins"] = F<FrameworkElement>("PageSkins");
            _pages["mods"] = F<FrameworkElement>("PageMods");
            _pages["builds"] = F<FrameworkElement>("PageBuilds");
            _pages["settings"] = F<FrameworkElement>("PageSettings");
            _pages["news"] = F<FrameworkElement>("PageNews");
            _pages["activity"] = F<FrameworkElement>("PageActivity");
            _pages["chat"] = F<FrameworkElement>("PageChat");
            string[] navNames = { "NavHome", "NavVersions", "NavNews", "NavChat", "NavSkins", "NavMods", "NavBuilds", "NavActivity", "NavSettings" };
            string[] tabs = { "home", "versions", "news", "chat", "skins", "mods", "builds", "activity", "settings" };
            for (int i = 0; i < navNames.Length; i++)
            {
                string t = tabs[i];
                Button b = F<Button>(navNames[i]);
                _nav[t] = b;
                if (b != null) b.Click += (s, e) => Switch(t);
            }

            // Home
            _homeGreeting = F<TextBlock>("HomeGreeting");
            _homeAccountInit = F<TextBlock>("HomeAccountInit");
            _homeAccountText = F<TextBlock>("HomeAccountText");
            _homeAccountSub = F<TextBlock>("HomeAccountSub");
            _homeVersionText = F<TextBlock>("HomeVersionText");
            _homeVersionSub = F<TextBlock>("HomeVersionSub");
            _homePlayHint = F<TextBlock>("HomePlayHint");
            _homePlayBtn = F<Button>("HomePlayBtn");
            _quickList = F<ListBox>("QuickList");
            _quickList.ItemsSource = _vm.QuickVersions;
            _quickList.SelectionChanged += (s, e) => { VersionEntry v = _quickList.SelectedItem as VersionEntry; if (v != null) { _vm.SelectedVersion = v; _vm.ShowVersionList(v); _quickList.SelectedItem = null; Toast("Версия: " + v.Id); } };
            _homePlayBtn.Background = new LinearGradientBrush(Color.FromRgb(0x2F, 0x7A, 0xD8), Color.FromRgb(0x14, 0x4A, 0x9A), 90);
            _homePlayBtn.Content = BuildPlayContent();
            F<Button>("HomeAccountBtn").Click += (s, e) => OpenAccounts(false);
            F<Button>("HomeVersionBtn").Click += (s, e) => Switch("versions");
            _homePlayBtn.Click += (s, e) => StartLaunch();
            _homeTipText.Text = _vm.Tip;
            F<Button>("QuickModsBtn").Click += (s, e) => Switch("mods");
            F<Button>("QuickSkinsBtn").Click += (s, e) => Switch("skins");
            F<Button>("QuickBuildsBtn").Click += (s, e) => Switch("builds");
            F<Button>("QuickFolderBtn").Click += (s, e) => OpenFolder(_vm.GameDirValidated);
            F<Button>("QuickRandomBtn").Click += (s, e) => PickRandomVersion();
            _updateCard = F<Border>("UpdateCard");
            _updateTitle = F<TextBlock>("UpdateTitle");
            _updateVersionText = F<TextBlock>("UpdateVersionText");
            _updateNotes = F<TextBlock>("UpdateNotes");
            _updateBar = F<ProgressBar>("UpdateBar");
            _updateStatus = F<TextBlock>("UpdateStatus");
            _updateDownloadBtn = F<Button>("UpdateDownloadBtn");
            _updateInstallBtn = F<Button>("UpdateInstallBtn");
            _updateChip = F<Button>("UpdateChip");
            _updateChipText = F<TextBlock>("UpdateChipText");
            _updateChip.Click += (s, e) => { _updateChip.Visibility = Visibility.Collapsed; Switch("home"); if (_pendingUpdate != null) ShowUpdateCard(_pendingUpdate); else CheckUpdatesAsync(false); };
            _updateDownloadBtn.Click += async (s, e) => { if (_pendingUpdate != null) await StartUpdateDownloadAsync(_pendingUpdate); };
            _updateInstallBtn.Click += (s, e) => InstallUpdateNow();

            // News page
            _devNewsList = F<ItemsControl>("DevNewsList");
            _devNewsCount = F<TextBlock>("DevNewsCount");
            _devNewsStatus = F<TextBlock>("DevNewsStatusText");
            _devNewsEmpty = F<StackPanel>("DevNewsEmpty");
            _devNewsList.ItemsSource = _vm.DevNews;
            _vm.DevNews.CollectionChanged += (s, e) => { foreach (DevNewsItem n in _vm.DevNews) n.EnsureImageAsync(); };
            _devNewsList.AddHandler(Button.ClickEvent, new RoutedEventHandler(OnDevNewsClick));
            _devNewsList.AddHandler(FrameworkElement.MouseLeftButtonUpEvent, new MouseButtonEventHandler(OnDevNewsMouseUp), true);
            _devNewsList.AddHandler(FrameworkElement.MouseRightButtonUpEvent, new MouseButtonEventHandler(OnDevNewsMouseUp), true);
            F<Button>("NewsRefreshBtn").Click += async (s, e) => { _newsLoaded = false; await LoadNewsAsync(); Toast("Лента обновляется…"); };
            InitZoomUi();
            InitChatUi();

            // Activity page
            _actLaunches = F<TextBlock>("ActLaunches");
            _actInstalled = F<TextBlock>("ActInstalled");
            _actMods = F<TextBlock>("ActMods");
            _actBuilds = F<TextBlock>("ActBuilds");
            _actCatalog = F<TextBlock>("ActCatalog");
            _actLastLaunch = F<TextBlock>("ActLastLaunch");
            _actLogText = F<TextBlock>("ActLogText");
            _actAchCount = F<TextBlock>("ActAchCount");
            _achList = F<ListBox>("AchievementsList");
            _achList.ItemsSource = _vm.Achievements;
            F<Button>("ActRefreshBtn").Click += (s, e) => { UpdateActivity(); Toast("Статистика обновлена"); };
            F<Button>("ActFolderBtn").Click += (s, e) => OpenFolder(_vm.GameDirValidated);

            // Palette overlay
            _paletteOverlay.Visibility = Visibility.Collapsed;
            _paletteOverlay.MouseLeftButtonDown += (s, e) => { if (e.OriginalSource == _paletteOverlay) ClosePalette(); };
            _paletteSearch.TextChanged += (s, e) => { _palettePlaceholder.Visibility = string.IsNullOrEmpty(_paletteSearch.Text) ? Visibility.Visible : Visibility.Collapsed; RefreshPalette(); };
            _paletteSearch.PreviewKeyDown += (s, e) =>
            {
                if (e.Key == Key.Down) { int i = _paletteList.SelectedIndex; if (_paletteList.Items.Count > 0) _paletteList.SelectedIndex = Math.Min(_paletteList.Items.Count - 1, i + 1); e.Handled = true; }
                else if (e.Key == Key.Up) { int i = _paletteList.SelectedIndex; if (_paletteList.Items.Count > 0) _paletteList.SelectedIndex = Math.Max(0, i - 1); e.Handled = true; }
                else if (e.Key == Key.Enter) { RunPalette(); e.Handled = true; }
                else if (e.Key == Key.Escape) { ClosePalette(); e.Handled = true; }
            };
            _paletteList.MouseDoubleClick += (s, e) => RunPalette();
            _paletteList.PreviewKeyDown += (s, e) => { if (e.Key == Key.Enter) { RunPalette(); e.Handled = true; } };

            // Versions page
            _verSearch = F<TextBox>("VerSearch");
            _verFilterAll = F<Button>("VerFilterAll");
            _verFilterRelease = F<Button>("VerFilterRelease");
            _verFilterFabric = F<Button>("VerFilterFabric");
            _verList = F<ListBox>("VerList");
            _verLoading = F<TextBlock>("VerLoading");
            _verDetailTitle = F<TextBlock>("VerDetailTitle");
            _verDetailMeta = F<TextBlock>("VerDetailMeta");
            _verDetailDesc = F<TextBlock>("VerDetailDesc");
            _verPlayBtn = F<Button>("VerPlayBtn");
            _verSearch.TextChanged += (s, e) => { _vm.SearchText = _verSearch.Text; RefreshVersions(); };
            _verFilterAll.Click += (s, e) => { _vm.Filter = "all"; RefreshVersions(); };
            _verFilterRelease.Click += (s, e) => { _vm.Filter = "release"; RefreshVersions(); };
            _verFilterFabric.Click += (s, e) => { _vm.Filter = "fabric"; RefreshVersions(); };
            F<Button>("VerRefresh").Click += async (s, e) => { try { await _vm.RefreshManifestAsync(); } catch { } RefreshVersions(); };
            _verList.ItemsSource = _vm.FilteredVersions;
            _verList.SelectionChanged += (s, e) => { VersionEntry v = _verList.SelectedItem as VersionEntry; if (v != null && v != _vm.SelectedVersion) { _vm.SelectedVersion = v; _vm.ShowVersionList(v); UpdateVersionsDetail(); } };
            _verPlayBtn.Click += (s, e) => StartLaunch();

            // Skins page
            _skinPreview = F<Image>("SkinPreviewImage");
            _skinFace = F<Image>("SkinFaceImage");
            _skinNickBox = F<TextBox>("SkinNickBox");
            _skinStatus = F<TextBlock>("SkinStatusText");
            _skinInfo = F<TextBlock>("SkinInfoText");
            _skinCaption = F<TextBlock>("SkinPreviewCaption");
            _skinSub = F<TextBlock>("SkinPreviewSub");
            _skinEmpty = F<TextBlock>("SkinPreviewEmpty");
            // Поле поиска скина не меняет ник игрока: поиск чужого скина не должен переключать чат и аккаунт.
            F<Button>("SkinFetchBtn").Click += (s, e) => FetchSkin();
            F<Button>("SkinPickBtn").Click += (s, e) => PickSkin();
            F<Button>("SkinResetBtn").Click += (s, e) => { _vm.SetSkinImage(null, null); _vm.SkinStatus = "Скин не выбран"; _vm.SkinInfo = "Поддерживаются PNG 64?64 и 64?32."; UpdateSkins(); Toast("Скин сброшен"); };

            // Mods page
            _modsList = F<ListBox>("ModsList");
            _modsList.ItemsSource = _vm.Mods;
            _modEmptyText = F<TextBlock>("ModsEmptyText");
            _modsCountText = F<TextBlock>("ModsCountText");
            _modsSelectedVersion = F<TextBlock>("ModsSelectedVersion");
            _modCatalogList = F<ListBox>("ModCatalogList");
            _modSearchBox = F<TextBox>("ModSearchBox");
            _modSearchStatus = F<TextBlock>("ModSearchStatusText");
            _fabricHint = F<TextBlock>("FabricHintText");
            _modLoaderBox = F<ComboBox>("ModLoaderBox");
            _modVersionBox = F<TextBox>("ModVersionBox");
            _modKindBox = F<ComboBox>("ModKindBox");
            _modKindBox.ItemsSource = MainViewModel.ModCatalogTypeNames;
            _modKindBox.SelectedIndex = 0;
            _modKindBox.SelectionChanged += (s, e) =>
            {
                int idx = _modKindBox.SelectedIndex;
                if (idx >= 0 && idx < MainViewModel.ModCatalogTypeKeys.Length)
                {
                    _vm.ModCatalogType = MainViewModel.ModCatalogTypeKeys[idx];
                    if (_modLoaderBox != null) _modLoaderBox.IsEnabled = !_vm.ModCatalogIsResourcePack;
                    RunModSearch();
                }
            };
            _modLoaderBox.ItemsSource = MainViewModel.ModLoaderNames;
            _modLoaderBox.SelectedIndex = 0;
            _modLoaderBox.SelectionChanged += (s, e) => { int idx = _modLoaderBox.SelectedIndex; if (idx >= 0 && idx < MainViewModel.ModLoaderKeys.Length) { _vm.ModLoaderFilter = MainViewModel.ModLoaderKeys[idx]; RunModSearch(); } };
            _modVersionBox.Text = "";
            _modVersionBox.ToolTip = "Версия Minecraft для каталога модов (пусто — версия выбранной сборки)";
            _modVersionBox.KeyDown += (s, e) => { if (e.Key == Key.Enter) { _vm.ModCatalogVersion = (_modVersionBox.Text ?? "").Trim(); RunModSearch(); } };
            _modSearchBox.KeyDown += (s, e) => { if (e.Key == Key.Enter) RunModSearch(); };
            _modSearchBox.TextChanged += (s, e) => { _vm.ModSearchQuery = _modSearchBox.Text; };
            F<Button>("ModSearchBtn").Click += (s, e) => RunModSearch();
            F<Button>("ModsRefreshBtn").Click += (s, e) => { _vm.RefreshMods(); UpdateModsList(); };
            F<Button>("ModsFolderBtn").Click += (s, e) => { if (_vm.SelectedVersion != null) OpenFolder(ModService.ModsDir(_vm.EffectiveGameDir, _vm.SelectedVersion.Id)); };
            F<Button>("ModsDisableAllBtn").Click += (s, e) => { _vm.ToggleAllMods(false); UpdateModsList(); };
            F<Button>("ModsEnableAllBtn").Click += (s, e) => { _vm.ToggleAllMods(true); UpdateModsList(); };
            F<Button>("FabricInstallBtn").Click += async (s, e) => { try { await _vm.InstallFabricAsync(); } catch { } UpdateModsList(); };
            _modsList.AddHandler(Button.ClickEvent, new RoutedEventHandler(OnModsListClick));
            _modCatalogList.AddHandler(Button.ClickEvent, new RoutedEventHandler(OnCatalogClick));

            // Builds page
            _buildNameBox = F<TextBox>("BuildNameBox");
            _buildVersionBox = F<ComboBox>("BuildVersionBox");
            _buildVersionBox.IsEditable = true;
            _buildVersionBox.ItemsSource = _vm.AllVersions;
            _buildVersionBox.DisplayMemberPath = "Id";
            _buildVersionBox.IsTextSearchEnabled = true;
            _buildError = F<TextBlock>("BuildError");
            _btnCreateBuild = F<Button>("BtnCreateBuild");
            _buildsList = F<ItemsControl>("BuildsList");
            _buildsEmpty = F<TextBlock>("BuildsEmptyText");
            _buildsCount = F<TextBlock>("BuildsCountText");
            _buildLoaderBox = F<ComboBox>("BuildLoaderBox");
            _buildLoaderBox.ItemsSource = new[] { "Ванилла", "Fabric", "Forge", "NeoForge", "Quilt", "OptiFine" };
            _buildLoaderBox.ToolTip = "Загрузчик модов для сборки";
            _buildLoaderBox.SelectedIndex = 1;
            _btnCreateBuild.Click += (s, e) => CreateBuildFromForm();
            _buildsList.AddHandler(Button.ClickEvent, new RoutedEventHandler(OnBuildsClick));

            // Settings page
            _setGameDir = F<TextBox>("SetGameDir");
            _setJava = F<TextBox>("SetJava");
            _setWidth = F<TextBox>("SetWidth");
            _setHeight = F<TextBox>("SetHeight");
            _setJvm = F<TextBox>("SetJvm");
            _setMemory = F<Slider>("SetMemory");
            _setMemoryMin = _setMemory.Minimum;
            _setMemoryMax = _setMemory.Maximum;
            _setFullscreen = F<CheckBox>("SetFullscreen");
            _setMinimize = F<CheckBox>("SetMinimize");
            _setSave = F<Button>("SetSaveBtn");
            _setSave.Click += (s, e) => SaveSettings();
            F<Button>("SetBrowseGameDir").Click += (s, e) =>
            {
                var dlg = new System.Windows.Forms.FolderBrowserDialog();
                dlg.Description = "Папка игры (.minecraft)";
                dlg.SelectedPath = _vm.GameDir;
                if (dlg.ShowDialog() == System.Windows.Forms.DialogResult.OK)
                {
                    _setGameDir.Text = dlg.SelectedPath;
                    _vm.GameDir = dlg.SelectedPath;
                    _vm.SaveConfig();
                    _vm.RefreshInstalled();
                    _vm.RefreshMods();
                }
            };
            F<Button>("SetBrowseJava").Click += (s, e) =>
            {
                var dlg = new Microsoft.Win32.OpenFileDialog();
                dlg.Filter = "Java (java.exe)|java.exe";
                if (dlg.ShowDialog(this) == true) { _setJava.Text = dlg.FileName; _vm.JavaPath = dlg.FileName; _vm.SaveConfig(); }
            };
            F<Button>("SetAutoJava").Click += (s, e) => { _setJava.Text = ""; _vm.JavaPath = ""; _vm.SaveConfig(); Toast("Java выбирается автоматически"); };
            F<Button>("SetOpenGameDir").Click += (s, e) => OpenFolder(_vm.GameDirValidated);
            F<Button>("SetOpenLogs").Click += (s, e) => OpenFolder(AppPaths.LogsDirectory);
            _setSounds = F<CheckBox>("SetSounds");
            _setTestSound = F<Button>("SetTestSound");
            _setSounds.Checked += (s, e) => ApplySoundToggle(true);
            _setSounds.Unchecked += (s, e) => ApplySoundToggle(false);
            _setTestSound.Click += (s, e) => { if (SoundService.Enabled) SoundService.Ding(); else Toast("Звуки выключены — включите флажок слева"); };
            _setCurrentVersion = F<TextBlock>("SetCurrentVersion");
            _setUpdateFeed = F<TextBox>("SetUpdateFeed");
            _setUpdateStatus = F<TextBlock>("SetUpdateStatus");
            _settingsBuildsList = F<ItemsControl>("SettingsBuildsList");
            _settingsBuildsEmpty = F<TextBlock>("SettingsBuildsEmpty");
            _settingsBuildsList.AddHandler(Button.ClickEvent, new RoutedEventHandler(OnSettingsBuildsClick));
            F<Button>("SetCheckUpdate").Click += async (s, e) => { _vm.UpdateFeedUrl = (_setUpdateFeed.Text ?? "").Trim(); _vm.SaveConfig(); await CheckUpdatesAsync(false); };
            F<Button>("SetOpenChannel").Click += (s, e) => OpenFolder(ChannelDirectory());
            _setSave.Click += (s, e) => { _vm.UpdateFeedUrl = (_setUpdateFeed.Text ?? "").Trim(); };

            // Account overlay
            _accountOverlay = F<Border>("AccountOverlay");
            _accountList = F<ListBox>("AccountList");
            _accountEmpty = F<TextBlock>("AccountEmpty");
            _accountTitle = F<TextBlock>("AccountTitle");
            _accountNameBox = F<TextBox>("AccountNameBox");
            _accountNamePlaceholder = F<TextBlock>("AccountNamePlaceholder");
            _accountError = F<TextBlock>("AccountError");
            _btnAccountSave = F<Button>("BtnAccountSave");
            _accountClose = F<Button>("BtnAccountClose");
            _accountList.ItemsSource = _vm.Accounts;
            _accountList.SelectionChanged += (s, e) =>
            {
                AccountRow row = _accountList.SelectedItem as AccountRow;
                if (row != null && !_accSuppress && !string.Equals(row.Name, _vm.ActiveAccountName, StringComparison.OrdinalIgnoreCase))
                {
                    _vm.SelectAccount(row.Name);
                    RefreshAccounts();
                    UpdateHome();
                    Toast("Аккаунт: " + row.Name);
                }
            };
            _accountList.AddHandler(Button.ClickEvent, new RoutedEventHandler((s, e) =>
            {
                Button b = e.OriginalSource as Button;
                AccountRow row = b != null ? b.Tag as AccountRow : null;
                if (row == null) return;
                if (MessageBox.Show("Удалить аккаунт «" + row.Name + "»? Сохранения не пострадают.", "AeroLauncher", MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes) return;
                _vm.DeleteAccount(row.Name);
                RefreshAccounts();
                UpdateHome();
                Toast("Аккаунт удалён");
            }));
            _btnAccountSave.Click += (s, e) => ConfirmAccount();
            _accountClose.Click += (s, e) => CloseAccounts();
            _accountNameBox.KeyDown += (s, e) => { if (e.Key == Key.Enter) ConfirmAccount(); };
            _accountNameBox.TextChanged += (s, e) => { _accountNamePlaceholder.Visibility = string.IsNullOrEmpty(_accountNameBox.Text) ? Visibility.Visible : Visibility.Collapsed; _accountError.Text = ""; };
            _accountOverlay.Visibility = Visibility.Collapsed;

            // Лицензионный вход Microsoft
            _btnSignedSignIn = F<Button>("BtnSignedSignIn");
            _signedBox = F<StackPanel>("SignedBox");
            _signedCodeBox = F<TextBox>("SignedCodeBox");
            _signedError = F<TextBlock>("SignedError");
            _btnSignedOpen = F<Button>("BtnSignedOpen");
            _btnSignedPaste = F<Button>("BtnSignedPaste");
            _btnSignedLogin = F<Button>("BtnSignedLogin");
            _btnSignedCancel = F<Button>("BtnSignedCancel");
            _btnSignedSignIn.Click += (s, e) => BeginSignedLogin();
            _btnSignedOpen.Click += (s, e) => OpenSignedPage();
            _btnSignedPaste.Click += (s, e) => PasteSignedLink();
            _btnSignedLogin.Click += async (s, e) => await CompleteSignedLoginAsync();
            _btnSignedCancel.Click += (s, e) => { _signedBox.Visibility = Visibility.Collapsed; if (_accountList != null) _accountList.Visibility = _vm.Accounts.Count > 0 ? Visibility.Visible : Visibility.Collapsed; _signedError.Text = ""; };
            _signedCodeBox.KeyDown += async (s, e) => { if (e.Key == Key.Enter) { e.Handled = true; await CompleteSignedLoginAsync(); } };
            _signedCodeBox.TextChanged += (s, e) => { _signedError.Text = ""; };
            _signedBox.Visibility = Visibility.Collapsed;

            // Launch overlay
            _launchOverlay = F<Border>("LaunchOverlay");
            _ovTitle = F<TextBlock>("OverlayTitle");
            _ovSub = F<TextBlock>("OverlaySubtitle");
            _ovDetail = F<TextBlock>("OverlayDetail");
            _ovPercent = F<TextBlock>("OverlayPercent");
            _ovBar = F<ProgressBar>("OverlayBar");
            _overlayHide = F<Button>("OverlayHide");
            _overlayDone = F<Button>("OverlayDone");
            _overlayHide.Click += (s, e) => { _vm.HideOverlay(); };
            _overlayDone.Click += (s, e) => { _vm.HideOverlay(); };
            _launchOverlay.Visibility = Visibility.Collapsed;

            // Toast
            _toastBorder = F<Border>("ToastBorder");
            _toastText = F<TextBlock>("ToastText");
            _root.AddHandler(Button.ClickEvent, new RoutedEventHandler((s, e) => SoundService.Click()), true);
            _toastTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(3) };
            _toastTimer.Tick += (s, e) => { _toastTimer.Stop(); _toastBorder.Opacity = 0; };

            UpdateHome();
            Switch("home");
            BuildFx();
            if (!string.IsNullOrEmpty(_selfTestShot))
            {
                DispatcherTimer pre = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(1300) };
                pre.Tick += (s, e) =>
                {
                    pre.Stop();
                    if (_selfTestShot.EndsWith("_versions.png", StringComparison.OrdinalIgnoreCase)) Switch("versions");
                    else if (_selfTestShot.EndsWith("_skins.png", StringComparison.OrdinalIgnoreCase)) Switch("skins");
                    else if (_selfTestShot.EndsWith("_mods.png", StringComparison.OrdinalIgnoreCase)) Switch("mods");
                    else if (_selfTestShot.EndsWith("_builds.png", StringComparison.OrdinalIgnoreCase)) Switch("builds");
                    else if (_selfTestShot.EndsWith("_settings.png", StringComparison.OrdinalIgnoreCase)) Switch("settings");
                    else if (_selfTestShot.EndsWith("_news.png", StringComparison.OrdinalIgnoreCase)) Switch("news");
                    else if (_selfTestShot.EndsWith("_activity.png", StringComparison.OrdinalIgnoreCase)) Switch("activity");
                    else                 if (_selfTestShot.EndsWith("_account.png", StringComparison.OrdinalIgnoreCase)) OpenAccounts(true);
                    else if (_selfTestShot.EndsWith("_chat.png", StringComparison.OrdinalIgnoreCase))
                    {
                        Switch("chat");
                        DispatcherTimer chatOpen = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(250) };
                        int tries = 0;
                        chatOpen.Tick += (s2, e2) =>
                        {
                            tries++;
                            if (_chat != null && _chat.Contacts != null)
                            {
                                ChatContact c = _chat.Contacts.FirstOrDefault(x => x.Status == ContactStatus.Accepted && !_chat.IsFavoritesContact(x) && !_chat.IsAeroContact(x))
                                    ?? _chat.Contacts.FirstOrDefault(x => x.Status == ContactStatus.Accepted);
                                if (c != null)
                                {
                                    chatOpen.Stop();
                                    _chat.OpenContact(c.Nick);
                                    return;
                                }
                            }
                            if (tries > 20) chatOpen.Stop();
                        };
                        chatOpen.Start();
                    }
                    else if (_selfTestShot.EndsWith("_aero.png", StringComparison.OrdinalIgnoreCase))
                    {
                        Switch("chat");
                        DispatcherTimer at = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(300) };
                        int tries = 0;
                        at.Tick += (s2, e2) =>
                        {
                            tries++;
                                            if (_chat != null && _chat.Contacts != null)
                            {
                                ChatContact a = _chat.AeroContact();
                                if (a != null)
                                {
                                    at.Stop();
                                    _chat.OpenContact(a.Nick);
                                    if (_chat.SendMessage("Привет, Аэро"))
                                    {
                                        _chat.SendMessage("как поставить мод");
                                    }
                                    return;
                                }
                            }
                            if (tries > 20) at.Stop();
                        };
                        at.Start();
                    }
                    else if (_selfTestShot.EndsWith("_chatset.png", StringComparison.OrdinalIgnoreCase))
                    {
                        Switch("chat");
                        DispatcherTimer cs = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(700) };
                        cs.Tick += (s2, e2) => { cs.Stop(); OpenChatSettings(); };
                        cs.Start();
                    }
                    else if (_selfTestShot.EndsWith("_chatmenu.png", StringComparison.OrdinalIgnoreCase))
                    {
                        Switch("chat");
                        DispatcherTimer cm = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(250) };
                        int tries = 0;
                        cm.Tick += (s2, e2) =>
                        {
                            tries++;
                            if (_chat != null && _chat.Contacts != null)
                            {
                                ChatContact c = _chat.Contacts.FirstOrDefault(x => x.Status == ContactStatus.Accepted && !_chat.IsFavoritesContact(x) && !_chat.IsAeroContact(x))
                                    ?? _chat.Contacts.FirstOrDefault(x => x.Status == ContactStatus.Accepted);
                                if (c != null)
                                {
                                    cm.Stop();
                                    _chat.OpenContact(c.Nick);
                                    Dispatcher.BeginInvoke(new Action(() => { try { ToggleChatAttachMenu(); } catch { } }), DispatcherPriority.Background);
                                    return;
                                }
                            }
                            if (tries > 20) cm.Stop();
                        };
                        cm.Start();
                    }
                    else if (_selfTestShot.EndsWith("_chatopen.png", StringComparison.OrdinalIgnoreCase))
                    {
                        Switch("chat");
                        DispatcherTimer co = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(250) };
                        int tries = 0;
                        co.Tick += (s2, e2) =>
                        {
                            tries++;
                            if (_chat != null && _chat.Contacts != null)
                            {
                                ChatContact c = _chat.Contacts.FirstOrDefault(x => x.Status == ContactStatus.Accepted && !_chat.IsFavoritesContact(x) && !_chat.IsAeroContact(x))
                                    ?? _chat.Contacts.FirstOrDefault(x => x.Status == ContactStatus.Accepted);
                                if (c != null)
                                {
                                    co.Stop();
                                    _chat.OpenContact(c.Nick);
                                    DispatcherTimer ot = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(900) };
                                    ot.Tick += (s3, e3) =>
                                    {
                                        ot.Stop();
                                        try
                                        {
                                            ChatMessage m = _chat.ActiveMessages.FirstOrDefault(x => x.HasAttachment && !string.IsNullOrEmpty(x.AttachmentLocal) && File.Exists(x.AttachmentLocal) && x.AttachmentKind == "image");
                                            if (m != null) OpenChatAttachment(m);
                                        }
                                        catch { }
                                    };
                                    ot.Start();
                                    return;
                                }
                            }
                            if (tries > 20) co.Stop();
                        };
                        co.Start();
                    }
                    else if (_selfTestShot.EndsWith("_chatdl.png", StringComparison.OrdinalIgnoreCase))
                    {
                        Switch("chat");
                        DispatcherTimer cd = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(250) };
                        int tries = 0;
                        cd.Tick += (s2, e2) =>
                        {
                            tries++;
                            if (_chat != null && _chat.Contacts != null)
                            {
                                ChatContact c = _chat.Contacts.FirstOrDefault(x => x.Status == ContactStatus.Accepted && !_chat.IsFavoritesContact(x) && !_chat.IsAeroContact(x))
                                    ?? _chat.Contacts.FirstOrDefault(x => x.Status == ContactStatus.Accepted);
                                if (c != null)
                                {
                                    cd.Stop();
                                    _chat.OpenContact(c.Nick);
                                    DispatcherTimer dt = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(900) };
                                    dt.Tick += (s3, e3) =>
                                    {
                                        dt.Stop();
                                        try
                                        {
                                            ChatMessage m = _chat.ActiveMessages.FirstOrDefault(x => x.HasAttachment && !x.Mine && string.IsNullOrEmpty(x.AttachmentLocal) && !string.IsNullOrEmpty(x.AttachmentUrl));
                                            if (m != null) DownloadChatAttachment(m);
                                        }
                                        catch { }
                                    };
                                    dt.Start();
                                    return;
                                }
                            }
                            if (tries > 20) cd.Stop();
                        };
                        cd.Start();
                    }
                };
                pre.Start();
                bool aeroShot = _selfTestShot.EndsWith("_aero.png", StringComparison.OrdinalIgnoreCase);
                DispatcherTimer shot = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(aeroShot ? 7000 : 4500) };
                shot.Tick += (s, e) =>
                {
                    shot.Stop();
                    try
                    {
                        _root.UpdateLayout();
                        RenderTargetBitmap rtb = new RenderTargetBitmap(1180, 720, 96, 96, PixelFormats.Pbgra32);
                        rtb.Render(_root);
                        PngBitmapEncoder enc = new PngBitmapEncoder();
                        enc.Frames.Add(BitmapFrame.Create(rtb));
                        using (FileStream fs = File.Create(_selfTestShot)) enc.Save(fs);
                    }
                    catch { }
                };
                shot.Start();
            }
            if (!string.IsNullOrEmpty(_zoomSelfTestShot))
            {
                Switch("news");
                DispatcherTimer zt = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(4200) };
                zt.Tick += (s, e) =>
                {
                    zt.Stop();
                    DevNewsItem devNewsItem = _vm.DevNews.Count > 0 ? _vm.DevNews[0] : null;
                    if (devNewsItem != null)
                    {
                        OpenZoom(devNewsItem);
                        _zoomScale.ScaleX = _zoomScale.ScaleY = 2.4;
                        _zoomPercent.Text = "240%";
                    }
                    DispatcherTimer zs = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(700) };
                    zs.Tick += (s2, e2) =>
                    {
                        zs.Stop();
                        try
                        {
                            _root.UpdateLayout();
                            RenderTargetBitmap rtb = new RenderTargetBitmap(1180, 720, 96, 96, PixelFormats.Pbgra32);
                            rtb.Render(_root);
                            PngBitmapEncoder enc = new PngBitmapEncoder();
                            enc.Frames.Add(BitmapFrame.Create(rtb));
                            using (FileStream fs = File.Create(_zoomSelfTestShot)) enc.Save(fs);
                        }
                        catch { }
                        DispatcherTimer ze = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(300) };
                        ze.Tick += (s3, e3) =>
                        {
                            ze.Stop();
                            CloseZoom();
                            Switch("news");
                            DispatcherTimer zc = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(500) };
                            zc.Tick += (s4, e4) =>
                            {
                                zc.Stop();
                                try { File.WriteAllText(_zoomSelfTestShot + ".state", "zoomOpen=" + _zoomOpen + " devNews=" + _vm.DevNews.Count); } catch { }
                                if (Application.Current != null) Application.Current.Shutdown(0);
                            };
                            zc.Start();
                        };
                        ze.Start();
                    };
                    zs.Start();
                };
                zt.Start();
            }
        }

        private bool IsClickable(DependencyObject d)
        {
            while (d != null)
            {
                if (d is Button || d is TextBox || d is Slider || d is ScrollBar || d is ListBoxItem) return true;
                d = VisualTreeHelper.GetParent(d);
            }
            return false;
        }

        private UIElement BuildPlayContent()
        {
            Grid g = new Grid();
            Border gloss = new Border { Height = 26, VerticalAlignment = VerticalAlignment.Top, CornerRadius = new CornerRadius(32, 32, 0, 0), IsHitTestVisible = false };
            gloss.Background = new LinearGradientBrush(Color.FromArgb(0x7A, 0xFF, 0xFF, 0xFF), Color.FromArgb(0x00, 0xFF, 0xFF, 0xFF), 90);
            g.Children.Add(gloss);
            System.Windows.Shapes.Ellipse shadow = new System.Windows.Shapes.Ellipse { Width = 200, Height = 16, VerticalAlignment = VerticalAlignment.Bottom, IsHitTestVisible = false, Fill = new SolidColorBrush(Color.FromArgb(0x40, 0x08, 0x25, 0x55)) };
            shadow.Margin = new Thickness(0, 0, 0, 7);
            g.Children.Add(shadow);
            StackPanel sp = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
            System.Windows.Shapes.Polygon tri = new System.Windows.Shapes.Polygon { Points = new PointCollection { new Point(0, 0), new Point(18, 10), new Point(0, 20) }, Fill = Brushes.White, Width = 18, Height = 20, Margin = new Thickness(0, 1, 12, 0), VerticalAlignment = VerticalAlignment.Center, Effect = new System.Windows.Media.Effects.DropShadowEffect { BlurRadius = 8, ShadowDepth = 0, Opacity = 0.35, Color = Colors.Navy } };
            TextBlock t = new TextBlock { Text = "ИГРАТЬ", Foreground = Brushes.White, FontSize = 24, FontWeight = FontWeights.Bold };
            sp.Children.Add(tri);
            sp.Children.Add(t);
            g.Children.Add(sp);
            return g;
        }
        private ImageBrush Crop(string file, Rect viewbox)
        {
            try
            {
                string path = Path.Combine(_assetsDir, file);
                if (!File.Exists(path)) return null;
                ImageBrush b = new ImageBrush(new BitmapImage(new Uri(path)));
                b.Stretch = Stretch.UniformToFill;
                b.Viewbox = viewbox;
                b.ViewboxUnits = BrushMappingMode.RelativeToBoundingBox;
                b.Freeze();
                return b;
            }
            catch { return null; }
        }

        private T F<T>(string name) where T : class { _lastElem = name; T r = Find<T>(_root, name); if (r == null) throw new NullReferenceException("F<" + typeof(T).Name + ">(" + name + ") == null"); return r; }

        public static T Find<T>(DependencyObject root, string name) where T : class
        {
            if (root == null) return null;
            FrameworkElement fe = root as FrameworkElement;
            if (fe != null && fe.Name == name && fe is T) return (T)(object)fe;
            int n = VisualTreeHelper.GetChildrenCount(root);
            for (int i = 0; i < n; i++) { T r = Find<T>(VisualTreeHelper.GetChild(root, i), name); if (r != null) return r; }
            ContentControl cc = root as ContentControl;
            if (cc != null && cc.Content is DependencyObject) { T r = Find<T>((DependencyObject)cc.Content, name); if (r != null) return r; }
            Decorator dec = root as Decorator;
            if (dec != null && dec.Child != null) { T r = Find<T>(dec.Child, name); if (r != null) return r; }
            Panel p = root as Panel;
            if (p != null) { foreach (UIElement ch in p.Children) { T r = Find<T>(ch, name); if (r != null) return r; } }
            return null;
        }

        // ===================== NAVIGATION =====================
        private void Switch(string tab)
        {
            if (!_pages.ContainsKey(tab)) return;
            bool same = tab == _tab;
            if (!same) SoundService.Switch();
            _tab = tab;
            foreach (KeyValuePair<string, FrameworkElement> kv in _pages) kv.Value.Visibility = kv.Key == tab ? Visibility.Visible : Visibility.Collapsed;
            foreach (KeyValuePair<string, Button> kv in _nav) if (kv.Value != null) kv.Value.Opacity = kv.Key == tab ? 1.0 : 0.78;
            FrameworkElement page = _pages[tab];
            if (!same && !Perf.LowPower)
            {
                page.BeginAnimation(UIElement.OpacityProperty, null);
                page.Opacity = 0;
                TranslateTransform tt = page.RenderTransform as TranslateTransform;
                if (tt == null) { tt = new TranslateTransform(); page.RenderTransform = tt; }
                tt.BeginAnimation(TranslateTransform.XProperty, null);
                tt.X = 22;
                CubicEase ease = new CubicEase { EasingMode = EasingMode.EaseOut };
                DoubleAnimation fade = new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(240)) { EasingFunction = ease };
                DoubleAnimation slide = new DoubleAnimation(22, 0, TimeSpan.FromMilliseconds(360)) { EasingFunction = new QuinticEase { EasingMode = EasingMode.EaseOut } };
                Timeline.SetDesiredFrameRate(fade, 45); Timeline.SetDesiredFrameRate(slide, 45);
                page.BeginAnimation(UIElement.OpacityProperty, fade);
                tt.BeginAnimation(TranslateTransform.XProperty, slide);
            }
            else { page.BeginAnimation(UIElement.OpacityProperty, null); page.Opacity = 1; }
            if (tab == "home") UpdateHome();
            else if (tab == "versions") { RefreshVersions(); UpdateVersionsDetail(); }
            else if (tab == "skins") UpdateSkins();
            else if (tab == "mods") { UpdateModsList(); StartCatalogIfNeeded(); }
            else if (tab == "builds") UpdateBuilds();
            else if (tab == "settings") SyncSettings();
            else if (tab == "news") { UpdateNewsUi(); LoadNewsIfNeeded(); }
            else if (tab == "activity") UpdateActivity();
            else if (tab == "chat") { UpdateChatUi(); }
        }

        // ===================== HOME =====================
        private void UpdateHome()
        {
            if (_homeGreeting == null) return;
            bool has = _vm.HasAccount;
            string nick = (_vm.Nickname ?? "").Trim();
            bool hasNick = has && nick.Length > 0;
            _homeGreeting.Text = hasNick ? ("Привет, " + nick + "!") : "Добро пожаловать!";
            _homeAccountInit.Text = hasNick ? nick.Substring(0, 1).ToUpperInvariant() : "+";
            _homeAccountText.Text = hasNick ? nick : "Аккаунт";
            _homeAccountSub.Text = has ? "Аккаунт активен · вход не нужен" : "Создайте аккаунт — вход не нужен";
            VersionEntry v = _vm.SelectedVersion;
            _homeVersionText.Text = v != null ? v.Id : "Выберите версию";
            _homeVersionSub.Text = v != null ? _vm.SelectedVersionMeta : "Нажмите, чтобы выбрать из каталога";
            if (_homePlayHint != null)
            {
                if (v == null) _homePlayHint.Text = "Сначала выберите версию";
                else if (!has) _homePlayHint.Text = "Создайте аккаунт";
                else _homePlayHint.Text = "Готово к запуску";
            }
            UpdateHomeWidgets();
        }

        private void UpdateHomeWidgets()
        {
            if (_homeTipText != null) _homeTipText.Text = string.IsNullOrEmpty(_vm.Tip) ? "Нажмите «Другой совет», чтобы получить подсказку." : _vm.Tip;
            if (_homeDateText != null)
            {
                DateTime now = DateTime.Now;
                System.Globalization.CultureInfo ru = System.Globalization.CultureInfo.GetCultureInfo("ru-RU");
                string wd = now.ToString("dddd", ru);
                _homeDateText.Text = now.ToString("d MMMM", ru) + " · " + ru.DateTimeFormat.GetAbbreviatedDayName(now.DayOfWeek).TrimEnd('.');
            }
            if (_homeNewsList != null)
            {
                List<DevNewsItem> top = new List<DevNewsItem>();
                for (int i = 0; i < _vm.DevNews.Count && i < 3; i++) top.Add(_vm.DevNews[i]);
                _homeNewsList.ItemsSource = top;
            }
            if (_homeStatVersions != null) _homeStatVersions.Text = _vm.AllVersions.Count.ToString();
            if (_homeStatMods != null) _homeStatMods.Text = _vm.Mods.Count.ToString();
            if (_homeStatBuilds != null) _homeStatBuilds.Text = _vm.Config.Builds != null ? _vm.Config.Builds.Count.ToString() : "0";
            int totalNews = _vm.DevNews.Count;
            if (_navNewsBadgeText != null) _navNewsBadgeText.Text = totalNews.ToString();
            if (_navNewsBadge != null) _navNewsBadge.Visibility = totalNews > 0 ? Visibility.Visible : Visibility.Collapsed;
        }

        private bool _newsStarted;
        private async Task LoadNewsAsync()
        {
            if (_devNewsStatus != null) _devNewsStatus.Text = "Загружаем новости…";
            try { await _vm.RefreshNewsAsync(); } catch { }
            UpdateNewsUi();
        }

        private void LoadNewsIfNeeded()
        {
            if (_newsLoaded) return;
            _newsLoaded = true;
            if (!_newsStarted)
            {
                _newsStarted = true;
                UpdateNewsUi();
            }
            LoadNewsAsync();
        }

        private void UpdateNewsUi()
        {
            int devCount = _vm.DevNews.Count;
            if (_devNewsCount != null) _devNewsCount.Text = devCount == 0 ? "лента разработчика" : "от разработчика · " + devCount;
            if (_devNewsStatus != null) _devNewsStatus.Text = string.IsNullOrEmpty(_vm.DevNewsStatus) ? "Актуальные новости и анонсы лаунчера" : _vm.DevNewsStatus;
            if (_devNewsList != null) _devNewsList.Visibility = devCount > 0 ? Visibility.Visible : Visibility.Collapsed;
            if (_devNewsEmpty != null) _devNewsEmpty.Visibility = devCount > 0 ? Visibility.Collapsed : Visibility.Visible;
            UpdateHomeWidgets();
            if (_tab == "activity") UpdateActivity();
        }

        private void OnDevNewsClick(object sender, RoutedEventArgs e)
        {
            Button b = e.OriginalSource as Button;
            DevNewsItem item = b != null ? b.Tag as DevNewsItem : null;
            if (item == null || string.IsNullOrEmpty(item.Link)) return;
            string link = NewsHub.AbsoluteUrl(_vm.EffectiveFeedUrl, item.Link);
            try { Process.Start(new ProcessStartInfo(link) { UseShellExecute = true }); Toast("Открываем ссылку"); }
            catch (Exception ex) { Toast("Не удалось открыть ссылку: " + ex.Message, true); }
        }

        private void OnDevNewsMouseUp(object sender, MouseButtonEventArgs e)
        {
            FrameworkElement src = e.OriginalSource as FrameworkElement;
            while (src != null && !string.Equals(src.Name, "NewsPhoto", StringComparison.Ordinal))
            {
                if (src is Button) return;
                src = VisualTreeHelper.GetParent(src) as FrameworkElement;
            }
            if (src == null) return;
            DevNewsItem item = src.DataContext as DevNewsItem;
            if (item == null || item.ImageSource == null) return;
            e.Handled = true;
            OpenZoom(item);
        }

        // ===================== PHOTO ZOOM =====================
        private void InitZoomUi()
        {
            _zoomOverlay = F<Border>("ZoomOverlay");
            _zoomImage = F<Image>("ZoomImage");
            _zoomCanvas = F<Canvas>("ZoomCanvas");
            TransformGroup ztg = _zoomImage.RenderTransform as TransformGroup;
            if (ztg != null)
            {
                _zoomScale = ztg.Children[0] as ScaleTransform;
                _zoomTranslate = ztg.Children[1] as TranslateTransform;
            }
            _zoomTitle = F<TextBlock>("ZoomTitle");
            _zoomPercent = F<TextBlock>("ZoomPercent");
            F<Button>("ZoomCloseBtn").Click += (s, e) => CloseZoom();
            F<Button>("ZoomInBtn").Click += (s, e) => ZoomBy(ZoomStep);
            F<Button>("ZoomOutBtn").Click += (s, e) => ZoomBy(1.0 / ZoomStep);
            F<Button>("ZoomResetBtn").Click += (s, e) => ApplyZoomAnimated(1.0, CenterX(), CenterY());
            _zoomOverlay.SizeChanged += (s, e) => { if (_zoomOpen) LayoutZoom(); };
        }

        private FrameworkElement ZoomRow(FrameworkElement fe)
        {
            while (fe != null && !(fe is FrameworkElement && (fe is ItemsControl || fe is Window || fe is UserControl))) fe = VisualTreeHelper.GetParent(fe) as FrameworkElement;
            return fe;
        }

        private void OpenZoom(DevNewsItem item)
        {
            if (_zoomOverlay == null || item == null || item.ImageSource == null) return;
            _zoomImage.Source = item.ImageSource;
            _zoomTitle.Text = item.Title ?? "";
            _zoomOpen = true;
            _zoomDragging = false;
            _zoomOverlay.Visibility = Visibility.Visible;
            _zoomOverlay.UpdateLayout();
            LayoutZoom();
            FitZoom();
            _zoomPercent.Text = Math.Round(_zoomScale.ScaleX * 100) + "%";
            if (!Perf.LowPower) FadeIn(_zoomOverlay);
            SoundService.Switch();
        }

        private void CloseZoom()
        {
            if (!_zoomOpen) return;
            _zoomOpen = false;
            _zoomDragging = false;
            if (_zoomOverlay != null) _zoomOverlay.Visibility = Visibility.Collapsed;
            if (_zoomImage != null) _zoomImage.Source = null;
            SoundService.Click();
        }

        private double CenterX() { return _zoomCanvas != null ? _zoomCanvas.ActualWidth / 2.0 : 0; }
        private double CenterY() { return _zoomCanvas != null ? _zoomCanvas.ActualHeight / 2.0 : 0; }

        private void LayoutZoom()
        {
            double vw = _zoomCanvas.ActualWidth, vh = _zoomCanvas.ActualHeight;
            BitmapSource bmp = _zoomImage.Source as BitmapSource;
            if (vw <= 1 || vh <= 1 || bmp == null) return;
            double iw = bmp.PixelWidth, ih = bmp.PixelHeight;
            double fit = Math.Min(vw / iw, vh / ih);
            _zoomBaseW = Math.Max(1, iw * fit);
            _zoomBaseH = Math.Max(1, ih * fit);
            _zoomImage.Width = _zoomBaseW;
            _zoomImage.Height = _zoomBaseH;
            Canvas.SetLeft(_zoomImage, (vw - _zoomBaseW) / 2.0);
            Canvas.SetTop(_zoomImage, (vh - _zoomBaseH) / 2.0);
            _zoomTx = Math.Max(-ZoomMax, Math.Min(ZoomMax, _zoomTx));
            _zoomTy = Math.Max(-ZoomMax, Math.Min(ZoomMax, _zoomTy));
            _zoomScale.ScaleX = _zoomScale.ScaleY = 1.0;
            _zoomTranslate.X = _zoomTranslate.Y = 0;
        }

        private void FitZoom()
        {
            double vw = _zoomCanvas.ActualWidth, vh = _zoomCanvas.ActualHeight;
            BitmapSource bmp = _zoomImage.Source as BitmapSource;
            if (vw <= 1 || vh <= 1 || bmp == null) return;
            double fit = Math.Min(vw / bmp.PixelWidth, vh / bmp.PixelHeight);
            _zoomBaseW = Math.Max(1, bmp.PixelWidth * fit);
            _zoomBaseH = Math.Max(1, bmp.PixelHeight * fit);
            _zoomImage.Width = _zoomBaseW;
            _zoomImage.Height = _zoomBaseH;
            Canvas.SetLeft(_zoomImage, (vw - _zoomBaseW) / 2.0);
            Canvas.SetTop(_zoomImage, (vh - _zoomBaseH) / 2.0);
            _zoomScale.BeginAnimation(ScaleTransform.ScaleXProperty, null);
            _zoomScale.BeginAnimation(ScaleTransform.ScaleYProperty, null);
            _zoomTranslate.BeginAnimation(TranslateTransform.XProperty, null);
            _zoomTranslate.BeginAnimation(TranslateTransform.YProperty, null);
            _zoomScale.ScaleX = _zoomScale.ScaleY = 1.0;
            _zoomTranslate.X = _zoomTranslate.Y = 0;
            _zoomTx = _zoomTy = 0;
        }

        private void ZoomBy(double factor)
        {
            if (!_zoomOpen) return;
            ApplyZoomAnimated(Math.Max(ZoomMin, Math.Min(ZoomMax, _zoomScale.ScaleX * factor)), _zoomCanvas.ActualWidth / 2.0, _zoomCanvas.ActualHeight / 2.0);
        }

        private void ApplyZoomAnimated(double target, double cx, double cy)
        {
            double from = _zoomScale.ScaleX;
            target = Math.Max(ZoomMin, Math.Min(ZoomMax, target));
            Point screen = new Point(cx, cy);
            Point contentLeft = new Point(Canvas.GetLeft(_zoomImage), Canvas.GetTop(_zoomImage));
            Point world = new Point(contentLeft.X + (cx - _zoomTranslate.X) / from, contentLeft.Y + (cy - _zoomTranslate.Y) / from);
            double x2 = cx - world.X * target;
            double y2 = cy - world.Y * target;
            double[] pan = ClampPan(x2, y2, target);
            _zoomAnimating = true;
            DoubleAnimation a1 = WinAnim(from, target, Perf.LowPower ? 1 : 180, new QuadraticEase { EasingMode = EasingMode.EaseOut });
            DoubleAnimation a2 = WinAnim(_zoomTranslate.X, pan[0], Perf.LowPower ? 1 : 180, new QuadraticEase { EasingMode = EasingMode.EaseOut });
            DoubleAnimation a3 = WinAnim(_zoomTranslate.Y, pan[1], Perf.LowPower ? 1 : 180, new QuadraticEase { EasingMode = EasingMode.EaseOut });
            a1.Completed += (s, e) =>
            {
                _zoomAnimating = false;
                _zoomScale.BeginAnimation(ScaleTransform.ScaleXProperty, null);
                _zoomScale.BeginAnimation(ScaleTransform.ScaleYProperty, null);
                _zoomTranslate.BeginAnimation(TranslateTransform.XProperty, null);
                _zoomTranslate.BeginAnimation(TranslateTransform.YProperty, null);
                _zoomScale.ScaleX = _zoomScale.ScaleY = target;
                _zoomTx = pan[0]; _zoomTy = pan[1];
                _zoomTranslate.X = _zoomTx; _zoomTranslate.Y = _zoomTy;
                _zoomAnimating = false;
            };
            _zoomScale.BeginAnimation(ScaleTransform.ScaleXProperty, a1);
            _zoomScale.BeginAnimation(ScaleTransform.ScaleYProperty, a1);
            _zoomTranslate.BeginAnimation(TranslateTransform.XProperty, a2);
            _zoomTranslate.BeginAnimation(TranslateTransform.YProperty, a3);
            _zoomTx = pan[0]; _zoomTy = pan[1];
            _zoomPercent.Text = Math.Round(target * 100) + "%";
        }

        private double[] ClampPan(double tx, double ty, double s)
        {
            double vw = _zoomCanvas.ActualWidth, vh = _zoomCanvas.ActualHeight;
            double w = _zoomBaseW * s, h = _zoomBaseH * s;
            double slackX = Math.Max(0, (w - vw) / 2.0) + Math.Min(vw, 80);
            double slackY = Math.Max(0, (h - vh) / 2.0) + Math.Min(vh, 80);
            double limX = slackX, limY = slackY;
            if (w < vw) limX = (vw - w) / 2.0;
            if (h < vh) limY = (vh - h) / 2.0;
            double[] r = new double[2];
            r[0] = Math.Max(-limX, Math.Min(limX, tx));
            r[1] = Math.Max(-limY, Math.Min(limY, ty));
            return r;
        }

        private void OnZoomWheel(object sender, MouseWheelEventArgs e)
        {
            if (!_zoomOpen) return;
            e.Handled = true;
            Point p = e.GetPosition(_zoomCanvas);
            double factor = e.Delta > 0 ? ZoomStep : 1.0 / ZoomStep;
            ApplyZoomAnimated(Math.Max(ZoomMin, Math.Min(ZoomMax, _zoomScale.ScaleX * factor)), p.X, p.Y);
        }

        private void OnZoomPointerDown(object sender, MouseButtonEventArgs e)
        {
            if (!_zoomOpen) return;
            if (e.ChangedButton == MouseButton.Right) { CloseZoom(); e.Handled = true; return; }
            if (e.ChangedButton != MouseButton.Left) return;
            FrameworkElement fe = e.OriginalSource as FrameworkElement;
            if (fe != null && (fe is Button || VisualTreeHelper.GetParent(fe) is Button)) return;
            Point pos = e.GetPosition(_zoomCanvas);
            if (e.ClickCount == 2)
            {
                if (Math.Abs(_zoomScale.ScaleX - 1.0) < 0.01) ApplyZoomAnimated(2.5, pos.X, pos.Y);
                else ApplyZoomAnimated(1.0, pos.X, pos.Y);
                e.Handled = true;
                return;
            }
            _zoomAnimating = false;
            _zoomScale.BeginAnimation(ScaleTransform.ScaleXProperty, null);
            _zoomScale.BeginAnimation(ScaleTransform.ScaleYProperty, null);
            _zoomTranslate.BeginAnimation(TranslateTransform.XProperty, null);
            _zoomTranslate.BeginAnimation(TranslateTransform.YProperty, null);
            _zoomTx = _zoomTranslate.X; _zoomTy = _zoomTranslate.Y;
            _zoomScale.ScaleX = _zoomScale.ScaleY = _zoomTx == 0 && _zoomTy == 0 ? 1.0 : _zoomScale.ScaleX;
            _zoomDragging = true;
            _zoomDragStart = e.GetPosition(_zoomOverlay);
            _zoomOverlay.CaptureMouse();
            e.Handled = true;
        }

        private void OnZoomPointerMove(object sender, MouseEventArgs e)
        {
            if (!_zoomOpen || !_zoomDragging || e.LeftButton != MouseButtonState.Pressed) { if (e.LeftButton != MouseButtonState.Pressed) _zoomDragging = false; return; }
            Point pos = e.GetPosition(_zoomOverlay);
            double s = _zoomScale.ScaleX;
            double nx = _zoomTx + (pos.X - _zoomDragStart.X), ny = _zoomTy + (pos.Y - _zoomDragStart.Y);
            double[] pan = ClampPan(nx, ny, s);
            _zoomTranslate.X = _zoomTx = pan[0];
            _zoomTranslate.Y = _zoomTy = pan[1];
            _zoomDragStart = pos;
            e.Handled = true;
        }

        private void OnZoomPointerUp(object sender, MouseButtonEventArgs e)
        {
            if (!_zoomOpen) return;
            if (e.ChangedButton == MouseButton.Right) { CloseZoom(); e.Handled = true; return; }
            if (_zoomDragging)
            {
                _zoomDragging = false;
                _zoomOverlay.ReleaseMouseCapture();
                _zoomTx = _zoomTranslate.X; _zoomTy = _zoomTranslate.Y;
            }
        }

        private bool _updatingActivity;
        private void UpdateActivity()
        {
            if (_actLaunches == null) return;
            if (_updatingActivity) return;
            _updatingActivity = true;
            try
            {
            _vm.RefreshStats();
            _actLaunches.Text = _vm.LaunchCountText;
            _actInstalled.Text = _vm.InstalledVersionsCount.ToString();
            _actMods.Text = _vm.Mods.Count.ToString();
            _actBuilds.Text = _vm.Config.Builds != null ? _vm.Config.Builds.Count.ToString() : "0";
            _actCatalog.Text = _vm.AllVersions.Count.ToString();
            _actLastLaunch.Text = _vm.LastLaunchText;
            string log = _vm.LaunchLogText;
            _actLogText.Text = string.IsNullOrWhiteSpace(log) ? "Журнал пуст — запустите игру." : log;
            _actAchCount.Text = _vm.AchievementsCountText;
            if (_achList != null) { _achList.ItemsSource = null; _achList.ItemsSource = _vm.Achievements; }
            }
            finally { _updatingActivity = false; }
        }

        private async void StartLaunch()
        {
            if (_vm.IsBusy) return;
            SoundService.Launch();
            try { await _vm.LaunchAsync(); }
            catch (Exception ex)
            {
                Toast("Ошибка запуска: " + ex.Message, true);
                try { _vm.HideOverlay(); } catch { }
                AppendLogSafe("Ошибка запуска: " + ex);
            }
            UpdateHome();
            UpdateVersionsDetail();
        }

        private void AppendLogSafe(string line)
        {
            try
            {
                Directory.CreateDirectory(AppPaths.LogsDirectory);
                File.AppendAllText(Path.Combine(AppPaths.LogsDirectory, "launcher-log.txt"), DateTime.Now + " " + line + "\r\n", System.Text.Encoding.UTF8);
            }
            catch { }
        }

        // ===================== VERSIONS =====================
        private void RefreshVersions()
        {
            if (_verList == null) return;
            _verFilterAll.Opacity = _vm.Filter == "all" ? 1.0 : 0.6;
            _verFilterRelease.Opacity = _vm.Filter == "release" ? 1.0 : 0.6;
            _verFilterFabric.Opacity = _vm.Filter == "fabric" ? 1.0 : 0.6;
            bool loading = _vm.AllVersions.Count == 0;
            _verLoading.Visibility = loading && _vm.FilteredVersions.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
            _verList.Visibility = _vm.FilteredVersions.Count == 0 ? Visibility.Collapsed : Visibility.Visible;
            if (_vm.SelectedVersionList != null) _verList.SelectedItem = _vm.SelectedVersionList;
        }

        private void UpdateVersionsDetail()
        {
            if (_verDetailTitle == null) return;
            VersionEntry v = _vm.SelectedVersion;
            if (v == null)
            {
                _verDetailTitle.Text = "Выберите версию"; _verDetailMeta.Text = ""; _verDetailDesc.Text = "";
                return;
            }
            _verDetailTitle.Text = v.Id;
            _verDetailMeta.Text = _vm.SelectedVersionMeta + (_vm.SelectedVersionInstalledText.Length > 0 ? "  ·  " + _vm.SelectedVersionInstalledText : "");
            _verDetailDesc.Text = _vm.SelectedVersionDescription ?? "";
        }

        // ===================== CHAT =====================
        private void InitChatUi()
        {
            _chatNickBox = F<TextBox>("ChatNickBox");
            _chatAddBtn = F<Button>("ChatAddBtn");
            _chatAddStatus = F<TextBlock>("ChatAddStatus");
            _chatRequestsTitle = F<TextBlock>("ChatRequestsTitle");
            _chatRequestsList = F<ItemsControl>("ChatRequestsList");
            _chatContactsEmpty = F<TextBlock>("ChatContactsEmpty");
            _chatContactsList = F<ItemsControl>("ChatContactsList");
            _chatAeroList = F<ItemsControl>("ChatAeroList");
            _chatFavoritesTitle = F<TextBlock>("ChatFavoritesTitle");
            _chatFavoritesEmpty = F<TextBlock>("ChatFavoritesEmpty");
            _chatFavoritesList = F<ItemsControl>("ChatFavoritesList");
            _chatOthersTitle = F<TextBlock>("ChatOthersTitle");
            _chatDialogHeader = F<Border>("ChatDialogHeader");
            _chatDialogAvatar = F<Image>("ChatDialogAvatar");
            _chatDialogNick = F<TextBlock>("ChatDialogNick");
            _chatDialogSub = F<TextBlock>("ChatDialogSub");
            _chatDialogEmpty = F<FrameworkElement>("ChatDialogEmpty");
            _chatMessagesScroll = F<ScrollViewer>("ChatMessagesScroll");
            _chatMessagesList = F<ItemsControl>("ChatMessagesList");
            _chatComposer = F<FrameworkElement>("ChatComposer");
            _chatMessageBox = F<TextBox>("ChatMessageBox");
            _chatSendBtn = F<Button>("ChatSendBtn");
            _chatAttachBtn = F<Button>("ChatAttachBtn");
            _chatAttachOverlay = F<Border>("ChatAttachOverlay");
            _chatAttachMenuPopup = F<Border>("ChatAttachMenuPopup");
            _chatAttachImageBtn = F<Button>("ChatAttachImageBtn");
            _chatAttachVideoBtn = F<Button>("ChatAttachVideoBtn");
            _chatAttachFileBtn = F<Button>("ChatAttachFileBtn");
            _chatRefreshBtn = F<Button>("ChatRefreshBtn");
            _chatMeText = F<TextBlock>("ChatMeText");
            _navChatBadge = F<Border>("NavChatBadge");
            _navChatBadgeText = F<TextBlock>("NavChatBadgeText");

            _chatSettingsBtn = F<Button>("ChatSettingsBtn");
            _chatSettingsOverlay = F<Border>("ChatSettingsOverlay");
            _chatSettingsClose = F<Button>("ChatSettingsClose");
            _chatSettingsReset = F<Button>("ChatSettingsReset");
            _chatSettingsDone = F<Button>("ChatSettingsDone");
            _chatSetSound = F<CheckBox>("ChatSetSound");
            _chatSetBanner = F<CheckBox>("ChatSetBanner");
            _chatSetTime = F<CheckBox>("ChatSetTime");
            _chatSetSample = F<CheckBox>("ChatSetSample");
            _chatSetAuto = F<CheckBox>("ChatSetAuto");
            _chatSetTestSound = F<Button>("ChatSetTestSound");
            _chatSetClearFav = F<Button>("ChatSetClearFav");
            _chatSetReset = F<Button>("ChatSetReset");
            _chatSetConfirm = F<Border>("ChatSetConfirm");
            _chatSetConfirmText = F<TextBlock>("ChatSetConfirmText");
            _chatSetConfirmYes = F<Button>("ChatSetConfirmYes");
            _chatSetConfirmNo = F<Button>("ChatSetConfirmNo");
            _chatSettingsOverlay.MouseLeftButtonDown += (s, e) => { if (e.OriginalSource == _chatSettingsOverlay) CloseChatSettings(); };

            _chat = new ChatService();
            _chat.Changed += OnChatChanged;
            _chat.Incoming += OnChatIncoming;
            _chat.RequestArrived += OnChatRequest;
            ChatService.UploadProgress += OnUploadProgress;
            ChatService.AttachmentFailed += OnAttachmentFailed;

            _chatSettingsBtn.Click += (s, e) => OpenChatSettings();
            _chatSettingsClose.Click += (s, e) => CloseChatSettings();
            _chatSettingsDone.Click += (s, e) => CloseChatSettings();
            _chatSettingsReset.Click += (s, e) => ResetChatSettingDefaults();
            _chatSetSound.Checked += (s, e) => { if (_chat != null && !_chatSuppress) { _chat.NotifySound = true; _chat.SaveChatSettings(); } };
            _chatSetSound.Unchecked += (s, e) => { if (_chat != null && !_chatSuppress) { _chat.NotifySound = false; _chat.SaveChatSettings(); } };
            _chatSetBanner.Checked += (s, e) => { if (_chat != null && !_chatSuppress) { _chat.NotificationBanner = true; _chat.SaveChatSettings(); } };
            _chatSetBanner.Unchecked += (s, e) => { if (_chat != null && !_chatSuppress) { _chat.NotificationBanner = false; _chat.SaveChatSettings(); } };
            _chatSetTime.Checked += (s, e) => { if (_chat != null && !_chatSuppress) { _chat.ShowMessageTime = true; _chat.SaveChatSettings(); RebuildChatMessages(_chat.Active); } };
            _chatSetTime.Unchecked += (s, e) => { if (_chat != null && !_chatSuppress) { _chat.ShowMessageTime = false; _chat.SaveChatSettings(); RebuildChatMessages(_chat.Active); } };
            _chatSetSample.Checked += (s, e) => { if (_chat != null && !_chatSuppress) { _chat.ShowContactSample = true; _chat.SaveChatSettings(); UpdateChatUi(); } };
            _chatSetSample.Unchecked += (s, e) => { if (_chat != null && !_chatSuppress) { _chat.ShowContactSample = false; _chat.SaveChatSettings(); UpdateChatUi(); } };
            _chatSetAuto.Checked += (s, e) => { if (_chat != null && !_chatSuppress) { _chat.SetAutoUpdate(true); Toast("Чат проверяет сообщения автоматически"); } };
            _chatSetAuto.Unchecked += (s, e) => { if (_chat != null && !_chatSuppress) { _chat.SetAutoUpdate(false); Toast("Автопроверка выключена — нажимайте «Обновить»"); } };
            _chatSetTestSound.Click += (s, e) =>
            {
                if (_chatSetSound.IsChecked != true) { Toast("Включите «Звук при новом сообщении»"); return; }
                if (SoundService.Enabled) SoundService.ChatReceive(); else Toast("Звуки интерфейса выключены в общей вкладке «Настройки»");
            };
            _chatSetClearFav.Click += (s, e) => AskChatClear("favorites", "Очистить все заметки в «Избранном»? Это действие нельзя отменить.");
            _chatSetReset.Click += (s, e) => AskChatClear("all", "Удалить все переписки, запросы и заметки «Избранного»? Это действие нельзя отменить.");
            _chatSetConfirmYes.Click += (s, e) =>
            {
                string what = _chatPendingClear;
                _chatPendingClear = null;
                _chatSetConfirm.Visibility = Visibility.Collapsed;
                if (_chat == null || string.IsNullOrEmpty(what)) return;
                if (what == "favorites")
                {
                    _chat.ClearHistory(ChatService.FavoritesKey);
                    Toast("«Избранное» очищено");
                }
                else
                {
                    _chat.ResetContacts();
                    Toast("Все переписки удалены");
                }
                SoundService.Click();
            };
            _chatSetConfirmNo.Click += (s, e) => { _chatPendingClear = null; _chatSetConfirm.Visibility = Visibility.Collapsed; };
            _chatSettingsOverlay.PreviewKeyDown += (s, e) => { if (e.Key == Key.Escape) { e.Handled = true; if (_chatSetConfirm.Visibility == Visibility.Visible) { _chatPendingClear = null; _chatSetConfirm.Visibility = Visibility.Collapsed; } else CloseChatSettings(); } };

            _chatAddBtn.Click += (s, e) => AddChatByNick();
            _chatNickBox.KeyDown += (s, e) => { if (e.Key == Key.Enter) { AddChatByNick(); e.Handled = true; } };
            _chatSendBtn.Click += (s, e) => SendChatMessage();
            _chatMessageBox.KeyDown += (s, e) => { if (e.Key == Key.Enter) { SendChatMessage(); e.Handled = true; } };
            _chatRefreshBtn.Click += (s, e) => { if (_chat == null) return; if (!_chat.Running) SyncChatIdentity(); _chat.RefreshInbox(); UpdateChatUi(); };
            _chatAttachBtn.Click += (s, e) => ToggleChatAttachMenu();
            _chatAttachImageBtn.Click += (s, e) => { CloseChatAttachMenu(); PickChatAttachment("image"); };
            _chatAttachVideoBtn.Click += (s, e) => { CloseChatAttachMenu(); PickChatAttachment("video"); };
            _chatAttachFileBtn.Click += (s, e) => { CloseChatAttachMenu(); PickChatAttachment("file"); };
            _chatAttachOverlay.MouseLeftButtonDown += (s, e) => { if (e.OriginalSource == _chatAttachOverlay) CloseChatAttachMenu(); };
            _chatMessagesList.AddHandler(Button.ClickEvent, new RoutedEventHandler(OnChatMessageClick));
            _chatContactsList.AddHandler(Button.ClickEvent, new RoutedEventHandler(OnChatFavClick));
            _chatContactsList.AddHandler(Button.ClickEvent, new RoutedEventHandler(OnChatContactClick));
            _chatFavoritesList.AddHandler(Button.ClickEvent, new RoutedEventHandler(OnChatFavClick));
            _chatFavoritesList.AddHandler(Button.ClickEvent, new RoutedEventHandler(OnChatContactClick));
            _chatRequestsList.AddHandler(Button.ClickEvent, new RoutedEventHandler(OnChatRequestClick));
            UpdateChatUi();
        }

        /// <summary>Собирает мод-пак для Аэро: моды Fabric к выбранной в лаунчере версии, затем создаёт сборку.</summary>
        private AeroModpackService.PackResult BuildAeroModpack(string body)
        {
            AeroModpackService.PackResult res = new AeroModpackService.PackResult();
            VersionEntry v = _vm.SelectedVersion;
            string versionId = v != null ? v.Id : "";
            string gameDir = _vm.EffectiveGameDir;
            if (string.IsNullOrEmpty(versionId))
            {
                res.Error = "не выбрана версия в лаунчере";
                return res;
            }
            if (string.IsNullOrEmpty(gameDir))
            {
                res.Error = "не указана папка игры в Настройках";
                return res;
            }
            string baseVersion = MainViewModel.BaseVersionId(versionId);
            string buildName = CreateAeroBuildName();
            string err;
            if (!_vm.CreateBuild(buildName, baseVersion, "fabric", out err))
                buildName = "";
            BuildItem created = buildName.Length > 0 ? _vm.Config.Builds.FirstOrDefault(b => b.Name == buildName) : null;
            string targetVersionId = created != null && !string.IsNullOrEmpty(created.VersionId) ? created.VersionId : versionId;
            string modsDir = ModService.ModsDir(gameDir, targetVersionId);
            AeroModpackService.PackResult built = AeroModpackService.Build(body, modsDir, "fabric", baseVersion, 4);
            if (built == null) return res;
            built.BuildName = buildName;
            try { _vm.RebuildBuilds(); } catch { }
            return built;
        }

        private string CreateAeroBuildName()
        {
            string baseName = "Мод-пак Аэро";
            string name = baseName;
            int i = 2;
            while (_vm.Config.Builds.Exists(b => string.Equals(b.Name, name, StringComparison.OrdinalIgnoreCase)))
            {
                name = baseName + " " + i;
                i++;
                if (i > 99) break;
            }
            return name;
        }

        private void SyncChatIdentity()
        {
            if (_chat == null) return;
            _chat.ModpackBuilder = BuildAeroModpack;
            string n = (_vm.Nickname ?? "").Trim();
            if (MainViewModel.IsValidNick(n)) _chat.Start(n);
            else _chat.Stop();
            UpdateChatUi();
        }

        private void AskChatClear(string what, string question)
        {
            _chatPendingClear = what;
            if (_chatSetConfirmText != null) _chatSetConfirmText.Text = question;
            if (_chatSetConfirm != null) _chatSetConfirm.Visibility = Visibility.Visible;
        }

        private void OpenChatSettings()
        {
            if (_chatSettingsOverlay == null) return;
            _chatPendingClear = null;
            if (_chatSetConfirm != null) _chatSetConfirm.Visibility = Visibility.Collapsed;
            SyncChatSettingsUi();
            _chatSettingsOverlay.Visibility = Visibility.Visible;
            if (!Perf.LowPower) FadeIn(_chatSettingsOverlay);
        }

        private void CloseChatSettings()
        {
            if (_chatSettingsOverlay == null) return;
            _chatSettingsOverlay.Visibility = Visibility.Collapsed;
            _chatPendingClear = null;
            if (_chatSetConfirm != null) _chatSetConfirm.Visibility = Visibility.Collapsed;
        }

        private void SyncChatSettingsUi()
        {
            if (_chat == null || _chatSetSound == null) return;
            _chatSuppress = true;
            try
            {
                _chatSetSound.IsChecked = _chat.NotifySound;
                _chatSetBanner.IsChecked = _chat.NotificationBanner;
                _chatSetTime.IsChecked = _chat.ShowMessageTime;
                _chatSetSample.IsChecked = _chat.ShowContactSample;
                _chatSetAuto.IsChecked = _chat.AutoUpdate;
            }
            finally { _chatSuppress = false; }
            bool soundOn = _chat.NotifySound && SoundService.Enabled;
            if (_chatSetTestSound != null) _chatSetTestSound.IsEnabled = soundOn;
        }

        private void ResetChatSettingDefaults()
        {
            if (_chat == null) return;
            _chat.NotifySound = true;
            _chat.NotificationBanner = true;
            _chat.ShowMessageTime = true;
            _chat.ShowContactSample = true;
            _chat.SaveChatSettings();
            _chat.SetAutoUpdate(true);
            SyncChatSettingsUi();
            RebuildChatMessages(_chat.Active);
            UpdateChatUi();
            Toast("Настройки чата сброшены");
            SoundService.Switch();
        }

        private void OnChatChanged()
        {
            if (!Dispatcher.CheckAccess()) { Dispatcher.BeginInvoke(new Action(UpdateChatUi)); return; }
            UpdateChatUi();
        }

        private void OnChatIncoming(ChatContact c, ChatMessage m)
        {
            if (!Dispatcher.CheckAccess()) { Dispatcher.BeginInvoke(new Action(() => OnChatIncoming(c, m))); return; }
            if (_chat != null && _chat.NotifySound) SoundService.ChatReceive();
            if (_chat != null && _chat.NotificationBanner && (_tab != "chat" || _chat.Active != c)) Toast("Сообщение от " + ChatDisplayName(c));
        }

        private void OnChatRequest(ChatContact c)
        {
            if (!Dispatcher.CheckAccess()) { Dispatcher.BeginInvoke(new Action(() => OnChatRequest(c))); return; }
            if (_chat != null && _chat.NotifySound) SoundService.ChatRequest();
            if (_chat != null && _chat.NotificationBanner) Toast(c.Nick + " хочет переписываться");
        }

        private void AddChatByNick()
        {
            if (_chat == null) return;
            string nick = (_chatNickBox.Text ?? "").Trim();
            if (nick.Length == 0) { _chatAddStatus.Text = "Введите ник игрока."; return; }
            if (!MainViewModel.IsValidNick(nick)) { _chatAddStatus.Text = "Ник: 3–16 символов, латиница, цифры и «_»."; return; }
            if (!_chat.Running || string.IsNullOrEmpty(_chat.Me)) { _chatAddStatus.Text = "Сначала создайте аккаунт во вкладке «Аккаунты»."; return; }
            if (string.Equals(nick, _chat.Me, StringComparison.OrdinalIgnoreCase)) { _chatAddStatus.Text = "Это ваш собственный ник."; return; }
            if (_chat.Find(nick) != null) { _chatAddStatus.Text = "Игрок " + nick + " уже есть в списке."; return; }
            _chat.SendRequest(nick);
            _chatNickBox.Text = "";
            _chatAddStatus.Text = "Запрос отправлен игроку " + nick + ". Ждём согласия.";
            SoundService.Click();
        }

        private void SendChatMessage()
        {
            if (_chat == null || _chat.Active == null) return;
            string text = (_chatMessageBox.Text ?? "").Trim();
            if (text.Length == 0) return;
            if (_chat.Active.Status != ContactStatus.Accepted) { Toast("Сначала дождитесь согласия на переписку"); return; }
            if (_chat.SendMessage(text))
            {
                _chatMessageBox.Text = "";
                if (_chat.NotifySound) SoundService.ChatSend();
                _chatMessageBox.Focus();
            }
        }

        // ===================== ВЛОЖЕНИЯ ЧАТА (фото, видео, файлы) =====================
        private string _lastBubbleId;

        private void AnimateBubbleIn(Border bubble)
        {
            if (Perf.LowPower || bubble == null) return;
            try
            {
                if (bubble.RenderTransform as TranslateTransform == null)
                {
                    bubble.RenderTransform = new TranslateTransform();
                }
                TranslateTransform tt = (TranslateTransform)bubble.RenderTransform;
                tt.BeginAnimation(TranslateTransform.YProperty, null);
                tt.Y = 14;
                bubble.BeginAnimation(UIElement.OpacityProperty, null);
                bubble.Opacity = 0;
                CubicEase ease = new CubicEase { EasingMode = EasingMode.EaseOut };
                DoubleAnimation fade = new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(240)) { EasingFunction = ease };
                DoubleAnimation rise = new DoubleAnimation(14, 0, TimeSpan.FromMilliseconds(320)) { EasingFunction = new QuinticEase { EasingMode = EasingMode.EaseOut } };
                Timeline.SetDesiredFrameRate(fade, 45);
                Timeline.SetDesiredFrameRate(rise, 45);
                bubble.BeginAnimation(UIElement.OpacityProperty, fade);
                tt.BeginAnimation(TranslateTransform.YProperty, rise);
            }
            catch { }
        }

        private void FadeToVisibility(FrameworkElement el, Visibility visible)
        {
            if (el == null) return;
            if (el.Visibility == visible) { return; }
            bool show = visible == Visibility.Visible;
            if (Perf.LowPower) { el.Visibility = visible; el.Opacity = 1; return; }
            try
            {
                if (show)
                {
                    el.Visibility = Visibility.Visible;
                    DoubleAnimation fade = new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(180)) { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut } };
                    Timeline.SetDesiredFrameRate(fade, 45);
                    el.Opacity = 0;
                    el.BeginAnimation(UIElement.OpacityProperty, fade);
                }
                else
                {
                    // Скрытие — сразу, без анимации: иначе при быстрой смене контактов анимация может не успеть
                    // завершиться и перекрывает диалог (пустое состояние остаётся поверх сообщений).
                    el.BeginAnimation(UIElement.OpacityProperty, null);
                    el.Visibility = Visibility.Collapsed;
                    el.Opacity = 1;
                }
            }
            catch { el.Visibility = (show ? Visibility.Visible : Visibility.Collapsed); el.Opacity = 1; }
        }
        private void AnimateMenuIn(Border popup)
        {
            if (Perf.LowPower || popup == null) return;
            try
            {
                if (popup.RenderTransform as TranslateTransform == null)
                {
                    popup.RenderTransform = new TranslateTransform();
                }
                TranslateTransform tt = (TranslateTransform)popup.RenderTransform;
                tt.BeginAnimation(TranslateTransform.YProperty, null);
                tt.Y = 10;
                popup.BeginAnimation(UIElement.OpacityProperty, null);
                popup.Opacity = 0;
                DoubleAnimation fade = new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(180)) { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut } };
                DoubleAnimation rise = new DoubleAnimation(10, 0, TimeSpan.FromMilliseconds(220)) { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut } };
                Timeline.SetDesiredFrameRate(fade, 45);
                Timeline.SetDesiredFrameRate(rise, 45);
                popup.BeginAnimation(UIElement.OpacityProperty, fade);
                tt.BeginAnimation(TranslateTransform.YProperty, rise);
            }
            catch { }
        }

        private void AnimateBadgePop(Border badge)
        {
            if (Perf.LowPower || badge == null) return;
            try
            {
                badge.BeginAnimation(UIElement.OpacityProperty, null);
                badge.Opacity = 0;
                badge.RenderTransformOrigin = new Point(0.5, 0.5);
                if (badge.RenderTransform as ScaleTransform == null)
                {
                    badge.RenderTransform = new ScaleTransform(0.4, 0.4);
                }
                ScaleTransform st = (ScaleTransform)badge.RenderTransform;
                st.BeginAnimation(ScaleTransform.ScaleXProperty, null);
                st.BeginAnimation(ScaleTransform.ScaleYProperty, null);
                DoubleAnimation fade = new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(160)) { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut } };
                DoubleAnimation grow = new DoubleAnimation(0.4, 1.0, TimeSpan.FromMilliseconds(260)) { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut } };
                Timeline.SetDesiredFrameRate(grow, 45);
                badge.BeginAnimation(UIElement.OpacityProperty, fade);
                st.BeginAnimation(ScaleTransform.ScaleXProperty, grow);
                st.BeginAnimation(ScaleTransform.ScaleYProperty, grow);
            }
            catch { }
        }

        private void ToggleChatAttachMenu()
        {
            if (_chat == null || _chat.Active == null) return;
            if (_chat.Active.Status != ContactStatus.Accepted) { Toast("Сначала дождитесь согласия на переписку к собеседнику"); return; }
            if (_chatAttachOverlay == null || _chatAttachOverlay.Visibility == Visibility.Visible) { CloseChatAttachMenu(); return; }
            _chatAttachOverlay.Visibility = Visibility.Visible;
            if (_chatAttachMenuPopup != null) _chatAttachMenuPopup.UpdateLayout();
            AnimateMenuIn(_chatAttachMenuPopup);
        }

        private void CloseChatAttachMenu()
        {
            if (_chatAttachOverlay != null) _chatAttachOverlay.Visibility = Visibility.Collapsed;
        }

        private void PickChatAttachment(string kind)
        {
            if (_chat == null || _chat.Active == null) return;
            if (_chat.Active.Status != ContactStatus.Accepted) { Toast("Сначала дождитесь согласия на переписку к собеседнику"); return; }
            Microsoft.Win32.OpenFileDialog dlg = new Microsoft.Win32.OpenFileDialog();
            string[] imageFilter = { "Фото|*.png;*.jpg;*.jpeg;*.gif;*.webp;*.bmp", "Видео|*.mp4;*.mov;*.webm;*.mkv;*.avi", "Файлы|*.*" };
            string title = "Прикрепить файл";
            string filter = "Все файлы|*.*";
            dlg.Multiselect = true;
            if (kind == "image") { title = "Выберите фото"; filter = imageFilter[0] + "|Все файлы|*.*"; }
            else if (kind == "video") { title = "Выберите видео"; filter = imageFilter[1] + "|Все файлы|*.*"; }
            else { title = "Выберите файл"; filter = imageFilter[2]; }
            dlg.Title = title;
            dlg.Filter = filter;
            if (dlg.ShowDialog(this) != true) return;
            // Сообщение из textarea становится комментарием к прикреплённым файлам.
            string caption = (_chatMessageBox.Text ?? "").Trim();
            bool sentAny = false;
            foreach (string file in dlg.FileNames)
            {
                try
                {
                    FileInfo fi = new FileInfo(file);
                    if (!fi.Exists || fi.Length == 0) { Toast("Файл пустой: " + fi.Name, true); continue; }
                    if (fi.Length > ChatService.MaxAttachmentBytes) { Toast("Файл больше 100 МБ: " + fi.Name + " (" + FormatFileSize(fi.Length) + ")", true); continue; }
                    if (_chat.SendAttachment(file, fi.Name, caption)) { sentAny = true; caption = ""; }
                }
                catch (Exception ex) { Toast("Не удалось прикрепить файл: " + ex.Message, true); }
            }
            if (sentAny)
            {
                _chatMessageBox.Text = "";
                _chatMessageBox.Focus();
                if (_chat.NotifySound) SoundService.ChatSend();
            }
        }

        private static string FormatFileSize(long bytes)
        {
            if (bytes >= 1048576) return (bytes / 1048576.0).ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) + " МБ";
            if (bytes >= 1024) return (bytes / 1024.0).ToString("0", System.Globalization.CultureInfo.InvariantCulture) + " КБ";
            return bytes + " Б";
        }

        private void OnUploadProgress(string id, int percent)
        {
            if (!Dispatcher.CheckAccess()) { Dispatcher.BeginInvoke(new Action(() => OnUploadProgress(id, percent))); return; }
            _uploadPct[id ?? ""] = percent;
            if (_chat == null) return;
            foreach (ChatMessage m in _chat.ActiveMessages)
            {
                if (m.Id == id && m.AttachmentState == "uploading") { RebuildChatMessages(_chat.Active); break; }
            }
        }

        private void OnAttachmentFailed(string error)
        {
            if (!Dispatcher.CheckAccess()) { Dispatcher.BeginInvoke(new Action(() => OnAttachmentFailed(error))); return; }
            Toast("Не удалось отправить вложение: " + error + ". Нажмите «Повторить» в сообщении.", true);
        }

        private void OnChatMessageClick(object sender, RoutedEventArgs e)
        {
            Button b = e.OriginalSource as Button;
            if (b == null) b = e.Source as Button;
            if (b == null || _chat == null) return;
            string tag = b.Tag as string;
            if (string.IsNullOrEmpty(tag)) return;
            ChatMessage m = FindChatMessage(tag);
            if (m == null) return;
            if (b.CommandParameter as string == "retry")
            {
                if (m.Mine) _chat.RetryAttachment(m);
                else { _chat.StartAttachmentDownload(m); RebuildChatMessages(_chat.Active); }
                return;
            }
            if (b.CommandParameter as string == "download") { DownloadChatAttachment(m); return; }
            if (m.HasAttachment) OpenChatAttachment(m);
        }

        private ChatMessage FindChatMessage(string id)
        {
            if (_chat == null || string.IsNullOrEmpty(id)) return null;
            foreach (ChatMessage m in _chat.ActiveMessages) if (m.Id == id) return m;
            return null;
        }

        private void OpenChatAttachment(ChatMessage m)
        {
            if (m == null || _chat == null) return;
            StartChatAttachmentDownload(m, true, false);
        }

        private void DownloadChatAttachment(ChatMessage m)
        {
            if (m == null || _chat == null) return;
            StartChatAttachmentDownload(m, false, true);
        }

        /// <summary>Скачивает вложение (если нужно) в фоне и затем открывает или сохраняет в «Загрузки».</summary>
        private void StartChatAttachmentDownload(ChatMessage m, bool openAfter, bool saveAfter)
        {
            if (!string.IsNullOrEmpty(m.AttachmentLocal) && File.Exists(m.AttachmentLocal))
            {
                if (saveAfter) SaveAttachmentToDownloads(m, m.AttachmentLocal);
                else OpenChatAttachmentLocal(m, m.AttachmentLocal);
                return;
            }
            if (string.IsNullOrEmpty(m.AttachmentUrl))
            {
                Toast(m.Mine ? "Файл ещё не загружен на хостинг — нажмите «Повторить»" : "Отправитель ещё не загрузил файл", true);
                return;
            }
            if (m.AttachmentState != "downloading")
            {
                _chat.StartAttachmentDownload(m);
                RebuildChatMessages(_chat.Active);
            }
            ChatMessage target = m;
            Task.Run(() =>
            {
                string path = null;
                for (int i = 0; i < 600; i++)
                {
                    Thread.Sleep(300);
                    string loc = target.AttachmentLocal;
                    if (!string.IsNullOrEmpty(loc) && File.Exists(loc)) { path = loc; break; }
                    if (target.AttachmentState == "failed") break;
                }
                Dispatcher.BeginInvoke(new Action(() =>
                {
                    if (string.IsNullOrEmpty(path))
                    {
                        Toast("Не удалось скачать вложение", true);
                        RebuildChatMessages(_chat.Active);
                        return;
                    }
                    target.AttachmentLocal = path;
                    target.AttachmentState = "";
                    RebuildChatMessages(_chat.Active);
                    if (saveAfter) SaveAttachmentToDownloads(target, path);
                    else OpenChatAttachmentLocal(target, path);
                }));
            });
        }

        private void OpenChatAttachmentLocal(ChatMessage m, string local)
        {
            string kind = m.AttachmentKind;
            if (kind == "image") OpenChatPhotoZoom(m);
            else if (kind == "video") PlayChatVideo(m, local);
            else OpenPathSafe(local);
        }

        /// <summary>Сохраняет вложение в папку «Загрузки» пользователя и показывает файл в проводнике.</summary>
        private void SaveAttachmentToDownloads(ChatMessage m, string local)
        {
            string dest;
            try
            {
                string dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads");
                Directory.CreateDirectory(dir);
                dest = UniqueFilePath(dir, SafeFileName(m.AttachmentName, local));
                File.Copy(local, dest, false);
            }
            catch (Exception ex)
            {
                Toast("Не удалось сохранить файл: " + ex.Message, true);
                return;
            }
            try { Process.Start(new ProcessStartInfo("explorer.exe", "/select,\"" + dest + "\"") { UseShellExecute = false }); } catch { }
            Toast("Файл сохранён в «Загрузки»");
            SoundService.Success();
        }

        private static string SafeFileName(string name, string fallbackPath)
        {
            if (string.IsNullOrWhiteSpace(name)) name = Path.GetFileName(fallbackPath ?? "");
            if (string.IsNullOrWhiteSpace(name)) name = "file";
            char[] bad = Path.GetInvalidFileNameChars();
            StringBuilder sb = new StringBuilder(name.Length);
            foreach (char c in name) sb.Append(Array.IndexOf(bad, c) >= 0 ? '_' : c);
            string s = sb.ToString().Trim().TrimEnd('.');
            return s.Length == 0 ? "file" : s;
        }

        private static string UniqueFilePath(string dir, string fileName)
        {
            string path = Path.Combine(dir, fileName);
            if (!File.Exists(path)) return path;
            string stem = Path.GetFileNameWithoutExtension(fileName);
            string ext = Path.GetExtension(fileName);
            for (int i = 2; i < 1000; i++)
            {
                string cand = Path.Combine(dir, stem + " (" + i + ")" + ext);
                if (!File.Exists(cand)) return cand;
            }
            return Path.Combine(dir, stem + " (" + DateTime.Now.Ticks + ")" + ext);
        }

        /// <summary>Открывает фото вложения в зум-просмотре (переиспользуется окно новостей).</summary>
        private void OpenChatPhotoZoom(ChatMessage m)
        {
            BitmapSource img = LoadChatImage(m);
            if (img == null) { Toast("Не удалось открыть изображение", true); return; }
            if (_zoomOverlay != null && _zoomImage != null)
            {
                _zoomImage.Source = img;
                if (_zoomTitle != null) _zoomTitle.Text = m.AttachmentName ?? "Фото";
                _zoomOpen = true;
                _zoomDragging = false;
                _zoomOverlay.Visibility = Visibility.Visible;
                _zoomOverlay.UpdateLayout();
                LayoutZoom();
                FitZoom();
                if (_zoomPercent != null) _zoomPercent.Text = Math.Round(_zoomScale.ScaleX * 100) + "%";
                if (!Perf.LowPower) FadeIn(_zoomOverlay);
                SoundService.Switch();
                return;
            }
            // Запасной вариант, если зум-окно недоступно: открыть системным просмотром.
            OpenPathSafe(m.AttachmentLocal);
        }

        private void PlayChatVideo(ChatMessage m, string local)
        {
            try
            {
                if (_zoomOverlay != null)
                {
                    _zoomImage.Source = null;
                    _zoomTitle.Text = (m.AttachmentName ?? "Видео") + " — открыто во внешнем проигрывателе";
                }
                OpenPathSafe(local);
            }
            catch { Toast("Не удалось открыть видео", true); }
        }

        private static void OpenPathSafe(string path)
        {
            try
            {
                if (string.IsNullOrEmpty(path) || !File.Exists(path)) return;
                Process.Start(new ProcessStartInfo("explorer.exe", "\"" + path + "\"") { UseShellExecute = false });
            }
            catch { }
        }

        private BitmapSource LoadChatImage(ChatMessage m)
        {
            try
            {
                string local = m.AttachmentLocal;
                if (string.IsNullOrEmpty(local) || !File.Exists(local)) local = _chat.EnsureAttachmentDownloaded(m);
                if (string.IsNullOrEmpty(local) || !File.Exists(local)) return null;
                byte[] data = File.ReadAllBytes(local);
                if (data.Length == 0) return null;
                BitmapImage b = new BitmapImage();
                using (MemoryStream ms = new MemoryStream(data))
                {
                    b.BeginInit();
                    b.CacheOption = BitmapCacheOption.OnLoad;
                    b.StreamSource = ms;
                    b.EndInit();
                }
                b.Freeze();
                _chatImageCache[m.Id] = b;
                return b;
            }
            catch { return null; }
        }

        private readonly Dictionary<string, BitmapSource> _chatImageCache = new Dictionary<string, BitmapSource>();
        private void OnChatContactClick(object sender, RoutedEventArgs e)
        {
            Button b = e.OriginalSource as Button;
            if (b == null) b = e.Source as Button;
            if (b == null || _chat == null) return;
            string nick = b.Tag as string;
            if (string.IsNullOrEmpty(nick) || nick.StartsWith("fav:")) return;
            _chat.OpenContact(nick);
        }

        private void OnChatRequestClick(object sender, RoutedEventArgs e)
        {
            Button b = e.OriginalSource as Button;
            if (b == null) b = e.Source as Button;
            if (b == null || _chat == null) return;
            string tag = b.Tag as string;
            if (string.IsNullOrEmpty(tag)) return;
            if (tag.StartsWith("acc:")) _chat.AcceptRequest(tag.Substring(4));
            else if (tag.StartsWith("dec:")) _chat.DeclineRequest(tag.Substring(4));
        }

        private void UpdateChatUi()
        {
            if (_chat == null || _chatContactsList == null) return;
            CloseChatAttachMenu();
            ChatContact active = _chat.Active;
            string me = (_vm.Nickname ?? "").Trim();
            bool hasMe = _chat.Running && !string.IsNullOrEmpty(_chat.Me);
            _chatMeText.Text = hasMe ? ("как " + _chat.Me) : "внутри лаунчера";
            if (!hasMe)
                _chatAddStatus.Text = "Создайте аккаунт во вкладке «Аккаунты», чтобы переписываться.";
            else if (_chatAddStatus.Text.StartsWith("Создайте аккаунт", StringComparison.Ordinal))
                _chatAddStatus.Text = "Напишите ник — игрок получит запрос на переписку.";

            RebuildChatLists(active);
            if (active == null)
            {
                bool anyChats = _chat.Contacts.Any(c => !_chat.IsFavoritesContact(c));
                _chatDialogNick.Text = "Выберите переписку";
                _chatDialogSub.Text = anyChats ? "Аватарка и ник — из скина игрока" : "Добавьте игрока по нику — после его согласия появится личная переписка";
                _chatDialogAvatar.Source = null;
                FadeToVisibility(_chatDialogEmpty, Visibility.Visible);
                FadeToVisibility(_chatMessagesScroll, Visibility.Collapsed);
                FadeToVisibility(_chatComposer, Visibility.Collapsed);
            }
            else
            {
                bool isFavNote = _chat.IsFavoritesContact(active);
                bool isAero = _chat.IsAeroContact(active);
                _chatDialogNick.Text = isFavNote ? ChatService.FavoritesTitle : (isAero ? ChatService.AeroTitle : active.Nick);
                _chatDialogAvatar.Source = active.Avatar;
                if (isFavNote) _chatDialogSub.Text = "личные заметки · видите только вы";
                else if (isAero) _chatDialogSub.Text = "ИИ-маскот лаунчера · отвечает локально";
                else if (active.Status == ContactStatus.Accepted) _chatDialogSub.Text = "личная переписка · сообщения сохраняются";
                else if (active.Status == ContactStatus.PendingOut) _chatDialogSub.Text = "ожидает подтверждения от игрока";
                else if (active.Status == ContactStatus.PendingIn) _chatDialogSub.Text = "хочет переписываться";
                else _chatDialogSub.Text = "";
                FadeToVisibility(_chatDialogEmpty, Visibility.Collapsed);
                FadeToVisibility(_chatMessagesScroll, Visibility.Visible);
                RebuildChatMessages(active);
                bool accepted = active.Status == ContactStatus.Accepted;
                FadeToVisibility(_chatComposer, accepted ? Visibility.Visible : Visibility.Collapsed);
                if (!accepted)
                {
                    _chatMessagesList.Items.Add(BuildChatNotice(active.Status == ContactStatus.PendingOut
                        ? "Запрос отправлен. Когда " + active.Nick + " примет переписку, здесь появится поле для сообщений."
                        : "Чтобы отвечать, примите запрос в блоке «Запросы на переписку» слева."));
                }
                Dispatcher.BeginInvoke(new Action(() => { try { _chatMessagesScroll.UpdateLayout(); _chatMessagesScroll.ScrollToEnd(); } catch { } }), DispatcherPriority.Background);
            }
            SyncChatSettingsUi();
            UpdateChatBadge();
        }

        private void UpdateChatBadge()
        {
            if (_navChatBadge == null || _navChatBadgeText == null) return;
            int n = _chat == null ? 0 : _chat.UnreadTotal() + _chat.RequestCount();
            _navChatBadgeText.Text = n > 99 ? "99+" : n.ToString();
            bool was = _navChatBadge.Visibility == Visibility.Visible;
            _navChatBadge.Visibility = n > 0 ? Visibility.Visible : Visibility.Collapsed;
            if (n > 0 && !was) AnimateBadgePop(_navChatBadge);
        }

        private void RebuildChatLists(ChatContact active)
        {
            _chatContactsList.Items.Clear();
            _chatRequestsList.Items.Clear();
            _chatFavoritesList.Items.Clear();
            if (_chatAeroList != null) _chatAeroList.Items.Clear();

            ChatContact aero = _chat.AeroContact();
            if (aero != null && _chatAeroList != null) _chatAeroList.Items.Add(BuildChatContactRow(aero, aero == active));

            List<ChatContact> reqs = _chat.Requests.ToList();
            _chatRequestsTitle.Visibility = reqs.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
            _chatRequestsTitle.Text = reqs.Count > 0 ? ("Запросы на переписку · " + reqs.Count) : "Запросы на переписку";
            foreach (ChatContact c in reqs) _chatRequestsList.Items.Add(BuildChatRequestRow(c));

            List<ChatContact> favorites = _chat.FavoriteContacts();
            ChatContact note = _chat.FavoritesContact();
            if (note != null) _chatFavoritesList.Items.Add(BuildChatContactRow(note, note == active));
            _chatFavoritesEmpty.Visibility = Visibility.Collapsed;
            _chatFavoritesTitle.Text = favorites.Count > 0 ? ("Избранное · " + (favorites.Count + 1)) : "Избранное";
            foreach (ChatContact c in favorites) _chatFavoritesList.Items.Add(BuildChatContactRow(c, c == active));

            List<ChatContact> others = _chat.OtherContacts().Concat(_chat.Contacts.Where(c => c.Status == ContactStatus.PendingOut).OrderByDescending(c => c.LastTs)).ToList();
            _chatOthersTitle.Visibility = others.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
            foreach (ChatContact c in others) _chatContactsList.Items.Add(BuildChatContactRow(c, c == active));

            _chatContactsEmpty.Visibility = (favorites.Count == 0 && others.Count == 0 && reqs.Count == 0) ? Visibility.Visible : Visibility.Collapsed;
        }

        private string ChatDisplayName(ChatContact c)
        {
            if (c == null) return "";
            if (_chat != null && _chat.IsFavoritesContact(c)) return ChatService.FavoritesTitle;
            if (_chat != null && _chat.IsAeroContact(c)) return ChatService.AeroTitle;
            return c.Nick;
        }

        private void OnChatFavClick(object sender, RoutedEventArgs e)
        {
            Button b = e.OriginalSource as Button;
            if (b == null) b = e.Source as Button;
            if (b == null || _chat == null) return;
            string tag = b.Tag as string;
            if (string.IsNullOrEmpty(tag) || !tag.StartsWith("fav:")) return;
            _chat.ToggleFavorite(tag.Substring(4));
        }

        private FrameworkElement ChatAvatar(ChatContact c, double size, bool showLetter)
        {
            Grid g = new Grid { Width = size, Height = size };
            System.Windows.Shapes.Ellipse e = new System.Windows.Shapes.Ellipse { Width = size, Height = size };
            e.Stroke = new SolidColorBrush(Color.FromArgb(220, 255, 255, 255));
            e.StrokeThickness = 1.5;
            if (c != null && c.Avatar != null)
            {
                ImageBrush br = new ImageBrush(c.Avatar) { Stretch = Stretch.UniformToFill };
                RenderOptions.SetBitmapScalingMode(br, BitmapScalingMode.HighQuality);
                e.Fill = br;
            }
            else
            {
                e.Fill = new LinearGradientBrush(Color.FromRgb(130, 205, 245), Color.FromRgb(47, 123, 214), 90);
                if (showLetter)
                {
                    g.Children.Add(e);
                    g.Children.Add(new TextBlock
                    {
                        Text = (c == null || string.IsNullOrEmpty(c.Nick)) ? "?" : c.Nick.Substring(0, 1).ToUpperInvariant(),
                        Foreground = Brushes.White, FontWeight = FontWeights.Bold, FontSize = size * 0.42,
                        HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center
                    });
                    return g;
                }
            }
            g.Children.Add(e);
            return g;
        }

        private FrameworkElement BuildChatContactRow(ChatContact c, bool isActive)
        {
            Style btnStyle = _chatRowStyle;
            Button b = new Button { Tag = c.Nick, Height = 58, Margin = new Thickness(0, 0, 0, 6), Padding = new Thickness(4), HorizontalContentAlignment = HorizontalAlignment.Stretch, Cursor = Cursors.Hand, FocusVisualStyle = null };
            if (btnStyle != null) b.Style = btnStyle;

            Grid g = new Grid();
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            FrameworkElement av = ChatAvatar(c, 40, true);
            av.VerticalAlignment = VerticalAlignment.Center;
            g.Children.Add(av);

            bool isFavNote = _chat != null && _chat.IsFavoritesContact(c);
            bool isAero = _chat != null && _chat.IsAeroContact(c);
            StackPanel sp = new StackPanel { Margin = new Thickness(9, 0, 4, 0), VerticalAlignment = VerticalAlignment.Center };
            sp.Children.Add(new TextBlock { Text = isFavNote ? ChatService.FavoritesTitle : (isAero ? ChatService.AeroTitle : c.Nick), Foreground = new SolidColorBrush(Color.FromRgb(18, 57, 92)), FontSize = 12.5, FontWeight = FontWeights.SemiBold, TextTrimming = TextTrimming.CharacterEllipsis });
            string preview = isFavNote
                ? (string.IsNullOrEmpty(c.LastText) ? "Личные заметки — видите только вы" : c.LastText.Replace("\r", " ").Replace("\n", " "))
                : (isAero
                ? (string.IsNullOrEmpty(c.LastText) ? "ИИ-маскот · спроси что-нибудь о лаунчере" : c.LastText.Replace("\r", " ").Replace("\n", " "))
                : (c.Status == ContactStatus.PendingOut ? "Ожидает подтверждения…"
                : (string.IsNullOrEmpty(c.LastText) ? "Нет сообщений — напишите первым" : c.LastText.Replace("\r", " ").Replace("\n", " "))));
            if (_chat != null && !_chat.ShowContactSample && (isFavNote || isAero || c.Status == ContactStatus.Accepted)) preview = "";
            if (preview.Length > 0)
                sp.Children.Add(new TextBlock { Text = preview, Foreground = new SolidColorBrush(Color.FromRgb(63, 107, 142)), FontSize = 10, TextTrimming = TextTrimming.CharacterEllipsis, Margin = new Thickness(0, 3, 0, 0) });
            Grid.SetColumn(sp, 1);
            g.Children.Add(sp);

            if (c.Status == ContactStatus.PendingOut)
            {
                TextBlock pend = new TextBlock { Text = "…", Foreground = new SolidColorBrush(Color.FromRgb(63, 107, 142)), FontSize = 16, FontWeight = FontWeights.Bold, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 4, 0) };
                Grid.SetColumn(pend, 2);
                g.Children.Add(pend);
            }
            else if (c.Unread > 0)
            {
                Border badge = new Border { Background = new SolidColorBrush(Color.FromRgb(255, 122, 69)), CornerRadius = new CornerRadius(9), Padding = new Thickness(6, 1, 6, 1), VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 2, 0) };
                badge.Child = new TextBlock { Text = c.Unread > 99 ? "99+" : c.Unread.ToString(), Foreground = Brushes.White, FontSize = 9, FontWeight = FontWeights.Bold };
                Grid.SetColumn(badge, 2);
                g.Children.Add(badge);
            }
            if (isActive)
            {
                Border mark = new Border { Width = 4, CornerRadius = new CornerRadius(2), Background = new SolidColorBrush(Color.FromRgb(47, 123, 214)), HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(-4, 6, 0, 6) };
                g.Children.Add(mark);
            }

            if (c.Status == ContactStatus.Accepted && !isFavNote && !isAero)
            {
                bool fav = c.Favorite;
                Button star = new Button
                {
                    Content = fav ? "?" : "?",
                    Tag = "fav:" + c.Nick,
                    Width = 26, Height = 26,
                    FontSize = 16,
                    Foreground = new SolidColorBrush(fav ? Color.FromRgb(255, 170, 30) : Color.FromRgb(110, 150, 185)),
                    Background = Brushes.Transparent,
                    BorderThickness = new Thickness(0),
                    Cursor = Cursors.Hand,
                    FocusVisualStyle = null,
                    ToolTip = fav ? "Убрать из избранного" : "Добавить в избранное",
                    VerticalAlignment = VerticalAlignment.Top,
                    Margin = new Thickness(0, -4, -2, 0),
                    Padding = new Thickness(0)
                };
                star.Template = BuildChatStarTemplate();
                Grid.SetColumn(star, 2);
                g.Children.Add(star);
            }
            b.Content = g;
            return b;
        }

        private ControlTemplate _chatStarTemplate;
        private ControlTemplate BuildChatStarTemplate()
        {
            if (_chatStarTemplate != null) return _chatStarTemplate;
            string xaml = @"
<ControlTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml' TargetType='Button'>
  <Border x:Name='Bd' Background='Transparent' CornerRadius='8'>
    <ContentPresenter HorizontalAlignment='Center' VerticalAlignment='Center'/>
  </Border>
  <ControlTemplate.Triggers>
    <Trigger Property='IsMouseOver' Value='True'><Setter TargetName='Bd' Property='Background' Value='#33FFFFFF'/></Trigger>
    <Trigger Property='IsPressed' Value='True'><Setter TargetName='Bd' Property='Opacity' Value='0.7'/></Trigger>
  </ControlTemplate.Triggers>
</ControlTemplate>";
            using (MemoryStream ms = new MemoryStream(System.Text.Encoding.UTF8.GetBytes(xaml)))
                _chatStarTemplate = (ControlTemplate)System.Windows.Markup.XamlReader.Load(ms);
            return _chatStarTemplate;
        }

        private FrameworkElement BuildChatRequestRow(ChatContact c)
        {
            Border card = new Border { Background = new SolidColorBrush(Color.FromArgb(200, 255, 255, 255)), BorderBrush = new SolidColorBrush(Color.FromArgb(220, 130, 200, 240)), BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(12), Padding = new Thickness(8), Margin = new Thickness(0, 0, 0, 6) };
            StackPanel sp = new StackPanel();
            Grid head = new Grid();
            head.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            head.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            head.Children.Add(ChatAvatar(c, 34, true));
            TextBlock nick = new TextBlock { Text = c.Nick, Foreground = new SolidColorBrush(Color.FromRgb(18, 57, 92)), FontSize = 12, FontWeight = FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(8, 0, 0, 0), TextTrimming = TextTrimming.CharacterEllipsis };
            Grid.SetColumn(nick, 1);
            head.Children.Add(nick);
            sp.Children.Add(head);

            StackPanel btns = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 8, 0, 0) };
            Style btnS = _chatBtnStyle;
            Button acc = new Button { Content = "Принять", Tag = "acc:" + c.Nick, Height = 28, Padding = new Thickness(12, 0, 12, 0), FontSize = 10.5, FontWeight = FontWeights.SemiBold, Cursor = Cursors.Hand, FocusVisualStyle = null };
            if (btnS != null) acc.Style = btnS;
            Button dec = new Button { Content = "Отклонить", Tag = "dec:" + c.Nick, Height = 28, Padding = new Thickness(12, 0, 12, 0), FontSize = 10.5, FontWeight = FontWeights.SemiBold, Cursor = Cursors.Hand, FocusVisualStyle = null, Margin = new Thickness(6, 0, 0, 0) };
            if (btnS != null) dec.Style = btnS;
            btns.Children.Add(acc);
            btns.Children.Add(dec);
            sp.Children.Add(btns);
            card.Child = sp;
            return card;
        }

        private FrameworkElement BuildChatNotice(string text)
        {
            Border card = new Border { Background = new SolidColorBrush(Color.FromArgb(150, 255, 255, 255)), BorderBrush = new SolidColorBrush(Color.FromArgb(180, 180, 220, 245)), BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(12), Padding = new Thickness(12, 8, 12, 8), Margin = new Thickness(0, 0, 0, 12), HorizontalAlignment = HorizontalAlignment.Center, MaxWidth = 440 };
            card.Child = new TextBlock { Text = text, Foreground = new SolidColorBrush(Color.FromRgb(18, 57, 92)), FontSize = 11, TextWrapping = TextWrapping.Wrap, TextAlignment = TextAlignment.Center, LineHeight = 17 };
            return card;
        }

        private static string FormatChatTime(long ts)
        {
            if (ts <= 0) return "";
            try
            {
                DateTime dt = new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc).AddSeconds(ts).ToLocalTime();
                return dt.ToString("HH:mm");
            }
            catch { return ""; }
        }

        private void RebuildChatMessages(ChatContact active)
        {
            _chatMessagesList.Items.Clear();
            string prevNick = _lastChatNick;
            int prevCount = _chatPrevMsgCount;
            if (active == null)
            {
                _lastChatNick = null;
                _chatPrevMsgCount = 0;
                return;
            }
            _lastChatNick = active.Nick;
            int count = _chat == null ? 0 : _chat.ActiveMessages.Count;
            Border lastBubble = null;
            if (active != null)
            {
                foreach (ChatMessage m in _chat.ActiveMessages)
                {
                    Border bubble = BuildChatMessageBubble(m);
                    _chatMessagesList.Items.Add(bubble);
                    lastBubble = bubble;
                }
            }
            _chatPrevMsgCount = count;
            if (!string.IsNullOrEmpty(prevNick) && string.Equals(prevNick, active.Nick, StringComparison.Ordinal) && prevCount > 0 && count > prevCount && lastBubble != null)
                AnimateBubbleIn(lastBubble);
        }

        /// <summary>Пузырь сообщения: текст, вложение (фото, видео, файл), статус отправки и время.</summary>
        private Border BuildChatMessageBubble(ChatMessage m)
        {
            bool mine = m.Mine;
            bool hasAtt = m.HasAttachment;
            Border bubble = new Border { CornerRadius = new CornerRadius(14), Padding = new Thickness(hasAtt ? 8 : 12, hasAtt ? 8 : 8, hasAtt ? 8 : 12, 8), BorderThickness = new Thickness(1), Margin = new Thickness(mine ? 60 : 0, 0, mine ? 0 : 60, 8), HorizontalAlignment = mine ? HorizontalAlignment.Right : HorizontalAlignment.Left, MaxWidth = hasAtt ? 380 : 430 };
            if (mine)
            {
                bubble.Background = new LinearGradientBrush(Color.FromRgb(160, 220, 252), Color.FromRgb(63, 150, 226), 90);
                bubble.BorderBrush = new SolidColorBrush(Color.FromArgb(210, 255, 255, 255));
            }
            else
            {
                bubble.Background = new SolidColorBrush(Color.FromArgb(240, 255, 255, 255));
                bubble.BorderBrush = new SolidColorBrush(Color.FromArgb(210, 160, 210, 242));
            }
            StackPanel sp = new StackPanel();
            if (hasAtt) sp.Children.Add(BuildChatAttachment(m, mine));
            if (!string.IsNullOrEmpty(m.Text))
            {
                sp.Children.Add(new TextBlock { Text = m.Text, TextWrapping = TextWrapping.Wrap, Foreground = new SolidColorBrush(mine ? Color.FromRgb(8, 45, 75) : Color.FromRgb(18, 57, 92)), FontSize = 12.5, LineHeight = 18, Margin = new Thickness(hasAtt ? 4 : 0, hasAtt ? 6 : 0, hasAtt ? 4 : 0, 0) });
            }
            if (_chat == null || _chat.ShowMessageTime)
                sp.Children.Add(new TextBlock { Text = FormatChatTime(m.Ts), Foreground = new SolidColorBrush(mine ? Color.FromRgb(18, 70, 110) : Color.FromRgb(95, 130, 160)), FontSize = 9, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 2, 0, 0), Opacity = 0.85 });
            bubble.Child = sp;
            return bubble;
        }

        private FrameworkElement BuildChatAttachment(ChatMessage m, bool mine)
        {
            string kind = m.AttachmentKind;
            string name = string.IsNullOrEmpty(m.AttachmentName) ? "Файл" : m.AttachmentName;
            string size = m.AttachmentSize > 0 ? "  ·  " + FormatFileSize(m.AttachmentSize) : "";
            string state = m.AttachmentState ?? "";
            if (kind == "image" && !string.IsNullOrEmpty(m.AttachmentLocal) && File.Exists(m.AttachmentLocal))
            {
                BitmapSource img;
                if (!_chatImageCache.TryGetValue(m.Id, out img))
                {
                    img = TryLoadChatBitmap(m.AttachmentLocal, 400);
                    if (img != null) _chatImageCache[m.Id] = img;
                }
                if (img != null)
                {
                    Button frame = new Button { Tag = m.Id, CommandParameter = "open", HorizontalAlignment = HorizontalAlignment.Left, Background = Brushes.Transparent, BorderThickness = new Thickness(0), Padding = new Thickness(0), Cursor = Cursors.Hand, FocusVisualStyle = null };
                    if (_chatAttachStyle != null) frame.Style = _chatAttachStyle;
                    Image im = new Image { Source = img, Stretch = Stretch.Uniform, HorizontalAlignment = HorizontalAlignment.Left, IsHitTestVisible = false };
                    // Подгоняем размер так, чтобы фото не вылезало за рамку пузыря.
                    double sw = img.PixelWidth, sh = img.PixelHeight;
                    double maxW = 340, maxH = 250;
                    if (sw > 0 && sh > 0)
                    {
                        double k = Math.Min(maxW / sw, maxH / sh);
                        if (k < 1) { im.Width = Math.Floor(sw * k); im.Height = Math.Floor(sh * k); }
                        else { im.Width = sw; im.Height = sh; }
                    }
                    else { im.MaxWidth = maxW; im.MaxHeight = maxH; }
                    RenderOptions.SetBitmapScalingMode(im, BitmapScalingMode.HighQuality);
                    frame.Content = im;
                    ToolTipService.SetToolTip(frame, "Нажмите, чтобы открыть фото · " + name + size);
                    return frame;
                }
            }
            // Карточка файла/видео (или фото, пока оно не скачано)
            Button card = new Button { Tag = m.Id, CommandParameter = "open", Padding = new Thickness(8, 6, 10, 6), Background = new SolidColorBrush(Color.FromArgb((byte)(mine ? 60 : 40), 255, 255, 255)), BorderBrush = new SolidColorBrush(Color.FromArgb(120, 255, 255, 255)), BorderThickness = new Thickness(1), HorizontalAlignment = HorizontalAlignment.Stretch };
            if (_chatAttachStyle != null) card.Style = _chatAttachStyle;
            StackPanel row = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            string icon = kind == "video" ? "?" : kind == "image" ? "??" : "??";
            Border ic = new Border { Width = 46, Height = 46, CornerRadius = new CornerRadius(23), Background = new LinearGradientBrush(Color.FromRgb(130, 205, 245), Color.FromRgb(47, 123, 214), 90), Margin = new Thickness(0, 0, 10, 0) };
            ic.Child = new TextBlock { Text = icon, Foreground = Brushes.White, FontSize = 20, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
            row.Children.Add(ic);
            StackPanel info = new StackPanel { VerticalAlignment = VerticalAlignment.Center, MaxWidth = 230 };
            info.Children.Add(new TextBlock { Text = name, Foreground = new SolidColorBrush(mine ? Color.FromRgb(8, 45, 75) : Color.FromRgb(18, 57, 92)), FontSize = 12, FontWeight = FontWeights.SemiBold, TextTrimming = TextTrimming.CharacterEllipsis });
            info.Children.Add(new TextBlock { Text = kind == "video" ? "Видео" + size : (kind == "image" ? "Фото" + size : "Файл" + size), Foreground = new SolidColorBrush(mine ? Color.FromRgb(18, 70, 110) : Color.FromRgb(95, 130, 160)), FontSize = 10, Margin = new Thickness(0, 2, 0, 0) });
            row.Children.Add(info);
            card.Content = row;
            StackPanel wrap = new StackPanel();
            wrap.Children.Add(card);
            // Статусная строка: отправка с прогрессом, ошибка с кнопкой «Повторить», скачивание, «Скачать» / «Открыть».
            bool hasLocal = !string.IsNullOrEmpty(m.AttachmentLocal) && File.Exists(m.AttachmentLocal);
            string status = null;
            bool showRetry = false;
            bool showDownload = false;
            bool showOpen = false;
            if (m.Mine && state == "uploading")
            {
                int pct = 0;
                _uploadPct.TryGetValue(m.Id ?? "", out pct);
                status = "Отправляем на хостинг… " + pct + "%";
            }
            else if (state == "failed")
            {
                status = m.AttachmentUrl == null && m.Mine ? "Не отправлено" : "Не скачано";
                showRetry = true;
            }
            else if (state == "downloading")
            {
                status = "Скачиваем вложение…";
            }
            else if (hasLocal)
            {
                showOpen = true;
            }
            else if (!string.IsNullOrEmpty(m.AttachmentUrl))
            {
                if (kind == "image") { status = "Загружаем фото…"; EnsureDownloadStarted(m); }
                else showDownload = true;
            }
            if (status != null || showRetry || showDownload || showOpen)
            {
                StackPanel st = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(4, 4, 0, 0) };
                if (status != null)
                    st.Children.Add(new TextBlock { Text = status, Foreground = new SolidColorBrush(mine ? Color.FromRgb(18, 70, 110) : Color.FromRgb(63, 107, 142)), FontSize = 10, VerticalAlignment = VerticalAlignment.Center });
                if (showRetry)
                {
                    Button retry = new Button { Content = "Повторить", Tag = m.Id, CommandParameter = "retry", Height = 22, Padding = new Thickness(8, 0, 8, 0), FontSize = 10, Margin = new Thickness(8, 0, 0, 0), Cursor = Cursors.Hand, FocusVisualStyle = null };
                    if (_chatBtnStyle != null) retry.Style = _chatBtnStyle;
                    st.Children.Add(retry);
                }
                if (showDownload)
                {
                    Button dl = new Button { Content = "Скачать", Tag = m.Id, CommandParameter = "download", Height = 22, Padding = new Thickness(10, 0, 10, 0), FontSize = 10, Cursor = Cursors.Hand, FocusVisualStyle = null };
                    if (_chatBtnStyle != null) dl.Style = _chatBtnStyle;
                    st.Children.Add(dl);
                }
                if (showOpen)
                {
                    Button open = new Button { Content = "Открыть", Tag = m.Id, CommandParameter = "open", Height = 22, Padding = new Thickness(10, 0, 10, 0), FontSize = 10, Cursor = Cursors.Hand, FocusVisualStyle = null };
                    if (_chatBtnStyle != null) open.Style = _chatBtnStyle;
                    st.Children.Add(open);
                }
                wrap.Children.Add(st);
            }
            return wrap;
        }

        private BitmapSource TryLoadChatBitmap(string path, int decodeWidth)
        {
            try
            {
                byte[] data = File.ReadAllBytes(path);
                if (data.Length == 0) return null;
                BitmapImage b = new BitmapImage();
                using (MemoryStream ms = new MemoryStream(data))
                {
                    b.BeginInit();
                    b.CacheOption = BitmapCacheOption.OnLoad;
                    if (decodeWidth > 0) b.DecodePixelWidth = decodeWidth;
                    b.StreamSource = ms;
                    b.EndInit();
                }
                b.Freeze();
                return b;
            }
            catch { return null; }
        }

        /// <summary>Запускает догрузку вложения у получателя (повтор не чаще раза в 10 секунд) и просит перерисовать чат.</summary>
        private void EnsureDownloadStarted(ChatMessage m)
        {
            if (_chat == null || m == null || m.Mine) return;
            string key = m.Id ?? "";
            if (string.IsNullOrEmpty(key)) return;
            DateTime last;
            if (_downloadTried.TryGetValue(key, out last) && (DateTime.UtcNow - last).TotalSeconds < 10) return;
            _downloadTried[key] = DateTime.UtcNow;
            bool localExists = !string.IsNullOrEmpty(m.AttachmentLocal) && File.Exists(m.AttachmentLocal);
            if (!localExists)
            {
                if (string.IsNullOrEmpty(m.AttachmentUrl)) return;
                _chat.StartAttachmentDownload(m);
            }
            Dispatcher.BeginInvoke(new Action(() =>
            {
                Task.Run(() =>
                {
                    for (int i = 0; i < 120; i++)
                    {
                        Thread.Sleep(400);
                        if (!string.IsNullOrEmpty(m.AttachmentLocal) && File.Exists(m.AttachmentLocal)) { _chat.TriggerChanged(); return; }
                        if (m.AttachmentState == "failed") { _chat.TriggerChanged(); return; }
                    }
                });
            }), DispatcherPriority.Background);
        }

        // ===================== SKINS =====================
        private void UpdateSkins()
        {
            if (_skinPreview == null) return;
            _skinPreview.Source = _vm.SkinPreview;
            _skinPreview.Visibility = _vm.SkinPreview != null ? Visibility.Visible : Visibility.Collapsed;
            _skinEmpty.Visibility = _vm.SkinPreview == null ? Visibility.Visible : Visibility.Collapsed;
            _skinFace.Source = _vm.SkinFace;
            _skinFace.Visibility = _vm.SkinFace != null ? Visibility.Visible : Visibility.Collapsed;
            _skinStatus.Text = _vm.SkinStatus;
            _skinInfo.Text = _vm.SkinInfo;
            _skinCaption.Text = _vm.SkinCaption;
            _skinSub.Text = _vm.SkinSub;
            // Если пользователь ещё ничего не вводил в поле поиска скина, подставляем его ник.
            if (_skinNickBox != null && string.IsNullOrWhiteSpace(_skinNickBox.Text) && !string.IsNullOrWhiteSpace(_vm.Nickname))
                _skinNickBox.Text = _vm.Nickname;
        }

        private void FetchSkin()
        {
            string nick = (_skinNickBox.Text ?? "").Trim();
            if (!MainViewModel.IsValidNick(nick))
            {
                _vm.SkinStatus = "Сначала введите корректный ник (3–16 символов)";
                _vm.SkinInfo = "Скин загружается по нику с сервера.";
                UpdateSkins();
                return;
            }
            _vm.SkinStatus = "Загрузка скина для " + nick + "…";
            _vm.SkinInfo = "Проверяем профили игроков…";
            UpdateSkins();
            string[] urls = { "https://crafatar.com/skins/" + Uri.EscapeDataString(nick) + "?default=MHF_Steve", "https://minotar.net/skin/" + Uri.EscapeDataString(nick), "https://mc-heads.net/skin/" + Uri.EscapeDataString(nick) };
            Task.Run(() =>
            {
                foreach (string url in urls)
                {
                    try
                    {
                        byte[] data = HttpUtil.Client.GetByteArrayAsync(url).GetAwaiter().GetResult();
                        if (data == null || data.Length < 100) continue;
                        Dispatcher.BeginInvoke(new Action(() =>
                        {
                            try
                            {
                                BitmapImage bmp = new BitmapImage();
                                bmp.BeginInit(); bmp.StreamSource = new MemoryStream(data); bmp.CacheOption = BitmapCacheOption.OnLoad; bmp.EndInit(); bmp.Freeze();
                                _vm.SetSkinImage(bmp, "crafatar:" + nick);
                                _vm.SkinStatus = "Скин загружен для " + nick;
                                _vm.SkinInfo = "Источник: " + new Uri(url).Host + " · " + bmp.PixelWidth + "?" + bmp.PixelHeight + " px";
                                UpdateSkins();
                                Toast("Скин загружен: " + nick);
                            }
                            catch { _vm.SkinStatus = "Не удалось разобрать PNG скина"; UpdateSkins(); }
                        }));
                        return;
                    }
                    catch { }
                }
                Dispatcher.BeginInvoke(new Action(() => { _vm.SkinStatus = "Скин для " + nick + " не найден"; _vm.SkinInfo = "Проверьте ник или загрузите свой PNG 64?64."; UpdateSkins(); }));
            });
        }

        private void PickSkin()
        {
            var dlg = new Microsoft.Win32.OpenFileDialog();
            dlg.Filter = "PNG изображения (*.png)|*.png";
            dlg.Title = "Выберите скин Minecraft (64?64)";
            if (dlg.ShowDialog(this) != true) return;
            try
            {
                BitmapImage bmp = new BitmapImage(new Uri(dlg.FileName));
                if (bmp.PixelWidth < 64 || bmp.PixelHeight < 32) { _vm.SkinStatus = "Файл слишком маленький"; _vm.SkinInfo = "Нужен PNG 64?64 или 64?32."; UpdateSkins(); return; }
                _vm.SetSkinImage(bmp, "file:" + dlg.FileName);
                _vm.SkinStatus = "Скин установлен: " + Path.GetFileName(dlg.FileName);
                _vm.SkinInfo = bmp.PixelWidth + "?" + bmp.PixelHeight + " px";
                UpdateSkins();
                Toast("Скин обновлён");
            }
            catch (Exception ex) { _vm.SkinStatus = "Не удалось открыть файл"; _vm.SkinInfo = ex.Message; UpdateSkins(); }
        }

        // ===================== MODS =====================
        private void UpdateModsList()
        {
            if (_modsList == null) return;
            _modsList.Items.Refresh();
            bool empty = _vm.Mods.Count == 0;
            _modEmptyText.Visibility = empty ? Visibility.Visible : Visibility.Collapsed;
            _modsList.Visibility = empty ? Visibility.Collapsed : Visibility.Visible;
            _modsCountText.Text = "\u00B7  " + _vm.ModsCountText;
            _modsSelectedVersion.Text = _vm.SelectedVersionId;
            _fabricHint.Text = _vm.FabricHint;
        }

        private void StartCatalogIfNeeded()
        {
            if (_vm.SelectedVersion == null) return;
            string id = _vm.SelectedVersion.Id;
            if (_catalogStarted && _catalogVersion == id) return;
            _catalogStarted = true; _catalogVersion = id;
            RunModSearch();
        }

        private void RunModSearch()
        {
            string q = (_modSearchBox.Text ?? "").Trim();
            if (q.Length == 0 && !_vm.ModCatalogIsResourcePack) q = "fabric api";
            // Версию каталогу можно задать в поле «Версия» справа — тогда выбранная версия не обязательна.
            if (_vm.SelectedVersion == null && string.IsNullOrWhiteSpace(_vm.ModCatalogVersion)) { _modSearchStatus.Text = "Сначала выберите версию Minecraft"; return; }
            _modSearchStatus.Text = _vm.ModCatalogIsResourcePack ? "Ищем ресурспаки…" : "Ищем моды…";
            int gen = ++_modSearchGen;
            _vm.SearchModsAsync(q).ContinueWith(t =>
            {
                Action apply = () =>
                {
                    // Пока шёл поиск, мог начаться новый — старый ответ не должен перетирать экран.
                    if (gen != _modSearchGen) return;
                    if (t.IsFaulted)
                    {
                        Exception ex = t.Exception != null ? t.Exception.GetBaseException() : null;
                        _modSearchStatus.Text = "Ошибка поиска: " + (ex != null ? ex.Message : "неизвестная ошибка");
                        return;
                    }
                    _modCatalogList.ItemsSource = _vm.CatalogMods;
                    _modSearchStatus.Text = _vm.ModSearchStatus;
                };
                try { Dispatcher.BeginInvoke(apply); } catch { }
            });
        }

        private int _modSearchGen;

        private void OnCatalogClick(object sender, RoutedEventArgs e)
        {
            Button b = e.OriginalSource as Button;
            CatalogMod mod = b != null ? b.Tag as CatalogMod : null;
            if (mod == null || mod.IsDownloading) return;
            if (mod.Installed)
            {
                if (mod.IsResourcePack) OpenFolder(ModService.ResourcePacksDir(_vm.EffectiveGameDir));
                else if (_vm.SelectedVersion != null) OpenFolder(ModService.ModsDir(_vm.EffectiveGameDir, _vm.SelectedVersion.Id));
                return;
            }
            if (_vm.SelectedVersion == null && string.IsNullOrWhiteSpace(_vm.ModCatalogVersion))
            {
                _modSearchStatus.Text = "Сначала выберите версию, в которую установить мод (или введите версию в поле «Версия»)";
                return;
            }
            string versionId = _vm.SelectedVersion != null ? _vm.SelectedVersion.Id : "";
            string baseVer = !string.IsNullOrWhiteSpace(_vm.ModCatalogVersion) ? _vm.ModCatalogVersion.Trim() : MainViewModel.BaseVersionId(versionId);
            string loader = (string.IsNullOrEmpty(_vm.ModLoaderFilter) ? "fabric" : _vm.ModLoaderFilter);
            bool rp = mod.IsResourcePack;
            mod.IsDownloading = true;
            _modSearchStatus.Text = (rp ? "Скачиваем ресурспак «" : "Скачиваем «") + mod.Title + "»…";
            Task.Run(() =>
            {
                try
                {
                    if (mod.IsPartner)
                    {
                        // Партнёрский мод (коллаборация): файл уже выбран в записи каталога, Modrinth не нужен.
                        if (string.IsNullOrEmpty(mod.FileUrl) || string.IsNullOrEmpty(mod.FileName))
                        {
                            Dispatcher.BeginInvoke(new Action(() => { mod.IsDownloading = false; _modSearchStatus.Text = "У «" + mod.Title + "» нет файла для скачивания"; _modCatalogList.Items.Refresh(); }));
                            return;
                        }
                    }
                    else
                    {
                        string resolveLoader = rp ? "minecraft" : loader;
                        CatalogMod resolved = ModrinthService.ResolveFileAsync(mod, resolveLoader, baseVer, CancellationToken.None).GetAwaiter().GetResult();
                        if (resolved == null)
                        {
                            Dispatcher.BeginInvoke(new Action(() => { mod.IsDownloading = false; _modSearchStatus.Text = "Нет файла для «" + mod.Title + "» под " + baseVer; _modCatalogList.Items.Refresh(); }));
                            return;
                        }
                    }
                    string targetVersionId = !string.IsNullOrEmpty(versionId) ? versionId : ("fabric-loader-dummy-" + baseVer);
                    string dir = rp ? ModService.ResourcePacksDir(_vm.EffectiveGameDir) : ModService.ModsDir(_vm.EffectiveGameDir, targetVersionId);
                    Directory.CreateDirectory(dir);
                    string targetFile = Path.Combine(dir, mod.FileName);
                    if (!(File.Exists(targetFile) && mod.FileSize > 0 && new FileInfo(targetFile).Length == mod.FileSize))
                        HttpUtil.DownloadToFileAsync(mod.FileUrl, targetFile, CancellationToken.None, null).GetAwaiter().GetResult();
                    Dispatcher.BeginInvoke(new Action(() =>
                    {
                        mod.IsDownloading = false;
                        mod.Installed = true;
                        _modCatalogList.Items.Refresh();
                        if (!rp) { _vm.RefreshMods(); UpdateModsList(); }
                        _modSearchStatus.Text = (rp ? "Ресурспак «" : "Мод «") + mod.Title + "» установлен";
                        Toast((rp ? "Ресурспак скачан: " : "Мод скачан: ") + mod.Title);
                    }));
                }
                catch (Exception ex)
                {
                    Dispatcher.BeginInvoke(new Action(() => { mod.IsDownloading = false; _modCatalogList.Items.Refresh(); _modSearchStatus.Text = "Ошибка загрузки: " + ex.Message; Toast(rp ? "Не удалось скачать ресурспак" : "Не удалось скачать мод", true); }));
                }
            });
        }

        private void OnModsListClick(object sender, RoutedEventArgs e)
        {
            Button b = e.OriginalSource as Button;
            ModItem m = b != null ? b.Tag as ModItem : null;
            if (m == null) return;
            string content = b.Content as string;
            if (content != null && content.StartsWith("Удалить", StringComparison.Ordinal))
            {
                if (MessageBox.Show("Удалить мод «" + m.Name + "»?", "AeroLauncher", MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes) return;
                _vm.DeleteMod(m);
                Toast("Мод удалён");
            }
            else _vm.ToggleMod(m);
            UpdateModsList();
        }

        // ===================== BUILDS =====================
        private void UpdateBuilds()
        {
            if (_buildsList == null) return;
            List<BuildItem> builds = _vm.Config != null && _vm.Config.Builds != null ? _vm.Config.Builds : new List<BuildItem>();
            _buildsList.ItemsSource = null;
            _buildsList.ItemsSource = builds;
            _buildsEmpty.Visibility = builds.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
            _buildsList.Visibility = builds.Count == 0 ? Visibility.Collapsed : Visibility.Visible;
            if (_buildsCount != null) _buildsCount.Text = "Сборок: " + builds.Count;
            if (_settingsBuildsList != null)
            {
                _settingsBuildsList.ItemsSource = null;
                _settingsBuildsList.ItemsSource = builds;
                _settingsBuildsList.Visibility = builds.Count == 0 ? Visibility.Collapsed : Visibility.Visible;
                if (_settingsBuildsEmpty != null) _settingsBuildsEmpty.Visibility = builds.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
            }
        }

        private string SelectedBuildKind()
        {
            string s = _buildLoaderBox != null && _buildLoaderBox.SelectedItem != null ? (_buildLoaderBox.SelectedItem.ToString() ?? "") : "";
            switch (s)
            {
                case "Fabric": return "fabric";
                case "Forge": return "forge";
                case "NeoForge": return "neoforge";
                case "Quilt": return "quilt";
                case "OptiFine": return "optifine";
                default: return "vanilla";
            }
        }

        private void CreateBuildFromForm()
        {
            _buildError.Text = "";
            string name = (_buildNameBox.Text ?? "").Trim();
            string ver = (_buildVersionBox.Text ?? "").Trim();
            string kind = SelectedBuildKind();
            string err;
            if (!_vm.CreateBuild(name, ver, kind, out err))
            {
                _buildError.Text = err ?? "Не удалось создать сборку.";
                SoundService.Error();
                return;
            }
            _buildNameBox.Text = "";
            UpdateBuilds();
            VersionEntry entry = _vm.AllVersions.FirstOrDefault(v => v.Id.Equals(ver, StringComparison.OrdinalIgnoreCase));
            if (entry != null) { _vm.SelectedVersion = entry; _vm.ShowVersionList(entry); }
            SoundService.Success();
            Toast("Сборка «" + name + "» создана");
            UpdateHome();
            UpdateVersionsDetail();
        }

        private void OpenBuildFolder(BuildItem build) { if (build == null) return; OpenFolder(ModService.ModsDir(_vm.EffectiveGameDir, build.VersionId)); }

        private void RenameBuildPrompt(BuildItem build)
        {
            if (build == null) return;
            string input = PromptText("Переименовать сборку", "Новое название для «" + build.Name + "»:", build.Name);
            if (input == null) return;
            string err;
            if (!_vm.RenameBuild(build, input, out err)) { Toast(err ?? "Не удалось переименовать сборку", true); return; }
            UpdateBuilds();
            UpdateHome();
            Toast("Сборка переименована: " + build.Name);
        }

        private void OnSettingsBuildsClick(object sender, RoutedEventArgs e)
        {
            Button b = e.OriginalSource as Button;
            BuildItem build = b != null ? b.Tag as BuildItem : null;
            if (build == null) return;
            string content = b.Content as string;
            if (content != null && content.StartsWith("Папка", StringComparison.Ordinal)) { OpenBuildFolder(build); return; }
            if (content != null && content.StartsWith("Переименовать", StringComparison.Ordinal)) { RenameBuildPrompt(build); return; }
            if (content != null && content.StartsWith("Удалить", StringComparison.Ordinal))
            {
                if (MessageBox.Show("Удалить сборку «" + build.Name + "»?", "AeroLauncher", MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes) return;
                _vm.DeleteBuild(build);
                UpdateBuilds();
                Toast("Сборка удалена");
            }
        }

        private void OnBuildsClick(object sender, RoutedEventArgs e)
        {
            Button b = e.OriginalSource as Button;
            BuildItem build = b != null ? b.Tag as BuildItem : null;
            if (build == null) return;
            string content = b.Content as string;
            if (content != null && content.StartsWith("Удалить", StringComparison.Ordinal))
            {
                if (MessageBox.Show("Удалить сборку «" + build.Name + "»?", "AeroLauncher", MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes) return;
                _vm.DeleteBuild(build);
                UpdateBuilds();
                Toast("Сборка удалена");
                return;
            }
            if (content != null && content.StartsWith("Папка", StringComparison.Ordinal)) { OpenBuildFolder(build); return; }
            if (content != null && content.StartsWith("Переименовать", StringComparison.Ordinal)) { RenameBuildPrompt(build); return; }
            if (content != null && content.StartsWith("Выбрать", StringComparison.Ordinal))
            {
                VersionEntry ve = _vm.AllVersions.FirstOrDefault(v => v.Id.Equals(build.VersionId, StringComparison.OrdinalIgnoreCase));
                if (ve != null) { _vm.SelectedVersion = ve; _vm.ShowVersionList(ve); Toast("Выбрана сборка: " + build.Name); }
                return;
            }
            VersionEntry entry = _vm.AllVersions.FirstOrDefault(v => v.Id.Equals(build.VersionId, StringComparison.OrdinalIgnoreCase));
            if (entry == null) { Toast("Версия " + build.VersionId + " не найдена в каталоге", true); return; }
            _vm.SelectedVersion = entry;
            _vm.ShowVersionList(entry);
            StartLaunch();
        }

        // ===================== SETTINGS =====================
        private void ApplySoundToggle(bool on)
        {
            if (_vm == null || _setSounds == null) return;
            if (_vm.SoundsEnabled == on && SoundService.Enabled == on) return;
            _vm.SoundsEnabled = on;
            SoundService.Enabled = on;
            if (_setTestSound != null) _setTestSound.IsEnabled = on;
            if (on) SoundService.Ding();
            Toast(on ? "Звуки включены (Windows 7 Aero)" : "Звуки выключены");
        }

        private void SyncSettings()
        {
            _setGameDir.Text = _vm.GameDir;
            _setJava.Text = _vm.JavaPath;
            _setWidth.Text = _vm.WinWidthBox;
            _setHeight.Text = _vm.WinHeightBox;
            _setJvm.Text = _vm.JvmArgs;
            double total = 0;
            try { total = Perf.RamTotalMb; } catch { }
            if (total <= 0) total = 16384;
            double max = Math.Floor(total * 0.75 / 256) * 256;
            if (max > _setMemoryMin) _setMemoryMax = max;
            _setMemory.Maximum = _setMemoryMax;
            _setMemory.Value = _vm.MemoryMb;
            _setFullscreen.IsChecked = _vm.Fullscreen;
            _setMinimize.IsChecked = _vm.MinimizeOnLaunch;
            if (_setSounds != null) _setSounds.IsChecked = _vm.SoundsEnabled;
            if (_setTestSound != null) _setTestSound.IsEnabled = _vm.SoundsEnabled;
            if (_setCurrentVersion != null) _setCurrentVersion.Text = "Установлена версия " + UpdateService.CurrentVersion;
            if (_setUpdateFeed != null) _setUpdateFeed.Text = _vm.UpdateFeedUrl ?? "";
            if (_setUpdateStatus != null && string.IsNullOrEmpty(_setUpdateStatus.Text)) _setUpdateStatus.Text = "Проверка идёт по адресу из канала обновлений.";
            UpdateBuilds();
        }

        private void SaveSettings()
        {
            try
            {
                _vm.GameDir = _setGameDir.Text;
                _vm.JavaPath = _setJava.Text;
                _vm.WinWidthBox = _setWidth.Text;
                _vm.WinHeightBox = _setHeight.Text;
                _vm.JvmArgs = _setJvm.Text;
                _vm.Fullscreen = _setFullscreen.IsChecked == true;
                _vm.MinimizeOnLaunch = _setMinimize.IsChecked == true;
                _vm.MemoryMb = (int)_setMemory.Value;
                _vm.UpdateFeedUrl = (_setUpdateFeed.Text ?? "").Trim();
                _vm.SoundsEnabled = _setSounds == null || _setSounds.IsChecked == true;
                _vm.SaveConfig();
                RefreshVersions();
                UpdateHome();
                Toast("Настройки сохранены");
            }
            catch (Exception ex) { Toast("Ошибка сохранения: " + ex.Message, true); }
        }

        // ===================== UPDATES =====================
        private UpdateInfo _pendingUpdate;
        private string _updateReadyPath;
        private bool _updateDownloading;
        private CancellationTokenSource _updateCts;
        private bool _updateCheckedOnce;

        private void ShowUpdateCard(UpdateInfo info)
        {
            if (_updateCard == null || info == null) return;
            _updateCard.Visibility = Visibility.Visible;
            _updateTitle.Text = string.IsNullOrEmpty(info.Notes) ? "Доступно обновление" : "Доступно обновление AeroLauncher";
            _updateVersionText.Text = UpdateService.CurrentVersion + "  >  " + info.Version;
            _updateNotes.Text = string.IsNullOrEmpty(info.Notes) ? "Исправления и улучшения лаунчера. Скачайте обновление, чтобы получить новую версию." : info.Notes;
            _updateBar.Visibility = Visibility.Collapsed;
            _updateBar.Value = 0;
            _updateInstallBtn.Visibility = Visibility.Collapsed;
            _updateDownloadBtn.Visibility = Visibility.Visible;
            _updateDownloadBtn.IsEnabled = true;
            _updateDownloadBtn.Content = "Скачать обновление" + (info.Size > 0 ? " · " + info.SizeText : "");
            _updateStatus.Text = info.Mandatory ? "Обновление обязательно для продолжения работы." : "Скачайте и установите — лаунчер перезапустится сам.";
            if (_updateChip != null)
            {
                _updateChip.Visibility = Visibility.Visible;
                if (_updateChipText != null) _updateChipText.Text = "Обновление " + info.Version;
            }
        }

        private async Task<bool> CheckForUpdateNowAsync()
        {
            string feed = _vm.EffectiveFeedUrl;
            if (string.IsNullOrEmpty(feed)) return false;
            try
            {
                CancellationTokenSource cts = new CancellationTokenSource(TimeSpan.FromSeconds(12));
                _pendingUpdate = await UpdateService.CheckAsync(feed, cts.Token);
                if (_pendingUpdate == null) return false;
                if (IsUpdateFresh(_pendingUpdate) || _promptedVersion != _pendingUpdate.Version) return _pendingUpdate != null;
                _pendingUpdate = null;
                return false;
            }
            catch { return false; }
        }

        private string _promptedVersion = "";
        private DateTime _promptedAt = DateTime.MinValue;

        private static bool IsUpdateFresh(UpdateInfo info)
        {
            if (info == null) return false;
            if (string.IsNullOrWhiteSpace(info.Published)) return true;
            DateTime published;
            if (!DateTime.TryParse(info.Published.Trim(), System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.AdjustToUniversal | System.Globalization.DateTimeStyles.AssumeUniversal, out published)) return true;
            // Свежее = опубликовано не раньше, чем 7 дней назад (раньше знак был перевёрнут и условие всегда истинно).
            return published.Date >= DateTime.UtcNow.Date.AddDays(-7);
        }

        private async void ShowStartupUpdatePrompt()
        {
            try
            {
                if (_pendingUpdate == null)
                {
                    if (string.IsNullOrEmpty(_vm.EffectiveFeedUrl)) return;
                    bool found = await CheckForUpdateNowAsync();
                    if (!found) return;
                }
                UpdateInfo info = _pendingUpdate;
                ShowUpdateCard(info);
                SoundService.UpdateReady();
                if (_promptedVersion == (info.Version ?? "") && (DateTime.UtcNow - _promptedAt).TotalMinutes < 2) return;
                // Окно предложения обновления важнее окна входа: скрываем его, пока идёт обновление,
                // и возвращаем обратно, если игрок ответил «Нет».
                bool accountWasOpen = _accountOverlay != null && _accountOverlay.Visibility == Visibility.Visible;
                if (accountWasOpen) _accountOverlay.Visibility = Visibility.Collapsed;
                try { Activate(); } catch { }
                UpdatePrompt prompt = new UpdatePrompt(info, UpdateService.CurrentVersion);
                _promptedVersion = info.Version ?? "";
                _promptedAt = DateTime.UtcNow;
                prompt.Owner = this;
                bool? res = prompt.ShowDialog();
                if (res == true)
                {
                    if (_accountOverlay != null) _accountOverlay.Visibility = Visibility.Collapsed;
                    UpdateChipHidden();
                    Close();
                }
                else if (accountWasOpen && _accountOverlay != null)
                {
                    _accountOverlay.Visibility = Visibility.Visible;
                }
            }
            catch (Exception ex) { Toast("Не удалось предложить обновление: " + ex.Message, true); }
        }

        private void UpdateChipHidden()
        {
            if (_updateChip != null) _updateChip.Visibility = Visibility.Collapsed;
            if (_updateCard != null) _updateCard.Visibility = Visibility.Collapsed;
        }

        private async Task CheckUpdatesAsync(bool silent)
        {
            string feed = _vm.EffectiveFeedUrl;
            if (string.IsNullOrEmpty(feed))
            {
                _pendingUpdate = null;
                if (_updateCard != null) _updateCard.Visibility = Visibility.Collapsed;
                if (_updateChip != null) _updateChip.Visibility = Visibility.Collapsed;
                if (_setUpdateStatus != null) _setUpdateStatus.Text = "Канал обновлений не настроен. Укажите адрес update.json в поле выше.";
                if (!silent) Toast("Канал обновлений не настроен", true);
                return;
            }
            if (!silent)
            {
                if (_setUpdateStatus != null) _setUpdateStatus.Text = "Проверяем обновления…";
                if (_updateStatus != null && _updateCard != null && _updateCard.Visibility == Visibility.Visible) _updateStatus.Text = "Проверяем обновления…";
            }
            try
            {
                CancellationTokenSource cts = new CancellationTokenSource(TimeSpan.FromSeconds(15));
                UpdateInfo info = await UpdateService.CheckAsync(feed, cts.Token);
                if (info == null)
                {
                    _pendingUpdate = null;
                    if (_updateCard != null) _updateCard.Visibility = Visibility.Collapsed;
                    if (_updateChip != null) _updateChip.Visibility = Visibility.Collapsed;
                    if (_setUpdateStatus != null) _setUpdateStatus.Text = "Обновлений нет · текущая версия " + UpdateService.CurrentVersion;
                    if (!silent) Toast("У вас последняя версия: " + UpdateService.CurrentVersion);
                    return;
                }
                if (!IsUpdateFresh(info) && !string.IsNullOrEmpty(_promptedVersion) && _promptedVersion == info.Version) { _pendingUpdate = null; return; }
                _pendingUpdate = info;
                ShowUpdateCard(info);
                if (_setUpdateStatus != null) _setUpdateStatus.Text = "Доступна версия " + info.Version + " (" + UpdateService.CurrentVersion + " > " + info.Version + ")";
                bool first = !_updateCheckedOnce;
                _updateCheckedOnce = true;
                if (first || !silent) { SoundService.UpdateReady(); if (!silent) Toast("Доступно обновление " + info.Version); }
            }
            catch (Exception ex)
            {
                if (_setUpdateStatus != null) _setUpdateStatus.Text = "Не удалось проверить обновления: " + ex.Message;
                if (!silent) Toast("Ошибка проверки обновлений: " + ex.Message, true);
            }
        }

        private async Task StartUpdateDownloadAsync(UpdateInfo info)
        {
            if (_updateDownloading || info == null) return;
            string target = UpdateService.PreparedPath(info);
            if (string.IsNullOrEmpty(info.Sha256) && File.Exists(target) && info.Size > 0)
            {
                FileInfo fi = new FileInfo(target);
                if (fi.Length == info.Size) { _updateReadyPath = target; MarkUpdateReady(info); return; }
            }
            if (!string.IsNullOrEmpty(info.Sha256) && File.Exists(target))
            {
                try { if (string.Equals(UpdateService.Sha256File(target), info.Sha256, StringComparison.OrdinalIgnoreCase)) { _updateReadyPath = target; MarkUpdateReady(info); return; } } catch { }
            }
            _updateDownloading = true;
            _updateCts = new CancellationTokenSource();
            _updateBar.Visibility = Visibility.Visible;
            _updateBar.Value = 0;
            _updateDownloadBtn.IsEnabled = false;
            _updateDownloadBtn.Content = "Загрузка…";
            _updateInstallBtn.Visibility = Visibility.Collapsed;
            _updateStatus.Text = "Подключение к серверу обновлений…";
            DateTime started = DateTime.Now;
            int lastPct = 0;
            Action<int> progress = pct =>
            {
                Dispatcher.BeginInvoke(new Action(() =>
                {
                    lastPct = pct;
                    _updateBar.Value = pct;
                    double sec = Math.Max(0.2, (DateTime.Now - started).TotalSeconds);
                    string speed = "";
                    if (info.Size > 0) { double kb = info.Size * (pct / 100.0) / 1024.0 / sec; speed = " · " + (kb >= 1024 ? (kb / 1024.0).ToString("0.0") + " МБ/с" : kb.ToString("0") + " КБ/с"); }
                    _updateStatus.Text = "Скачиваем обновление… " + pct + "%" + (info.Size > 0 ? " из " + info.SizeText : "") + speed;
                }));
            };
            try
            {
                await UpdateService.DownloadAsync(info, target, _updateCts.Token, progress);
                if (info.HasAssets)
                {
                    string assetsTarget = UpdateService.PreparedAssetsPath(info);
                    _updateStatus.Text = "Скачиваем интерфейс и ресурсы обновления…";
                    await UpdateService.DownloadAssetsAsync(info, assetsTarget, _updateCts.Token, null);
                    if (!UpdateService.ValidateAssetsZip(assetsTarget))
                    {
                        try { File.Delete(assetsTarget); } catch { }
                        throw new InvalidOperationException("Архив обновления повреждён или не содержит интерфейс.");
                    }
                }
                _updateReadyPath = target;
                MarkUpdateReady(info);
            }
            catch (OperationCanceledException)
            {
                _updateDownloadBtn.IsEnabled = true;
                _updateDownloadBtn.Content = "Скачать обновление";
                _updateStatus.Text = "Загрузка отменена.";
                _updateBar.Visibility = Visibility.Collapsed;
            }
            catch (Exception ex)
            {
                _updateDownloadBtn.IsEnabled = true;
                _updateDownloadBtn.Content = "Повторить загрузку";
                _updateStatus.Text = "Ошибка загрузки: " + ex.Message;
                Toast("Не удалось скачать обновление: " + ex.Message, true);
            }
            finally { _updateDownloading = false; }
        }

        private void MarkUpdateReady(UpdateInfo info)
        {
            _updateBar.Value = 100;
            _updateBar.Visibility = Visibility.Visible;
            _updateStatus.Text = "Обновление " + info.Version + " готово к установке. Лаунчер закроется, установит новую версию и откроется снова.";
            _updateDownloadBtn.Visibility = Visibility.Collapsed;
            _updateInstallBtn.Visibility = Visibility.Visible;
            _updateInstallBtn.IsEnabled = true;
            SoundService.Success();
        }

        private void InstallUpdateNow()
        {
            if (string.IsNullOrEmpty(_updateReadyPath) || _pendingUpdate == null) { Toast("Сначала скачайте обновление", true); return; }
            string assetsZip = null;
            if (_pendingUpdate.HasAssets)
            {
                assetsZip = UpdateService.PreparedAssetsPath(_pendingUpdate);
                if (!UpdateService.ValidateAssetsZip(assetsZip)) { Toast("Архив обновления не найден или повреждён — скачайте обновление заново", true); return; }
            }
            string err;
            if (!UpdateService.ApplyAndRestart(_updateReadyPath, assetsZip, out err))
            {
                _updateStatus.Text = "Не удалось установить обновление: " + (err ?? "неизвестная ошибка");
                Toast("Не удалось установить обновление", true);
                return;
            }
            SoundService.Success();
            Close();
        }

        private string ChannelDirectory()
        {
            string feed = _vm.EffectiveFeedUrl;
            if (UpdateService.IsHttp(feed)) return UpdateService.UpdatesDirectory;
            if (!string.IsNullOrEmpty(feed) && File.Exists(feed)) return Path.GetDirectoryName(feed);
            return AppPaths.AssetsDirectory;
        }

        private void PickRandomVersion()
        {
            List<VersionEntry> pool = new List<VersionEntry>();
            foreach (VersionEntry v in _vm.AllVersions) if (v.Type == "release") pool.Add(v);
            if (pool.Count == 0) foreach (VersionEntry v in _vm.AllVersions) pool.Add(v);
            if (pool.Count == 0) { Toast("Каталог версий ещё не загружен", true); return; }
            VersionEntry pick = pool[new Random().Next(pool.Count)];
            _vm.SelectedVersion = pick;
            _vm.ShowVersionList(pick);
            UpdateHome();
            UpdateVersionsDetail();
            Toast("Случайная версия: " + pick.Id);
        }

        private string PromptText(string title, string message, string initial)
        {
            Window w = new Window();
            w.Title = title;
            w.Width = 420; w.Height = 190;
            w.ResizeMode = ResizeMode.NoResize;
            w.WindowStartupLocation = WindowStartupLocation.CenterOwner;
            w.Owner = this;
            w.ShowInTaskbar = false;
            w.Background = Palette.Brush("#F4FAFF");
            w.FontFamily = new FontFamily("Segoe UI");
            StackPanel sp = new StackPanel(); sp.Margin = new Thickness(18, 14, 18, 14);
            TextBlock msg = new TextBlock(); msg.Text = message; msg.Foreground = Palette.Brush("#12395C"); msg.FontSize = 12.5; msg.TextWrapping = TextWrapping.Wrap; msg.Margin = new Thickness(0, 0, 0, 8);
            TextBox box = new TextBox(); box.Text = initial ?? ""; box.FontSize = 13; box.Height = 32; box.Padding = new Thickness(8, 5, 8, 0); box.MaxLength = 40;
            box.SelectAll();
            StackPanel row = new StackPanel(); row.Orientation = Orientation.Horizontal; row.HorizontalAlignment = HorizontalAlignment.Right; row.Margin = new Thickness(0, 12, 0, 0);
            Button okBtn = new Button(); okBtn.Content = "Сохранить"; okBtn.Width = 108; okBtn.Height = 32; okBtn.IsDefault = true; okBtn.Margin = new Thickness(0, 0, 8, 0); okBtn.Click += (s, e) => { w.DialogResult = true; w.Close(); };
            Button cancelBtn = new Button(); cancelBtn.Content = "Отмена"; cancelBtn.Width = 90; cancelBtn.Height = 32; cancelBtn.IsCancel = true; cancelBtn.Click += (s, e) => { w.DialogResult = false; w.Close(); };
            row.Children.Add(okBtn); row.Children.Add(cancelBtn);
            sp.Children.Add(msg); sp.Children.Add(box); sp.Children.Add(row);
            w.Content = sp;
            w.Loaded += (s, e) => { box.Focus(); box.SelectAll(); };
            bool? r = w.ShowDialog();
            if (r == true) return box.Text;
            return null;
        }

        private void OpenFolder(string path)
        {
            try { Directory.CreateDirectory(path); Process.Start("explorer.exe", "\"" + path + "\""); }
            catch (Exception ex) { Toast("Не удалось открыть папку: " + ex.Message, true); }
        }

        // ===================== ACCOUNTS =====================
        private void OpenAccounts(bool focusCreate)
        {
            _accountOverlay.Visibility = Visibility.Visible;
            if (_signedBox != null) _signedBox.Visibility = Visibility.Collapsed;
            RefreshAccounts();
            if (focusCreate || _vm.Accounts.Count == 0) { _accountNameBox.Text = ""; _accountError.Text = ""; _accountNameBox.Focus(); }
        }

        private void RefreshAccounts()
        {
            _accSuppress = true;
            _accountList.SelectedItem = null;
            foreach (AccountRow row in _vm.Accounts) if (string.Equals(row.Name, _vm.ActiveAccountName, StringComparison.OrdinalIgnoreCase)) { _accountList.SelectedItem = row; break; }
            _accSuppress = false;
            bool empty = _vm.Accounts.Count == 0;
            _accountEmpty.Visibility = empty ? Visibility.Visible : Visibility.Collapsed;
            _accountList.Visibility = empty ? Visibility.Collapsed : Visibility.Visible;
            _accountTitle.Text = empty ? "Создайте аккаунт" : "Аккаунты";
            _btnAccountSave.Content = empty ? "Создать" : "Добавить";
            _accountClose.Visibility = empty ? Visibility.Collapsed : Visibility.Visible;
        }

        private void ConfirmAccount()
        {
            string n = (_accountNameBox.Text ?? "").Trim();
            if (!MainViewModel.IsValidNick(n)) { _accountError.Text = "Ник: 3–16 символов — латиница, цифры и «_»"; return; }
            bool existed = _vm.Config.Accounts.Exists(a => string.Equals(a.Name, n, StringComparison.OrdinalIgnoreCase));
            if (existed) { _vm.SelectAccount(n); Toast("Аккаунт выбран: " + n); }
            else { _vm.CreateAccount(n); Toast("Аккаунт создан: " + n); }
            _vm.Config.FirstRunDone = true;
            _vm.SaveConfig();
            _accountNameBox.Text = "";
            _accountError.Text = "";
            bool wasEmpty = _vm.Accounts.Count <= 1;
            UpdateHome();
            RefreshAccounts();
            if (wasEmpty) _accountOverlay.Visibility = Visibility.Collapsed;
        }

        private void CloseAccounts()
        {
            _accountOverlay.Visibility = Visibility.Collapsed;
            if (_signedBox != null) _signedBox.Visibility = Visibility.Collapsed;
            if (_signedError != null) _signedError.Text = "";
        }

        private void BeginSignedLogin()
        {
            if (_signedBox == null) return;
            _signedBox.Visibility = Visibility.Visible;
            _signedError.Text = "";
            _signedCodeBox.Text = "";
            _signedCodeBox.Focus();
            OpenSignedPage();
        }

        private void OpenSignedPage()
        {
            try { Process.Start(new ProcessStartInfo(MicrosoftAuth.AuthorizeUrl) { UseShellExecute = true }); Toast("Войдите в аккаунт Microsoft в браузере"); }
            catch (Exception ex) { Toast("Не удалось открыть браузер: " + ex.Message, true); }
        }

        private void PasteSignedLink()
        {
            try { if (Clipboard.ContainsText()) _signedCodeBox.Text = Clipboard.GetText().Trim(); } catch { }
        }

        private async Task CompleteSignedLoginAsync()
        {
            if (_signedBusy) return;
            string input = (_signedCodeBox.Text ?? "").Trim();
            if (input.Length == 0) { _signedError.Text = "Вставьте ссылку из адресной строки браузера после входа."; return; }
            _signedBusy = true;
            _btnSignedLogin.IsEnabled = false;
            _btnSignedSignIn.IsEnabled = false;
            _signedError.Text = "";
            _btnSignedLogin.Content = "Входим…";
            try
            {
                Account acc = await MicrosoftAuth.LoginWithCodeAsync(input, CancellationToken.None);
                _vm.AddLicensedAccount(acc);
                UpdateHome();
                RefreshAccounts();
                _signedBox.Visibility = Visibility.Collapsed;
                _signedCodeBox.Text = "";
                Toast("Лицензия подключена: " + acc.Name);
                if (_vm.Accounts.Count == 1) _accountOverlay.Visibility = Visibility.Collapsed;
            }
            catch (Exception ex) { _signedError.Text = ex.Message; }
            finally { _signedBusy = false; _btnSignedLogin.IsEnabled = true; _btnSignedSignIn.IsEnabled = true; _btnSignedLogin.Content = "Войти"; }
        }

        // ===================== LAUNCH OVERLAY / TOAST =====================
        private void OnOverlayChanged()
        {
            string state = _vm.OverlayState;
            if (string.IsNullOrEmpty(state)) { _launchOverlay.Visibility = Visibility.Collapsed; _lastOverlayPct = -1; return; }
            _launchOverlay.Visibility = Visibility.Visible;
            _ovTitle.Text = _vm.LaunchTitle;
            _ovSub.Text = _vm.LaunchDetail;
            _ovBar.Value = _vm.Progress;
            int pct = (int)_vm.Progress;
            _ovPercent.Text = pct + "%";
            _ovDetail.Text = _vm.Progress > 0 ? "Завершено " + pct + "%" : "Подготовка…";
            _lastOverlayPct = pct;
            if (state == "running")
            {
                _overlayHide.Visibility = Visibility.Visible;
                _overlayDone.Visibility = Visibility.Collapsed;
            }
            else
            {
                _overlayHide.Visibility = Visibility.Collapsed;
                _overlayDone.Visibility = Visibility.Visible;
                if (state == "success")
                {
                    _ovTitle.Text = "Minecraft " + (_vm.SelectedVersion != null ? _vm.SelectedVersion.Id : "") + " запущен!";
                    _ovSub.Text = "Игра открывается в отдельном окне. Лаунчер можно свернуть.";
                    _ovPercent.Text = "100%";
                    _ovBar.Value = 100;
                    _ovDetail.Text = "Java: " + (_vm.JavaPathDisplay ?? "") + (_vm.LaunchedProcess != null ? "  ·  процесс " + _vm.LaunchedProcess.Id : "");
                }
                else
                {
                    _ovTitle.Text = "Не удалось запустить Minecraft";
                    _ovSub.Text = _vm.LaunchDetail;
                    _ovDetail.Text = "Подробности в папке Logs.";
                }
            }
        }

        private void OnToast(string text, bool error)
        {
            if (!Dispatcher.CheckAccess()) { Dispatcher.BeginInvoke(new Action(() => OnToast(text, error))); return; }
            if (error) SoundService.Error();
            _toastText.Text = text;
            _toastBorder.Background = error ? Palette.Brush("#E69B2C2C") : Palette.Brush("#E6103A5E");
            _toastBorder.Opacity = 1;
            if (!Perf.LowPower)
            {
                TranslateTransform tt = _toastBorder.RenderTransform as TranslateTransform;
                if (tt == null) { tt = new TranslateTransform(); _toastBorder.RenderTransform = tt; }
                tt.BeginAnimation(TranslateTransform.YProperty, null);
                tt.Y = 14;
                DoubleAnimation up = new DoubleAnimation(14, 0, TimeSpan.FromMilliseconds(260)) { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut } };
                tt.BeginAnimation(TranslateTransform.YProperty, up);
            }
            _toastTimer.Stop();
            _toastTimer.Interval = TimeSpan.FromSeconds(error ? 4 : 3);
            _toastTimer.Start();
        }

        private void Toast(string text, bool error = false) { OnToast(text, error); }

        private void OnVmProp(object sender, System.ComponentModel.PropertyChangedEventArgs e)
        {
            string p = e.PropertyName;
            if (p == null) return;
            if (p == "SelectedVersion" || p.StartsWith("SelectedVersion"))
            {
                UpdateHome(); UpdateVersionsDetail();
                if (_tab == "activity") UpdateActivity();
            }
            else if (p == "Nickname" || p == "HasAccount" || p.StartsWith("Account")) { UpdateHome(); SyncChatIdentity(); }
            else if (p == "CanPlay" || p == "StatusText" || p == "Online" || p == "MemoryMb" || p == "MemoryText") UpdateHome();
            else if (p == "LaunchTitle" || p == "LaunchDetail" || p == "Progress" || p == "OverlayState")
            {
                if (_vm.OverlayState == "running" && p == "Progress")
                {
                    int pct = (int)_vm.Progress;
                    _ovBar.Value = _vm.Progress;
                    _ovPercent.Text = pct + "%";
                    _ovDetail.Text = _vm.Progress > 0 ? "Завершено " + pct + "%" : "Подготовка…";
                    _ovTitle.Text = _vm.LaunchTitle;
                    _ovSub.Text = _vm.LaunchDetail;
                }
                else if (p == "LaunchTitle" || p == "LaunchDetail") OnOverlayChanged();
            }
            else if (p == "FabricHint") { if (_fabricHint != null) _fabricHint.Text = _vm.FabricHint; }
            else if (p.StartsWith("Skin")) { UpdateSkins(); }
            else if (p == "QuickVersions") { if (_quickList != null) _quickList.Items.Refresh(); }
            else if (p == "ResultsCountText" || p == "Filter") { if (_tab == "versions") RefreshVersions(); }
            else if (p == "ModSearchStatus") { if (_modSearchStatus != null) _modSearchStatus.Text = _vm.ModSearchStatus; }
            else if (p == "ModsCountText" || p == "Mods") { if (_tab == "mods") UpdateModsList(); UpdateHomeWidgets(); }
            else if (p == "DevNewsCount" || p == "DevNewsStatus" || p == "DevNewsMetaText") { UpdateNewsUi(); }
            else if (p == "Tip") { if (_homeTipText != null) _homeTipText.Text = _vm.Tip; }
            else if (p == "LaunchCountText" || p == "LastLaunchText" || p == "AchievementsCountText") { if (_tab == "activity") UpdateActivity(); }
        }

        // ===================== FX (пузырьки) =====================
        private void BuildFx()
        {
            if (_fx == null) return;
            _fx.Children.Clear();
            Random rnd = new Random(7);
            double w = 1160, h = 720;
            int count = Perf.LowPower ? 12 : 20;
            if (!Perf.LowPower) _fxStory = new Storyboard();
            for (int i = 0; i < count; i++)
            {
                double size = 5 + rnd.NextDouble() * 14;
                System.Windows.Shapes.Ellipse b = new System.Windows.Shapes.Ellipse();
                b.Width = size; b.Height = size;
                RadialGradientBrush rb = new RadialGradientBrush();
                rb.GradientStops.Add(new GradientStop(Color.FromArgb(150, 255, 255, 255), 0));
                rb.GradientStops.Add(new GradientStop(Color.FromArgb(40, 255, 255, 255), 0.7));
                rb.GradientStops.Add(new GradientStop(Color.FromArgb(130, 255, 255, 255), 1));
                b.Fill = rb;
                b.Opacity = 0.25 + rnd.NextDouble() * 0.35;
                b.IsHitTestVisible = false;
                Canvas.SetLeft(b, rnd.NextDouble() * w);
                Canvas.SetTop(b, rnd.NextDouble() * h);
                _fx.Children.Add(b);
                if (Perf.LowPower) continue;
                TranslateTransform tt = new TranslateTransform();
                b.RenderTransform = tt;
                DoubleAnimation rise = new DoubleAnimation(0, -(h + 60), TimeSpan.FromSeconds(16 + rnd.NextDouble() * 16)) { BeginTime = TimeSpan.FromSeconds(rnd.NextDouble() * 16), RepeatBehavior = RepeatBehavior.Forever };
                Timeline.SetDesiredFrameRate(rise, 12);
                Storyboard.SetTarget(rise, tt);
                Storyboard.SetTargetProperty(rise, new PropertyPath(TranslateTransform.YProperty));
                _fxStory.Children.Add(rise);
                DoubleAnimation sway = new DoubleAnimation(0, (rnd.NextDouble() - 0.5) * 90, TimeSpan.FromSeconds(3 + rnd.NextDouble() * 3)) { BeginTime = TimeSpan.FromSeconds(rnd.NextDouble() * 10), AutoReverse = true, RepeatBehavior = RepeatBehavior.Forever, EasingFunction = new SineEase { EasingMode = EasingMode.EaseInOut } };
                Timeline.SetDesiredFrameRate(sway, 12);
                Storyboard.SetTarget(sway, tt);
                Storyboard.SetTargetProperty(sway, new PropertyPath(TranslateTransform.XProperty));
                _fxStory.Children.Add(sway);
            }
            if (_fxStory != null)
            {
                try { Timeline.SetDesiredFrameRate(_fxStory, 12); _fxStory.Begin(this, true); _fxOn = true; } catch { _fxOn = false; }
                Activated += (s, e) => { if (_fxOn) { try { _fxStory.Resume(this); } catch { } } };
                Deactivated += (s, e) => { if (_fxOn) { try { _fxStory.Pause(this); } catch { } } };
            }
        }

        // ===================== SKY / CLOUDS / SUN RAYS =====================
        private void BuildSky()
        {
            if (_cloudCanvas == null) return;
            _cloudCanvas.Children.Clear();
            Random rnd = new Random(11);
            Storyboard clouds = Perf.LowPower ? null : new Storyboard();
            for (int i = 0; i < 5; i++)
            {
                double scale = 0.7 + rnd.NextDouble() * 0.8;
                double w = 190 * scale, h = 46 * scale;
                Grid cloud = new Grid();
                cloud.Width = w; cloud.Height = h;
                cloud.Opacity = 0.35 + rnd.NextDouble() * 0.35;
                cloud.IsHitTestVisible = false;
                for (int k = 0; k < 3; k++)
                {
                    System.Windows.Shapes.Ellipse e = new System.Windows.Shapes.Ellipse();
                    double ew = w * (0.44 + rnd.NextDouble() * 0.18);
                    double eh = h * (0.7 + rnd.NextDouble() * 0.3);
                    e.Width = ew; e.Height = eh;
                    e.HorizontalAlignment = HorizontalAlignment.Left; e.VerticalAlignment = VerticalAlignment.Bottom;
                    e.Margin = new Thickness(w * k * 0.26, 0, 0, 0);
                    SolidColorBrush fill = new SolidColorBrush(Color.FromArgb(225, 255, 255, 255));
                    e.Fill = fill;
                    cloud.Children.Add(e);
                }
                double top = 30 + rnd.NextDouble() * 300;
                double left = rnd.NextDouble() * 1000 - 200;
                Canvas.SetTop(cloud, top);
                Canvas.SetLeft(cloud, left);
                _cloudCanvas.Children.Add(cloud);
                if (clouds == null) continue;
                TranslateTransform tt = new TranslateTransform();
                cloud.RenderTransform = tt;
                double drift = 60 + rnd.NextDouble() * 70;
                DoubleAnimation move = new DoubleAnimation(0, drift, TimeSpan.FromSeconds(36 + rnd.NextDouble() * 26)) { BeginTime = TimeSpan.FromSeconds(rnd.NextDouble() * 12), AutoReverse = true, RepeatBehavior = RepeatBehavior.Forever, EasingFunction = new SineEase { EasingMode = EasingMode.EaseInOut } };
                Timeline.SetDesiredFrameRate(move, 10);
                Storyboard.SetTarget(move, tt);
                Storyboard.SetTargetProperty(move, new PropertyPath(TranslateTransform.XProperty));
                clouds.Children.Add(move);
            }
            if (clouds != null)
            {
                try { Timeline.SetDesiredFrameRate(clouds, 10); clouds.Begin(this, true); _cloudsStory = clouds; } catch { }
            }
            if (_raysCanvas != null)
            {
                _raysCanvas.Children.Clear();
                if (!Perf.LowPower)
                {
                    Grid rays = new Grid();
                    rays.Width = 540; rays.Height = 540;
                    rays.RenderTransformOrigin = new Point(0.5, 0.5);
                    RotateTransform rt = new RotateTransform(0);
                    rays.RenderTransform = rt;
                    rays.Opacity = 0.5;
                    rays.IsHitTestVisible = false;
                    for (int i = 0; i < 12; i++)
                    {
                        System.Windows.Shapes.Rectangle r = new System.Windows.Shapes.Rectangle();
                        r.Width = 3 + (i % 3) * 2;
                        r.Height = 250 + (i % 4) * 22;
                        r.RadiusX = 2; r.RadiusY = 2;
                        LinearGradientBrush g = new LinearGradientBrush { StartPoint = new Point(0, 1), EndPoint = new Point(0, 0) };
                        g.GradientStops.Add(new GradientStop(Color.FromArgb(95, 255, 255, 255), 0));
                        g.GradientStops.Add(new GradientStop(Color.FromArgb(0, 255, 255, 255), 1));
                        r.Fill = g;
                        r.HorizontalAlignment = HorizontalAlignment.Center;
                        r.VerticalAlignment = VerticalAlignment.Bottom;
                        r.RenderTransformOrigin = new Point(0.5, 1);
                        r.RenderTransform = new RotateTransform(i * 30);
                        rays.Children.Add(r);
                    }
                    Canvas.SetLeft(rays, -230);
                    Canvas.SetTop(rays, -260);
                    _raysCanvas.Children.Add(rays);
                    DoubleAnimation spin = new DoubleAnimation(0, 360, TimeSpan.FromSeconds(90)) { RepeatBehavior = RepeatBehavior.Forever };
                    Timeline.SetDesiredFrameRate(spin, 12);
                    rt.BeginAnimation(RotateTransform.AngleProperty, spin);
                }
            }
            if (_playGlow != null && !Perf.LowPower)
            {
                DoubleAnimation glow = new DoubleAnimation(0.10, 0.45, TimeSpan.FromSeconds(1.8)) { AutoReverse = true, RepeatBehavior = RepeatBehavior.Forever, EasingFunction = new SineEase { EasingMode = EasingMode.EaseInOut } };
                Timeline.SetDesiredFrameRate(glow, 20);
                _playGlow.BeginAnimation(UIElement.OpacityProperty, glow);
            }
        }
        private Storyboard _cloudsStory;

        private void SetupClock()
        {
            UpdateClock();
            _clockTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(Perf.LowPower ? 30 : 1) };
            _clockTimer.Tick += (s, e) => UpdateClock();
            _clockTimer.Start();
            if (!Perf.LowPower)
            {
                _tipTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(70) };
                _tipTimer.Tick += (s, e) => { if (_tab == "home") { _vm.NextTip(true); UpdateHomeWidgets(); } };
                _tipTimer.Start();
            }
        }

        private void UpdateClock()
        {
            DateTime now = DateTime.Now;
            if (_titleClock != null) _titleClock.Text = now.ToString("HH:mm") + "  ·  " + now.ToString("d MMMM", System.Globalization.CultureInfo.GetCultureInfo("ru-RU"));
            if (_homeDateText != null) { System.Globalization.CultureInfo ruD = System.Globalization.CultureInfo.GetCultureInfo("ru-RU"); _homeDateText.Text = now.ToString("d MMMM", ruD) + " · " + ruD.DateTimeFormat.GetAbbreviatedDayName(now.DayOfWeek).TrimEnd(new char[] { '.' }); }
        }

        // ===================== COMMAND PALETTE (Ctrl+K) =====================
        private void BuildPaletteItems()
        {
            _paletteItems.Clear();
            _paletteItems.Add(new PaletteItem { Title = "Главная", Subtitle = "Запуск игры и быстрый выбор", Keywords = "home главная запуск play", Accent = Palette.Brush("#1E88D6"), Run = () => Switch("home") });
            _paletteItems.Add(new PaletteItem { Title = "Версии Minecraft", Subtitle = "Каталог версий и загрузка", Keywords = "versions версии каталог minecraft", Accent = Palette.Brush("#2AA45C"), Run = () => Switch("versions") });
            _paletteItems.Add(new PaletteItem { Title = "Новости", Subtitle = "Лента новостей и обновлений", Keywords = "news новости лента", Accent = Palette.Brush("#D9712C"), Run = () => Switch("news") });
            _paletteItems.Add(new PaletteItem { Title = "Активность и достижения", Subtitle = "Статистика запусков", Keywords = "activity активность достижения статистика", Accent = Palette.Brush("#B388FF"), Run = () => Switch("activity") });
            _paletteItems.Add(new PaletteItem { Title = "Скины", Subtitle = "Загрузить PNG или найти по нику", Keywords = "skins скины скин ник", Accent = Palette.Brush("#3B8BD9"), Run = () => Switch("skins") });
            _paletteItems.Add(new PaletteItem { Title = "Моды", Subtitle = "Каталог Modrinth и установленные моды", Keywords = "mods моды fabric modrinth", Accent = Palette.Brush("#1FA97A"), Run = () => Switch("mods") });
            _paletteItems.Add(new PaletteItem { Title = "Сборки", Subtitle = "Создать сборку под версию", Keywords = "builds сборки профили", Accent = Palette.Brush("#E0A030"), Run = () => Switch("builds") });
            _paletteItems.Add(new PaletteItem { Title = "Настройки", Subtitle = "Папка игры, Java, ОЗУ, JVM-аргументы", Keywords = "settings настройки java память", Accent = Palette.Brush("#7A8FA8"), Run = () => Switch("settings") });
            _paletteItems.Add(new PaletteItem { Title = "Запустить игру", Subtitle = "Запуск выбранной версии (Enter)", Keywords = "play запустить играть старт", Accent = Palette.Brush("#2AA45C"), Run = () => { ClosePalette(); StartLaunch(); } });
            _paletteItems.Add(new PaletteItem { Title = "Обновить каталог версий", Subtitle = "Проверить версии у Mojang", Keywords = "refresh обновить каталог версии", Accent = Palette.Brush("#1E88D6"), Run = () => { ClosePalette(); RefreshVersionsAsync(); } });
            _paletteItems.Add(new PaletteItem { Title = "Обновить новости", Subtitle = "Перечитать RSS-ленты", Keywords = "news обновить новости", Accent = Palette.Brush("#D9712C"), Run = () => { ClosePalette(); _newsLoaded = true; LoadNewsAsync(); Toast("Лента обновляется…"); } });
            _paletteItems.Add(new PaletteItem { Title = "Аккаунты", Subtitle = "Сменить или создать офлайн-аккаунт", Keywords = "account аккаунт ник профиль", Accent = Palette.Brush("#3B8BD9"), Run = () => { ClosePalette(); OpenAccounts(false); } });
            _paletteItems.Add(new PaletteItem { Title = "Другой совет дня", Subtitle = "Подсказка на главной", Keywords = "tip совет подсказка", Accent = Palette.Brush("#2AA45C"), Run = () => { ClosePalette(); _vm.NextTip(false); UpdateHome(); Toast("Совет обновлён"); } });
            _paletteItems.Add(new PaletteItem { Title = "Открыть папку игры", Subtitle = "Проводник: .minecraft", Keywords = "folder папка проводник minecraft", Accent = Palette.Brush("#E0A030"), Run = () => { ClosePalette(); OpenFolder(_vm.GameDirValidated); } });
            _paletteItems.Add(new PaletteItem { Title = "Открыть журналы", Subtitle = "Логи лаунчера и игры", Keywords = "logs журналы логи", Accent = Palette.Brush("#7A8FA8"), Run = () => { ClosePalette(); OpenFolder(AppPaths.LogsDirectory); } });
        }

        private async void RefreshVersionsAsync()
        {
            bool ok = true;
            try { await _vm.RefreshManifestAsync(); } catch (Exception ex) { ok = false; AppendLogSafe("Каталог версий: " + ex); }
            RefreshVersions();
            UpdateHomeWidgets();
            if (ok && _vm.AllVersions.Count > 0) Toast("Каталог версий обновлён");
            else Toast("Не удалось обновить каталог версий", true);
        }

        private void OpenPalette()
        {
            if (_paletteOverlay == null) return;
            if (_paletteItems.Count == 0) BuildPaletteItems();
            _paletteSearch.Text = "";
            _palettePlaceholder.Visibility = Visibility.Visible;
            RefreshPalette();
            _paletteOverlay.Visibility = Visibility.Visible;
            if (!Perf.LowPower) FadeIn(_paletteOverlay);
            _paletteSearch.Focus();
        }

        private void ClosePalette()
        {
            if (_paletteOverlay != null) _paletteOverlay.Visibility = Visibility.Collapsed;
        }

        private void RefreshPalette()
        {
            string q = (_paletteSearch.Text ?? "").Trim().ToLowerInvariant();
            List<PaletteItem> result = new List<PaletteItem>();
            foreach (PaletteItem it in _paletteItems)
            {
                if (q.Length == 0 || it.Title.ToLowerInvariant().Contains(q) || it.Subtitle.ToLowerInvariant().Contains(q) || it.Keywords.ToLowerInvariant().Contains(q)) result.Add(it);
            }
            _paletteList.ItemsSource = null;
            _paletteList.ItemsSource = result;
            if (result.Count > 0) _paletteList.SelectedIndex = 0;
            _paletteEmpty.Visibility = result.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        }

        private void RunPalette()
        {
            PaletteItem it = _paletteList.SelectedItem as PaletteItem;
            if (it == null && _paletteList.Items.Count > 0) it = _paletteList.Items[0] as PaletteItem;
            if (it == null || it.Run == null) return;
            Action run = it.Run;
            run();
        }

        private void FadeIn(UIElement el)
        {
            if (Perf.LowPower) return;
            el.BeginAnimation(UIElement.OpacityProperty, null);
            el.Opacity = 0;
            DoubleAnimation fade = new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(200)) { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut } };
            Timeline.SetDesiredFrameRate(fade, 45);
            el.BeginAnimation(UIElement.OpacityProperty, fade);
        }

        // ===================== KEYBOARD / LIFECYCLE =====================
        protected override void OnPreviewKeyDown(KeyEventArgs e)
        {
            base.OnPreviewKeyDown(e);
            if (e.Handled) return;
            if (e.Key == Key.K && (Keyboard.Modifiers & ModifierKeys.Control) == ModifierKeys.Control)
            {
                e.Handled = true;
                if (_paletteOverlay.Visibility == Visibility.Visible) ClosePalette(); else OpenPalette();
                return;
            }
            if (_paletteOverlay.Visibility == Visibility.Visible)
            {
                if (e.Key == Key.Escape) { e.Handled = true; ClosePalette(); }
                return;
            }
            if (_zoomOpen)
            {
                if (e.Key == Key.Escape) { e.Handled = true; CloseZoom(); return; }
                if (e.Key == Key.Add || e.Key == Key.OemPlus) { e.Handled = true; ZoomBy(ZoomStep); return; }
                if (e.Key == Key.Subtract || e.Key == Key.OemMinus) { e.Handled = true; ZoomBy(1.0 / ZoomStep); return; }
                if (e.Key == Key.D0 || e.Key == Key.NumPad0) { e.Handled = true; ApplyZoomAnimated(1.0, _zoomCanvas.ActualWidth / 2.0, _zoomCanvas.ActualHeight / 2.0); return; }
                if (e.Key == Key.Left || e.Key == Key.Right || e.Key == Key.Up || e.Key == Key.Down)
                {
                    e.Handled = true;
                    double step = 60, s = _zoomScale.ScaleX;
                    double[] pan = ClampPan(_zoomTranslate.X + (e.Key == Key.Left ? step : e.Key == Key.Right ? -step : 0), _zoomTranslate.Y + (e.Key == Key.Up ? step : e.Key == Key.Down ? -step : 0), s);
                    _zoomTranslate.X = _zoomTx = pan[0]; _zoomTranslate.Y = _zoomTy = pan[1];
                    return;
                }
                return;
            }
            if (e.Key == Key.Escape)
            {
                if (_chatAttachOverlay != null && _chatAttachOverlay.Visibility == Visibility.Visible)
                {
                    e.Handled = true;
                    CloseChatAttachMenu();
                    return;
                }
                if (_chatSettingsOverlay != null && _chatSettingsOverlay.Visibility == Visibility.Visible)
                {
                    e.Handled = true;
                    if (_chatSetConfirm != null && _chatSetConfirm.Visibility == Visibility.Visible) { _chatPendingClear = null; _chatSetConfirm.Visibility = Visibility.Collapsed; }
                    else CloseChatSettings();
                    return;
                }
                if (_accountOverlay.Visibility == Visibility.Visible) { e.Handled = true; _accountOverlay.Visibility = Visibility.Collapsed; return; }
                if (_launchOverlay.Visibility == Visibility.Visible) { e.Handled = true; _vm.HideOverlay(); return; }
            }
            if (e.Key == Key.Enter)
            {
                if (_accountOverlay.Visibility == Visibility.Visible || _launchOverlay.Visibility == Visibility.Visible) return;
                if (_chatSettingsOverlay != null && _chatSettingsOverlay.Visibility == Visibility.Visible) return;
                if (Keyboard.FocusedElement is TextBox) return;
                if (_tab == "home" && _vm.CanPlay) { e.Handled = true; StartLaunch(); }
            }
        }

        private static DoubleAnimation WinAnim(double from, double to, double ms, IEasingFunction ease)
        {
            DoubleAnimation a = new DoubleAnimation(from, to, TimeSpan.FromMilliseconds(ms)) { EasingFunction = ease };
            Timeline.SetDesiredFrameRate(a, 60);
            return a;
        }

        private void EnsureRootTransforms()
        {
            if (_winScale != null) return;
            TransformGroup tg = new TransformGroup();
            _winScale = new ScaleTransform(1, 1);
            _winSlide = new TranslateTransform(0, 0);
            tg.Children.Add(_winScale);
            tg.Children.Add(_winSlide);
            _root.RenderTransformOrigin = new Point(0.5, 0.5);
            _root.RenderTransform = tg;
        }

        private void BeginOpenAnimation()
        {
            if (Perf.LowPower) { BeginAnimation(OpacityProperty, null); Opacity = 1; return; }
            EnsureRootTransforms();
            DoubleAnimation fade = WinAnim(0, 1, 520, new CubicEase { EasingMode = EasingMode.EaseOut });
            BeginAnimation(OpacityProperty, fade);
            _winScaleCur = 0.955;
            _winScale.ScaleX = 0.955; _winScale.ScaleY = 0.955;
            _winSlide.Y = 16;
            QuinticEase soft = new QuinticEase { EasingMode = EasingMode.EaseOut };
            _winScale.BeginAnimation(ScaleTransform.ScaleXProperty, WinAnim(0.955, 1, 700, soft));
            _winScale.BeginAnimation(ScaleTransform.ScaleYProperty, WinAnim(0.955, 1, 700, soft));
            _winSlide.BeginAnimation(TranslateTransform.YProperty, WinAnim(16, 0, 640, new CubicEase { EasingMode = EasingMode.EaseOut }));
        }

        private void AnimateClose()
        {
            EnsureRootTransforms();
            _winScaleCur = _winScale.ScaleX;
            double dur = Perf.LowPower ? 120 : 320;
            CubicEase accel = new CubicEase { EasingMode = EasingMode.EaseIn };
            DoubleAnimation fade = WinAnim(Math.Max(0.0, Math.Min(1.0, Opacity)), 0, dur, accel);
            fade.Completed += (s, e) => Close();
            BeginAnimation(OpacityProperty, fade);
            if (!Perf.LowPower)
            {
                _winScale.BeginAnimation(ScaleTransform.ScaleXProperty, WinAnim(_winScaleCur, 0.965, dur + 30, accel));
                _winScale.BeginAnimation(ScaleTransform.ScaleYProperty, WinAnim(_winScaleCur, 0.965, dur + 30, accel));
                _winSlide.BeginAnimation(TranslateTransform.YProperty, WinAnim(0, 10, dur + 30, accel));
            }
        }

        protected override void OnClosing(System.ComponentModel.CancelEventArgs e)
        {
            if (!_closingAnimated && _initStarted)
            {
                _closingAnimated = true;
                e.Cancel = true;
                if (_updateChipTimer != null) { _updateChipTimer.Stop(); }
                if (_chat != null) { try { _chat.Stop(); } catch { } }
                ChatService.UploadProgress -= OnUploadProgress;
                ChatService.AttachmentFailed -= OnAttachmentFailed;
                SoundService.Shutdown();
                AnimateClose();
                return;
            }
            base.OnClosing(e);
        }

        private bool _initStarted;
        protected override void OnContentRendered(EventArgs e)
        {
            base.OnContentRendered(e);
            if (_initStarted) return;
            _initStarted = true;
            BeginOpenAnimation();
            SoundService.Startup();
            // Сразу при открытии проверяем обновление: окно предложения показываем раньше
            // окна входа в аккаунт и остальных стартовых задач, чтобы его не терять.
            Dispatcher.BeginInvoke(new Action(async () =>
            {
                _vm.NextTip(true);
                BuildSky();
                SetupClock();
                _updateChipTimer = new DispatcherTimer { Interval = TimeSpan.FromMinutes(3) };
                _updateChipTimer.Tick += async (s, ev) => { await CheckUpdatesAsync(true); if (_pendingUpdate != null && (_pendingUpdate.Version ?? "") != _promptedVersion) ShowStartupUpdatePrompt(); };
                _updateChipTimer.Start();
                // Запускаем проверку и одновременно готовим остальное окно, чтобы не задерживать старт.
                Task<bool> updateCheck = CheckForUpdateNowAsync();
                UpdateHome();
                UpdateHomeWidgets();
                UpdateChatBadge();
                SyncChatIdentity();
                bool hasUpdate = false;
                try { hasUpdate = await updateCheck; } catch { hasUpdate = false; }
                if (hasUpdate && _pendingUpdate != null)
                {
                    Toast("Доступно обновление " + _pendingUpdate.Version);
                    ShowStartupUpdatePrompt();
                    if (_closingAnimated) return;
                    if (!_vm.HasAccount) OpenAccounts(false);
                }
                else
                {
                    if (!_vm.HasAccount) OpenAccounts(false);
                    CheckUpdatesAsync(true);
                }
                try { await _vm.InitializeAsync(); } catch { }
                _vm.RefreshStats();
                UpdateHome();
                RefreshVersions();
                UpdateVersionsDetail();
                UpdateSkins();
                UpdateModsList();
                UpdateBuilds();
                SyncSettings();
                UpdateActivity();
                LoadNewsIfNeeded();
                UpdateHomeWidgets();
            }), DispatcherPriority.ApplicationIdle);
        }
    }
}
