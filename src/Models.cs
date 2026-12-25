using System;
using System.Collections.Generic;
using System.Web.Script.Serialization;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace BlueLauncher
{
    public class LauncherConfig
    {
        public string Nickname { get; set; }
        public string GameDir { get; set; }
        public string JavaPath { get; set; }
        public int MemoryMb { get; set; }
        public int Width { get; set; }
        public int Height { get; set; }
        public bool Fullscreen { get; set; }
        public string JvmArgs { get; set; }
        public bool MinimizeOnLaunch { get; set; }
        public string LastVersion { get; set; }
        public bool FirstRunDone { get; set; }
        public List<Account> Accounts { get; set; }
        public string ActiveAccount { get; set; }
        public List<BuildItem> Builds { get; set; }
        public string ActiveBuild { get; set; }
        public List<string> VersionHistory { get; set; }
        public string UpdateFeedUrl { get; set; }
        public bool MuteSounds { get; set; }
        public int LaunchCount { get; set; }
        public string LastLaunch { get; set; }

        public LauncherConfig()
        {
            LaunchCount = 0;
            LastLaunch = "";
            Nickname = "";
            GameDir = "";
            JavaPath = "";
            MemoryMb = 0;
            Width = 925;
            Height = 530;
            Fullscreen = false;
            JvmArgs = "";
            MinimizeOnLaunch = true;
            LastVersion = "";
            FirstRunDone = false;
            Accounts = new List<Account>();
            ActiveAccount = "";
            Builds = new List<BuildItem>();
            ActiveBuild = "";
            VersionHistory = new List<string>();
            UpdateFeedUrl = "";
            MuteSounds = false;
        }
    }

    public class AchievementItem
    {
        public string Title { get; set; }
        public string Description { get; set; }
        public bool Unlocked { get; set; }
        public string StatusText { get { return Unlocked ? "Получено" : "Ещё впереди"; } }
        public Brush Accent { get { return Palette.Brush(Unlocked ? "#2AA45C" : "#87A3C4"); } }
        public Brush TileBrush { get { return Palette.Brush(Unlocked ? "#3349B36A" : "#33FFFFFF"); } }
        public Visibility LockedVisibility { get { return Unlocked ? Visibility.Collapsed : Visibility.Visible; } }
        public Visibility DoneVisibility { get { return Unlocked ? Visibility.Visible : Visibility.Collapsed; } }
        public AchievementItem() { Title = ""; Description = ""; }
    }

    public class PaletteItem
    {
        public string Title { get; set; }
        public string Subtitle { get; set; }
        public string Keywords { get; set; }
        public Geometry GlyphGeometry { get; set; }
        public Brush Accent { get; set; }
        public Action Run { get; set; }
        public PaletteItem() { Title = ""; Subtitle = ""; Keywords = ""; }
    }

    public class Account
    {
        public string Name { get; set; }
        public string Kind { get; set; }
        public string Created { get; set; }
        public string Uuid { get; set; }
        public string AccessToken { get; set; }
        public string RefreshToken { get; set; }
        public Account() { Name = ""; Kind = "offline"; Created = ""; Uuid = ""; AccessToken = ""; RefreshToken = ""; }
        [ScriptIgnore]
        public bool IsLicensed { get { return string.Equals(Kind, "licensed", StringComparison.OrdinalIgnoreCase); } }
    }

    public class AccountRow
    {
        public string Name { get; set; }
        public bool IsActive { get; set; }
        public string Created { get; set; }
        public bool Licensed { get; set; }
        public string Initial { get { return string.IsNullOrEmpty(Name) ? "?" : Name.Substring(0, 1).ToUpperInvariant(); } }
        public string KindText
        {
            get
            {
                if (Licensed) return "Лицензия Microsoft" + (string.IsNullOrEmpty(Created) ? "" : "  ·  вход " + Created);
                return "Офлайн-аккаунт" + (string.IsNullOrEmpty(Created) ? "" : "  ·  создан " + Created);
            }
        }
        public Visibility ActiveVisibility { get { return IsActive ? Visibility.Visible : Visibility.Collapsed; } }
        public Visibility LicensedVisibility { get { return Licensed ? Visibility.Visible : Visibility.Collapsed; } }
    }

    public class BuildItem
    {
        public string Name { get; set; }
        public string VersionId { get; set; }
        public string Kind { get; set; }
        public string Created { get; set; }
        public string IconPath { get; set; }
        public BuildItem() { Name = ""; VersionId = ""; Kind = "vanilla"; Created = ""; IconPath = ""; }

        [ScriptIgnore]
        public string KindLabel
        {
            get
            {
                switch (Kind)
                {
                    case "fabric": return "Fabric";
                    case "vanilla": return "Ванилла";
                    default: return Kind ?? "Сборка";
                }
            }
        }
        [ScriptIgnore]
        public Brush KindBrush
        {
            get
            {
                switch (Kind)
                {
                    case "fabric": return Palette.Brush("#B388FF");
                    case "forge": return Palette.Brush("#FF956B");
                    case "quilt": return Palette.Brush("#8CE0FF");
                    default: return Palette.Brush("#3DDC97");
                }
            }
        }
        [ScriptIgnore]
        public string SubText { get { return KindLabel + "  ·  " + VersionId; } }
        [ScriptIgnore]
        public string CreatedText { get { return string.IsNullOrEmpty(Created) ? "" : Created; } }

        [ScriptIgnore]
        public string Initial { get { return string.IsNullOrEmpty(Name) ? "?" : Name.Substring(0, 1).ToUpperInvariant(); } }
        [ScriptIgnore]
        public string CreatedShort { get { return string.IsNullOrEmpty(Created) ? "" : Created; } }
    }

    public class BuildCard : BuildItem
    {
        public string Description { get; set; }
        public string FooterText { get; set; }
        public BuildCard() { Description = ""; FooterText = ""; }
    }

    public class CatalogMod
    {
        public string ProjectId { get; set; }
        public string Slug { get; set; }
        public string Title { get; set; }
        public string Description { get; set; }
        public string Author { get; set; }
        public string IconUrl { get; set; }
        public long Downloads { get; set; }
        public string Loaders { get; set; }
        public string VersionsText { get; set; }
        public string VersionId { get; set; }
        public string VersionNumber { get; set; }
        public string FileName { get; set; }
        public string FileUrl { get; set; }
        public string Sha1 { get; set; }
        public long FileSize { get; set; }
        public bool Installed { get; set; }
        public bool IsDownloading { get; set; }
        /// <summary>Локальная иконка (папка Assets\images), если на сайте-источнике её нет.</summary>
        public string LocalIconPath { get; set; }
        /// <summary>Партнёрский мод (коллаборация): берётся из GitHub-релиза, а не из Modrinth.</summary>
        public bool IsPartner { get; set; }
        /// <summary>Запись каталога — ресурспак (качается в resourcepacks, а не в mods).</summary>
        public bool IsResourcePack { get; set; }
        public string DownloadText { get { return Installed ? "Установлен" : (IsDownloading ? "Загрузка…" : "Скачать"); } }
        public string DownloadsText
        {
            get
            {
                if (Downloads >= 1000000) return (Downloads / 1000000.0).ToString("0.0") + "M загрузок";
                if (Downloads >= 1000) return (Downloads / 1000.0).ToString("0") + "K загрузок";
                return Downloads + " загрузок";
            }
        }
        public string SizeText
        {
            get
            {
                if (FileSize >= 1048576) return (FileSize / 1048576.0).ToString("0.0") + " МБ";
                if (FileSize >= 1024) return (FileSize / 1024.0).ToString("0") + " КБ";
                return FileSize + " Б";
            }
        }
        public Brush CardBorder { get { return Palette.Brush(Installed ? "#3F8F79" : "#2D5079"); } }
        public Brush ActionBrush { get { return Palette.Brush(Installed ? "#16382F" : "#2F7BFF"); } }
        public string ActionText { get { return Installed ? "Установлен ✓" : (IsDownloading ? "Загрузка…" : "Скачать"); } }
        public bool CanDownload { get { return !Installed && !IsDownloading; } }
        public Visibility SpinnerVisibility { get { return IsDownloading ? Visibility.Visible : Visibility.Collapsed; } }

        private ImageSource _icon;
        [ScriptIgnore]
        public ImageSource IconSource
        {
            get
            {
                if (_icon == null && !string.IsNullOrWhiteSpace(LocalIconPath))
                {
                    try
                    {
                        if (System.IO.File.Exists(LocalIconPath))
                        {
                            BitmapImage b = new BitmapImage();
                            Uri fileUri = new Uri(LocalIconPath, UriKind.Absolute);
                            b.BeginInit();
                            b.UriSource = fileUri;
                            b.CacheOption = BitmapCacheOption.OnLoad;
                            b.DecodePixelWidth = 56;
                            b.EndInit();
                            b.Freeze();
                            _icon = b;
                        }
                    }
                    catch { }
                }
                if (_icon == null && !string.IsNullOrWhiteSpace(IconUrl))
                {
                    try
                    {
                        BitmapImage b = new BitmapImage();
                        b.BeginInit();
                        b.UriSource = new Uri(IconUrl);
                        b.DecodePixelWidth = 56;
                        b.CacheOption = BitmapCacheOption.OnDemand;
                        b.EndInit();
                        _icon = b;
                    }
                    catch { }
                }
                return _icon;
            }
        }
        [ScriptIgnore]
        public Visibility IconVisibility { get { return IconSource != null ? Visibility.Visible : Visibility.Collapsed; } }
        [ScriptIgnore]
        public string Initial { get { return string.IsNullOrEmpty(Title) ? "?" : Title.Substring(0, 1).ToUpperInvariant(); } }
    }

    public class VersionEntry
    {
        public string Id { get; set; }
        public string Type { get; set; }
        public string Url { get; set; }
        public string Time { get; set; }
        public string ReleaseTime { get; set; }
        public string Sha1 { get; set; }
        public bool IsInstalled { get; set; }
        public bool IsLocal { get; set; }
        public bool IsFabric { get; set; }

        public string TypeLabel
        {
            get
            {
                if (IsFabric) return "Fabric";
                switch (Type)
                {
                    case "release": return "Релиз";
                    case "snapshot": return "Снимок";
                    case "old_beta": return "Beta";
                    case "old_alpha": return "Alpha";
                    default: return IsLocal ? "Локальная" : "Версия";
                }
            }
        }

        public string TypeKey
        {
            get
            {
                if (IsFabric) return "fabric";
                switch (Type)
                {
                    case "release": return "release";
                    case "snapshot": return "snapshot";
                    case "old_beta":
                    case "old_alpha": return "old";
                    default: return IsLocal ? "local" : "other";
                }
            }
        }

        public string DateText
        {
            get { return FormatDate(ReleaseTime); }
        }

        public string MetaText
        {
            get { return TypeLabel + "  ·  " + DateText; }
        }

        public Visibility InstalledVisibility
        {
            get { return IsInstalled ? Visibility.Visible : Visibility.Collapsed; }
        }

        public Visibility FabricVisibility
        {
            get { return IsFabric ? Visibility.Visible : Visibility.Collapsed; }
        }

        public Visibility LocalVisibility
        {
            get { return (IsLocal && !IsFabric) ? Visibility.Visible : Visibility.Collapsed; }
        }

        public Brush TypeBrush
        {
            get
            {
                switch (TypeKey)
                {
                    case "release": return Palette.Brush("#3DDC97");
                    case "snapshot": return Palette.Brush("#FFC857");
                    case "old": return Palette.Brush("#FF956B");
                    case "fabric": return Palette.Brush("#B388FF");
                    case "local": return Palette.Brush("#FFB35C");
                    default: return Palette.Brush("#6FC3FF");
                }
            }
        }

        public static string FormatDate(string iso)
        {
            DateTime dt;
            if (!string.IsNullOrEmpty(iso) && DateTime.TryParse(iso, System.Globalization.CultureInfo.InvariantCulture,
                System.Globalization.DateTimeStyles.AdjustToUniversal | System.Globalization.DateTimeStyles.AssumeUniversal, out dt))
            {
                return dt.ToString("dd.MM.yyyy");
            }
            return "—";
        }
    }

    public class VersionManifest
    {
        public string LatestRelease { get; set; }
        public string LatestSnapshot { get; set; }
        public List<VersionEntry> Versions { get; set; }

        public VersionManifest()
        {
            LatestRelease = "";
            LatestSnapshot = "";
            Versions = new List<VersionEntry>();
        }
    }

    public class ModItem
    {
        public string Name { get; set; }
        public string FileName { get; set; }
        public string FullPath { get; set; }
        public bool IsEnabled { get; set; }
        public long Size { get; set; }
        public string SizeText
        {
            get
            {
                if (Size >= 1048576) return (Size / 1048576.0).ToString("0.0") + " МБ";
                if (Size >= 1024) return (Size / 1024.0).ToString("0") + " КБ";
                return Size + " Б";
            }
        }

        public string StateText { get { return IsEnabled ? "включён" : "отключён"; } }
        public string ToggleText { get { return IsEnabled ? "Отключить" : "Включить"; } }
        public Brush StateBrush { get { return Palette.Brush(IsEnabled ? "#3DDC97" : "#87A3C4"); } }
    }

    public class DownloadItem
    {
        public string Url { get; set; }
        public string TargetPath { get; set; }
        public string Sha1 { get; set; }
        public long Size { get; set; }
        public string Label { get; set; }
        public bool Optional { get; set; }
    }

    public class ProgressBox
    {
        public double Value { get; set; }
        public ProgressBox(double value) { Value = value; }
    }

    public enum LaunchState
    {
        Downloading,
        Launching,
        Success,
        Error
    }

    public class LaunchProgress
    {
        public LaunchState State { get; set; }
        public string Title { get; set; }
        public string Detail { get; set; }
        public double Percent { get; set; }
        public bool IsIndeterminate { get; set; }
        public string LogLine { get; set; }
    }

    public static class Palette
    {
        private static readonly Dictionary<string, SolidColorBrush> Cache = new Dictionary<string, SolidColorBrush>();

        public static SolidColorBrush Brush(string hex)
        {
            SolidColorBrush b;
            if (!Cache.TryGetValue(hex, out b))
            {
                b = (SolidColorBrush)new BrushConverter().ConvertFromString(hex);
                b.Freeze();
                Cache[hex] = b;
            }
            return b;
        }
    }
}
