using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;

namespace BlueLauncher
{
    /// <summary>
    /// Сборка мод-пака по запросу: ищет моды на Modrinth через API v2, скачивает файлы,
    /// кладёт их в папку сборки и возвращает список названий.
    /// </summary>
    public static class AeroModpackService
    {
        public sealed class PackResult
        {
            public string Error = "";
            public List<string> Titles = new List<string>();
            public string BuildName = "";
        }

        private static readonly Dictionary<string, string[]> Topics = new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase)
        {
            { "horror", new string[] { "хоррор", "хорор", "ужас", "страшн", "herobrine", "херобрин", "скрип", "creepy", "horror", "бэкрумс", "бекрумс", "backrooms", "from the fog", "туман", "монстр" } },
            { "tech", new string[] { "техно", "технич", "механ", "машин", "завод", "индустр", "reactor", "реактор" } },
            { "magic", new string[] { "маги", "колдун", "заклят", "зель", "волшеб" } },
            { "adventure", new string[] { "приключен", "адвенчур", "рпг", "квест", "подземел", "dungeon" } },
            { "farming", new string[] { "ферм", "еда", "кулинар", "готов", "урожай" } },
            { "pvp", new string[] { "pvp", "пвп", "бой", "оружи" } },
            { "mining", new string[] { "шахт", "добыч", "копать", "руд" } },
            { "optimization", new string[] { "оптимиз", "фпс", "fps", "производ", "лаг" } },
            { "decoration", new string[] { "декор", "мебел", "строит", "интерьер" } },
            { "cute", new string[] { "мил", "уютн", "няшн" } }
        };

        private static readonly Dictionary<string, string> TopicNames = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            { "horror", "хоррор" }, { "tech", "техно" }, { "magic", "магия" }, { "adventure", "приключения" },
            { "farming", "ферма" }, { "pvp", "PvP" }, { "mining", "шахты" }, { "optimization", "оптимизация" },
            { "decoration", "декор" }, { "cute", "уютные" }
        };

        private static readonly Dictionary<string, string[]> Queries = new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase)
        {
            { "horror", new string[] { "horror", "from the fog", "herobrine" } },
            { "tech", new string[] { "technology", "machines", "create" } },
            { "magic", new string[] { "magic", "spells" } },
            { "adventure", new string[] { "adventure", "dungeons", "rpg" } },
            { "farming", new string[] { "farming", "cooking", "food" } },
            { "pvp", new string[] { "pvp", "combat" } },
            { "mining", new string[] { "mining", "ores", "caves" } },
            { "optimization", new string[] { "optimization", "sodium", "performance" } },
            { "decoration", new string[] { "decoration", "furniture", "building" } },
            { "cute", new string[] { "cute", "cozy", "aesthetic" } }
        };

        /// <summary>Постройки: скачивает моды по запросу в папку сборки. Никогда не бросает исключений.</summary>
        public static PackResult Build(string text, string modsDir, string loader, string gameVersion, int count)
        {
            PackResult res = new PackResult();
            try
            {
                if (count <= 0) count = 3;
                string l = string.IsNullOrEmpty(loader) ? "fabric" : loader.ToLowerInvariant();
                string gv = (gameVersion ?? "").Trim();
                List<string> topics = DetectTopics(text);
                List<CatalogMod> picked = new List<CatalogMod>();
                HashSet<string> used = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

                foreach (string topic in topics)
                {
                    if (picked.Count >= count) break;
                    string[] qs;
                    if (!Queries.TryGetValue(topic, out qs)) qs = new string[] { topic };
                    foreach (string q in qs)
                    {
                        if (picked.Count >= count) break;
                        AddHits(q, l, gv, picked, used, count);
                    }
                }

                if (picked.Count == 0)
                {
                    string[] words = (text ?? "").ToLowerInvariant().Replace("ё", "е")
                        .Split(new char[] { ' ', ',', '.', '!', '?', ':', ';', '(', ')', '-', '—', '«', '»', '"', '\'', '\n', '\r', '\t' }, StringSplitOptions.RemoveEmptyEntries);
                    List<string> skip = new List<string> { "аэро", "aero", "собери", "собрать", "сборку", "сборка", "мод", "моды", "модов", "модпак", "мод-пак", "для", "мне", "пожалуйста", "хочу", "нужен", "нужна", "набор", "пак", "по", "из", "с", "со", "на", "и", "в", "the", "a", "and", "with" };
                    foreach (string w in words)
                    {
                        if (w.Length < 3 || skip.Contains(w)) continue;
                        if (!IsLatin(w) && DetectTopics(w).Count == 0) continue;
                        if (picked.Count >= count) break;
                        AddHits(w, l, gv, picked, used, count);
                    }
                }

                if (picked.Count == 0)
                {
                    res.Error = "нет подходящих модов";
                    return res;
                }

                if (string.IsNullOrEmpty(modsDir))
                {
                    res.Error = "не найдена папка сборки";
                    return res;
                }
                Directory.CreateDirectory(modsDir);
                foreach (CatalogMod mod in picked)
                {
                    string target = Path.Combine(modsDir, mod.FileName);
                    try
                    {
                        if (!(File.Exists(target) && mod.FileSize > 0 && new FileInfo(target).Length == mod.FileSize))
                            HttpUtil.DownloadToFileAsync(mod.FileUrl, target, CancellationToken.None, null).GetAwaiter().GetResult();
                        if (File.Exists(target)) res.Titles.Add(mod.Title);
                    }
                    catch { }
                }
                if (res.Titles.Count == 0) res.Error = "не удалось скачать моды";
                return res;
            }
            catch (Exception ex)
            {
                res.Error = ex.Message ?? "ошибка";
                return res;
            }
        }

        private static void AddHits(string query, string loader, string gameVersion, List<CatalogMod> picked, HashSet<string> used, int count)
        {
            List<CatalogMod> hits = null;
            try { hits = ModrinthService.SearchAsync(query, loader, gameVersion, CancellationToken.None).GetAwaiter().GetResult(); }
            catch { }
            if (hits == null) return;
            foreach (CatalogMod h in hits)
            {
                if (picked.Count >= count) return;
                if (h == null || string.IsNullOrEmpty(h.ProjectId)) continue;
                if (used.Contains(h.ProjectId)) continue;
                CatalogMod resolved = null;
                try { resolved = ModrinthService.ResolveFileAsync(h, loader, gameVersion, CancellationToken.None).GetAwaiter().GetResult(); }
                catch { }
                if (resolved == null || string.IsNullOrEmpty(resolved.FileUrl)) continue;
                picked.Add(resolved);
                used.Add(resolved.ProjectId);
            }
        }

        private static bool IsLatin(string w)
        {
            foreach (char c in w) if (c >= 'а' && c <= 'я') return false;
            return true;
        }

        /// <summary>Определяет темы из запроса: «хоррор», «техно», «адвенчуры» и т.п.</summary>
        public static List<string> DetectTopics(string text)
        {
            List<string> result = new List<string>();
            string u = (text ?? "").ToLowerInvariant().Replace("ё", "е");
            foreach (KeyValuePair<string, string[]> kv in Topics)
            {
                foreach (string key in kv.Value)
                {
                    if (u.IndexOf(key, StringComparison.Ordinal) >= 0) { if (!result.Contains(kv.Key)) result.Add(kv.Key); break; }
                }
            }
            return result;
        }

        public static string TopicName(string key)
        {
            string name;
            return TopicNames.TryGetValue(key ?? "", out name) ? name : (key ?? "");
        }

        public static string TopicNamesText(List<string> topics)
        {
            List<string> names = new List<string>();
            foreach (string t in topics) names.Add(TopicName(t));
            return string.Join(", ", names);
        }
    }
}
