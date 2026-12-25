using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using System.Web.Script.Serialization;

namespace AeroAdmin
{
    public class NewsRow
    {
        public string Id { get; set; }
        public string Title { get; set; }
        public string Text { get; set; }
        public string Date { get; set; }
        public string Author { get; set; }
        public string Tag { get; set; }
        public string Image { get; set; }
        public string Link { get; set; }
        public NewsRow() { Id = ""; Title = ""; Text = ""; Date = ""; Author = ""; Tag = "Новость"; Image = ""; Link = ""; }
    }

    public static class Program
    {
        [STAThread]
        public static void Main(string[] args)
        {
            string shot = null;
            string page = "news";
            for (int i = 0; i < args.Length; i++)
            {
                if (args[i] == "--shot" && i + 1 < args.Length) shot = args[i + 1];
                if (args[i] == "--page" && i + 1 < args.Length) page = args[i + 1];
            }
            try
            {
                Application app = new Application();
                app.ShutdownMode = ShutdownMode.OnMainWindowClose;
                AdminWindow w = new AdminWindow();
                if (shot != null)
                {
                    app.ShutdownMode = ShutdownMode.OnExplicitShutdown;
                    w.WindowStartupLocation = WindowStartupLocation.Manual;
                    w.Left = 40; w.Top = 40;
                    w.Show();
                    w.SelectPage(page);
                    DispatcherTimer timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(1100) };
                    timer.Tick += (s, e) =>
                    {
                        timer.Stop();
                        try
                        {
                            FrameworkElement root = w.Content as FrameworkElement;
                            root.UpdateLayout();
                            int pw = (int)Math.Ceiling(root.ActualWidth), ph = (int)Math.Ceiling(root.ActualHeight);
                            RenderTargetBitmap rtb = new RenderTargetBitmap(pw, ph, 96, 96, PixelFormats.Pbgra32);
                            rtb.Render(root);
                            PngBitmapEncoder enc = new PngBitmapEncoder();
                            enc.Frames.Add(BitmapFrame.Create(rtb));
                            using (FileStream fs = File.Create(shot)) enc.Save(fs);
                        }
                        catch { }
                        w.Close();
                        app.Shutdown(0);
                    };
                    timer.Start();
                    app.Run();
                }
                else
                {
                    app.Run(w);
                }
            }
            catch (Exception ex)
            {
                try { File.AppendAllText(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "admin-error.log"), DateTime.Now + " " + ex.ToString() + "\r\n", Encoding.UTF8); } catch { }
                try { MessageBox.Show("Ошибка AeroAdmin:\n" + ex.Message, "AeroAdmin", MessageBoxButton.OK, MessageBoxImage.Error); } catch { }
            }
        }
    }

    public class AdminWindow : Window
    {
        private static readonly JavaScriptSerializer Ser = new JavaScriptSerializer { MaxJsonLength = int.MaxValue, RecursionLimit = 64 };

        private string _channelDir;
        private List<NewsRow> _news = new List<NewsRow>();
        private int _editIndex = -1;

        private Grid _root;
        private TextBlock _statusText, _channelPath, _newsCountText, _updStatus, _settingsStatus, _updCurrent;
        private StackPanel _newsListPanel;
        private Button _navNews, _navUpdates, _navSettings;
        private Grid _pageNews, _pageUpdates, _pageSettings;

        // news editor
        private TextBox _edTitle, _edDate, _edAuthor, _edImage, _edLink, _edText;
        private ComboBox _edTag;
        private Border _edImageBox;
        private Image _edImagePreview;
        private TextBlock _edHeading;

        // update publisher
        private TextBox _upVersion, _upFile, _upNotes;
        private CheckBox _upMandatory;

        // launcher settings
        private TextBox _stName, _stDev, _stMotto, _stBanner;

        public AdminWindow()
        {
            Title = "AeroAdmin — панель разработчика AeroLauncher";
            Width = 1080; Height = 720; MinWidth = 1080; MinHeight = 720;
            WindowStyle = WindowStyle.None;
            AllowsTransparency = true;
            Background = Brushes.Transparent;
            ResizeMode = ResizeMode.NoResize;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            FontFamily = new FontFamily("Segoe UI");
            UseLayoutRounding = true;
            LoadChannelDir();
            string legacyDir = null;
            if (!IsLauncherAssets(_channelDir))
            {
                _foundLauncherDir = null; _foundSearchCount = 0;
                string found = FindLauncherDir();
                if (found.Length > 0)
                {
                    if (File.Exists(Path.Combine(_channelDir, "news-feed.json"))) legacyDir = _channelDir;
                    _channelDir = Path.Combine(found, "Assets");
                    SaveChannelDir();
                }
            }
            LoadData();
            if (legacyDir != null) MergeLegacyNews(legacyDir);
            Build();
            RefreshNewsList();
            SelectPage("news");
        }

        private void MergeLegacyNews(string legacyDir)
        {
            try
            {
                string feedPath = Path.Combine(legacyDir, "news-feed.json");
                if (!File.Exists(feedPath)) return;
                List<NewsRow> old = ReadNewsFile(feedPath);
                bool added = false;
                for (int i = old.Count - 1; i >= 0; i--)
                {
                    NewsRow r = old[i];
                    bool exists = false;
                    foreach (NewsRow x in _news) if (string.Equals(x.Id, r.Id, StringComparison.OrdinalIgnoreCase) || (x.Title == r.Title && x.Date == r.Date)) { exists = true; break; }
                    if (!exists) { _news.Add(r); added = true; }
                }
                // картинки, на которые ссылаются перенесённые новости
                string oldImages = Path.Combine(legacyDir, "images");
                if (Directory.Exists(oldImages))
                {
                    string newImages = Path.Combine(_channelDir, "images");
                    Directory.CreateDirectory(newImages);
                    foreach (NewsRow r in _news)
                    {
                        string rel = (r.Image ?? "").Trim().Replace('\\', '/');
                        if (rel.Length == 0 || rel.StartsWith("http", StringComparison.OrdinalIgnoreCase) || Path.IsPathRooted(rel)) continue;
                        string src = Path.Combine(legacyDir, rel.Replace('/', Path.DirectorySeparatorChar));
                        string dst = Path.Combine(_channelDir, rel.Replace('/', Path.DirectorySeparatorChar));
                        if (File.Exists(src) && !File.Exists(dst)) { try { Directory.CreateDirectory(Path.GetDirectoryName(dst)); File.Copy(src, dst, true); } catch { } }
                    }
                }
                if (added)
                {
                    string err;
                    PublishNews(out err);
                }
            }
            catch { }
        }

        private static List<NewsRow> ReadNewsFile(string feedPath)
        {
            List<NewsRow> list = new List<NewsRow>();
            try
            {
                if (!File.Exists(feedPath)) return list;
                Dictionary<string, object> root = Ser.DeserializeObject(File.ReadAllText(feedPath, Encoding.UTF8).TrimStart('\uFEFF')) as Dictionary<string, object>;
                object itemsObj;
                if (root != null && root.TryGetValue("items", out itemsObj) && itemsObj is System.Collections.IEnumerable && !(itemsObj is string))
                {
                    foreach (object o in (System.Collections.IEnumerable)itemsObj)
                    {
                        Dictionary<string, object> d = o as Dictionary<string, object>;
                        if (d == null) continue;
                        NewsRow r = new NewsRow();
                        r.Id = S(d, "id"); r.Title = S(d, "title"); r.Text = S(d, "text"); r.Date = S(d, "date");
                        r.Author = S(d, "author"); r.Tag = S(d, "tag"); r.Image = S(d, "image"); r.Link = S(d, "link");
                        if (r.Tag.Length == 0) r.Tag = "Новость";
                        list.Add(r);
                    }
                }
            }
            catch { }
            return list;
        }

        // ===================== STORAGE =====================
        private string AdminConfigPath { get { return Path.Combine(AdminExeDir, "admin-config.json"); } }
        private static string AdminExeDir { get { return Path.GetDirectoryName(System.Diagnostics.Process.GetCurrentProcess().MainModule.FileName); } }

        /// <summary>Ищет папку лаунчера AeroLauncher: где лежит AeroLauncher.exe и есть Assets\UI\Aero.xaml.</summary>
        private static string FindLauncherDir()
        {
            List<string> roots = new List<string>();
            try { roots.Add(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Desktop")); } catch { }
            try { roots.Add(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads")); } catch { }
            try { roots.Add(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Documents")); } catch { }
            roots.Add(AdminExeDir);
            foreach (string root in roots) if (root.Length > 0) SearchLauncherDir(root, 0, roots);
            return _foundLauncherDir ?? "";
        }

        private static string _foundLauncherDir;
        private static int _foundSearchCount;
        private const int FindSearchLimit = 2500;

        private static bool IsLauncherDir(string dir)
        {
            try { return File.Exists(Path.Combine(dir, "AeroLauncher.exe")) && File.Exists(Path.Combine(dir, "Assets", "UI", "Aero.xaml")); }
            catch { return false; }
        }

        /// <summary>Папка канала — это папка Assets внутри папки лаунчера.</summary>
        private static bool IsLauncherAssets(string channelDir)
        {
            try
            {
                if (string.IsNullOrEmpty(channelDir)) return false;
                string normalized = channelDir.TrimEnd('\\', '/');
                if (!File.Exists(Path.Combine(normalized, "UI", "Aero.xaml"))) return false;
                string parent = Path.GetDirectoryName(normalized);
                return !string.IsNullOrEmpty(parent) && File.Exists(Path.Combine(parent, "AeroLauncher.exe"));
            }
            catch { return false; }
        }

        private static string NormalizeChannelDir(string dir)
        {
            dir = (dir ?? "").Trim();
            if (dir.Length == 0) return dir;
            if (IsLauncherDir(dir)) return Path.Combine(dir, "Assets");
            return dir;
        }

        private static void SearchLauncherDir(string dir, int depth, List<string> roots)
        {
            if (_foundLauncherDir != null || depth > 3 || _foundSearchCount > FindSearchLimit) return;
            try
            {
                if (!Directory.Exists(dir)) return;
                _foundSearchCount++;
                if (IsLauncherDir(dir)) { _foundLauncherDir = dir; return; }
                foreach (string sub in Directory.GetDirectories(dir))
                {
                    string name = Path.GetFileName(sub);
                    if (name.StartsWith("$", StringComparison.Ordinal) || name.Equals(".git", StringComparison.OrdinalIgnoreCase)) continue;
                    SearchLauncherDir(sub, depth + 1, roots);
                    if (_foundLauncherDir != null) return;
                }
            }
            catch { }
        }

        private void LoadChannelDir()
        {
            _channelDir = Path.Combine(AdminExeDir, "Assets");
            try
            {
                if (File.Exists(AdminConfigPath))
                {
                    Dictionary<string, object> d = Ser.DeserializeObject(File.ReadAllText(AdminConfigPath, Encoding.UTF8).TrimStart('\uFEFF')) as Dictionary<string, object>;
                    object v;
                    if (d != null && d.TryGetValue("channelDir", out v) && v != null && v.ToString().Trim().Length > 0) _channelDir = v.ToString().Trim();
                }
            }
            catch { }
        }

        private void SaveChannelDir()
        {
            try
            {
                Dictionary<string, object> d = new Dictionary<string, object>();
                d["channelDir"] = _channelDir;
                File.WriteAllText(AdminConfigPath, Ser.Serialize(d), new UTF8Encoding(false));
            }
            catch { }
        }

        private void LoadData()
        {
            _news.Clear();
            try
            {
                string feedPath = Path.Combine(_channelDir, "news-feed.json");
                if (File.Exists(feedPath))
                {
                    Dictionary<string, object> root = Ser.DeserializeObject(File.ReadAllText(feedPath, Encoding.UTF8).TrimStart('\uFEFF')) as Dictionary<string, object>;
                    object itemsObj;
                    if (root != null && root.TryGetValue("items", out itemsObj) && itemsObj is System.Collections.IEnumerable && !(itemsObj is string))
                    {
                        foreach (object o in (System.Collections.IEnumerable)itemsObj)
                        {
                            Dictionary<string, object> d = o as Dictionary<string, object>;
                            if (d == null) continue;
                            NewsRow r = new NewsRow();
                            r.Id = S(d, "id"); r.Title = S(d, "title"); r.Text = S(d, "text"); r.Date = S(d, "date");
                            r.Author = S(d, "author"); r.Tag = S(d, "tag"); r.Image = S(d, "image"); r.Link = S(d, "link");
                            if (r.Tag.Length == 0) r.Tag = "Новость";
                            _news.Add(r);
                        }
                    }
                }
            }
            catch { }
        }

        private string JoinChannelPath(string fileName)
        {
            return Path.Combine(_channelDir, fileName);
        }

        private Dictionary<string, object> LoadDictFile(string fileName)
        {
            try
            {
                string p = Path.Combine(_channelDir, fileName);
                if (!File.Exists(p)) return new Dictionary<string, object>();
                Dictionary<string, object> d = Ser.DeserializeObject(File.ReadAllText(p, Encoding.UTF8).TrimStart('\uFEFF')) as Dictionary<string, object>;
                return d ?? new Dictionary<string, object>();
            }
            catch { return new Dictionary<string, object>(); }
        }

        private static string S(Dictionary<string, object> d, string k)
        {
            object v;
            if (d != null && d.TryGetValue(k, out v) && v != null) return v.ToString() ?? "";
            return "";
        }

        private static string Sha256File(string path)
        {
            using (SHA256 sha = SHA256.Create())
            using (FileStream fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, 65536))
            {
                byte[] hash = sha.ComputeHash(fs);
                StringBuilder sb = new StringBuilder(hash.Length * 2);
                foreach (byte b in hash) sb.Append(b.ToString("x2"));
                return sb.ToString();
            }
        }

        private static string FormatSize(long bytes)
        {
            if (bytes >= 1024 * 1024) return (bytes / 1024.0 / 1024.0).ToString("0.0") + " МБ";
            if (bytes >= 1024) return (bytes / 1024.0).ToString("0") + " КБ";
            return bytes + " Б";
        }

        private bool PublishNews(out string error)
        {
            error = null;
            try
            {
                Directory.CreateDirectory(_channelDir);
                List<object> items = new List<object>();
                foreach (NewsRow r in _news)
                {
                    Dictionary<string, object> d = new Dictionary<string, object>();
                    d["id"] = r.Id; d["title"] = r.Title; d["text"] = r.Text; d["date"] = r.Date;
                    d["author"] = r.Author; d["tag"] = r.Tag; d["image"] = r.Image; d["link"] = r.Link;
                    items.Add(d);
                }
                Dictionary<string, object> root = new Dictionary<string, object>();
                root["items"] = items;
                File.WriteAllText(Path.Combine(_channelDir, "news-feed.json"), Ser.Serialize(root), new UTF8Encoding(false));
                return true;
            }
            catch (Exception ex) { error = ex.Message; return false; }
        }

        private void SaveSettingsDict(Dictionary<string, object> updates, out string error)
        {
            error = null;
            try
            {
                Dictionary<string, object> d = LoadDictFile("settings.json");
                if (updates != null) foreach (KeyValuePair<string, object> kv in updates) d[kv.Key] = kv.Value;
                Directory.CreateDirectory(_channelDir);
                File.WriteAllText(Path.Combine(_channelDir, "settings.json"), Ser.Serialize(d), new UTF8Encoding(false));
            }
            catch (Exception ex) { error = ex.Message; }
        }

        // ===================== UI BUILD =====================
        private static SolidColorBrush Br(string hex) { return (SolidColorBrush)new BrushConverter().ConvertFromString(hex); }

        private TextBlock Txt(string text, double size, string color, FontWeight weight)
        {
            return new TextBlock { Text = text, FontSize = size, Foreground = Br(color), FontWeight = weight, TextWrapping = TextWrapping.Wrap };
        }

        private TextBlock Label(string text)
        {
            TextBlock t = new TextBlock { Text = text, FontSize = 10.5, FontWeight = FontWeights.SemiBold, Foreground = Br("#3F6B8E"), Margin = new Thickness(2, 10, 0, 4) };
            return t;
        }

        private TextBox Input(bool multiline, double height)
        {
            TextBox tb = new TextBox();
            tb.FontSize = 12.5; tb.Foreground = Br("#12395C");
            tb.Background = Br("#CCFFFFFF"); tb.BorderBrush = Br("#99BFE3FF"); tb.BorderThickness = new Thickness(1);
            tb.Padding = new Thickness(8, 6, 8, 6);
            tb.MinHeight = multiline ? height : 34;
            if (multiline) { tb.AcceptsReturn = true; tb.TextWrapping = TextWrapping.Wrap; tb.VerticalScrollBarVisibility = ScrollBarVisibility.Auto; tb.VerticalContentAlignment = VerticalAlignment.Top; }
            else { tb.Height = 34; tb.VerticalContentAlignment = VerticalAlignment.Center; }
            return tb;
        }

        private Button Btn(string text, bool primary, double height, double width)
        {
            Button b = new Button { Content = text, Height = height, MinWidth = width, FontSize = 12, FontWeight = FontWeights.SemiBold, Cursor = Cursors.Hand, FocusVisualStyle = null, Margin = new Thickness(0, 0, 8, 0), Padding = new Thickness(14, 0, 14, 0) };
            string xaml;
            if (primary)
                xaml = "<ControlTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml' TargetType='Button'><Border x:Name='Bd' CornerRadius='11' BorderThickness='1' BorderBrush='#66FFFFFF'><Border.Background><LinearGradientBrush StartPoint='0,0' EndPoint='0,1'><GradientStop Color='#3F8FE8' Offset='0'/><GradientStop Color='#1450A8' Offset='0.55'/><GradientStop Color='#0F3C84' Offset='1'/></LinearGradientBrush></Border.Background><ContentPresenter HorizontalAlignment='Center' VerticalAlignment='Center'/></Border><ControlTemplate.Triggers><Trigger Property='IsMouseOver' Value='True'><Setter TargetName='Bd' Property='Opacity' Value='0.92'/></Trigger><Trigger Property='IsPressed' Value='True'><Setter TargetName='Bd' Property='Opacity' Value='0.82'/></Trigger></ControlTemplate.Triggers></ControlTemplate>";
            else
                xaml = "<ControlTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml' TargetType='Button'><Border x:Name='Bd' CornerRadius='11' Background='#80FFFFFF' BorderThickness='1' BorderBrush='#99FFFFFF'><ContentPresenter HorizontalAlignment='Center' VerticalAlignment='Center'/></Border><ControlTemplate.Triggers><Trigger Property='IsMouseOver' Value='True'><Setter TargetName='Bd' Property='Background' Value='#CCFFFFFF'/></Trigger><Trigger Property='IsPressed' Value='True'><Setter TargetName='Bd' Property='Opacity' Value='0.82'/></Trigger></ControlTemplate.Triggers></ControlTemplate>";
            using (MemoryStream ms = new MemoryStream(Encoding.UTF8.GetBytes(xaml)))
                b.Template = (ControlTemplate)System.Windows.Markup.XamlReader.Load(ms);
            b.Foreground = primary ? Brushes.White : Br("#124E7C");
            return b;
        }

        private Border Glass(double padding)
        {
            return new Border { CornerRadius = new CornerRadius(16), Background = Br("#66FFFFFF"), BorderBrush = Br("#CCFFFFFF"), BorderThickness = new Thickness(1), Padding = new Thickness(padding), Margin = new Thickness(0, 0, 0, 10) };
        }

        private Button WinBtn(string glyph)
        {
            Button b = new Button { Content = glyph, Width = 36, Height = 28, FontSize = 13, Foreground = Brushes.White, Background = Brushes.Transparent, BorderThickness = new Thickness(0), Cursor = Cursors.Hand, FocusVisualStyle = null };
            string xaml = "<ControlTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml' TargetType='Button'><Border x:Name='Bd' CornerRadius='7' Background='#33FFFFFF' BorderBrush='#66FFFFFF' BorderThickness='1'><ContentPresenter HorizontalAlignment='Center' VerticalAlignment='Center'/></Border><ControlTemplate.Triggers><Trigger Property='IsMouseOver' Value='True'><Setter TargetName='Bd' Property='Background' Value='#4DFFFFFF'/></Trigger></ControlTemplate.Triggers></ControlTemplate>";
            using (MemoryStream ms = new MemoryStream(Encoding.UTF8.GetBytes(xaml)))
                b.Template = (ControlTemplate)System.Windows.Markup.XamlReader.Load(ms);
            return b;
        }

        private Button NavBtn(string text)
        {
            Button b = new Button { Content = text, Height = 42, FontSize = 13, Foreground = Br("#124E7C"), HorizontalContentAlignment = HorizontalAlignment.Left, Padding = new Thickness(16, 0, 0, 0), Margin = new Thickness(0, 0, 0, 8), Cursor = Cursors.Hand, FocusVisualStyle = null, FontWeight = FontWeights.SemiBold };
            b.Template = BuildNavTemplate();
            b.Tag = "nav";
            return b;
        }

        private static ControlTemplate BuildNavTemplate()
        {
            string xaml = "<ControlTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml' TargetType='Button'><Border x:Name='Bd' CornerRadius='12' Background='#66FFFFFF' BorderBrush='#CCFFFFFF' BorderThickness='1'><ContentPresenter HorizontalAlignment='Left' VerticalAlignment='Center'/></Border><ControlTemplate.Triggers><Trigger Property='IsMouseOver' Value='True'><Setter TargetName='Bd' Property='Background' Value='#CCFFFFFF'/></Trigger></ControlTemplate.Triggers></ControlTemplate>";
            using (MemoryStream ms = new MemoryStream(Encoding.UTF8.GetBytes(xaml)))
                return (ControlTemplate)System.Windows.Markup.XamlReader.Load(ms);
        }

        private void Build()
        {
            Border root = new Border { CornerRadius = new CornerRadius(20), BorderThickness = new Thickness(1.5), BorderBrush = Br("#CCFFFFFF"), ClipToBounds = true };
            LinearGradientBrush bg = new LinearGradientBrush();
            bg.StartPoint = new Point(0, 0); bg.EndPoint = new Point(0, 1);
            bg.GradientStops.Add(new GradientStop(Color.FromRgb(0xF3, 0xFA, 0xFF), 0));
            bg.GradientStops.Add(new GradientStop(Color.FromRgb(0xD7, 0xEC, 0xFF), 0.6));
            bg.GradientStops.Add(new GradientStop(Color.FromRgb(0xC4, 0xE4, 0xFF), 0.8));
            bg.GradientStops.Add(new GradientStop(Color.FromRgb(0x9F, 0xD8, 0x8E), 1));
            root.Background = bg;
            DropShadowEffect sh = new DropShadowEffect { BlurRadius = 28, ShadowDepth = 6, Opacity = 0.25, Color = Color.FromRgb(0x0E, 0x3A, 0x66) };
            root.Effect = sh;
            Content = root;
            _root = new Grid();
            _root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(62) });
            _root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            _root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(34) });
            root.Child = _root;

            // Header
            Border header = new Border { Background = Br("#CC1E78C8") };
            header.MouseLeftButtonDown += (s, e) => { if (e.LeftButton == MouseButtonState.Pressed) { try { DragMove(); } catch { } } };
            Grid.SetRow(header, 0);
            _root.Children.Add(header);
            Grid hg = new Grid();
            hg.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            hg.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            header.Child = hg;
            StackPanel hl = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(20, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
            Border logo = new Border { Width = 40, Height = 40, CornerRadius = new CornerRadius(13), Margin = new Thickness(0, 0, 12, 0) };
            LinearGradientBrush lb = new LinearGradientBrush();
            lb.StartPoint = new Point(0, 0); lb.EndPoint = new Point(1, 1);
            lb.GradientStops.Add(new GradientStop(Color.FromRgb(0xBF, 0xE8, 0xFF), 0));
            lb.GradientStops.Add(new GradientStop(Color.FromRgb(0x1E, 0x6F, 0xC8), 0.6));
            lb.GradientStops.Add(new GradientStop(Color.FromRgb(0x0F, 0x3C, 0x84), 1));
            logo.Background = lb;
            logo.Child = new TextBlock { Text = "A", Foreground = Brushes.White, FontSize = 20, FontWeight = FontWeights.Bold, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
            hl.Children.Add(logo);
            StackPanel ht = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            ht.Children.Add(new TextBlock { Text = "AeroAdmin  ·  панель разработчика", Foreground = Brushes.White, FontSize = 16, FontWeight = FontWeights.SemiBold });
            ht.Children.Add(new TextBlock { Text = "Публикация новостей, обновлений и настроек AeroLauncher", Foreground = Br("#CCFFFFFF"), FontSize = 10.5, Margin = new Thickness(0, 1, 0, 0) });
            hl.Children.Add(ht);
            hg.Children.Add(hl);
            StackPanel hr = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 14, 0) };
            Button bmin = WinBtn("—"); bmin.Click += (s, e) => WindowState = WindowState.Minimized;
            Button bclose = WinBtn("✕"); bclose.Margin = new Thickness(6, 0, 0, 0); bclose.Click += (s, e) => Close();
            hr.Children.Add(bmin); hr.Children.Add(bclose);
            Grid.SetColumn(hr, 1);
            hg.Children.Add(hr);

            // Body
            Grid body = new Grid { Margin = new Thickness(16, 12, 16, 0) };
            body.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(228) });
            body.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            Grid.SetRow(body, 1);
            _root.Children.Add(body);

            // Sidebar
            StackPanel side = new StackPanel { Margin = new Thickness(0, 0, 14, 0) };
            Grid.SetColumn(side, 0);
            body.Children.Add(side);

            Border chCard = Glass(12);
            StackPanel chs = new StackPanel();
            chs.Children.Add(new TextBlock { Text = "ПАПКА ЛАУНЧЕРА", FontSize = 10.5, FontWeight = FontWeights.SemiBold, Foreground = Br("#3F6B8E") });
            chs.Children.Add(new TextBlock { Text = "Новости из админки записываются в Assets этой папки — во вкладке «Новости» лаунчера они появятся сразу после «Обновить».", FontSize = 10, Foreground = Br("#5B7F9F"), TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 3, 0, 6) });
            _channelPath = new TextBlock { FontSize = 10.5, Foreground = Br("#12395C"), TextWrapping = TextWrapping.Wrap, FontWeight = FontWeights.SemiBold };
            chs.Children.Add(_channelPath);
            StackPanel chb = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 8, 0, 0) };
            Button pickDir = Btn("Выбрать", false, 30, 0); pickDir.FontSize = 11; pickDir.Click += (s, e) => PickChannelDir();
            Button openDir = Btn("Открыть", false, 30, 0); openDir.FontSize = 11; openDir.Click += (s, e) => { try { Directory.CreateDirectory(_channelDir); System.Diagnostics.Process.Start("explorer.exe", "\"" + _channelDir + "\""); } catch { } };
            chb.Children.Add(pickDir); chb.Children.Add(openDir);
            chs.Children.Add(chb);
            Button findLauncher = Btn("Найти папку лаунчера", false, 30, 0); findLauncher.FontSize = 11; findLauncher.Margin = new Thickness(0, 6, 0, 0); findLauncher.HorizontalAlignment = HorizontalAlignment.Left;
            findLauncher.Click += (s, e) =>
            {
                _foundLauncherDir = null; _foundSearchCount = 0;
                string dir = FindLauncherDir();
                if (dir.Length == 0) { SetStatus("Лаунчер AeroLauncher.exe не найден на Рабочем столе, в Загрузках и Документах — выберите папку вручную кнопкой «Выбрать»."); return; }
                SwitchChannelDir(dir);
            };
            chs.Children.Add(findLauncher);
            chCard.Child = chs;
            side.Children.Add(chCard);

            _navNews = NavBtn("✦  Новости"); _navNews.Click += (s, e) => SelectPage("news");
            _navUpdates = NavBtn("↑  Обновления"); _navUpdates.Click += (s, e) => SelectPage("updates");
            _navSettings = NavBtn("⚙  Настройки"); _navSettings.Click += (s, e) => SelectPage("settings");
            side.Children.Add(_navNews); side.Children.Add(_navUpdates); side.Children.Add(_navSettings);

            // Pages host
            Grid host = new Grid();
            Grid.SetColumn(host, 1);
            body.Children.Add(host);
            _pageNews = BuildNewsPage();
            _pageUpdates = BuildUpdatesPage();
            _pageSettings = BuildSettingsPage();
            host.Children.Add(_pageNews); host.Children.Add(_pageUpdates); host.Children.Add(_pageSettings);

            // Status bar
            _statusText = new TextBlock { Foreground = Br("#1B4A73"), FontSize = 10.5, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(22, 0, 0, 0), TextTrimming = TextTrimming.CharacterEllipsis };
            Grid.SetRow(_statusText, 2);
            _root.Children.Add(_statusText);
        }

        private void SetStatus(string text)
        {
            if (_statusText != null) _statusText.Text = text;
        }

        private void PickChannelDir()
        {
            using (System.Windows.Forms.FolderBrowserDialog dlg = new System.Windows.Forms.FolderBrowserDialog())
            {
                dlg.Description = "Выберите папку, где лежит AeroLauncher.exe (новости попадут в её Assets)";
                dlg.SelectedPath = _channelDir;
                if (dlg.ShowDialog() == System.Windows.Forms.DialogResult.OK) SwitchChannelDir(dlg.SelectedPath);
            }
        }

        private void SwitchChannelDir(string dir)
        {
            if (string.IsNullOrEmpty(dir)) return;
            _channelDir = NormalizeChannelDir(dir);
            SaveChannelDir();
            LoadData();
            RefreshNewsList();
            _editIndex = -1;
            LoadEditor(new NewsRow());
            if (_channelPath != null) _channelPath.Text = _channelDir;
            string hint = IsLauncherAssets(_channelDir) ? " — папка лаунчера найдена: новости сразу появятся во вкладке «Новости»" : " — в этой папке нет лаунчера (AeroLauncher.exe), проверьте путь";
            SetStatus("Папка канала изменена: " + _channelDir + hint);
        }

        public void SelectPage(string page)
        {
            if (_pageNews == null) return;
            _pageNews.Visibility = page == "news" ? Visibility.Visible : Visibility.Collapsed;
            _pageUpdates.Visibility = page == "updates" ? Visibility.Visible : Visibility.Collapsed;
            _pageSettings.Visibility = page == "settings" ? Visibility.Visible : Visibility.Collapsed;
            if (_channelPath != null) _channelPath.Text = _channelDir;
            if (page == "updates") RefreshUpdatesPage();
            if (page == "settings") RefreshSettingsPage();
            SetStatus(page == "news" ? "Новости: " + _news.Count + " шт. · папка: " + _channelDir : (page == "updates" ? "Публикация обновлений лаунчера" : "Настройки лаунчера"));
        }

        // ===================== NEWS PAGE =====================
        private Grid BuildNewsPage()
        {
            Grid page = new Grid();
            page.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(330) });
            page.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(14) });
            page.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            StackPanel left = new StackPanel();
            Grid.SetColumn(left, 0);
            page.Children.Add(left);
            left.Children.Add(new TextBlock { Text = "Новости лаунчера", FontSize = 22, FontWeight = FontWeights.SemiBold, Foreground = Br("#12395C") });
            _newsCountText = new TextBlock { Text = "Лента разработчика на главной и на странице «Новости»", FontSize = 10.5, Foreground = Br("#3F6B8E"), Margin = new Thickness(0, 3, 0, 10), TextWrapping = TextWrapping.Wrap };
            left.Children.Add(_newsCountText);
            Button addBtn = Btn("＋  Новая новость", true, 36, 0);
            addBtn.HorizontalAlignment = HorizontalAlignment.Left;
            addBtn.Click += (s, e) => { _editIndex = -1; LoadEditor(new NewsRow()); SetStatus("Новая новость: заполните поля и нажмите «Сохранить и опубликовать»"); };
            left.Children.Add(addBtn);
            ScrollViewer scroll = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled, Margin = new Thickness(0, 12, 0, 0), MaxHeight = 470 };
            _newsListPanel = new StackPanel();
            scroll.Content = _newsListPanel;
            left.Children.Add(scroll);

            Grid.SetColumn(scroll, 0);

            // Editor
            Border editor = Glass(16);
            editor.VerticalAlignment = VerticalAlignment.Stretch;
            Grid.SetColumn(editor, 2);
            page.Children.Add(editor);
            ScrollViewer es = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled };
            editor.Child = es;
            StackPanel f = new StackPanel();
            es.Content = f;
            _edHeading = new TextBlock { Text = "Редактор новости", FontSize = 17, FontWeight = FontWeights.SemiBold, Foreground = Br("#12395C") };
            f.Children.Add(_edHeading);

            f.Children.Add(Label("ЗАГОЛОВОК"));
            _edTitle = Input(false, 0);
            f.Children.Add(_edTitle);

            StackPanel c1 = new StackPanel(); c1.Children.Add(Label("ТЕГ")); _edTag = new ComboBox { Height = 34, FontSize = 12.5, ItemsSource = new[] { "Новость", "Анонс", "Обновление", "Событие", "Гайд" } }; _edTag.SelectedIndex = 0; c1.Children.Add(_edTag);
            StackPanel c2 = new StackPanel(); c2.Children.Add(Label("ДАТА")); _edDate = Input(false, 0); c2.Children.Add(_edDate);
            StackPanel c3 = new StackPanel(); c3.Children.Add(Label("АВТОР")); _edAuthor = Input(false, 0); c3.Children.Add(_edAuthor);
            Grid rowDate = new Grid { Margin = new Thickness(0, 0, 0, 0) };
            rowDate.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(150) });
            rowDate.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(10) });
            rowDate.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(150) });
            rowDate.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(10) });
            rowDate.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            rowDate.Children.Add(c1);
            Grid.SetColumn(c2, 2); rowDate.Children.Add(c2);
            Grid.SetColumn(c3, 4); rowDate.Children.Add(c3);
            f.Children.Add(rowDate);

            f.Children.Add(Label("ССЫЛКА (необязательно)"));
            _edLink = Input(false, 0);
            f.Children.Add(_edLink);

            f.Children.Add(Label("КАРТИНКА (необязательно)"));
            Grid imgRow = new Grid();
            imgRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            imgRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            imgRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            _edImage = Input(false, 0);
            imgRow.Children.Add(_edImage);
            Button pickImg = Btn("Выбрать…", false, 34, 0); pickImg.Margin = new Thickness(8, 0, 0, 0); Grid.SetColumn(pickImg, 1);
            pickImg.Click += (s, e) => PickNewsImage();
            imgRow.Children.Add(pickImg);
            Button clearImg = Btn("×", false, 34, 0); clearImg.Margin = new Thickness(6, 0, 0, 0); Grid.SetColumn(clearImg, 2);
            clearImg.Click += (s, e) => { _edImage.Text = ""; UpdateEditorImage(); };
            imgRow.Children.Add(clearImg);
            f.Children.Add(imgRow);
            _edImageBox = new Border { CornerRadius = new CornerRadius(12), Height = 120, Margin = new Thickness(0, 8, 0, 0), ClipToBounds = true, Background = Br("#66EAF6FF"), Visibility = Visibility.Collapsed };
            _edImagePreview = new Image { Stretch = Stretch.UniformToFill };
            _edImageBox.Child = _edImagePreview;
            f.Children.Add(_edImageBox);

            f.Children.Add(Label("ТЕКСТ НОВОСТИ"));
            _edText = Input(true, 120);
            f.Children.Add(_edText);

            StackPanel btns = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 14, 0, 0) };
            Button saveBtn = Btn("Сохранить и опубликовать", true, 38, 0);
            saveBtn.Click += (s, e) => SaveEditorAndPublish();
            Button delBtn = Btn("Удалить новость", false, 38, 0);
            delBtn.Click += (s, e) => DeleteEditing();
            btns.Children.Add(saveBtn); btns.Children.Add(delBtn);
            f.Children.Add(btns);
            TextBlock hint = new TextBlock { Text = "Сохранение сразу записывает news-feed.json в папку лаунчера. В лаунчере нажмите «Обновить» на вкладке «Новости» — новость появится в блоке «От разработчика».", FontSize = 10, Foreground = Br("#5B7F9F"), TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 8, 0, 0) };
            f.Children.Add(hint);

            LoadEditor(new NewsRow());
            return page;
        }

        private void RefreshNewsList()
        {
            if (_newsListPanel == null) return;
            _newsListPanel.Children.Clear();
            if (_news.Count == 0)
            {
                _newsListPanel.Children.Add(new TextBlock { Text = "Новостей пока нет. Нажмите «Новая новость», чтобы создать первую.", FontSize = 11.5, Foreground = Br("#3F6B8E"), TextWrapping = TextWrapping.Wrap, Margin = new Thickness(2, 6, 0, 0) });
            }
            for (int i = 0; i < _news.Count; i++)
            {
                NewsRow r = _news[i];
                int idx = i;
                Border card = new Border { CornerRadius = new CornerRadius(12), Background = idx == _editIndex ? Br("#CCFFFFFF") : Br("#66FFFFFF"), BorderBrush = Br("#CCFFFFFF"), BorderThickness = new Thickness(1), Padding = new Thickness(10, 8, 10, 8), Margin = new Thickness(0, 0, 0, 8), Cursor = Cursors.Hand };
                StackPanel cs = new StackPanel();
                Grid top = new Grid();
                Border tag = new Border { Background = Br("#1E88D6"), CornerRadius = new CornerRadius(7), Padding = new Thickness(6, 2, 6, 2), HorizontalAlignment = HorizontalAlignment.Left };
                tag.Child = new TextBlock { Text = r.Tag, Foreground = Brushes.White, FontSize = 9, FontWeight = FontWeights.SemiBold };
                top.Children.Add(tag);
                TextBlock dt = new TextBlock { Text = r.Date, Foreground = Br("#5B7F9F"), FontSize = 9.5, HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Center };
                top.Children.Add(dt);
                cs.Children.Add(top);
                cs.Children.Add(new TextBlock { Text = r.Title, Foreground = Br("#12395C"), FontSize = 12.5, FontWeight = FontWeights.SemiBold, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 4, 0, 0) });
                string preview = r.Text ?? "";
                if (preview.Length > 70) preview = preview.Substring(0, 70) + "…";
                cs.Children.Add(new TextBlock { Text = preview, Foreground = Br("#3F6B8E"), FontSize = 10.5, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 2, 0, 0) });
                card.Child = cs;
                card.MouseLeftButtonDown += (s, e) => { _editIndex = idx; LoadEditor(_news[idx]); RefreshNewsList(); SetStatus("Редактируется: " + _news[idx].Title); };
                _newsListPanel.Children.Add(card);
            }
        }

        private void LoadEditor(NewsRow r)
        {
            _edTitle.Text = r.Title ?? "";
            _edText.Text = r.Text ?? "";
            _edDate.Text = string.IsNullOrEmpty(r.Date) ? DateTime.Now.ToString("dd.MM.yyyy") : r.Date;
            _edAuthor.Text = r.Author ?? "";
            _edLink.Text = r.Link ?? "";
            _edImage.Text = r.Image ?? "";
            string tag = r.Tag ?? "Новость";
            bool found = false;
            for (int i = 0; i < _edTag.Items.Count; i++) { if (string.Equals(_edTag.Items[i].ToString(), tag, StringComparison.OrdinalIgnoreCase)) { _edTag.SelectedIndex = i; found = true; break; } }
            if (!found) _edTag.SelectedIndex = 0;
            UpdateEditorImage();
            if (_edHeading != null) _edHeading.Text = _editIndex >= 0 ? "Редактор новости" : "Новая новость";
        }

        private void UpdateEditorImage()
        {
            string img = (_edImage.Text ?? "").Trim();
            string full = "";
            if (img.Length > 0)
            {
                full = Path.IsPathRooted(img) ? img : Path.Combine(_channelDir, img.Replace('/', Path.DirectorySeparatorChar));
            }
            if (full.Length > 0 && File.Exists(full))
            {
                try
                {
                    BitmapImage b = new BitmapImage();
                    b.BeginInit();
                    b.UriSource = new Uri(full);
                    b.DecodePixelWidth = 460;
                    b.CacheOption = BitmapCacheOption.OnLoad;
                    b.EndInit();
                    _edImagePreview.Source = b;
                    _edImageBox.Visibility = Visibility.Visible;
                    return;
                }
                catch { }
            }
            _edImagePreview.Source = null;
            _edImageBox.Visibility = Visibility.Collapsed;
        }

        private void PickNewsImage()
        {
            Microsoft.Win32.OpenFileDialog dlg = new Microsoft.Win32.OpenFileDialog();
            dlg.Filter = "Изображения (*.png;*.jpg;*.jpeg;*.gif)|*.png;*.jpg;*.jpeg;*.gif";
            if (dlg.ShowDialog(this) != true) return;
            try
            {
                string imagesDir = Path.Combine(_channelDir, "images");
                Directory.CreateDirectory(imagesDir);
                string ext = Path.GetExtension(dlg.FileName);
                if (ext.Length == 0) ext = ".png";
                string name = "news-" + DateTime.Now.ToString("yyyyMMdd-HHmmss") + ext.ToLowerInvariant();
                File.Copy(dlg.FileName, Path.Combine(imagesDir, name), true);
                _edImage.Text = "images/" + name;
                UpdateEditorImage();
                SetStatus("Картинка скопирована в канал: images/" + name);
            }
            catch (Exception ex) { MessageBox.Show("Не удалось скопировать картинку: " + ex.Message, "AeroAdmin", MessageBoxButton.OK, MessageBoxImage.Warning); }
        }

        private void SaveEditorAndPublish()
        {
            string title = (_edTitle.Text ?? "").Trim();
            if (title.Length == 0) { SetStatus("Укажите заголовок новости"); _edTitle.Focus(); return; }
            NewsRow r;
            if (_editIndex >= 0 && _editIndex < _news.Count) r = _news[_editIndex];
            else { r = new NewsRow(); r.Id = DateTime.Now.ToString("yyyyMMddHHmmss"); _news.Insert(0, r); _editIndex = 0; }
            r.Title = title;
            r.Text = (_edText.Text ?? "").Trim();
            r.Date = (_edDate.Text ?? "").Trim();
            r.Author = (_edAuthor.Text ?? "").Trim();
            r.Tag = _edTag.SelectedItem != null ? _edTag.SelectedItem.ToString() : "Новость";
            r.Image = (_edImage.Text ?? "").Trim();
            r.Link = (_edLink.Text ?? "").Trim();
            string err;
            if (!PublishNews(out err)) { SetStatus("Ошибка публикации: " + err); MessageBox.Show("Не удалось записать news-feed.json: " + err, "AeroAdmin", MessageBoxButton.OK, MessageBoxImage.Error); return; }
            RefreshNewsList();
            LoadEditor(r);
            SetStatus("Опубликовано в лаунчер: «" + r.Title + "» → " + Path.Combine(_channelDir, "news-feed.json") + " · на вкладке «Новости» в лаунчере нажмите «Обновить»");
        }

        private void DeleteEditing()
        {
            if (_editIndex < 0 || _editIndex >= _news.Count) { SetStatus("Выберите новость слева, чтобы удалить её"); return; }
            if (MessageBox.Show("Удалить новость «" + _news[_editIndex].Title + "»?", "AeroAdmin", MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes) return;
            string t = _news[_editIndex].Title;
            _news.RemoveAt(_editIndex);
            _editIndex = -1;
            string err;
            PublishNews(out err);
            RefreshNewsList();
            LoadEditor(new NewsRow());
            SetStatus("Удалено: «" + t + "»");
        }

        // ===================== UPDATES PAGE =====================
        private Grid BuildUpdatesPage()
        {
            Grid page = new Grid();
            ScrollViewer sc = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled };
            page.Children.Add(sc);
            StackPanel p = new StackPanel { Margin = new Thickness(0, 0, 8, 0) };
            sc.Content = p;
            p.Children.Add(new TextBlock { Text = "Обновления лаунчера", FontSize = 22, FontWeight = FontWeights.SemiBold, Foreground = Br("#12395C") });
            p.Children.Add(new TextBlock { Text = "Опубликуйте новую версию — и каждый, кто запустит лаунчер после этого (хоть сегодня, хоть через месяц), увидит вопрос «Обновить лаунчер? (Да/Нет)».", FontSize = 10.5, Foreground = Br("#3F6B8E"), TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 3, 0, 10) });

            Border card = Glass(16);
            StackPanel f = new StackPanel();
            card.Child = f;
            p.Children.Add(card);

            Grid row = new Grid();
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(150) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(12) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            StackPanel c1 = new StackPanel(); c1.Children.Add(Label("НОВАЯ ВЕРСИЯ")); _upVersion = Input(false, 0); c1.Children.Add(_upVersion);
            StackPanel c2 = new StackPanel(); c2.Children.Add(Label("ФАЙЛ ЛАУНЧЕРА (.EXE)")); _upFile = Input(false, 0); c2.Children.Add(_upFile);
            Button pick = Btn("Выбрать exe…", false, 34, 0); pick.HorizontalAlignment = HorizontalAlignment.Left; pick.Margin = new Thickness(0, 6, 0, 0);
            pick.Click += (s, e) => { Microsoft.Win32.OpenFileDialog d = new Microsoft.Win32.OpenFileDialog(); d.Filter = "AeroLauncher.exe|*.exe"; if (d.ShowDialog(this) == true) _upFile.Text = d.FileName; };
            c2.Children.Add(pick);
            row.Children.Add(c1); Grid.SetColumn(c2, 2); row.Children.Add(c2);
            f.Children.Add(row);

            f.Children.Add(Label("ЧТО НОВОГО В ЭТОЙ ВЕРСИИ"));
            _upNotes = Input(true, 90);
            f.Children.Add(_upNotes);
            _upMandatory = new CheckBox { Content = "Обязательное обновление (без установки нельзя продолжать)", FontSize = 11.5, Foreground = Br("#12395C"), Margin = new Thickness(0, 10, 0, 0) };
            f.Children.Add(_upMandatory);
            StackPanel ob = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 14, 0, 0) };
            Button publish = Btn("Опубликовать обновление", true, 40, 0);
            publish.Click += (s, e) => PublishUpdate();
            ob.Children.Add(publish);
            f.Children.Add(ob);
            _updStatus = new TextBlock { Text = "Заполните версию, выберите exe и нажмите «Опубликовать обновление».", FontSize = 10.5, Foreground = Br("#3F6B8E"), TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 10, 0, 0) };
            f.Children.Add(_updStatus);

            Border cur = Glass(14);
            StackPanel cs = new StackPanel();
            cs.Children.Add(new TextBlock { Text = "СЕЙЧАС В КАНАЛЕ", FontSize = 10.5, FontWeight = FontWeights.SemiBold, Foreground = Br("#3F6B8E") });
            _updCurrent = new TextBlock { Text = "—", FontSize = 11, Foreground = Br("#12395C"), TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 4, 0, 0), LineHeight = 16 };
            cs.Children.Add(_updCurrent);
            cur.Child = cs;
            p.Children.Add(cur);

            Border howCard = Glass(14);
            StackPanel hs = new StackPanel();
            hs.Children.Add(new TextBlock { Text = "КАК ЭТО РАБОТАЕТ", FontSize = 10.5, FontWeight = FontWeights.SemiBold, Foreground = Br("#3F6B8E") });
            hs.Children.Add(new TextBlock { Text = "1. Выберите собранный AeroLauncher.exe новой версии.\n2. Нажмите «Опубликовать обновление»: в папке канала появятся update.json и AeroLauncher-<версия>.exe.\n3. Выложите содержимое папки канала в интернет (бесплатный хостинг, GitHub Pages, Яндекс Диск) и укажите в лаунчере адрес …/update.json в поле «Канал обновлений».\n4. При каждом запуске лаунчер сверяет версию с update.json: если версия новее — спрашивает «Обновить лаунчер? (Да / Нет)». Кто ответил «Да» — скачивает и перезапускается. Кто «Нет» — получит вопрос при следующем запуске, а пока на главной останется карточка обновления.", FontSize = 11, Foreground = Br("#2C5476"), TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 5, 0, 0), LineHeight = 17 });
            howCard.Child = hs;
            p.Children.Add(howCard);
            return page;
        }

        private void RefreshUpdatesPage()
        {
            if (_updCurrent == null) return;
            Dictionary<string, object> up = LoadDictFile("update.json");
            if (up.Count == 0)
            {
                _updCurrent.Text = "update.json ещё не опубликован. Укажите версию и файл выше и нажмите «Опубликовать обновление».";
            }
            else
            {
                _updCurrent.Text = "Версия: " + S(up, "version") + "\nФайл: " + S(up, "url") + "\nРазмер: " + FormatSize(ToLong(up, "size")) + "\nSHA-256: " + S(up, "sha256") + "\nОбязательное: " + (ToBool(up, "mandatory") ? "да" : "нет") + "\nОпубликовано: " + S(up, "published") + "\nЧто нового: " + S(up, "notes");
                if (_upVersion.Text.Length == 0) _upVersion.Text = S(up, "version");
                if (_upNotes.Text.Length == 0) _upNotes.Text = S(up, "notes");
            }
        }

        private static long ToLong(Dictionary<string, object> d, string k)
        {
            object v;
            if (d != null && d.TryGetValue(k, out v) && v != null) { try { return Convert.ToInt64(v); } catch { return 0; } }
            return 0;
        }

        private static bool ToBool(Dictionary<string, object> d, string k)
        {
            object v;
            if (d != null && d.TryGetValue(k, out v) && v is bool) return (bool)v;
            return false;
        }

        private void PublishUpdate()
        {
            string ver = (_upVersion.Text ?? "").Trim();
            string file = (_upFile.Text ?? "").Trim();
            if (ver.Length == 0) { _updStatus.Text = "Укажите версию новой сборки, например 1.0.1."; _upVersion.Focus(); return; }
            if (file.Length == 0 || !File.Exists(file)) { _updStatus.Text = "Выберите существующий AeroLauncher.exe для публикации."; return; }
            try
            {
                Directory.CreateDirectory(_channelDir);
                string safe = ver;
                foreach (char ch in Path.GetInvalidFileNameChars()) safe = safe.Replace(ch, '_');
                string targetName = "AeroLauncher-" + safe + ".exe";
                string targetPath = Path.Combine(_channelDir, targetName);
                if (!string.Equals(Path.GetFullPath(file), Path.GetFullPath(targetPath), StringComparison.OrdinalIgnoreCase)) File.Copy(file, targetPath, true);
                long size = new FileInfo(targetPath).Length;
                string sha = Sha256File(targetPath);
                Dictionary<string, object> up = new Dictionary<string, object>();
                up["version"] = ver;
                up["notes"] = (_upNotes.Text ?? "").Trim();
                up["url"] = targetName;
                up["size"] = size;
                up["sha256"] = sha;
                up["mandatory"] = _upMandatory != null && _upMandatory.IsChecked == true;
                up["published"] = DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ssZ");
                // Архив интерфейса и ресурсов: без него новый exe со старым Aero.xaml может не запуститься.
                string assetsZipName = "AeroLauncher-" + safe + "-assets.zip";
                string assetsZipPath = Path.Combine(_channelDir, assetsZipName);
                string exeDir = Path.GetDirectoryName(Path.GetFullPath(file));
                string assetsDir = Path.Combine(exeDir, "Assets");
                if (!Directory.Exists(assetsDir)) assetsDir = JoinChannelPath("Assets");
                if (Directory.Exists(assetsDir))
                {
                    if (File.Exists(assetsZipPath)) File.Delete(assetsZipPath);
                    System.IO.Compression.ZipFile.CreateFromDirectory(assetsDir, assetsZipPath);
                    up["assets"] = assetsZipName;
                    up["assetsSha256"] = Sha256File(assetsZipPath);
                    up["assetsSize"] = new FileInfo(assetsZipPath).Length;
                }
                File.WriteAllText(Path.Combine(_channelDir, "update.json"), Ser.Serialize(up), new UTF8Encoding(false));
                string serr;
                Dictionary<string, object> st = new Dictionary<string, object>();
                st["latestVersion"] = ver;
                st["updateUrl"] = targetName;
                st["updateNotes"] = up["notes"];
                st["updateSha256"] = sha;
                st["updateSize"] = size;
                st["updateMandatory"] = up["mandatory"];
                SaveSettingsDict(st, out serr);
                _updStatus.Text = "Опубликовано! Версия " + ver + " · " + targetName + " · " + FormatSize(size) + (up.ContainsKey("assets") ? " + архив Assets.zip" : " (архив Assets.zip не найден — обновляется только exe)") + ". Лаунчер предложит обновление при следующем запуске (и тем, кто запустит позже).";
                SetStatus("Обновление " + ver + " опубликовано в " + _channelDir);
                if (_edHeading != null) { }
                RefreshUpdatesPage();
            }
            catch (Exception ex)
            {
                _updStatus.Text = "Ошибка публикации: " + ex.Message;
                SetStatus("Ошибка публикации обновления: " + ex.Message);
            }
        }

        // ===================== SETTINGS PAGE =====================
        private Grid BuildSettingsPage()
        {
            Grid page = new Grid();
            ScrollViewer sc = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled };
            page.Children.Add(sc);
            StackPanel p = new StackPanel { Margin = new Thickness(0, 0, 8, 0) };
            sc.Content = p;
            p.Children.Add(new TextBlock { Text = "Настройки лаунчера", FontSize = 22, FontWeight = FontWeights.SemiBold, Foreground = Br("#12395C") });
            p.Children.Add(new TextBlock { Text = "Заголовок и подпись лаунчера, баннер и данные разработчика. Пишутся в settings.json рядом с лентой.", FontSize = 10.5, Foreground = Br("#3F6B8E"), TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 3, 0, 10) });
            Border card = Glass(16);
            StackPanel f = new StackPanel();
            card.Child = f;
            p.Children.Add(card);
            f.Children.Add(Label("НАЗВАНИЕ ЛАУНЧЕРА"));
            _stName = Input(false, 0);
            f.Children.Add(_stName);
            f.Children.Add(Label("РАЗРАБОТЧИК (показывается в новостях)"));
            _stDev = Input(false, 0);
            f.Children.Add(_stDev);
            f.Children.Add(Label("ДЕВИЗ / ПОДПИСЬ"));
            _stMotto = Input(false, 0);
            f.Children.Add(_stMotto);
            f.Children.Add(Label("БАННЕР (картинка, необязательно)"));
            Grid br = new Grid();
            br.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            br.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            _stBanner = Input(false, 0);
            br.Children.Add(_stBanner);
            Button pickB = Btn("Выбрать…", false, 34, 0); pickB.Margin = new Thickness(8, 0, 0, 0); Grid.SetColumn(pickB, 1);
            pickB.Click += (s, e) => { Microsoft.Win32.OpenFileDialog d = new Microsoft.Win32.OpenFileDialog(); d.Filter = "Изображения (*.png;*.jpg;*.jpeg)|*.png;*.jpg;*.jpeg"; if (d.ShowDialog(this) == true) { try { Directory.CreateDirectory(Path.Combine(_channelDir, "images")); string n = "banner-" + DateTime.Now.ToString("yyyyMMdd-HHmmss") + Path.GetExtension(d.FileName).ToLowerInvariant(); File.Copy(d.FileName, Path.Combine(_channelDir, "images", n), true); _stBanner.Text = "images/" + n; } catch (Exception ex) { MessageBox.Show(ex.Message); } } };
            br.Children.Add(pickB);
            f.Children.Add(br);
            StackPanel sb = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 14, 0, 0) };
            Button save = Btn("Сохранить настройки", true, 38, 0);
            save.Click += (s, e) =>
            {
                string err;
                Dictionary<string, object> st = new Dictionary<string, object>();
                st["launcherName"] = (_stName.Text ?? "").Trim();
                st["developer"] = (_stDev.Text ?? "").Trim();
                st["motto"] = (_stMotto.Text ?? "").Trim();
                st["banner"] = (_stBanner.Text ?? "").Trim();
                SaveSettingsDict(st, out err);
                if (err != null) { _settingsStatus.Text = "Ошибка сохранения: " + err; return; }
                _settingsStatus.Text = "Сохранено в " + Path.Combine(_channelDir, "settings.json");
                SetStatus("Настройки лаунчера сохранены");
            };
            sb.Children.Add(save);
            f.Children.Add(sb);
            _settingsStatus = new TextBlock { Text = "", FontSize = 10.5, Foreground = Br("#3F6B8E"), TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 10, 0, 0) };
            f.Children.Add(_settingsStatus);
            return page;
        }

        private void RefreshSettingsPage()
        {
            Dictionary<string, object> st = LoadDictFile("settings.json");
            _stName.Text = S(st, "launcherName").Length > 0 ? S(st, "launcherName") : "AeroLauncher";
            _stDev.Text = S(st, "developer").Length > 0 ? S(st, "developer") : "Команда AeroLauncher";
            _stMotto.Text = S(st, "motto");
            _stBanner.Text = S(st, "banner");
        }
    }
}
