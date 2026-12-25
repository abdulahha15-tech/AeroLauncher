using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;

namespace BlueLauncher
{
    public class MainViewModel : INotifyPropertyChanged
    {
        public event PropertyChangedEventHandler PropertyChanged;
        protected void Raise([CallerMemberName] string name = null)
        {
            if (PropertyChanged != null) PropertyChanged(this, new PropertyChangedEventArgs(name));
        }
        protected bool Set<T>(ref T field, T value, [CallerMemberName] string name = null)
        {
            if (EqualityComparer<T>.Default.Equals(field, value)) return false;
            field = value;
            Raise(name);
            return true;
        }

        public LauncherConfig Config { get; private set; }
        public ObservableCollection<VersionEntry> AllVersions { get; private set; }
        public ObservableCollection<VersionEntry> FilteredVersions { get; private set; }
        public ObservableCollection<VersionEntry> QuickVersions { get; private set; }
        public ObservableCollection<VersionEntry> RecentVersions { get; private set; }
        public ObservableCollection<ModItem> Mods { get; private set; }
        public ObservableCollection<string> LaunchLog { get; private set; }
        public ObservableCollection<AccountRow> Accounts { get; private set; }
        public ObservableCollection<BuildItem> Builds { get; private set; }
        public ObservableCollection<CatalogMod> CatalogMods { get; private set; }
        public ObservableCollection<BuildItem> HomeBuilds { get; private set; }
        public ObservableCollection<BuildCard> BuildCards { get; private set; }

        private VersionManifest _manifest;
        private CancellationTokenSource _manifestCts;
        private bool _manifestLoading;
        private Task _manifestTask;
        private readonly HashSet<string> _recentIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private VersionEntry _selectedVersion;
        private VersionEntry _selectedVersionList;

        public MainViewModel()
        {
            Config = ConfigStore.Load();
            AllVersions = new ObservableCollection<VersionEntry>();
            FilteredVersions = new ObservableCollection<VersionEntry>();
            QuickVersions = new ObservableCollection<VersionEntry>();
            RecentVersions = new ObservableCollection<VersionEntry>();
            Mods = new ObservableCollection<ModItem>();
            LaunchLog = new ObservableCollection<string>();
            Accounts = new ObservableCollection<AccountRow>();
            Builds = new ObservableCollection<BuildItem>();
            CatalogMods = new ObservableCollection<CatalogMod>();
            HomeBuilds = new ObservableCollection<BuildItem>();
            BuildCards = new ObservableCollection<BuildCard>();
            HistoryVersions = new ObservableCollection<VersionEntry>();
            _activeAccountName = Config.ActiveAccount ?? "";
            _nickname = string.IsNullOrEmpty(_activeAccountName) && (Config.Nickname ?? "").Length > 0 && Config.Accounts.Count == 0 ? Config.Nickname : (Config.Accounts.Count > 0 ? Config.Nickname ?? "" : "");
            _buildName = "";
            _buildVersion = "";
            _buildFabricLoader = "";
            _buildCountText = "Сборок пока нет";
            _modSearchQuery = "fabric api";
            _modSearchStatus = "Ищем моды для вашей версии…";
            _modSearching = false;
            _modLoaderFilter = "fabric";
            RebuildAccounts();
            _gameDir = Config.GameDir;
            _javaPath = Config.JavaPath ?? "";
            _updateFeedUrl = Config.UpdateFeedUrl ?? "";
            _memoryMb = Config.MemoryMb > 0 ? Config.MemoryMb : 4096;
            _winWidthBox = Config.Width.ToString();
            _winHeightBox = Config.Height.ToString();
            _fullscreen = Config.Fullscreen;
            _jvmArgs = Config.JvmArgs ?? "";
            _minimizeOnLaunch = Config.MinimizeOnLaunch;
            _filter = "all";
            _searchText = "";
            _launchTitle = "Готов к запуску";
            _launchDetail = "";
            _progress = 0;
            _online = false;
            _statusText = "Подготовка лаунчера…";
            _fabricGameVersion = "";
            _fabricLoaderVersion = "";
            _fabricHint = "Версия игры подставится из выбранной версии, версия Fabric — автоматически.";
            _skinStatus = "Скин не выбран";
            _skinInfo = "Поддерживаются файлы 64×64 и 64×32 (PNG).";
            _skinCaption = "Стандартный вид";
            _skinSub = "Предпросмотр скина в лаунчере";
            News = new ObservableCollection<NewsItem>();
            DevNews = new ObservableCollection<DevNewsItem>();
            DevSettings = new DevSettings();
            _devNewsStatus = "Загружаем ленту разработчика…";
            SoundService.Enabled = Config == null || !Config.MuteSounds;
            NewsLoading = true;
            NewsStatus = "Загружаем новости…";
            _newsUpdated = "";
            _newsSource = "";
            _tip = "";
            _lastLaunchText = "";
            Achievements = new ObservableCollection<AchievementItem>();
            RebuildAchievements();
            RefreshNewsState();
        }

        // ==================== News ====================
        public ObservableCollection<NewsItem> News { get; private set; }
        public ObservableCollection<DevNewsItem> DevNews { get; private set; }
        public DevSettings DevSettings { get; private set; }
        private string _devNewsStatus;
        public string DevNewsStatus { get { return _devNewsStatus; } set { Set(ref _devNewsStatus, value ?? ""); } }
        public string DevNewsMetaText { get { return DevNews.Count == 0 ? "лента разработчика" : "от разработчика · " + DevNews.Count; } }
        public string EffectiveFeedUrl
        {
            get
            {
                if (Config != null && !string.IsNullOrWhiteSpace(Config.UpdateFeedUrl)) return Config.UpdateFeedUrl.Trim();
                return UpdateService.DiscoverFeedUrl();
            }
        }
        public bool SoundsEnabled
        {
            get { return Config == null || !Config.MuteSounds; }
            set { if (Config != null && Config.MuteSounds == !value) return; if (Config != null) { Config.MuteSounds = !value; SoundService.Enabled = value; SaveConfig(); Raise("SoundsEnabled"); } }
        }
        private bool _newsLoading;
        public bool NewsLoading
        {
            get { return _newsLoading; }
            set { if (Set(ref _newsLoading, value)) Raise("NewsEmptyVisibility"); }
        }
        private string _newsStatus;
        public string NewsStatus { get { return _newsStatus; } set { Set(ref _newsStatus, value ?? ""); } }
        private string _newsUpdated;
        public string NewsUpdated { get { return _newsUpdated; } set { Set(ref _newsUpdated, value ?? ""); Raise("NewsMetaText"); } }
        private string _newsSource;
        public string NewsSource { get { return _newsSource; } set { Set(ref _newsSource, value ?? ""); Raise("NewsMetaText"); } }
        public string NewsMetaText
        {
            get
            {
                string s = NewsSource;
                if (!string.IsNullOrEmpty(_newsUpdated)) s += (s.Length > 0 ? "  ·  " : "") + "обновлено " + _newsUpdated;
                return s;
            }
        }
        public int NewsCount { get { return News.Count; } }
        public string NewsBadgeText { get { return News.Count.ToString(); } }
        public Visibility NewsEmptyVisibility { get { return (!_newsLoading && News.Count == 0) ? Visibility.Visible : Visibility.Collapsed; } }
        public Visibility NewsListVisibility { get { return News.Count > 0 ? Visibility.Visible : Visibility.Collapsed; } }

        private int _newsGen;

        public async Task RefreshNewsAsync()
        {
            if (_newsLoading && DevNews.Count > 0) return;
            NewsLoading = true;
            DevNewsStatus = "Загружаем ленту разработчика…";
            // Новая загрузка отменяет предыдущую, а устаревший ответ не должен перетирать более свежий.
            int gen = ++_newsGen;
            try
            {
                CancellationTokenSource cts = new CancellationTokenSource(TimeSpan.FromSeconds(14));
                NewsPackage pack = await NewsHub.FetchAsync(EffectiveFeedUrl, cts.Token).ConfigureAwait(false);
                Dispatcher dispatcher = Application.Current != null ? Application.Current.Dispatcher : null;
                Action apply = () =>
                {
                    if (gen != _newsGen) return;
                    DevSettings = pack.Settings ?? new DevSettings();
                    Raise("DevSettings");
                    DevNews.Clear();
                    foreach (DevNewsItem n in pack.Items) DevNews.Add(n);
                    DevNewsStatus = pack.Error.Length > 0 && pack.Items.Count == 0 ? "Лента разработчика недоступна" : (pack.Error.Length > 0 ? "Показана сохранённая лента" : "Актуально · обновлено " + DateTime.Now.ToString("HH:mm"));
                    NewsLoading = false;
                    Raise("DevNewsMetaText"); Raise("DevNewsCount");
                };
                if (dispatcher != null) dispatcher.BeginInvoke(apply); else apply();
            }
            catch (Exception ex)
            {
                Dispatcher dispatcher = Application.Current != null ? Application.Current.Dispatcher : null;
                Action fail = () =>
                {
                    DevNewsStatus = "Лента разработчика недоступна: " + ex.Message;
                    NewsLoading = false;
                };
                if (dispatcher != null) dispatcher.BeginInvoke(fail); else fail();
            }
        }

        private void RefreshNewsState()
        {
            Raise("NewsEmptyVisibility"); Raise("NewsListVisibility"); Raise("NewsCount"); Raise("NewsBadgeText");
        }

        // ==================== Tip of the day ====================
        private static readonly string[] Tips =
        {
            "Нажмите Enter на главной — выбранная версия запустится мгновенно.",
            "Ctrl+K открывает быструю палитру команд: версии, вкладки, аккаунты.",
            "Экономный режим включается флагом --low-power и экономит батарею в дороге.",
            "Скин 64×64 можно загрузить PNG-файлом во вкладке «Скины» или найти по нику.",
            "Моды ставятся в один клик из каталога Modrinth — нужна версия Fabric.",
            "Сборка — это имя, версия и Fabric в одном месте: создайте её во вкладке «Сборки».",
            "Если игра тормозит, попробуйте 4096 МБ ОЗУ и полноэкранный режим.",
            "Журналы игр лежат в папке Logs — кнопка «Журналы» в настройках откроет её.",
            "Первый запуск новой версии скачает все библиотеки — дальше запуск идёт с диска.",
            "Быстрый выбор на главной показывает последние версии, с которыми вы работали."
        };
        private string _tip;
        public string Tip
        {
            get { return _tip; }
            set { Set(ref _tip, value ?? ""); }
        }
        public void NextTip(bool silent)
        {
            Random rnd = new Random(DateTime.Now.Millisecond + Environment.TickCount);
            string t = Tips[rnd.Next(Tips.Length)];
            if (t == _tip && Tips.Length > 1) t = Tips[(Array.IndexOf(Tips, t) + 1) % Tips.Length];
            Tip = t;
        }

        // ==================== Activity / stats ====================
        private string _lastLaunchText;
        public string LastLaunchText { get { return _lastLaunchText; } set { Set(ref _lastLaunchText, value ?? ""); } }
        public int LaunchCount { get { return Config != null ? Config.LaunchCount : 0; } }
        public string LaunchCountText { get { return LaunchCount + (LaunchCount == 1 ? " раз" : " раза"); } }
        public ObservableCollection<AchievementItem> Achievements { get; private set; }
        public string AchievementsCountText
        {
            get { return Achievements.Count(a => a.Unlocked) + " из " + Achievements.Count; }
        }
        public int InstalledVersionsCount
        {
            get { return AllVersions.Count(v => v.IsInstalled) + Config.VersionHistory.Count; }
        }

        public void RebuildAchievements()
        {
            if (Achievements == null) return;
            List<bool> st = new List<bool>();
            st.Add(HasAccount);
            st.Add(Config.Accounts != null && Config.Accounts.Count > 1);
            st.Add(Config.VersionHistory != null && Config.VersionHistory.Count > 0);
            st.Add(Config.VersionHistory != null && Config.VersionHistory.Count > 2);
            st.Add(Config.LaunchCount > 0);
            st.Add(Config.LaunchCount >= 10);
            st.Add(Config.Builds != null && Config.Builds.Count > 0);
            st.Add(Mods != null && Mods.Count > 0);
            st.Add(SkinPreview != null);
            st.Add((_jvmArgs ?? "").Trim().Length > 0 || Config.Width != 925 || Config.Height != 530);
            string[] titles = { "Первый вход", "Друзья рядом", "Выбор версии", "Искатель версий", "Поехали!", "Постоянный клиент", "Свой уголок", "Модник", "Стильный вид", "Тонкая настройка" };
            string[] desc =
            {
                "Создать офлайн-аккаунт",
                "Добавить второй аккаунт",
                "Выбрать первую версию",
                "Попробовать три разные версии",
                "Запустить Minecraft в первый раз",
                "Запустить игру десять раз",
                "Создать первую сборку",
                "Установить хотя бы один мод",
                "Выбрать или найти скин",
                "Сохранить свои JVM-аргументы"
            };
            for (int i = 0; i < titles.Length; i++)
            {
                if (i < Achievements.Count)
                {
                    Achievements[i].Unlocked = st[i];
                    Achievements[i].Title = titles[i];
                    Achievements[i].Description = desc[i];
                }
                else Achievements.Add(new AchievementItem { Title = titles[i], Description = desc[i], Unlocked = st[i] });
            }
            Raise("AchievementsCountText");
        }
        public void RefreshStats()
        {
            try
            {
                if (string.IsNullOrEmpty(Config.LastLaunch)) LastLaunchText = "Вы ещё не запускали игру — самое время начать.";
                else
                {
                    DateTime t;
                    if (DateTime.TryParse(Config.LastLaunch, out t)) LastLaunchText = "Последний запуск: " + t.ToString("dd.MM.yyyy HH:mm") + "  ·  всего " + LaunchCountText;
                    else LastLaunchText = "Всего запусков: " + LaunchCountText;
                }
            }
            catch { }
            RebuildAchievements();
        }

        // ==================== Accounts ====================
        private string _nickname;
        public string Nickname
        {
            get { return _nickname; }
            set
            {
                string v = value ?? "";
                if (v.Length > 16) v = v.Substring(0, 16);
                if (Set(ref _nickname, v))
                {
                    SyncConfig();
                    Raise("NickHint");
                    Raise("CanPlay");
                    Raise("HeroSettingsText");
                    Raise("HasAccount");
                    Raise("AccountSummary");
                    Raise("AccountEmptyVisible");
                }
            }
        }
        public bool NicknameValid
        {
            get
            {
                string n = (_nickname ?? "").Trim();
                if (n.Length < 3 || n.Length > 16) return false;
                foreach (char c in n)
                {
                    bool ok = (c >= 'a' && c <= 'z') || (c >= 'A' && c <= 'Z') || (c >= '0' && c <= '9') || c == '_';
                    if (!ok) return false;
                }
                return true;
            }
        }
        public string NickHint
        {
            get { return NicknameValid ? "Ник корректен — можно играть" : "3–16 символов: латиница, цифры и «_»"; }
        }
        public static bool IsValidNick(string n)
        {
            n = (n ?? "").Trim();
            if (n.Length < 3 || n.Length > 16) return false;
            foreach (char c in n)
            {
                bool ok = (c >= 'a' && c <= 'z') || (c >= 'A' && c <= 'Z') || (c >= '0' && c <= '9') || c == '_';
                if (!ok) return false;
            }
            return true;
        }

        private string _activeAccountName;
        public string ActiveAccountName
        {
            get { return _activeAccountName ?? ""; }
            set { if (Set(ref _activeAccountName, value ?? "")) SyncConfig(); }
        }
        public bool HasAccount { get { return Config.Accounts != null && Config.Accounts.Count > 0 && !string.IsNullOrEmpty(ActiveAccountName); } }
        public string AccountSummary { get { return HasAccount ? ActiveAccountName : "нет аккаунта"; } }
        public bool AccountEmptyVisible { get { return !HasAccount; } }

        public void RebuildAccounts()
        {
            Accounts.Clear();
            foreach (Account a in Config.Accounts)
            {
                Accounts.Add(new AccountRow { Name = a.Name, IsActive = string.Equals(a.Name, ActiveAccountName, StringComparison.OrdinalIgnoreCase), Created = a.Created ?? "", Licensed = a.IsLicensed });
            }
            Raise("HasAccount");
            Raise("AccountSummary");
            Raise("AccountEmptyVisible");
            Raise("CanPlay");
            Raise("AccountsEmptyVisible");
        }

        public bool AccountsEmptyVisible { get { return Accounts.Count == 0; } }

        public bool CreateAccount(string name)
        {
            name = (name ?? "").Trim();
            if (!IsValidNick(name)) return false;
            if (Config.Accounts.Exists(a => string.Equals(a.Name, name, StringComparison.OrdinalIgnoreCase)))
                return SelectAccount(name);
            Account acc = new Account { Name = name, Kind = "offline", Created = DateTime.Now.ToString("dd.MM.yyyy") };
            Config.Accounts.Add(acc);
            ActiveAccountName = name;
            Nickname = name;
            RebuildAccounts();
            SaveConfig();
            return true;
        }

        /// <summary>Добавляет (или обновляет) аккаунт, вошедший по лицензии Microsoft.</summary>
        public void AddLicensedAccount(Account acc)
        {
            if (acc == null || string.IsNullOrWhiteSpace(acc.Name)) return;
            Account existing = Config.Accounts.Find(a => (a.Uuid ?? "").Length > 0 && string.Equals(a.Uuid, acc.Uuid, StringComparison.OrdinalIgnoreCase))
                ?? Config.Accounts.Find(a => string.Equals(a.Name, acc.Name, StringComparison.OrdinalIgnoreCase) && a.IsLicensed);
            if (existing != null)
            {
                existing.Name = acc.Name;
                existing.Kind = "licensed";
                existing.Uuid = acc.Uuid;
                existing.AccessToken = acc.AccessToken;
                existing.RefreshToken = acc.RefreshToken;
                existing.Created = acc.Created;
                acc = existing;
            }
            else Config.Accounts.Add(acc);
            ActiveAccountName = acc.Name;
            Nickname = acc.Name;
            RebuildAccounts();
            SaveConfig();
        }

        public Account ActiveAccountObject
        {
            get
            {
                if (Config == null || Config.Accounts == null) return null;
                return Config.Accounts.Find(a => string.Equals(a.Name, ActiveAccountName, StringComparison.OrdinalIgnoreCase));
            }
        }

        public bool SelectAccount(string name)
        {
            Account acc = Config.Accounts.Find(a => string.Equals(a.Name, name, StringComparison.OrdinalIgnoreCase));
            if (acc == null) return false;
            ActiveAccountName = acc.Name;
            Nickname = acc.Name;
            RebuildAccounts();
            SaveConfig();
            return true;
        }

        public bool DeleteAccount(string name)
        {
            Account acc = Config.Accounts.Find(a => string.Equals(a.Name, name, StringComparison.OrdinalIgnoreCase));
            if (acc == null) return false;
            Config.Accounts.Remove(acc);
            if (string.Equals(ActiveAccountName, acc.Name, StringComparison.OrdinalIgnoreCase))
            {
                ActiveAccountName = Config.Accounts.Count > 0 ? Config.Accounts[0].Name : "";
                Nickname = ActiveAccountName;
            }
            RebuildAccounts();
            SaveConfig();
            return true;
        }

        // ==================== Settings ====================
        private string _gameDir;
        public string GameDir
        {
            get { return _gameDir; }
            set { if (Set(ref _gameDir, value ?? "")) { SyncConfig(); } }
        }

        public string GameDirValidated
        {
            get
            {
                string dir = string.IsNullOrWhiteSpace(_gameDir) ? ConfigStore.DefaultGameDir : _gameDir.Trim();
                try { return Path.GetFullPath(dir); } catch { return ConfigStore.DefaultGameDir; }
            }
        }

        public string EffectiveGameDir
        {
            get { return string.IsNullOrWhiteSpace(_gameDir) ? ConfigStore.DefaultGameDir : _gameDir.Trim(); }
        }

        private string _javaPath;
        public string JavaPath
        {
            get { return _javaPath; }
            set { if (Set(ref _javaPath, value ?? "")) { SyncConfig(); Raise("HeroSettingsText"); Raise("JavaPathDisplay"); } }
        }
        public string JavaPathDisplay
        {
            get { return string.IsNullOrWhiteSpace(_javaPath) ? "Автоматически" : _javaPath; }
        }

        private int _memoryMb;
        public int MemoryMb
        {
            get { return _memoryMb; }
            set
            {
                int v = Math.Max(0, Math.Min(32768, value));
                if (Set(ref _memoryMb, v))
                {
                    SyncConfig();
                    Raise("MemoryText");
                    Raise("RamHint");
                    Raise("HeroSettingsText");
                }
            }
        }
        public string MemoryText { get { return _memoryMb + " МБ"; } }
        public string RamHint
        {
            get
            {
                if (_memoryMb < 2048) return "Для старых версий этого может хватить, но для 1.18+ лучше 4096 МБ.";
                if (_memoryMb >= 8192) return "Много памяти — подходит для тяжёлых модпаков и шейдеров.";
                return "Хороший выбор для свежих версий и умеренного количества модов.";
            }
        }

        private string _winWidthBox;
        public string WinWidthBox
        {
            get { return _winWidthBox; }
            set { if (Set(ref _winWidthBox, value ?? "")) { SyncConfig(); Raise("HeroSettingsText"); } }
        }
        private string _winHeightBox;
        public string WinHeightBox
        {
            get { return _winHeightBox; }
            set { if (Set(ref _winHeightBox, value ?? "")) { SyncConfig(); Raise("HeroSettingsText"); } }
        }

        private bool _fullscreen;
        public bool Fullscreen
        {
            get { return _fullscreen; }
            set { if (Set(ref _fullscreen, value)) { SyncConfig(); Raise("HeroSettingsText"); } }
        }

        private string _jvmArgs;
        public string JvmArgs
        {
            get { return _jvmArgs; }
            set { if (Set(ref _jvmArgs, value ?? "")) SyncConfig(); }
        }

        private bool _minimizeOnLaunch;
        public bool MinimizeOnLaunch
        {
            get { return _minimizeOnLaunch; }
            set { if (Set(ref _minimizeOnLaunch, value)) SyncConfig(); }
        }

        private string _updateFeedUrl;
        public string UpdateFeedUrl
        {
            get { return _updateFeedUrl; }
            set { if (Set(ref _updateFeedUrl, value ?? "")) SyncConfig(); }
        }

        public string HeroSettingsText
        {
            get
            {
                int w, h;
                int.TryParse((_winWidthBox ?? "").Trim(), out w);
                int.TryParse((_winHeightBox ?? "").Trim(), out h);
                if (w <= 0) w = 925;
                if (h <= 0) h = 530;
                return (_fullscreen ? "Полный экран" : "Окно " + w + "×" + h) + "  ·  " + _memoryMb + " МБ ОЗУ  ·  " + (string.IsNullOrWhiteSpace(_javaPath) ? "Java автоматически" : "своя Java");
            }
        }

        // ==================== Skin ====================
        private ImageSource _skinPreview;
        public ImageSource SkinPreview { get { return _skinPreview; } set { if (Set(ref _skinPreview, value)) { } } }
        private ImageSource _skinFace;
        public ImageSource SkinFace { get { return _skinFace; } set { if (Set(ref _skinFace, value)) { } } }
        private string _skinStatus;
        public string SkinStatus { get { return _skinStatus; } set { Set(ref _skinStatus, value ?? ""); } }
        private string _skinInfo;
        public string SkinInfo { get { return _skinInfo; } set { Set(ref _skinInfo, value ?? ""); } }
        private string _skinCaption;
        public string SkinCaption { get { return _skinCaption; } set { Set(ref _skinCaption, value ?? ""); } }
        private string _skinSub;
        public string SkinSub { get { return _skinSub; } set { Set(ref _skinSub, value ?? ""); } }

        // ==================== Fabric ====================
        private string _fabricGameVersion;
        public string FabricGameVersion
        {
            get { return _fabricGameVersion; }
            set { if (Set(ref _fabricGameVersion, value ?? "")) { } }
        }
        private string _fabricLoaderVersion;
        public string FabricLoaderVersion
        {
            get { return _fabricLoaderVersion; }
            set { if (Set(ref _fabricLoaderVersion, value ?? "")) { } }
        }
        private string _fabricHint;
        public string FabricHint { get { return _fabricHint; } set { Set(ref _fabricHint, value ?? ""); } }

        // ==================== Filter ====================
        private string _filter;
        public string Filter
        {
            get { return _filter; }
            set { if (Set(ref _filter, value)) { ApplyFilter(); Raise("FilterAllActive"); Raise("FilterReleaseActive"); Raise("FilterSnapshotActive"); Raise("FilterFabricActive"); Raise("FilterLocalActive"); } }
        }
        public string FilterAllActive { get { return _filter == "all" ? "active" : null; } }
        public string FilterReleaseActive { get { return _filter == "release" ? "active" : null; } }
        public string FilterSnapshotActive { get { return _filter == "snapshot" ? "active" : null; } }
        public string FilterFabricActive { get { return _filter == "fabric" ? "active" : null; } }
        public string FilterLocalActive { get { return _filter == "local" ? "active" : null; } }

        private string _searchText;
        public string SearchText
        {
            get { return _searchText; }
            set { if (Set(ref _searchText, value ?? "")) ApplyFilter(); }
        }

        // ==================== State ====================
        private bool _isBusy;
        public bool IsBusy
        {
            get { return _isBusy; }
            set { if (Set(ref _isBusy, value)) { Raise("CanPlay"); Raise("CanInstallFabric"); Raise("SelectedVersionFabricButtonEnabled"); } }
        }
        public bool CanPlay { get { return !_isBusy && _selectedVersion != null && HasAccount; } }
        public bool CanInstallFabric { get { return !_isBusy; } }

        private string _launchTitle;
        public string LaunchTitle { get { return _launchTitle; } set { Set(ref _launchTitle, value ?? ""); } }
        private string _launchDetail;
        public string LaunchDetail { get { return _launchDetail ?? ""; } set { Set(ref _launchDetail, value ?? ""); } }
        private double _progress;
        public double Progress { get { return _progress; } set { Set(ref _progress, value); Raise("ProgressText"); } }
        public string ProgressText { get { return ((int)_progress) + "%"; } }

        private bool _online;
        public bool Online { get { return _online; } set { Set(ref _online, value); Raise("StatusBrush"); } }
        public Brush StatusBrush { get { return Palette.Brush(_online ? "#3DDC97" : "#FFC857"); } }
        private string _statusText;
        public string StatusText { get { return _statusText; } set { Set(ref _statusText, value ?? ""); } }

        private string _selectedTab;
        public string SelectedTab { get { return _selectedTab; } set { if (Set(ref _selectedTab, value)) { } } }

        // ==================== Versions ====================
        public VersionEntry SelectedVersion
        {
            get { return _selectedVersion; }
            set
            {
                VersionEntry prev = _selectedVersion;
                if (!Set(ref _selectedVersion, value, "SelectedVersion")) return;
                if (prev != null && _selectedVersionList == prev) _selectedVersionList = value;
                Raise("SelectedVersionId"); Raise("SelectedVersionMeta"); Raise("SelectedVersionDescription");
                Raise("SelectedVersionJava"); Raise("SelectedVersionStateShort"); Raise("SelectedVersionFabricText");
                Raise("SelectedVersionFabricButtonText"); Raise("SelectedVersionFabricButtonEnabled");
                Raise("CanPlay"); Raise("SelectedVersionInstalledText");
                Raise("SelectedVersionTypeLabel"); Raise("SelectedVersionDateText");
                if (value != null)
                {
                    Config.LastVersion = value.Id;
                    if (Config.VersionHistory == null) Config.VersionHistory = new List<string>();
                    Config.VersionHistory.RemoveAll(x => string.Equals(x, value.Id, StringComparison.OrdinalIgnoreCase));
                    Config.VersionHistory.Insert(0, value.Id);
                    if (Config.VersionHistory.Count > 20) Config.VersionHistory.RemoveRange(20, Config.VersionHistory.Count - 20);
                    SaveConfigThrottled();
                    RefreshMods();
                    Raise("ModTargetText");
                    if (string.IsNullOrWhiteSpace(_fabricGameVersion) || _fabricGameVersion == "—")
                    {
                        _fabricGameVersion = BaseVersionId(value.Id);
                        Raise("FabricGameVersion");
                    }
                }
            }
        }
        public VersionEntry SelectedVersionList
        {
            get { return _selectedVersionList; }
            set { if (Set(ref _selectedVersionList, value) && value != null && value != _selectedVersion) SelectedVersion = value; }
        }
        public string SelectedVersionId { get { return _selectedVersion != null ? _selectedVersion.Id : "Выберите версию"; } }
        public string SelectedVersionMeta { get { return _selectedVersion != null ? _selectedVersion.MetaText : "Каталог версий пуст"; } }
        public string SelectedVersionTypeLabel { get { return _selectedVersion != null ? _selectedVersion.TypeLabel : "—"; } }
        public string SelectedVersionDateText { get { return _selectedVersion != null ? _selectedVersion.DateText : "—"; } }
        public string SelectedVersionInstalledText
        {
            get
            {
                if (_selectedVersion == null) return "";
                return _selectedVersion.IsInstalled ? "Версия установлена в папке игры" : "Будет загружена при первом запуске";
            }
        }
        public string SelectedVersionDescription
        {
            get
            {
                if (_selectedVersion == null) return "";
                if (_selectedVersion.IsFabric) return "Модовая сборка Fabric для Minecraft " + BaseVersionId(_selectedVersion.Id) + ". Управляйте модами в разделе «Моды» и запускайте игру кнопкой «Играть».";
                switch (_selectedVersion.Type)
                {
                    case "release": return "Стабильный официальный релиз Minecraft Java Edition. Подходит для обычной игры и большинства серверов.";
                    case "snapshot": return "Экспериментальный снимок из ветки разработки. Знакомит с будущими функциями, но может быть нестабилен.";
                    case "old_beta":
                    case "old_alpha": return "Архивная версия ранних этапов Minecraft. Запускается с Java 8 и старым форматом аргументов.";
                    default: return _selectedVersion.IsLocal ? "Локальный профиль версии, найденный в папке игры." : "Официальная сборка из каталога версий Minecraft.";
                }
            }
        }
        public string SelectedVersionJava
        {
            get
            {
                if (_selectedVersion == null) return "—";
                if (_selectedVersion.IsFabric) return "Java 17 / 21 (авто)";
                if (_selectedVersion.Type == "old_beta" || _selectedVersion.Type == "old_alpha") return "Java 8";
                if (CompareMcVersion(_selectedVersion.Id, "1.20.5") >= 0) return "Java 21";
                if (CompareMcVersion(_selectedVersion.Id, "1.18") >= 0) return "Java 17";
                if (CompareMcVersion(_selectedVersion.Id, "1.17") >= 0) return "Java 16+";
                return "Java 8";
            }
        }
        public string SelectedVersionStateShort
        {
            get
            {
                if (_selectedVersion == null) return "—";
                if (_selectedVersion.IsFabric) return "Fabric готов к игре";
                return _selectedVersion.IsInstalled ? "Установлена" : "Доступна в каталоге";
            }
        }
        public string SelectedVersionFabricText
        {
            get
            {
                if (_selectedVersion == null) return "";
                if (_selectedVersion.IsFabric) return "Профиль готов: " + _selectedVersion.Id;
                return "Установить Fabric для " + BaseVersionId(_selectedVersion.Id);
            }
        }
        public string SelectedVersionFabricButtonText
        {
            get
            {
                if (_selectedVersion == null) return "Установить";
                if (_selectedVersion.IsFabric) return "Открыть моды";
                return "Установить";
            }
        }
        public bool SelectedVersionFabricButtonEnabled { get { return !_isBusy && _selectedVersion != null; } }

        public static string BaseVersionId(string id)
        {
            if (string.IsNullOrEmpty(id)) return "";
            const string prefix = "fabric-loader-";
            if (!id.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)) return id;
            string rest = id.Substring(prefix.Length);
            int dash = rest.IndexOf('-');
            return dash < 0 ? rest : rest.Substring(dash + 1);
        }

        private static int CompareMcVersion(string a, string b)
        {
            try
            {
                string[] pa = a.Split('-')[0].Split('.');
                string[] pb = b.Split('-')[0].Split('.');
                int n = Math.Max(pa.Length, pb.Length);
                for (int i = 0; i < n; i++)
                {
                    int va = i < pa.Length ? int.Parse(pa[i]) : 0;
                    int vb = i < pb.Length ? int.Parse(pb[i]) : 0;
                    if (va != vb) return va.CompareTo(vb);
                }
                bool aPre = a.IndexOf('-') >= 0;
                bool bPre = b.IndexOf('-') >= 0;
                if (aPre == bPre) return string.Compare(a, b, StringComparison.OrdinalIgnoreCase);
                return aPre ? -1 : 1;
            }
            catch { return string.Compare(a, b, StringComparison.OrdinalIgnoreCase); }
        }

        public string ResultsCountText { get { return FilteredVersions.Count + " версий"; } }

        // ==================== History / Recents ====================
        public ObservableCollection<VersionEntry> HistoryVersions { get; private set; }
        public bool HistoryEmptyVisible { get { return HistoryVersions.Count == 0; } }
        public bool HistoryVisible { get { return HistoryVersions.Count > 0; } }

        public void RefreshHistory()
        {
            if (HistoryVersions == null) HistoryVersions = new ObservableCollection<VersionEntry>();
            HistoryVersions.Clear();
            HashSet<string> seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (Config.VersionHistory != null)
            {
                foreach (string id in Config.VersionHistory)
                {
                    if (seen.Contains(id)) continue;
                    VersionEntry v = AllVersions.FirstOrDefault(x => x.Id.Equals(id, StringComparison.OrdinalIgnoreCase));
                    if (v != null) { HistoryVersions.Add(v); seen.Add(id); }
                }
            }
            Raise("HistoryEmptyVisible");
            Raise("HistoryVisible");
        }

        public void ClearHistory()
        {
            Config.VersionHistory.Clear();
            RefreshHistory();
            SaveConfig();
        }

        private void SyncConfig()
        {
            if (Config == null) return;
            Config.Nickname = _nickname ?? "";
            Config.ActiveAccount = _activeAccountName ?? "";
            Config.GameDir = EffectiveGameDir;
            Config.JavaPath = _javaPath ?? "";
            Config.UpdateFeedUrl = (_updateFeedUrl ?? "").Trim();
            Config.MemoryMb = _memoryMb;
            int w, h;
            if (int.TryParse((_winWidthBox ?? "").Trim(), out w) && w >= 320 && w <= 7680) Config.Width = w;
            if (int.TryParse((_winHeightBox ?? "").Trim(), out h) && h >= 240 && h <= 4320) Config.Height = h;
            Config.Fullscreen = _fullscreen;
            Config.JvmArgs = _jvmArgs ?? "";
            Config.MinimizeOnLaunch = _minimizeOnLaunch;
        }

        private DateTime _lastConfigSave = DateTime.MinValue;

        public void SaveConfig()
        {
            SyncConfig();
            try { ConfigStore.Save(Config); _lastConfigSave = DateTime.UtcNow; }
            catch (Exception ex) { AppendLog("Не удалось сохранить настройки: " + ex.Message); }
        }

        /// <summary>Частые мелкие изменения (выбор версии) сохраняем не чаще раза в 2 секунды.</summary>
        private void SaveConfigThrottled()
        {
            if ((DateTime.UtcNow - _lastConfigSave).TotalSeconds < 2) return;
            SaveConfig();
        }

        // ==================== Init ====================
        public async Task InitializeAsync()
        {
            RefreshInstalled();
            RebuildBuilds();
            await RefreshManifestAsync();
        }

        // ==================== Builds ====================
        private string _buildName;
        public string BuildName { get { return _buildName; } set { Set(ref _buildName, value ?? ""); } }
        private string _buildVersion;
        public string BuildVersion { get { return _buildVersion; } set { if (Set(ref _buildVersion, value ?? "")) Raise("BuildVersionHint"); } }
        private string _buildFabricLoader;
        public string BuildFabricLoader { get { return _buildFabricLoader; } set { Set(ref _buildFabricLoader, value ?? ""); } }
        private string _buildCountText;
        public string BuildCountText { get { return _buildCountText; } set { Set(ref _buildCountText, value ?? ""); } }
        public bool BuildsEmptyVisible { get { return Builds.Count == 0; } }
        public string BuildVersionHint
        {
            get
            {
                if (string.IsNullOrWhiteSpace(_buildVersion)) return "Например: 1.21.1 или 1.20.1";
                if (_manifest != null && !_manifest.Versions.Any(v => v.Id == _buildVersion.Trim()))
                    return "Такой версии нет в каталоге — проверьте написание";
                return "Версия найдена в каталоге Mojang";
            }
        }

        public void RebuildBuilds()
        {
            Builds.Clear();
            BuildCards.Clear();
            foreach (BuildItem b in Config.Builds)
            {
                Builds.Add(b);
                BuildCard card = new BuildCard { Name = b.Name, VersionId = b.VersionId, Kind = b.Kind, Created = b.Created, IconPath = b.IconPath };
                string modsDir = ModService.ModsDir(EffectiveGameDir, b.VersionId);
                int modCount = 0;
                try { if (Directory.Exists(modsDir)) modCount = Directory.GetFiles(modsDir, "*.jar").Length; } catch { }
                switch (b.Kind)
                {
                    case "fabric": card.Description = "Готово для модов Fabric. Оцените сборку и играйте!"; break;
                    case "forge": card.Description = "Сборка с загрузчиком Forge"; break;
                    default: card.Description = "Официальные ванильные версии Minecraft"; break;
                }
                card.FooterText = (modCount > 0 ? modCount + " мод(ов)  ·  " : "модов нет  ·  ") + (string.IsNullOrEmpty(b.Created) ? "" : "создана " + b.Created);
                BuildCards.Add(card);
            }
            HomeBuilds.Clear();
            foreach (BuildItem b in Config.Builds.Take(4)) HomeBuilds.Add(b);
            _buildCountText = Config.Builds.Count == 0 ? "Сборок пока нет" : "Сборок: " + Config.Builds.Count;
            Raise("BuildCountText");
            Raise("BuildsEmptyVisible");
        }

        public void DeleteBuild(BuildItem b)
        {
            if (b == null) return;
            Config.Builds.Remove(b);
            if (string.Equals(Config.ActiveBuild, b.Name, StringComparison.OrdinalIgnoreCase)) Config.ActiveBuild = "";
            RebuildBuilds();
            SaveConfig();
        }

        public bool CreateBuild(string name, string versionId, string kind, out string error)
        {
            error = null;
            name = (name ?? "").Trim();
            versionId = (versionId ?? "").Trim();
            if (kind == "fabric" || kind == "forge" || kind == "neoforge" || kind == "quilt" || kind == "optifine") { }
            else kind = "vanilla";
            if (name.Length < 2 || name.Length > 28)
            {
                error = "Название сборки: от 2 до 28 символов.";
                return false;
            }
            if (Config.Builds.Exists(b => string.Equals(b.Name, name, StringComparison.OrdinalIgnoreCase)))
            {
                error = "Сборка с таким названием уже существует.";
                return false;
            }
            if (string.IsNullOrEmpty(versionId))
            {
                error = "Укажите версию Minecraft для сборки.";
                return false;
            }
            VersionEntry entry = AllVersions.FirstOrDefault(v => v.Id.Equals(versionId, StringComparison.OrdinalIgnoreCase));
            if (entry == null)
            {
                error = "Версия «" + versionId + "» не найдена в каталоге Minecraft.";
                return false;
            }
            if (kind == "fabric")
            {
                VersionEntry fab = AllVersions.FirstOrDefault(v => v.IsFabric && v.Id.EndsWith("-" + entry.Id, StringComparison.OrdinalIgnoreCase));
                if (fab != null) entry = fab;
            }
            BuildItem item = new BuildItem
            {
                Name = name,
                VersionId = entry.Id,
                Kind = kind,
                Created = DateTime.Now.ToString("dd.MM.yyyy")
            };
            Config.Builds.Insert(0, item);
            Config.ActiveBuild = item.Name;
            RebuildBuilds();
            SaveConfig();
            return true;
        }

        public bool RenameBuild(BuildItem b, string newName, out string error)
        {
            error = null;
            if (b == null) { error = "Сборка не выбрана."; return false; }
            newName = (newName ?? "").Trim();
            if (newName.Length < 2 || newName.Length > 28) { error = "Название сборки: от 2 до 28 символов."; return false; }
            if (Config.Builds.Exists(x => !ReferenceEquals(x, b) && string.Equals(x.Name, newName, StringComparison.OrdinalIgnoreCase))) { error = "Сборка с таким названием уже существует."; return false; }
            string old = b.Name;
            b.Name = newName;
            if (string.Equals(Config.ActiveBuild, old, StringComparison.OrdinalIgnoreCase)) Config.ActiveBuild = newName;
            RebuildBuilds();
            SaveConfig();
            return true;
        }

        // ==================== Mod catalog ====================
        private string _modSearchQuery;
        public string ModSearchQuery { get { return _modSearchQuery; } set { if (Set(ref _modSearchQuery, value ?? "")) { } } }
        private string _modSearchStatus;
        public string ModSearchStatus { get { return _modSearchStatus; } set { Set(ref _modSearchStatus, value ?? ""); } }
        private bool _modSearching;
        public bool ModSearching { get { return _modSearching; } set { if (Set(ref _modSearching, value)) Raise("ModCatalogEmptyVisible"); } }
        private string _modLoaderFilter;
        public string ModLoaderFilter { get { return _modLoaderFilter; } set { if (Set(ref _modLoaderFilter, value ?? "fabric")) Raise("ModTargetText"); } }
        private string _modCatalogVersion;
        public string ModCatalogVersion { get { return _modCatalogVersion; } set { if (Set(ref _modCatalogVersion, value ?? "")) Raise("ModTargetText"); } }
        private string _modCatalogType = "mod";
        /// <summary>Тип каталога: "mod" — моды, "resourcepack" — ресурспаки.</summary>
        public string ModCatalogType
        {
            get { return _modCatalogType; }
            set { if (Set(ref _modCatalogType, string.Equals(value, "resourcepack", StringComparison.OrdinalIgnoreCase) ? "resourcepack" : "mod")) { Raise("ModTargetText"); Raise("ModCatalogTypeLabel"); } }
        }
        public bool ModCatalogIsResourcePack { get { return string.Equals(_modCatalogType, "resourcepack", StringComparison.OrdinalIgnoreCase); } }
        public string ModCatalogTypeLabel { get { return ModCatalogIsResourcePack ? "Ресурспак" : "Мод"; } }
        public static readonly string[] ModCatalogTypeKeys = { "mod", "resourcepack" };
        public static readonly string[] ModCatalogTypeNames = { "Моды", "Ресурспаки" };
        public static readonly string[] ModLoaderKeys = { "fabric", "forge", "neoforge", "quilt", "optifine" };
        public static readonly string[] ModLoaderNames = { "Fabric", "Forge", "NeoForge", "Quilt", "OptiFine" };
        public static readonly string[] ModVersionPresets = { "1.21.11", "1.21.1", "1.20.1", "1.20.2", "1.19.2", "1.18.2", "1.16.5", "1.12.2" };
        public bool ModCatalogEmptyVisible { get { return CatalogMods.Count == 0 && !_modSearching; } }
        public bool ModCatalogVisible { get { return CatalogMods.Count > 0; } }
        public string ModTargetText
        {
            get
            {
                string baseId = !string.IsNullOrWhiteSpace(_modCatalogVersion) ? _modCatalogVersion : BaseVersionId(_selectedVersion != null ? _selectedVersion.Id : "");
                if (ModCatalogIsResourcePack) return "Ресурспаки  ·  Minecraft " + (string.IsNullOrEmpty(baseId) ? "—" : baseId);
                string loader = _modLoaderFilter ?? "fabric";
                return (loader.Length > 0 ? loader.Substring(0, 1).ToUpperInvariant() + loader.Substring(1) : "Fabric") + "  ·  Minecraft " + (string.IsNullOrEmpty(baseId) ? "—" : baseId);
            }
        }

        private CancellationTokenSource _modSearchCts;
        public async Task SearchModsAsync(string query)
        {
            if (_modSearchCts != null) { try { _modSearchCts.Cancel(); } catch { } }
            CancellationTokenSource mine = new CancellationTokenSource();
            _modSearchCts = mine;
            CancellationToken ct = mine.Token;
            ModSearching = true;
            bool resourcePack = ModCatalogIsResourcePack;
            ModSearchStatus = resourcePack ? "Ищем ресурспаки на Modrinth…" : "Ищем моды на Modrinth…";
            string baseId = !string.IsNullOrWhiteSpace(_modCatalogVersion) ? _modCatalogVersion.Trim() : BaseVersionId(_selectedVersion != null ? _selectedVersion.Id : "");
            string loader = string.IsNullOrEmpty(_modLoaderFilter) ? "fabric" : _modLoaderFilter;
            string modsDir = _selectedVersion != null ? ModService.ModsDir(EffectiveGameDir, _selectedVersion.Id) : "";
            string packsDir = ModService.ResourcePacksDir(EffectiveGameDir);
            List<CatalogMod> partners = resourcePack ? new List<CatalogMod>() : PartnerMods.For(loader, baseId);
            try
            {
                if (!resourcePack && loader == "optifine")
                {
                    CatalogMods.Clear();
                    ModSearchStatus = "OptiFine не поддерживает сторонние моды — это патч. Выберите Fabric, Forge, NeoForge или Quilt, а OptiFine можно добавить в сборку отдельно.";
                    Raise("ModCatalogEmptyVisible");
                    Raise("ModCatalogVisible");
                    return;
                }
                List<CatalogMod> found;
                string modrinthError = null;
                try
                {
                    found = await ModrinthService.SearchAsync(query, loader, baseId, ct, resourcePack ? "resourcepack" : "mod");
                }
                catch (OperationCanceledException) { throw; }
                catch (Exception ex)
                {
                    // Если Modrinth недоступен, партнёрские моды всё равно показываем.
                    modrinthError = ex.Message;
                    found = new List<CatalogMod>();
                }
                if (!ReferenceEquals(mine, _modSearchCts) || ct.IsCancellationRequested) return;
                CatalogMods.Clear();
                string qLow = (query ?? "").Trim().ToLowerInvariant();
                foreach (CatalogMod m in found)
                {
                    m.IsResourcePack = resourcePack;
                    m.Installed = resourcePack ? IsModInstalledInDir(packsDir, m, "*.zip") : IsModInstalledInDir(modsDir, m);
                    CatalogMods.Add(m);
                }
                // Партнёрские показываем всегда (в поиске — среди найденных), при пустом запросе — первыми.
                foreach (CatalogMod pm in partners)
                {
                    bool match = qLow.Length == 0 || ((pm.Title ?? "") + " " + (pm.Author ?? "") + " " + (pm.Description ?? "")).ToLowerInvariant().Contains(qLow);
                    if (!match) continue;
                    pm.Installed = IsModInstalledInDir(modsDir, pm);
                    CatalogMods.Add(pm);
                }
                string loaderName = loader.Substring(0, 1).ToUpperInvariant() + loader.Substring(1);
                if (resourcePack)
                {
                    if (modrinthError != null) ModSearchStatus = "Не удалось связаться с Modrinth: " + modrinthError;
                    else if (CatalogMods.Count == 0) ModSearchStatus = "По запросу «" + query + "» ресурспаков для Minecraft " + baseId + " не найдено. Попробуйте другое название.";
                    else ModSearchStatus = "Найдено: " + CatalogMods.Count + " ресурспаков для Minecraft " + baseId;
                }
                else if (modrinthError != null)
                    ModSearchStatus = (CatalogMods.Count > 0 ? "Modrinth недоступен (" + modrinthError + "). Показаны партнёрские моды для Minecraft " + baseId + " · " + loaderName + "." : "Не удалось связаться с Modrinth: " + modrinthError);
                else if (CatalogMods.Count == 0) ModSearchStatus = "По запросу «" + query + "» ничего не найдено для Minecraft " + baseId + " · " + loaderName + ". Попробуйте другое название или другой загрузчик.";
                else ModSearchStatus = "Найдено: " + CatalogMods.Count + " модов для Minecraft " + baseId + " · " + loaderName;
                Raise("ModCatalogEmptyVisible");
                Raise("ModCatalogVisible");
            }
            catch (OperationCanceledException) { }
            catch (Exception ex)
            {
                if (ReferenceEquals(mine, _modSearchCts))
                {
                    ModSearchStatus = "Не удалось связаться с Modrinth: " + ex.Message;
                    Raise("ModCatalogEmptyVisible");
                }
            }
            finally
            {
                // Старый отменённый поиск не должен сбрасывать индикатор у нового.
                if (ReferenceEquals(mine, _modSearchCts)) ModSearching = false;
            }
        }

        public void MarkInstalled(CatalogMod mod)
        {
            if (mod == null || _selectedVersion == null) return;
            mod.Installed = IsModInstalledInDir(ModService.ModsDir(EffectiveGameDir, _selectedVersion.Id), mod);
            RefreshMods();
        }

        public static bool IsModInstalledInDir(string modsDir, CatalogMod mod, string searchPattern = "*.jar")
        {
            if (string.IsNullOrEmpty(modsDir) || !Directory.Exists(modsDir) || mod == null) return false;
            string key = (mod.Title ?? "").ToLowerInvariant().Replace(" ", "").Replace("-", "").Replace("_", "");
            if (key.Length == 0) return false;
            string[] files;
            try { files = Directory.GetFiles(modsDir, string.IsNullOrEmpty(searchPattern) ? "*.jar" : searchPattern); }
            catch { return false; }
            foreach (string f in files)
            {
                string name = Path.GetFileNameWithoutExtension(f).ToLowerInvariant().Replace(" ", "").Replace("-", "").Replace("_", "");
                if (name.Contains(key) || (key.Length > 4 && name.StartsWith(key.Substring(0, Math.Min(8, key.Length))))) return true;
            }
            return false;
        }

        public void RefreshInstalled()
        {
            List<VersionEntry> locals = VersionService.GetInstalledVersions(EffectiveGameDir);
            HashSet<string> installed = new HashSet<string>(locals.Select(v => v.Id), StringComparer.OrdinalIgnoreCase);
            foreach (VersionEntry v in AllVersions) v.IsInstalled = installed.Contains(v.Id);
            RowsChanged();
            RebuildRecent();
        }

        private void RowsChanged()
        {
            if (FilteredVersions == null) return;
            VersionEntry sel = _selectedVersion;
            List<VersionEntry> copy = FilteredVersions.ToList();
            FilteredVersions.Clear();
            foreach (VersionEntry v in copy) FilteredVersions.Add(v);
            if (sel != null && copy.Contains(sel))
            {
                _selectedVersionList = sel;
                Raise("SelectedVersionList");
            }
            Raise("SelectedVersionStateShort");
            Raise("SelectedVersionFabricButtonText");
            Raise("SelectedVersionFabricText");
            Raise("SelectedVersionInstalledText");
            Raise("SelectedVersionDescription");
        }

        public async Task RefreshManifestAsync()
        {
            if (_manifestLoading) { if (_manifestTask != null) { try { await _manifestTask; } catch { } } return; }
            _manifestLoading = true;
            if (_manifestCts != null) { try { _manifestCts.Cancel(); } catch { } }
            _manifestCts = new CancellationTokenSource();
            CancellationToken ct = _manifestCts.Token;
            TaskCompletionSource<bool> tcs = new TaskCompletionSource<bool>();
            _manifestTask = tcs.Task;
            StatusText = "Загрузка каталога версий Minecraft…";
            try
            {
                // ConfigureAwait(true): после загрузки манифеста продолжаем в UI-потоке (коллекции и свойства — на диспетчере).
                VersionManifest manifest = await VersionService.FetchManifestAsync(ct).ConfigureAwait(true);
                _manifest = manifest;
                Online = true;
                StatusText = "Каталог обновлён: " + manifest.Versions.Count + " версий · последний релиз " + manifest.LatestRelease;
                List<VersionEntry> locals = VersionService.GetInstalledVersions(EffectiveGameDir);
                HashSet<string> installed = new HashSet<string>(locals.Select(v => v.Id), StringComparer.OrdinalIgnoreCase);
                List<VersionEntry> merged = new List<VersionEntry>();
                foreach (VersionEntry v in manifest.Versions)
                {
                    v.IsInstalled = installed.Contains(v.Id);
                    merged.Add(v);
                }
                foreach (VersionEntry local in locals)
                {
                    if (!merged.Any(m => m.Id.Equals(local.Id, StringComparison.OrdinalIgnoreCase))) merged.Insert(0, local);
                }
                string previousId = _selectedVersion != null ? _selectedVersion.Id : Config.LastVersion;
                AllVersions.Clear();
                foreach (VersionEntry v in merged) AllVersions.Add(v);
                RefreshHistory();
                RebuildQuick();
                RebuildRecent();
                ApplyFilter();
                VersionEntry toSelect = AllVersions.FirstOrDefault(v => v.Id.Equals(previousId, StringComparison.OrdinalIgnoreCase))
                    ?? AllVersions.FirstOrDefault(v => v.Id == manifest.LatestRelease) ?? AllVersions.FirstOrDefault();
                if (toSelect != null)
                {
                    SelectedVersion = toSelect;
                    _selectedVersionList = FilteredVersions.Contains(toSelect) ? toSelect : null;
                    Raise("SelectedVersionList");
                }
            }
            catch (OperationCanceledException) { }
            catch (Exception ex)
            {
                Online = false;
                StatusText = "Каталог Mojang недоступен — доступны локальные версии";
                List<VersionEntry> locals = VersionService.GetInstalledVersions(EffectiveGameDir);
                AllVersions.Clear();
                foreach (VersionEntry v in locals) AllVersions.Add(v);
                RebuildQuick(); RebuildRecent(); ApplyFilter();
                if (locals.Count > 0 && _selectedVersion == null) SelectedVersion = locals[0];
                LaunchDetail = "Нет сети: " + ex.Message;
            }
            finally
            {
                _manifestLoading = false;
                _manifestTask = null;
                tcs.TrySetResult(true);
            }
        }

        private void RebuildQuick()
        {
            QuickVersions.Clear();
            List<VersionEntry> picks = new List<VersionEntry>();
            VersionEntry fab = AllVersions.FirstOrDefault(v => v.IsFabric);
            if (fab != null) picks.Add(fab);
            if (_manifest != null)
            {
                VersionEntry rel = AllVersions.FirstOrDefault(v => v.Id == _manifest.LatestRelease);
                if (rel != null && !picks.Contains(rel)) picks.Add(rel);
                VersionEntry snap = AllVersions.FirstOrDefault(v => v.Id == _manifest.LatestSnapshot);
                if (snap != null && !picks.Contains(snap)) picks.Add(snap);
                foreach (VersionEntry v in AllVersions.Where(v => v.Type == "release" && !v.IsFabric).OrderByDescending(v => v.ReleaseTime).Take(12))
                {
                    if (picks.Count >= 4) break;
                    if (picks.Contains(v)) continue;
                    picks.Add(v);
                }
            }
            else
            {
                foreach (VersionEntry v in AllVersions.Take(4)) picks.Add(v);
            }
            foreach (VersionEntry v in picks) QuickVersions.Add(v);
        }

        private void RebuildRecent()
        {
            RecentVersions.Clear();
            List<VersionEntry> list = new List<VersionEntry>();
            foreach (VersionEntry v in AllVersions.Where(x => x.IsFabric || x.IsInstalled).OrderBy(x => x.IsFabric ? 0 : 1).ThenByDescending(x => x.ReleaseTime))
            {
                if (list.Count >= 4) break;
                if (!list.Contains(v)) list.Add(v);
            }
            if (_manifest != null)
            {
                VersionEntry rel = AllVersions.FirstOrDefault(v => v.Id == _manifest.LatestRelease);
                if (rel != null && !list.Contains(rel)) list.Add(rel);
                VersionEntry snap = AllVersions.FirstOrDefault(v => v.Id == _manifest.LatestSnapshot);
                if (snap != null && !list.Contains(snap) && list.Count < 6) list.Add(snap);
            }
            // Сначала — недавние из истории (в порядке последнего использования), затем добавленные в этой сессии.
            List<string> recentOrder = new List<string>();
            if (Config.VersionHistory != null) recentOrder.AddRange(Config.VersionHistory);
            foreach (string id in _recentIds)
            {
                if (!recentOrder.Any(x => string.Equals(x, id, StringComparison.OrdinalIgnoreCase))) recentOrder.Add(id);
            }
            foreach (string id in recentOrder)
            {
                VersionEntry v = AllVersions.FirstOrDefault(x => x.Id.Equals(id, StringComparison.OrdinalIgnoreCase));
                if (v != null && !list.Contains(v)) list.Add(v);
            }
            foreach (VersionEntry v in AllVersions.Where(x => x.Type == "release" && !x.IsFabric).OrderByDescending(x => x.ReleaseTime))
            {
                if (list.Count >= 10) break;
                if (!list.Contains(v)) list.Add(v);
            }
            foreach (VersionEntry v in list.Take(10)) RecentVersions.Add(v);
        }

        public void ApplyFilter()
        {
            if (FilteredVersions == null) return;
            string q = (_searchText ?? "").Trim();
            IEnumerable<VersionEntry> query = AllVersions;
            if (q.Length > 0) query = query.Where(v => v.Id.IndexOf(q, StringComparison.OrdinalIgnoreCase) >= 0);
            switch (_filter)
            {
                case "release": query = query.Where(v => v.Type == "release" && !v.IsFabric); break;
                case "snapshot": query = query.Where(v => v.Type == "snapshot"); break;
                case "fabric": query = query.Where(v => v.IsFabric); break;
                case "local": query = query.Where(v => v.IsLocal && !v.IsFabric); break;
            }
            List<VersionEntry> list = query.ToList();
            VersionEntry sel = _selectedVersion;
            FilteredVersions.Clear();
            foreach (VersionEntry v in list) FilteredVersions.Add(v);
            if (sel != null && list.Contains(sel))
            {
                _selectedVersionList = sel;
                Raise("SelectedVersionList");
            }
            Raise("ResultsCountText");
        }

        public void ShowVersionList(VersionEntry v)
        {
            if (v == null) return;
            if (!FilteredVersions.Contains(v)) FilteredVersions.Insert(0, v);
            _selectedVersionList = v;
            Raise("SelectedVersionList");
            SelectedVersion = v;
        }

        // ==================== Mods ====================
        public string ModsCountText
        {
            get { return Mods.Count(m => m.IsEnabled) + " активных из " + Mods.Count; }
        }

        public void RefreshMods()
        {
            Mods.Clear();
            if (_selectedVersion != null)
            {
                foreach (ModItem m in ModService.ListMods(EffectiveGameDir, _selectedVersion.Id)) Mods.Add(m);
            }
            Raise("ModsCountText");
        }

        public void ToggleMod(ModItem m)
        {
            if (m == null || _selectedVersion == null) return;
            ModService.SetEnabled(m, !m.IsEnabled);
            RefreshMods();
        }

        public void DeleteMod(ModItem m)
        {
            if (m == null) return;
            try { ModService.Delete(m); } catch { }
            RefreshMods();
        }

        public void ToggleAllMods(bool enabled)
        {
            if (_selectedVersion == null) return;
            ModService.ToggleAll(EffectiveGameDir, _selectedVersion.Id, enabled);
            RefreshMods();
        }

        // ==================== Fabric ====================
        public async Task InstallFabricAsync()
        {
            if (IsBusy) return;
            string game = (_fabricGameVersion ?? "").Trim();
            string loader = (_fabricLoaderVersion ?? "").Trim();
            if (string.IsNullOrEmpty(game))
            {
                FabricHint = "Сначала укажите версию Minecraft (например, 1.21.1).";
                return;
            }
            IsBusy = true;
            LaunchTitle = "Установка Fabric…";
            LaunchDetail = "Подключение к meta.fabricmc.net";
            Progress = 0;
            OverlayState = "running";
            if (OverlayChanged != null) OverlayChanged();
            AppendLog("Fabric: начинаю установку для Minecraft " + game);
            CancellationTokenSource cts = new CancellationTokenSource();
            try
            {
                if (string.IsNullOrEmpty(loader))
                {
                    FabricHint = "Получаю список версий Fabric…";
                    List<string> loaders = await VersionService.GetFabricLoadersAsync(game, cts.Token);
                    if (loaders == null || loaders.Count == 0) throw new Exception("Для версии " + game + " нет сборок Fabric.");
                    loader = loaders[0];
                    _fabricLoaderVersion = loader;
                    Raise("FabricLoaderVersion");
                }
                await VersionService.InstallFabricAsync(EffectiveGameDir, game, loader, cts.Token, (t, p, d) =>
                {
                    UpdateProgress(t, p, d);
                });
                FabricHint = "Fabric " + loader + " для " + game + " установлен. Профиль появился в списке версий.";
                AppendLog("Fabric установлен: fabric-loader-" + loader + "-" + game);
                HideOverlay();
                await RefreshManifestAsync();
                VersionEntry profile = AllVersions.FirstOrDefault(v => v.Id.Equals("fabric-loader-" + loader + "-" + game, StringComparison.OrdinalIgnoreCase));
                if (profile != null)
                {
                    SelectedVersion = profile;
                    _selectedVersionList = FilteredVersions.Contains(profile) ? profile : null;
                    Raise("SelectedVersionList");
                }
                IsBusy = false;
                Toast("Профиль Fabric " + loader + " установлен");
            }
            catch (Exception ex)
            {
                IsBusy = false;
                AppendLog("Fabric ошибка: " + ex.Message);
                FabricHint = "Ошибка: " + ex.Message;
                LaunchTitle = "Не удалось установить Fabric";
                LaunchDetail = ex.Message;
                OverlayState = "error";
                if (OverlayChanged != null) OverlayChanged();
            }
        }

        // ==================== Launch ====================
        private void AppendLog(string line)
        {
            Dispatcher d = Application.Current != null ? Application.Current.Dispatcher : null;
            Action act = () => { LaunchLog.Add(DateTime.Now.ToString("HH:mm:ss") + "  " + line); Raise("LaunchLogText"); };
            if (d != null && !d.CheckAccess()) d.BeginInvoke(act); else act();
        }

        public string LaunchLogText { get { return string.Join("\r\n", LaunchLog); } }

        public async Task LaunchAsync()
        {
            if (IsBusy) return;
            if (_selectedVersion == null)
            {
                Toast("Сначала выберите версию в каталоге", true);
                return;
            }
            VersionEntry v = _selectedVersion;
            string nick = (_nickname ?? "").Trim();
            if (!HasAccount || !NicknameValid)
            {
                Toast("Создайте аккаунт внизу слева — вход не требуется", true);
                if (AccountRequested != null) AccountRequested();
                return;
            }
            IsBusy = true;
            LaunchLog.Clear();
            Raise("LaunchLogText");
            LaunchTitle = "Подготовка к запуску " + v.Id + "…";
            LaunchDetail = "";
            Progress = 2;
            OverlayState = "running";
            if (OverlayChanged != null) OverlayChanged();
            SyncConfig();
            int w = 925, h = 530;
            int.TryParse((_winWidthBox ?? "").Trim(), out w);
            int.TryParse((_winHeightBox ?? "").Trim(), out h);
            if (w < 320) w = 925;
            if (h < 240) h = 530;
            try { Directory.CreateDirectory(EffectiveGameDir); } catch { }
            Account act = ActiveAccountObject;
            bool licensed = act != null && act.IsLicensed && !string.IsNullOrEmpty(act.AccessToken);
            if (act != null && act.IsLicensed && string.IsNullOrEmpty(act.AccessToken))
            {
                try
                {
                    if (!string.IsNullOrEmpty(act.RefreshToken))
                        await MicrosoftAuth.RefreshAsync(act, CancellationToken.None).ConfigureAwait(true);
                }
                catch { }
                licensed = !string.IsNullOrEmpty(act.AccessToken);
                if (!licensed)
                {
                    IsBusy = false;
                    OverlayState = "";
                    if (OverlayChanged != null) OverlayChanged();
                    Toast("Сессия лицензии истекла — войдите через Microsoft в аккаунтах", true);
                    if (AccountRequested != null) AccountRequested();
                    return;
                }
                SaveConfig();
            }
            LaunchOptions opts = new LaunchOptions
            {
                VersionId = v.Id,
                GameDir = EffectiveGameDir,
                JavaPath = _javaPath,
                MemoryMb = _memoryMb,
                Width = w,
                Height = h,
                Fullscreen = _fullscreen,
                JvmArgs = _jvmArgs,
                PlayerName = licensed ? act.Name : nick,
                Uuid = licensed ? (act.Uuid ?? "") : "",
                AccessToken = licensed ? (act.AccessToken ?? "") : "",
                UserType = licensed ? "msa" : "legacy"
            };
            try
            {
                AppendLog("Запуск " + v.Id + " от имени " + nick + " (" + EffectiveGameDir + ")");
                LaunchResult result = await LaunchService.LaunchAsync(opts, CancellationToken.None, (title, percent, detail) =>
                {
                    UpdateProgress(title, percent, detail);
                    if (!string.IsNullOrEmpty(title)) AppendLog(title);
                }, AppendLog);
                v.IsInstalled = true;
                _recentIds.Add(v.Id);
                LaunchTitle = "Minecraft " + v.Id + " запущен";
                LaunchDetail = "Процесс запущен (PID " + result.Process.Id + "). Java: " + result.JavaPath;
                AppendLog("Игра запущена. PID " + result.Process.Id);
                AppendLog("Журнал: " + result.LogPath);
                Progress = 100;
                RowsChanged();
                RebuildQuick(); RebuildRecent();
                Config.LaunchCount = Config.LaunchCount + 1;
                Config.LastLaunch = DateTime.Now.ToString("dd.MM.yyyy HH:mm");
                SaveConfig();
                RefreshStats();
                IsBusy = false;
                OverlayState = "success";
                LaunchedProcess = result.Process;
                if (OverlayChanged != null) OverlayChanged();
                // Сворачивание не должно попадать в общий catch: игра уже запущена.
                if (_minimizeOnLaunch)
                {
                    try
                    {
                        if (Application.Current != null && Application.Current.MainWindow != null)
                            Application.Current.MainWindow.WindowState = WindowState.Minimized;
                    }
                    catch { }
                }
            }
            catch (Exception ex)
            {
                LaunchTitle = "Не удалось запустить Minecraft";
                LaunchDetail = ex.Message;
                AppendLog("ОШИБКА: " + ex.Message);
                IsBusy = false;
                OverlayState = "error";
                if (OverlayChanged != null) OverlayChanged();
            }
        }

        public string OverlayState { get; private set; }
        public Process LaunchedProcess { get; private set; }

        public void HideOverlay()
        {
            OverlayState = "";
            if (OverlayChanged != null) OverlayChanged();
        }
        public event Action OverlayChanged;
        public event Action<string, bool> ToastRequested;
        public event Action AccountRequested;

        public void Toast(string text, bool error = false)
        {
            if (ToastRequested != null) ToastRequested(text, error);
        }

        private void UpdateProgress(string title, double? percent, string detail)
        {
            Dispatcher dispatcher = Application.Current != null ? Application.Current.Dispatcher : null;
            Action act = () =>
            {
                if (!string.IsNullOrEmpty(title)) LaunchTitle = title;
                if (percent.HasValue) Progress = Math.Max(0, Math.Min(100, percent.Value));
                if (detail != null) LaunchDetail = detail;
            };
            if (dispatcher != null && !dispatcher.CheckAccess()) dispatcher.BeginInvoke(act);
            else act();
        }
    }
}
