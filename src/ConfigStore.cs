using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Web.Script.Serialization;

namespace BlueLauncher
{
    public static class ConfigStore
    {
        private static string _configPath;

        public static string ConfigPath
        {
            get
            {
                if (_configPath == null)
                    _configPath = Path.Combine(AppPaths.AppDirectory, "config.json");
                return _configPath;
            }
        }

        public static string DefaultGameDir
        {
            get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), ".bluecraft"); }
        }

        public static LauncherConfig Load()
        {
            LauncherConfig cfg = null;
            try
            {
                if (File.Exists(ConfigPath))
                {
                    string text = File.ReadAllText(ConfigPath, Encoding.UTF8);
                    cfg = Json.FromJson<LauncherConfig>(text);
                }
            }
            catch
            {
                cfg = null;
            }

            if (cfg == null)
            {
                // Бэкап и запасная копия из AppData (читаем только если основной файл отсутствует/нечитаем).
                foreach (string fallback in new[] { ConfigPath + ".bak", Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "BlueLauncher", "config.json") })
                {
                    try
                    {
                        if (!File.Exists(fallback)) continue;
                        LauncherConfig tmp = Json.FromJson<LauncherConfig>(File.ReadAllText(fallback, Encoding.UTF8));
                        if (tmp != null) { cfg = tmp; _configPath = fallback; break; }
                    }
                    catch { }
                }
            }

            if (cfg == null) cfg = new LauncherConfig();
            Normalize(cfg);
            SanitizeStringList(cfg);
            return cfg;
        }

        private static void SanitizeStringList(LauncherConfig cfg)
        {
            // Ничего не удаляем: защита от пустых записей
            if (cfg.Accounts != null)
            {
                for (int i = cfg.Accounts.Count - 1; i >= 0; i--)
                {
                    Account a = cfg.Accounts[i];
                    if (a == null || string.IsNullOrWhiteSpace(a.Name)) cfg.Accounts.RemoveAt(i);
                }
            }
            if (cfg.Builds != null)
            {
                for (int i = cfg.Builds.Count - 1; i >= 0; i--)
                {
                    BuildItem b = cfg.Builds[i];
                    if (b == null || string.IsNullOrWhiteSpace(b.Name) || string.IsNullOrWhiteSpace(b.VersionId)) cfg.Builds.RemoveAt(i);
                }
            }
        }

        public static void Normalize(LauncherConfig cfg)
        {
            if (cfg == null) return;
            if (cfg.Nickname == null) cfg.Nickname = "";
            if (cfg.JavaPath == null) cfg.JavaPath = "";
            if (cfg.JvmArgs == null) cfg.JvmArgs = "";
            if (cfg.LastVersion == null) cfg.LastVersion = "";
            if (string.IsNullOrWhiteSpace(cfg.GameDir)) cfg.GameDir = DefaultGameDir;
            if (cfg.Width < 320 || cfg.Width > 7680) cfg.Width = 925;
            if (cfg.Height < 240 || cfg.Height > 4320) cfg.Height = 530;
            if (cfg.MemoryMb < 0) cfg.MemoryMb = 0;
            if (cfg.Accounts == null) cfg.Accounts = new System.Collections.Generic.List<Account>();
            if (cfg.Builds == null) cfg.Builds = new System.Collections.Generic.List<BuildItem>();
            if (cfg.UpdateFeedUrl == null) cfg.UpdateFeedUrl = "";
            if (cfg.LastLaunch == null) cfg.LastLaunch = "";
            if (cfg.LaunchCount < 0) cfg.LaunchCount = 0;
            if (cfg.VersionHistory == null) cfg.VersionHistory = new System.Collections.Generic.List<string>();
            if (cfg.VersionHistory.Count > 20) cfg.VersionHistory.RemoveRange(20, cfg.VersionHistory.Count - 20);
            if (cfg.ActiveAccount == null) cfg.ActiveAccount = "";
            if (cfg.ActiveBuild == null) cfg.ActiveBuild = "";
            if (cfg.Accounts.Count == 0 && !string.IsNullOrWhiteSpace(cfg.Nickname))
            {
                cfg.Accounts.Add(new Account { Name = cfg.Nickname.Trim(), Kind = "offline", Created = DateTime.Now.ToString("dd.MM.yyyy") });
                cfg.ActiveAccount = cfg.Accounts[0].Name;
            }
            if (string.IsNullOrEmpty(cfg.ActiveAccount) && cfg.Accounts.Count > 0) cfg.ActiveAccount = cfg.Accounts[0].Name;
            Account active = cfg.Accounts.Find(a => string.Equals(a.Name, cfg.ActiveAccount, StringComparison.OrdinalIgnoreCase));
            if (active != null) cfg.Nickname = active.Name;
            else if (cfg.Accounts.Count > 0) { active = cfg.Accounts[0]; cfg.ActiveAccount = active.Name; cfg.Nickname = active.Name; }
        }

        public static void Save(LauncherConfig cfg)
        {
            Normalize(cfg);
            string text;
            try
            {
                text = Json.ToJson(cfg);
            }
            catch
            {
                // Fallback: сериализуем ручной проекцией, чтобы не потерять настройки
                text = BuildProjection(cfg);
            }
            // Атомарная запись: пишем во временный файл и подменяем. При сбое основной файл не теряется.
            string tmp = ConfigPath + ".tmp";
            try
            {
                using (FileStream fs = new FileStream(tmp, FileMode.Create, FileAccess.Write, FileShare.None))
                {
                    byte[] bytes = new UTF8Encoding(false).GetBytes(text);
                    fs.Write(bytes, 0, bytes.Length);
                    fs.Flush(true);
                }
                if (File.Exists(ConfigPath)) File.Replace(tmp, ConfigPath, ConfigPath + ".bak");
                else File.Move(tmp, ConfigPath);
                return;
            }
            catch
            {
                try { if (File.Exists(tmp)) File.Delete(tmp); } catch { }
            }
            // Основной файл недоступен для записи (например, лаунчер в Program Files): запасная копия в AppData.
            try
            {
                string dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "BlueLauncher");
                Directory.CreateDirectory(dir);
                string fallback = Path.Combine(dir, "config.json");
                string ftmp = fallback + ".tmp";
                File.WriteAllText(ftmp, text, new UTF8Encoding(false));
                if (File.Exists(fallback)) File.Replace(ftmp, fallback, null);
                else File.Move(ftmp, fallback);
            }
            catch { }
        }

        private static string BuildProjection(LauncherConfig cfg)
        {
            System.Collections.Generic.Dictionary<string, object> map = new System.Collections.Generic.Dictionary<string, object>();
            map["Nickname"] = cfg.Nickname ?? "";
            map["GameDir"] = cfg.GameDir ?? "";
            map["JavaPath"] = cfg.JavaPath ?? "";
            map["MemoryMb"] = cfg.MemoryMb;
            map["Width"] = cfg.Width;
            map["Height"] = cfg.Height;
            map["Fullscreen"] = cfg.Fullscreen;
            map["JvmArgs"] = cfg.JvmArgs ?? "";
            map["MinimizeOnLaunch"] = cfg.MinimizeOnLaunch;
            map["LastVersion"] = cfg.LastVersion ?? "";
            map["FirstRunDone"] = cfg.FirstRunDone;
            map["ActiveAccount"] = cfg.ActiveAccount ?? "";
            map["ActiveBuild"] = cfg.ActiveBuild ?? "";
            System.Collections.Generic.List<object> accounts = new System.Collections.Generic.List<object>();
            foreach (Account a in cfg.Accounts)
            {
                System.Collections.Generic.Dictionary<string, object> m = new System.Collections.Generic.Dictionary<string, object>();
                m["Name"] = a.Name ?? ""; m["Kind"] = a.Kind ?? "offline"; m["Created"] = a.Created ?? "";
                m["Uuid"] = a.Uuid ?? ""; m["AccessToken"] = a.AccessToken ?? ""; m["RefreshToken"] = a.RefreshToken ?? "";
                accounts.Add(m);
            }
            map["Accounts"] = accounts;
            System.Collections.Generic.List<object> builds = new System.Collections.Generic.List<object>();
            foreach (BuildItem b in cfg.Builds)
            {
                System.Collections.Generic.Dictionary<string, object> m = new System.Collections.Generic.Dictionary<string, object>();
                m["Name"] = b.Name ?? ""; m["VersionId"] = b.VersionId ?? ""; m["Kind"] = b.Kind ?? "vanilla";
                m["Created"] = b.Created ?? ""; m["IconPath"] = b.IconPath ?? "";
                builds.Add(m);
            }
            map["Builds"] = builds;
            map["VersionHistory"] = cfg.VersionHistory != null ? new List<string>(cfg.VersionHistory) : new List<string>();
            map["UpdateFeedUrl"] = cfg.UpdateFeedUrl ?? "";
            return Json.ToJson(map);
        }
    }

    public static class AppPaths
    {
        public static string AppDirectory
        {
            get
            {
                string exe = System.Reflection.Assembly.GetExecutingAssembly().Location;
                if (string.IsNullOrEmpty(exe)) exe = AppDomain.CurrentDomain.BaseDirectory;
                return Path.GetDirectoryName(exe);
            }
        }

        public static string AssetsDirectory
        {
            get { return Path.Combine(AppDirectory, "Assets"); }
        }

        public static string LogsDirectory
        {
            get { return Path.Combine(AppDirectory, "Logs"); }
        }

        public static string SafeCombine(string root, params string[] parts)
        {
            string result = root;
            foreach (string p in parts) result = Path.Combine(result, p);
            string fullRoot = Path.GetFullPath(root).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar) + Path.DirectorySeparatorChar;
            string full = Path.GetFullPath(result);
            if (!full.StartsWith(fullRoot, StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("Недопустимый путь: " + result);
            return full;
        }
    }
}
