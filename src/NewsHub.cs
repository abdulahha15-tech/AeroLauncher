using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace BlueLauncher
{
    public class DevNewsItem
    {
        public string Id { get; set; }
        public string Title { get; set; }
        public string Text { get; set; }
        public string Date { get; set; }
        public string Author { get; set; }
        public string Tag { get; set; }
        public string Image { get; set; }
        public string Link { get; set; }
        public DevNewsItem() { Id = ""; Title = ""; Text = ""; Date = ""; Author = ""; Tag = ""; Image = ""; Link = ""; }

        private ImageSource _imgSource;
        private bool _imgTried;
        [ScriptIgnore]
        public ImageSource ImageSource
        {
            get
            {
                if (_imgSource == null && !string.IsNullOrWhiteSpace(Image))
                {
                    try
                    {
                        Uri uri;
                        if (!Uri.TryCreate(Image, UriKind.Absolute, out uri)) return null;
                        BitmapImage b = new BitmapImage();
                        b.BeginInit();
                        b.UriSource = uri;
                        b.DecodePixelWidth = 360;
                        b.CacheOption = BitmapCacheOption.OnLoad;
                        b.EndInit();
                        b.Freeze();
                        _imgSource = b;
                    }
                    catch { }
                }
                return _imgSource;
            }
        }

        /// <summary>Фоновая подгрузка картинки новости: синхронная загрузка в биндинге блокировала UI на медленной сети.</summary>
        public void EnsureImageAsync()
        {
            if (_imgTried || string.IsNullOrWhiteSpace(Image)) return;
            _imgTried = true;
            if (_imgSource != null) return;
            string img = Image;
            Task.Run(() =>
            {
                BitmapImage bmp = NewsHub.LoadBitmap(img, 360);
                if (bmp == null) return;
                Action apply = () =>
                {
                    _imgSource = bmp;
                    Action changed = ImageLoaded;
                    if (changed != null) changed();
                };
                if (Application.Current != null) Application.Current.Dispatcher.BeginInvoke(apply); else apply();
            });
        }

        [ScriptIgnore]
        public Action ImageLoaded { get; set; }
        [ScriptIgnore]
        public Visibility ImageVisibility { get { return ImageSource != null ? Visibility.Visible : Visibility.Collapsed; } }
        [ScriptIgnore]
        public Visibility NoImageVisibility { get { return ImageSource != null ? Visibility.Collapsed : Visibility.Visible; } }
        [ScriptIgnore]
        public Visibility LinkVisibility { get { return string.IsNullOrWhiteSpace(Link) ? Visibility.Collapsed : Visibility.Visible; } }
        [ScriptIgnore]
        public Visibility AuthorVisibility { get { return string.IsNullOrWhiteSpace(Author) ? Visibility.Collapsed : Visibility.Visible; } }
    }

    public class DevSettings
    {
        public string LauncherName { get; set; }
        public string Developer { get; set; }
        public string Motto { get; set; }
        public string Banner { get; set; }
        public string LatestVersion { get; set; }
        public string UpdateUrl { get; set; }
        public string UpdateNotes { get; set; }
        public string UpdateSha256 { get; set; }
        public long UpdateSize { get; set; }
        public bool UpdateMandatory { get; set; }
        public string NewsJson { get; set; }
        public DevSettings()
        {
            LauncherName = "AeroLauncher";
            Developer = "";
            Motto = "";
            Banner = "";
            LatestVersion = "";
            UpdateUrl = "";
            UpdateNotes = "";
            UpdateSha256 = "";
            UpdateSize = 0;
            UpdateMandatory = false;
            NewsJson = "";
        }
    }

    public class NewsPackage
    {
        public List<DevNewsItem> Items { get; set; }
        public DevSettings Settings { get; set; }
        public string Error { get; set; }
        public NewsPackage() { Items = new List<DevNewsItem>(); Settings = new DevSettings(); Error = ""; }
    }

    public static class NewsHub
    {
        public const string FeedFileName = "news-feed.json";
        public const string SettingsFileName = "settings.json";
        public static int LastStatusCode;

        public static string FeedLocalPath
        {
            get { return Path.Combine(AppPaths.AssetsDirectory, FeedFileName); }
        }

        public static string SettingsLocalPath
        {
            get { return Path.Combine(AppPaths.AssetsDirectory, SettingsFileName); }
        }

        public static string HttpBase(string feedUrl)
        {
            if (string.IsNullOrWhiteSpace(feedUrl) || !UpdateService.IsHttp(feedUrl)) return "";
            string u = feedUrl.Trim();
            int q = u.IndexOf('?');
            if (q >= 0) u = u.Substring(0, q);
            int slash = u.LastIndexOf('/');
            if (slash < 0) return "";
            return u.Substring(0, slash + 1);
        }

        public static string AbsoluteUrl(string feedUrl, string relative)
        {
            if (string.IsNullOrWhiteSpace(relative)) return "";
            if (UpdateService.IsHttp(relative)) return relative.Trim();
            string baseUrl = HttpBase(feedUrl);
            if (baseUrl.Length > 0) return baseUrl + relative.TrimStart('/');
            return UpdateService.ResolveUrl(feedUrl, relative);
        }

        private static string StripBom(string s)
        {
            if (s == null) return "";
            if (s.Length > 0 && s[0] == '\uFEFF') return s.Substring(1);
            return s;
        }

        public static List<DevNewsItem> ParseFeed(string json)
        {
            List<DevNewsItem> result = new List<DevNewsItem>();
            if (string.IsNullOrWhiteSpace(json)) return result;
            json = StripBom(json);
            JavaScriptSerializer ser = new JavaScriptSerializer { MaxJsonLength = int.MaxValue, RecursionLimit = 64 };
            object parsed;
            try { parsed = ser.DeserializeObject(json); } catch { return result; }
            Dictionary<string, object> root = parsed as Dictionary<string, object>;
            if (root == null) return result;
            object itemsObj;
            if (root.TryGetValue("items", out itemsObj) && itemsObj != null)
            {
                System.Collections.IEnumerable en = itemsObj as System.Collections.IEnumerable;
                if (en != null && !(itemsObj is string))
                {
                    foreach (object o in en)
                    {
                        Dictionary<string, object> d = o as Dictionary<string, object>;
                        if (d == null) continue;
                        DevNewsItem n = new DevNewsItem();
                        n.Id = S(d, "id");
                        n.Title = S(d, "title");
                        n.Text = S(d, "text");
                        n.Date = S(d, "date");
                        n.Author = S(d, "author");
                        n.Tag = S(d, "tag");
                        n.Image = S(d, "image");
                        n.Link = S(d, "link");
                        if (n.Title.Length > 0 || n.Text.Length > 0 || n.Image.Length > 0) result.Add(n);
                    }
                }
            }
            return result;
        }

        public static DevSettings ParseSettings(string json)
        {
            DevSettings s = new DevSettings();
            if (string.IsNullOrWhiteSpace(json)) return s;
            json = StripBom(json);
            JavaScriptSerializer ser = new JavaScriptSerializer { MaxJsonLength = int.MaxValue, RecursionLimit = 64 };
            Dictionary<string, object> d = null;
            try { d = ser.DeserializeObject(json) as Dictionary<string, object>; } catch { d = null; }
            if (d == null) return s;
            s.LauncherName = S(d, "launcherName"); if (s.LauncherName.Length == 0) s.LauncherName = "AeroLauncher";
            s.Developer = S(d, "developer");
            s.Motto = S(d, "motto");
            s.Banner = S(d, "banner");
            s.LatestVersion = S(d, "latestVersion");
            s.UpdateUrl = S(d, "updateUrl");
            s.UpdateNotes = S(d, "updateNotes");
            s.UpdateSha256 = S(d, "updateSha256");
            object sizeObj;
            if (d.TryGetValue("updateSize", out sizeObj) && sizeObj != null) { try { s.UpdateSize = Convert.ToInt64(sizeObj); } catch { s.UpdateSize = 0; } }
            object mandObj;
            if (d.TryGetValue("updateMandatory", out mandObj) && mandObj is bool) s.UpdateMandatory = (bool)mandObj;
            s.NewsJson = S(d, "newsJson");
            return s;
        }

        private static string S(Dictionary<string, object> d, string key)
        {
            object v;
            if (d.TryGetValue(key, out v) && v != null) return v.ToString() ?? "";
            return "";
        }

        public static void ResolveImages(List<DevNewsItem> items, string feedUrl)
        {
            if (items == null) return;
            bool http = UpdateService.IsHttp(feedUrl);
            foreach (DevNewsItem n in items)
            {
                if (string.IsNullOrWhiteSpace(n.Image)) continue;
                string img = n.Image.Trim();
                if (UpdateService.IsHttp(img) || Path.IsPathRooted(img)) continue;
                if (http) n.Image = AbsoluteUrl(feedUrl, img);
                else
                {
                    string local = Path.Combine(AppPaths.AssetsDirectory, img.Replace('/', Path.DirectorySeparatorChar));
                    if (File.Exists(local)) n.Image = local;
                }
            }
        }

        public static async Task<NewsPackage> FetchAsync(string feedUrl, CancellationToken ct)
        {
            NewsPackage pack = new NewsPackage();
            string localFeed = FeedLocalPath;
            string localSettings = SettingsLocalPath;
            if (!UpdateService.IsHttp(feedUrl))
            {
                if (File.Exists(localFeed)) pack.Items = ParseFeed(File.ReadAllText(localFeed, Encoding.UTF8));
                if (File.Exists(localSettings)) pack.Settings = ParseSettings(File.ReadAllText(localSettings, Encoding.UTF8));
                if (pack.Items.Count == 0 && pack.Settings.NewsJson.Length > 0) pack.Items = ParseFeed(pack.Settings.NewsJson);
                ResolveImages(pack.Items, "");
                if (pack.Items.Count == 0) pack.Error = "Лента разработчика не настроена";
                return pack;
            }
            string feedHttp = feedUrl.Trim();
            try
            {
                string json = await HttpUtil.GetStringWithRetryAsync(feedHttp, ct, 2).ConfigureAwait(false);
                pack.Items = ParseFeed(json);
            }
            catch (Exception ex) { pack.Error = ex.Message; }
            string baseUrl = HttpBase(feedHttp);
            if (baseUrl.Length > 0)
            {
                try
                {
                    string sj = await HttpUtil.GetStringWithRetryAsync(baseUrl + SettingsFileName, ct, 1).ConfigureAwait(false);
                    pack.Settings = ParseSettings(sj);
                }
                catch { }
            }
            if (pack.Items.Count == 0)
            {
                if (pack.Settings.NewsJson.Length > 0) pack.Items = ParseFeed(pack.Settings.NewsJson);
                else if (File.Exists(localFeed)) pack.Items = ParseFeed(File.ReadAllText(localFeed, Encoding.UTF8));
                ResolveImages(pack.Items, "");
            }
            else ResolveImages(pack.Items, feedHttp);
            if (pack.Error.Length > 0) pack.Error = "Сервер недоступен";
            return pack;
        }

        /// <summary>Скачивает/читает картинку в фоне и возвращает замороженный BitmapImage (безопасно передавать в UI-поток).</summary>
        public static BitmapImage LoadBitmap(string source, int decodeWidth)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(source)) return null;
                byte[] data;
                if (UpdateService.IsHttp(source))
                {
                    System.Threading.Tasks.Task<byte[]> get = HttpUtil.Client.GetByteArrayAsync(source.Trim());
                    System.Threading.Tasks.Task done = System.Threading.Tasks.Task.WhenAny(get, System.Threading.Tasks.Task.Delay(12000)).GetAwaiter().GetResult();
                    if (done != get) return null;
                    data = get.GetAwaiter().GetResult();
                }
                else
                {
                    string path = source.StartsWith("file://", StringComparison.OrdinalIgnoreCase) ? new Uri(source).LocalPath : source;
                    if (!File.Exists(path)) return null;
                    data = File.ReadAllBytes(path);
                }
                if (data == null || data.Length == 0) return null;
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
    }
}
