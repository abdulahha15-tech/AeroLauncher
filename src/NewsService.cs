using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace BlueLauncher
{
    public class NewsItem
    {
        public string Title { get; set; }
        public string Summary { get; set; }
        public string Link { get; set; }
        public string Source { get; set; }
        public string DateText { get; set; }
        public string TimeText { get; set; }
        public string Tag { get; set; }
        public string SourceColor { get; set; }
        public NewsItem() { Title = ""; Summary = ""; Link = ""; Source = ""; DateText = ""; TimeText = ""; Tag = ""; SourceColor = "#1E88D6"; }
    }

    public static class NewsService
    {
        private class Feed
        {
            public string Source;
            public string Url;
            public string Tag;
            public string Color;
        }

        private static readonly Feed[] Feeds =
        {
            new Feed { Source = "Minecraft.net", Url = "https://www.minecraft.net/en-us/feeds/patchnotes.rss", Tag = "Официально", Color = "#2AA45C" },
            new Feed { Source = "Хабр · Игры", Url = "https://habr.com/ru/rss/hubs/games/news/", Tag = "Сообщество", Color = "#3B8BD9" }
        };

        private static readonly string[] BlockWords = { "войн", "суд", "санкц", "автоаварии", "убийств", "наркот", "теракт", "трагеди", "пропал", "розыск", "взрыв", "обстрел", "дтп", "криминал" };

        public static List<NewsItem> Demo()
        {
            List<NewsItem> list = new List<NewsItem>();
            list.Add(new NewsItem { Title = "Minecraft 1.21.11: что нового в версии", Summary = "Свежий релиз Mojang: улучшения генерации, новые руды и мелкие исправления. Проверьте список изменений на minecraft.net.", Link = "https://www.minecraft.net/en-us/updates", Source = "Minecraft.net", SourceColor = "#2AA45C", Tag = "Официально", DateText = "сегодня", TimeText = "09:00" });
            list.Add(new NewsItem { Title = "Fabric продолжает обновляться", Summary = "Загрузчик модов Fabric получил новую версию для актуальной версии Minecraft — моды ставятся прямо из лаунчера.", Link = "https://fabricmc.net/", Source = "Fabric MC", SourceColor = "#B388FF", Tag = "Моды", DateText = "сегодня", TimeText = "08:10" });
            list.Add(new NewsItem { Title = "Лучшие бесплатные моды недели", Summary = "Подборка модов с Modrinth: оптимизация, новые биомы и удобные интерфейсы. Ставьте их во вкладке «Моды».", Link = "https://modrinth.com/mods", Source = "Modrinth", SourceColor = "#1FA97A", Tag = "Подборка", DateText = "вчера", TimeText = "19:40" });
            list.Add(new NewsItem { Title = "Скины и плащи: как выделиться", Summary = "Загрузите свой PNG-скин 64×64 во вкладке «Скины» или найдите скин по нику игрока.", Link = "https://www.minecraft.net/en-us/article/adding-player-skins", Source = "Minecraft.net", SourceColor = "#2AA45C", Tag = "Гайд", DateText = "вчера", TimeText = "15:20" });
            list.Add(new NewsItem { Title = "JavaScript не нужен: советы по настройке Java", Summary = "Если игра не запускается — проверьте, какая версия Java выбрана в «Настройках»: для 1.21+ нужна Java 21.", Link = "https://www.minecraft.net/en-us/download", Source = "AeroLauncher", SourceColor = "#1E88D6", Tag = "Совет", DateText = "позавчера", TimeText = "12:00" });
            return list;
        }

        public static async Task<List<NewsItem>> FetchAsync(CancellationToken ct)
        {
            Task<List<NewsItem>>[] tasks = Feeds.Select(f => LoadFeedAsync(f, ct)).ToArray();
            List<NewsItem>[] parts = await Task.WhenAll(tasks).ConfigureAwait(false);
            List<NewsItem> all = new List<NewsItem>();
            foreach (List<NewsItem> part in parts) if (part != null && part.Count > 0) all.AddRange(part);
            if (all.Count == 0) return Demo();
            List<NewsItem> filtered = new List<NewsItem>();
            foreach (NewsItem n in all)
            {
                string t = (n.Title + " " + n.Summary).ToLowerInvariant();
                bool bad = false;
                foreach (string w in BlockWords) if (t.Contains(w)) { bad = true; break; }
                if (!bad) filtered.Add(n);
            }
            filtered.Sort((a, b) => string.CompareOrdinal(b.DateText, a.DateText));
            return filtered.Take(18).ToList();
        }

        private static async Task<List<NewsItem>> LoadFeedAsync(Feed f, CancellationToken ct)
        {
            List<NewsItem> list = new List<NewsItem>();
            try
            {
                string xml = await HttpUtil.GetStringWithRetryAsync(f.Url, ct, 1).ConfigureAwait(false);
                if (string.IsNullOrEmpty(xml)) return list;
                int itemPos = xml.IndexOf("<item", StringComparison.OrdinalIgnoreCase);
                if (itemPos < 0) itemPos = xml.IndexOf("<entry", StringComparison.OrdinalIgnoreCase);
                if (itemPos < 0) return list;
                string body = xml.Substring(itemPos);
                Regex rx = new Regex("<(item|entry)\\b[^>]*>(.*?)</\\1>", RegexOptions.Singleline | RegexOptions.IgnoreCase);
                foreach (Match m in rx.Matches(body))
                {
                    string block = m.Groups[2].Value;
                    string title = Clean(Tag(block, "title"));
                    if (title.Length < 4) continue;
                    string link = Tag(block, "link");
                    if (link.Length == 0 || link.StartsWith("<", StringComparison.Ordinal)) link = Attr(block, "link", "href");
                    if (link.Length == 0) link = Tag(block, "guid");
                    string desc = Tag(block, "description");
                    if (desc.Length == 0) desc = Tag(block, "summary");
                    if (desc.Length == 0) desc = Tag(block, "content");
                    desc = Clean(desc);
                    if (desc.Length > 190) desc = desc.Substring(0, 187).TrimEnd(' ', ',', '.') + "…";
                    string dateRaw = Tag(block, "pubDate");
                    if (dateRaw.Length == 0) dateRaw = Tag(block, "updated");
                    DateTime dt;
                    string dateText = "сегодня";
                    string timeText = "";
                    if (DateTime.TryParse(dateRaw, CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal, out dt))
                    {
                        DateTime local = dt.ToLocalTime();
                        dateText = FormatDate(local);
                        timeText = local.ToString("HH:mm", CultureInfo.InvariantCulture);
                    }
                    NewsItem n = new NewsItem();
                    n.Title = title; n.Summary = desc; n.Link = link; n.Source = f.Source; n.SourceColor = f.Color; n.Tag = f.Tag; n.DateText = dateText; n.TimeText = timeText;
                    list.Add(n);
                    if (list.Count >= 8) break;
                }
            }
            catch { }
            return list;
        }

        private static string FormatDate(DateTime d)
        {
            DateTime today = DateTime.Today;
            if (d.Date == today) return "сегодня";
            if (d.Date == today.AddDays(-1)) return "вчера";
            if (d.Date > today.AddDays(-7)) return d.ToString("dddd", CultureInfo.GetCultureInfo("ru-RU"));
            return d.ToString("d MMM", CultureInfo.GetCultureInfo("ru-RU"));
        }

        private static string Tag(string block, string name)
        {
            Match m = Regex.Match(block, "<" + name + "\\b[^>]*>(.*?)</" + name + ">", RegexOptions.Singleline | RegexOptions.IgnoreCase);
            if (!m.Success) return "";
            string s = m.Groups[1].Value.Trim();
            int cdata = s.IndexOf("<![CDATA[", StringComparison.Ordinal);
            if (cdata >= 0)
            {
                int end = s.IndexOf("]]>", cdata, StringComparison.Ordinal);
                if (end > cdata) return s.Substring(cdata + 9, end - cdata - 9).Trim();
            }
            return s;
        }

        private static string Attr(string block, string name, string attr)
        {
            Match m = Regex.Match(block, "<" + name + "\\b[^>]*" + attr + "\\s*=\\s*\"([^\"]+)\"", RegexOptions.IgnoreCase);
            return m.Success ? m.Groups[1].Value.Trim() : "";
        }

        private static string Clean(string s)
        {
            string t = System.Net.WebUtility.HtmlDecode(s ?? "");
            t = Regex.Replace(t, "<[^>]+>", " ");
            t = t.Replace("\r", " ").Replace("\n", " ").Replace("\t", " ");
            while (t.Contains("  ")) t = t.Replace("  ", " ");
            return t.Trim();
        }
    }
}
