using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;

namespace BlueLauncher
{
    public class Fixup
    {
        public string Context { get; set; }
    }

    public class MavenFileInfo
    {
        public string Url { get; set; }
        public string Sha1 { get; set; }
        public long Size { get; set; }
        public string Path { get; set; }
    }

    public class MavenLookup
    {
        public List<MavenFileInfo> Files { get; set; }
        public MavenLookup() { Files = new List<MavenFileInfo>(); }
    }

    public static class HttpRuntimeInfoProbe
    {
        public class JavaInfo
        {
            public string Exe { get; set; }
            public int Major { get; set; }
            public string Version { get; set; }
        }
    }

    public static class VersionService
    {
        public const string ManifestUrl = "https://piston-meta.mojang.com/mc/game/version_manifest_v2.json";
        public const string ResourcesBase = "https://resources.download.minecraft.net/";
        public const string LibrariesBase = "https://libraries.minecraft.net/";
        public const string AssetsIndexBase = "https://piston-meta.mojang.com/v1/packages/";
        public const string FabricMeta = "https://meta.fabricmc.net/v2";
        public const string FabricMaven = "https://maven.fabricmc.net/";

        public static string VersionsDir(string gameDir) { return Path.Combine(gameDir, "versions"); }
        public static string LibrariesDir(string gameDir) { return Path.Combine(gameDir, "libraries"); }
        public static string AssetsDir(string gameDir) { return Path.Combine(gameDir, "assets"); }
        public static string VersionJsonPath(string gameDir, string versionId) { return Path.Combine(VersionsDir(gameDir), versionId, versionId + ".json"); }
        public static string VersionJarPath(string gameDir, string versionId) { return Path.Combine(VersionsDir(gameDir), versionId, versionId + ".jar"); }

        public static List<VersionEntry> GetInstalledVersions(string gameDir)
        {
            List<VersionEntry> result = new List<VersionEntry>();
            string dir = VersionsDir(gameDir);
            if (!Directory.Exists(dir)) return result;
            foreach (string sub in Directory.GetDirectories(dir))
            {
                string id = Path.GetFileName(sub);
                string jsonPath = Path.Combine(sub, id + ".json");
                if (!File.Exists(jsonPath)) continue;
                try
                {
                    Dictionary<string, object> root = Json.Obj(File.ReadAllText(jsonPath));
                    string type = Json.S(root, "type", "release");
                    string releaseTime = Json.S(root, "releaseTime", Json.S(root, "time"));
                    bool isFabric = Json.Has(root, "fabricLoader") || Json.Has(root, "blueFabricLoader");
                    VersionEntry v = new VersionEntry
                    {
                        Id = id,
                        Type = type,
                        ReleaseTime = releaseTime,
                        Time = Json.S(root, "time", releaseTime),
                        IsLocal = true,
                        IsInstalled = true,
                        IsFabric = isFabric
                    };
                    result.Add(v);
                }
                catch { }
            }
            return result;
        }

        public static async Task<VersionManifest> FetchManifestAsync(CancellationToken ct)
        {
            string json = await HttpUtil.GetStringWithRetryAsync(ManifestUrl, ct, 3).ConfigureAwait(false);
            Dictionary<string, object> root = Json.Obj(json);
            VersionManifest manifest = new VersionManifest();
            Dictionary<string, object> latest = Json.O(root, "latest");
            manifest.LatestRelease = Json.S(latest, "release");
            manifest.LatestSnapshot = Json.S(latest, "snapshot");
            foreach (object o in Json.List(root, "versions"))
            {
                Dictionary<string, object> v = o as Dictionary<string, object>;
                if (v == null) continue;
                manifest.Versions.Add(new VersionEntry
                {
                    Id = Json.S(v, "id"),
                    Type = Json.S(v, "type", "release"),
                    Url = Json.S(v, "url"),
                    Time = Json.S(v, "time"),
                    ReleaseTime = Json.S(v, "releaseTime"),
                    Sha1 = Json.S(v, "sha1")
                });
            }
            return manifest;
        }

        public static async Task<List<string>> FetchFabricLoaderVersionsAsync(CancellationToken ct)
        {
            List<string> result = new List<string>();
            try
            {
                string json = await HttpUtil.GetStringWithRetryAsync(FabricMeta + "/versions/loader/" + Uri.EscapeDataString(""), ct, 1).ConfigureAwait(false);
            }
            catch { }
            return result;
        }

        public static async Task<Dictionary<string, object>> LoadVersionJsonAsync(string gameDir, string versionId, CancellationToken ct)
        {
            string path = VersionJsonPath(gameDir, versionId);
            Dictionary<string, object> root = null;
            if (File.Exists(path))
            {
                try { root = Json.Obj(File.ReadAllText(path)); } catch { root = null; }
            }
            if (root == null && !string.IsNullOrEmpty(versionId))
            {
                VersionManifest manifest = await FetchManifestAsync(ct).ConfigureAwait(false);
                VersionEntry entry = manifest.Versions.FirstOrDefault(v => v.Id == versionId);
                if (entry != null && !string.IsNullOrEmpty(entry.Url))
                {
                    string json = await HttpUtil.GetStringWithRetryAsync(entry.Url, ct, 3).ConfigureAwait(false);
                    root = Json.Obj(json);
                }
            }
            return root;
        }

        public static async Task<Dictionary<string, object>> InheritVersionAsync(string gameDir, Dictionary<string, object> root, CancellationToken ct, HashSet<string> visited)
        {
            if (visited == null) visited = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            string id = Json.S(root, "id");
            if (!visited.Add(id)) return root;
            string parentId = Json.S(root, "inheritsFrom");
            if (string.IsNullOrEmpty(parentId)) return root;
            Dictionary<string, object> parent = await LoadVersionJsonAsync(gameDir, parentId, ct).ConfigureAwait(false);
            if (parent == null) throw new Exception("Не найден базовый профиль версии: " + parentId);
            return await InheritVersionAsync(gameDir, parent, ct, visited).ConfigureAwait(false);
        }

        public static async Task<List<string>> GetFabricLoadersAsync(string gameVersion, CancellationToken ct)
        {
            List<string> result = new List<string>();
            string json = await HttpUtil.GetStringWithRetryAsync(FabricMeta + "/versions/loader/" + Uri.EscapeDataString(gameVersion), ct, 2).ConfigureAwait(false);
            object parsed = new System.Web.Script.Serialization.JavaScriptSerializer().DeserializeObject(json);
            foreach (object o in Json.FromObject(parsed))
            {
                Dictionary<string, object> item = o as Dictionary<string, object>;
                Dictionary<string, object> loader = Json.O(item, "loader");
                if (loader != null) result.Add(Json.S(loader, "version"));
            }
            return result;
        }

        public static async Task InstallFabricAsync(string gameDir, string gameVersion, string loaderVersion, CancellationToken ct,
            Action<string, double?, string> progress)
        {
            progress("Получение профиля Fabric…", 0, gameVersion);
            string baseJson = "";
            string localJsonPath = VersionJsonPath(gameDir, gameVersion);
            if (File.Exists(localJsonPath))
            {
                try
                {
                    string localText = File.ReadAllText(localJsonPath);
                    Dictionary<string, object> localRoot = Json.Obj(localText);
                    if (localRoot != null && localRoot.Count > 0 && !string.IsNullOrEmpty(Json.S(localRoot, "mainClass")))
                        baseJson = localText;
                }
                catch { baseJson = ""; }
            }
            if (string.IsNullOrEmpty(baseJson))
            {
                VersionManifest manifest = await FetchManifestAsync(ct).ConfigureAwait(false);
                VersionEntry entry = manifest.Versions.FirstOrDefault(v => v.Id == gameVersion);
                if (entry == null) throw new Exception("Версия " + gameVersion + " не найдена в каталоге.");
                baseJson = await HttpUtil.GetStringWithRetryAsync(entry.Url, ct, 3).ConfigureAwait(false);
            }
            string versionId = "fabric-loader-" + loaderVersion + "-" + gameVersion;
            string json = await HttpUtil.GetStringWithRetryAsync(FabricMeta + "/versions/loader/" + Uri.EscapeDataString(gameVersion) + "/" + Uri.EscapeDataString(loaderVersion) + "/profile/json", ct, 3).ConfigureAwait(false);
            Dictionary<string, object> profile = Json.Obj(json);
            profile["inheritsFrom"] = gameVersion;
            profile["id"] = versionId;
            profile["blueFabricLoader"] = loaderVersion;
            string dir = Path.Combine(VersionsDir(gameDir), versionId);
            Directory.CreateDirectory(dir);
            File.WriteAllText(Path.Combine(dir, versionId + ".json"), Json.ToJson(profile), new System.Text.UTF8Encoding(false));
            // Save vanilla metadata too
            try
            {
                string vdir = Path.Combine(VersionsDir(gameDir), gameVersion);
                string vjson = Path.Combine(vdir, gameVersion + ".json");
                if (!File.Exists(vjson))
                {
                    Directory.CreateDirectory(vdir);
                    File.WriteAllText(vjson, baseJson, new System.Text.UTF8Encoding(false));
                }
            }
            catch { }
            progress("Профиль Fabric создан", 5, versionId);
        }

        public static async Task<List<Fixup>> DownloadLibrariesAsync(string gameDir, List<Dictionary<string, object>> versionChain, Dictionary<string, object> versionRoot,
            CancellationToken ct, Action<string, double?, string> progress, ProgressBox progressBox, double baseDone)
        {
            List<Fixup> fixups = new List<Fixup>();
            string osName = "windows";
            string arch = Environment.Is64BitOperatingSystem ? "64" : "32";
            foreach (Dictionary<string, object> root in versionChain)
            {
                if (!Json.Has(root, "libraries")) continue;
                string versionId = Json.S(root, "id");
                foreach (object o in Json.List(root, "libraries"))
                {
                    Dictionary<string, object> lib = o as Dictionary<string, object>;
                    if (lib == null) continue;
                    if (!RulesAllowed(Json.List(lib, "rules"), osName, arch)) continue;
                    string classifier = ClassifierForPlatform(lib);
                    string name = Json.S(lib, "name");
                    Dictionary<string, object> downloads = Json.O(lib, "downloads");
                    string sha1 = "";
                    string url = "";
                    long size = 0;
                    if (downloads != null)
                    {
                        Dictionary<string, object> artifact = Json.O(downloads, "artifact");
                        if (classifier != null && Json.O(downloads, "classifiers") != null)
                        {
                            Dictionary<string, object> cls = Json.O(downloads, "classifiers");
                            if (cls.ContainsKey(classifier)) artifact = Json.O(cls, classifier);
                        }
                        if (artifact != null)
                        {
                            url = Json.S(artifact, "url");
                            sha1 = Json.S(artifact, "sha1");
                            size = Json.L(artifact, "size", 0);
                        }
                        if (artifact == null)
                        {
                            fixups.Add(new Fixup { Context = name });
                            continue;
                        }
                    }
                    if (string.IsNullOrEmpty(url))
                    {
                        string path = Json.S(lib, "url", LibrariesBase);
                        if (!path.EndsWith("/")) path += "/";
                        string rel = MavenToPath(name, classifier);
                        url = path + rel;
                        sha1 = Json.S(lib, "sha1");
                        size = Json.S(lib, "size") != "" ? Json.L(lib, "size", 0) : 0;
                    }
                    string target = Path.Combine(LibrariesDir(gameDir), MavenToPath(name, classifier));
                    List<DownloadItem> items = new List<DownloadItem>();
                    if (!string.IsNullOrEmpty(url)) items.Add(new DownloadItem { Url = url, TargetPath = target, Sha1 = sha1, Size = size, Label = "Библиотеки" });
                    await DownloadBatchAsync(items, ct, progress, progressBox, baseDone, 45).ConfigureAwait(false);
                }
            }
            return fixups;
        }

        public static async Task DownloadBatchAsync(List<DownloadItem> items, CancellationToken ct, Action<string, double?, string> progress, ProgressBox progressBox, double baseDone, double weight)
        {
            if (items == null || items.Count == 0) return;
            long total = items.Sum(i => Math.Max(0, i.Size));
            if (total <= 0) total = items.Count * 10000;
            long unit = Math.Max(1, total / items.Count);
            long completedBytes = 0;
            int index = 0;
            int totalCount = items.Count;
            object gate = new object();
            int next = 0;
            int lastPct = -1;

            List<DownloadItem> need = new List<DownloadItem>();
            foreach (DownloadItem item in items)
            {
                if (File.Exists(item.TargetPath) && new FileInfo(item.TargetPath).Length > 0)
                {
                    if (string.IsNullOrEmpty(item.Sha1) || !HttpUtil.LooksLikeSha1(item.Sha1) || HttpUtil.Sha1File(item.TargetPath).Equals(item.Sha1, StringComparison.OrdinalIgnoreCase))
                    {
                        lock (gate) { completedBytes += item.Size > 0 ? item.Size : unit; index++; }
                        continue;
                    }
                }
                need.Add(item);
            }

            if (need.Count == 0)
            {
                if (progressBox != null) progressBox.Value = baseDone + weight;
                progress(null, baseDone + weight, null);
                return;
            }

            Func<Task> worker = async () =>
            {
                while (true)
                {
                    int idx;
                    lock (gate)
                    {
                        if (next >= need.Count) return;
                        idx = next++;
                    }
                    DownloadItem item = need[idx];
                    int attempts = 0;
                    while (true)
                    {
                        attempts++;
                        try
                        {
                            using (HttpResponseMessage resp = await HttpUtil.Client.GetAsync(item.Url, HttpCompletionOption.ResponseHeadersRead, ct).ConfigureAwait(false))
                            {
                                if (!resp.IsSuccessStatusCode)
                                {
                                    if (item.Optional) { lock (gate) { completedBytes += item.Size > 0 ? item.Size : unit; index++; } break; }
                                    throw new Exception("HTTP " + (int)resp.StatusCode);
                                }
                                Directory.CreateDirectory(Path.GetDirectoryName(item.TargetPath));
                                string temp = item.TargetPath + ".part";
                                long written = 0;
                                using (Stream input = await resp.Content.ReadAsStreamAsync().ConfigureAwait(false))
                                using (FileStream output = new FileStream(temp, FileMode.Create, FileAccess.Write, FileShare.None, 65536, true))
                                {
                                    byte[] buffer = new byte[65536];
                                    int read;
                                    while ((read = await input.ReadAsync(buffer, 0, buffer.Length, ct).ConfigureAwait(false)) > 0)
                                    {
                                        await output.WriteAsync(buffer, 0, read, ct).ConfigureAwait(false);
                                        written += read;
                                        lock (gate)
                                        {
                                            completedBytes += read;
                                            double localDone = baseDone + weight * Math.Min(1.0, (double)completedBytes / total);
                                            int pct = (int)localDone;
                                            if (pct != lastPct && progress != null)
                                            {
                                                lastPct = pct;
                                                progress("Загрузка файлов  " + index + " / " + totalCount + "  ·  " + item.Label, localDone, item.Label);
                                            }
                                        }
                                    }
                                }
                                if (File.Exists(item.TargetPath)) File.Delete(item.TargetPath);
                                File.Move(temp, item.TargetPath);
                                lock (gate)
                                {
                                    if (item.Size <= 0) completedBytes += Math.Max(0, written - unit);
                                    index++;
                                }
                                break;
                            }
                        }
                        catch (OperationCanceledException) { throw; }
                        catch (Exception ex)
                        {
                            if (attempts >= 3 || ct.IsCancellationRequested)
                            {
                                if (item.Optional)
                                {
                                    lock (gate) { completedBytes += item.Size > 0 ? item.Size : unit; index++; }
                                    break;
                                }
                                throw new Exception("Не удалось скачать " + item.Label + " (" + Path.GetFileName(item.TargetPath) + "): " + ex.Message, ex);
                            }
                        }
                        await Task.Delay(300 * attempts, ct).ConfigureAwait(false);
                    }
                }
            };

            int count = Math.Min(8, need.Count);
            await Task.WhenAll(Enumerable.Range(0, count).Select(_ => worker())).ConfigureAwait(false);
            if (progressBox != null) progressBox.Value = baseDone + weight;
            if (progress != null) progress(null, baseDone + weight, null);
        }

        public static async Task DownloadAssetsAsync(string gameDir, Dictionary<string, object> versionRoot, CancellationToken ct,
            Action<string, double?, string> progress, ProgressBox progressBox, double baseDone)
        {
            Dictionary<string, object> assetIndex = Json.O(versionRoot, "assetIndex");
            if (assetIndex == null) return;
            string indexUrl = Json.S(assetIndex, "url");
            string indexId = Json.S(assetIndex, "id", "index");
            string indexPath = Path.Combine(AssetsDir(gameDir), "indexes", indexId + ".json");
            Directory.CreateDirectory(Path.GetDirectoryName(indexPath));
            Dictionary<string, object> indexRoot = null;
            if (File.Exists(indexPath))
            {
                try { indexRoot = Json.Obj(File.ReadAllText(indexPath)); } catch { indexRoot = null; }
            }
            if (indexRoot == null && !string.IsNullOrEmpty(indexUrl))
            {
                string json = await HttpUtil.GetStringWithRetryAsync(indexUrl, ct, 3).ConfigureAwait(false);
                indexRoot = Json.Obj(json);
                File.WriteAllText(indexPath, json, new System.Text.UTF8Encoding(false));
            }
            if (indexRoot == null) return;
            Dictionary<string, object> objects = Json.O(indexRoot, "objects");
            if (objects == null) return;
            List<DownloadItem> items = new List<DownloadItem>();
            int idx = 0;
            foreach (KeyValuePair<string, object> kv in objects)
            {
                Dictionary<string, object> o = kv.Value as Dictionary<string, object>;
                if (o == null) continue;
                string hash = Json.S(o, "hash");
                if (hash.Length < 2) continue;
                long size = Json.L(o, "size", 0);
                string target = Path.Combine(AssetsDir(gameDir), "objects", hash.Substring(0, 2), hash);
                items.Add(new DownloadItem
                {
                    Url = ResourcesBase + hash.Substring(0, 2) + "/" + hash,
                    TargetPath = target,
                    Sha1 = hash,
                    Size = size,
                    Label = "Ассеты"
                });
                idx++;
            }
            await DownloadBatchAsync(items, ct, progress, progressBox, baseDone, 35).ConfigureAwait(false);
        }

        public static string ClassifierForPlatform(Dictionary<string, object> lib)
        {
            Dictionary<string, object> natives = Json.O(lib, "natives");
            if (natives != null)
            {
                string arch = Environment.Is64BitOperatingSystem ? "64" : "32";
                string cls = Json.S(natives, "windows").Replace("${arch}", arch);
                if (!string.IsNullOrEmpty(cls)) return cls;
            }
            // Новый формат (1.19+): нативные библиотеки лежат отдельными элементами с правилом windows
            string name = Json.S(lib, "name");
            string ln = name.ToLowerInvariant();
            if (ln.Contains(":natives-windows"))
            {
                if (ln.EndsWith(":natives-windows-arm64") && RuntimeService.CurrentPlatform != "windows-arm64") return null;
                if (ln.EndsWith(":natives-windows-x86") && Environment.Is64BitOperatingSystem) return null;
                return "";
            }
            return null;
        }

        public static bool RulesAllowed(List<object> rules, string osName, string arch)
        {
            if (rules == null || rules.Count == 0) return true;
            bool allowed = false;
            foreach (object o in rules)
            {
                Dictionary<string, object> rule = o as Dictionary<string, object>;
                if (rule == null) continue;
                string action = Json.S(rule, "action");
                if (RuleMatches(rule, osName, arch))
                {
                    allowed = action == "allow";
                }
            }
            return allowed;
        }

        // Проверяет ОДНО правило: подходит ли оно текущей платформе и окружению
        public static bool RuleMatches(Dictionary<string, object> rule, string osName, string arch)
        {
            if (rule == null) return false;
            Dictionary<string, object> os = Json.O(rule, "os");
            if (os != null)
            {
                string name = Json.S(os, "name");
                if (!string.IsNullOrEmpty(name) && name != osName) return false;
                string version = Json.S(os, "version");
                if (!string.IsNullOrEmpty(version) && !System.Text.RegularExpressions.Regex.IsMatch(Environment.OSVersion.VersionString, version)) return false;
                string a = Json.S(os, "arch");
                if (!string.IsNullOrEmpty(a))
                {
                    if (a == "x86" && Environment.Is64BitOperatingSystem) return false;
                    if (a == "arm64" && RuntimeService.CurrentPlatform != "windows-arm64") return false;
                }
            }
            Dictionary<string, object> features = Json.O(rule, "features");
            if (features != null)
            {
                foreach (KeyValuePair<string, object> fkv in features)
                {
                    bool requirement = false;
                    if (fkv.Value is bool) requirement = (bool)fkv.Value;
                    // Лаунчер не включает демо-режим, быстрый запуск и прочие feature-флаги
                    if (requirement) return false;
                }
            }
            return true;
        }

        public static string MavenToPath(string name, string classifier)
        {
            string[] parts = name.Split(':');
            if (parts.Length < 3) return name.Replace(':', '/');
            string group = parts[0].Replace('.', '/');
            string artifact = parts[1];
            string version = parts[2];
            string prefix = group + "/" + artifact + "/" + version + "/" + artifact + "-" + version;
            if (parts.Length >= 4 && !string.IsNullOrEmpty(parts[3])) prefix += "-" + parts[3];
            if (!string.IsNullOrEmpty(classifier)) prefix += "-" + classifier;
            return prefix + ".jar";
        }

        public static List<string> ClasspathEntries(string gameDir, List<Dictionary<string, object>> versionChain, Dictionary<string, object> versionRoot)
        {
            List<string> entries = new List<string>();
            foreach (Dictionary<string, object> root in versionChain)
            {
                foreach (object o in Json.List(root, "libraries"))
                {
                    Dictionary<string, object> lib = o as Dictionary<string, object>;
                    if (lib == null) continue;
                    if (!RulesAllowed(Json.List(lib, "rules"), "windows", Environment.Is64BitOperatingSystem ? "64" : "32")) continue;
                    string classifier = ClassifierForPlatform(lib);
                    string name = Json.S(lib, "name");
                    Dictionary<string, object> downloads = Json.O(lib, "downloads");
                    if (downloads != null)
                    {
                        Dictionary<string, object> artifact = Json.O(downloads, "artifact");
                        if (artifact == null && classifier != null)
                        {
                            Dictionary<string, object> classifiers = Json.O(downloads, "classifiers");
                            if (classifiers != null && classifiers.ContainsKey(classifier)) artifact = Json.O(classifiers, classifier);
                        }
                        if (artifact == null) continue;
                    }
                    string path = Path.Combine(LibrariesDir(gameDir), MavenToPath(name, classifier));
                    if (File.Exists(path) && !entries.Contains(path)) entries.Add(path);
                }
            }
            return entries;
        }
    }
}
