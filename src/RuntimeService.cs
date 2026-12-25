using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;

namespace BlueLauncher
{
    public class RuntimeInfo
    {
        public string Component { get; set; }
        public string VersionName { get; set; }
        public string Platform { get; set; }
        public string JavaExe { get; set; }
        public string JavaHome { get; set; }
        public int MajorVersion { get; set; }
    }

    public static class RuntimeService
    {
        private const string AllUrl = "https://launchermeta.mojang.com/v1/products/java-runtime/2ec0cc96c44e5a76b9c8b7c39df7210883d12871/all.json";
        private static readonly string[] ComponentOrder =
        {
            "java-runtime-delta", "java-runtime-epsilon", "java-runtime-gamma", "java-runtime-beta",
            "java-runtime-alpha", "jre-legacy"
        };

        public static string CurrentPlatform
        {
            get
            {
                string arch = Environment.GetEnvironmentVariable("PROCESSOR_ARCHITECTURE") ?? "";
                bool is64 = Environment.Is64BitOperatingSystem;
                if (arch.IndexOf("ARM64", StringComparison.OrdinalIgnoreCase) >= 0 || !is64 && arch.IndexOf("ARM", StringComparison.OrdinalIgnoreCase) >= 0)
                    return "windows-arm64";
                return is64 ? "windows-x64" : "windows-x86";
            }
        }

        public static string FindBundledJava(string gameDir, string component)
        {
            string root = Path.Combine(gameDir, "runtime", component);
            if (!Directory.Exists(root)) return null;
            foreach (string dir in Directory.GetDirectories(root))
            {
                string exe = Path.Combine(dir, "bin", "java.exe");
                if (File.Exists(exe))
                {
                    string prefix = Path.GetFileName(dir).Length > 3 ? Path.GetFileName(dir).Substring(0, 3) : "0";
                    if (prefix == "win") return exe;
                }
                string nested = Path.Combine(dir, "runtime", "bin", "java.exe");
                if (File.Exists(nested)) return nested;
            }
            return null;
        }

        public static int DetectMajor(HttpRuntimeInfoProbe.JavaInfo info)
        {
            return info != null ? info.Major : 0;
        }

        public static async Task<RuntimeInfo> EnsureRuntimeAsync(string gameDir, int requiredMajor, string componentHint, CancellationToken ct,
            Action<string, double?, string> progress)
        {
            string preferred = componentHint;
            string platform = CurrentPlatform;
            Dictionary<string, object> all = null;
            try
            {
                string json = await HttpUtil.GetStringWithRetryAsync(AllUrl, ct, 3).ConfigureAwait(false);
                all = Json.Obj(json);
            }
            catch { all = null; }

            List<RuntimeInfo> candidates = new List<RuntimeInfo>();
            if (all != null)
            {
                Dictionary<string, object> plat = Json.O(all, platform);
                if (plat != null)
                {
                    foreach (KeyValuePair<string, object> kv in plat)
                    {
                        object[] entries = kv.Value as object[];
                        if (entries == null || entries.Length == 0) continue;
                        Dictionary<string, object> e = entries[0] as Dictionary<string, object>;
                        if (e == null) continue;
                        string ver = Json.S(e, "version");
                        Dictionary<string, object> verObj = Json.O(e, "version");
                        if (verObj != null) ver = Json.S(verObj, "name", ver);
                        Dictionary<string, object> manifest = Json.O(e, "manifest");
                        if (manifest == null) continue;
                        RuntimeInfo info = new RuntimeInfo
                        {
                            Component = kv.Key,
                            VersionName = ver,
                            Platform = platform,
                            MajorVersion = GuessMajor(kv.Key, ver),
                            JavaHome = Path.Combine(gameDir, "runtime", kv.Key, IsArm(platform) ? "windows-arm64" : ("windows-" + (platform == "windows-x86" ? "x86" : "x64")))
                        };
                        info.JavaExe = Path.Combine(info.JavaHome, "bin", "java.exe");
                        candidates.Add(info);
                    }
                }
            }

            RuntimeInfo chosen = candidates.FirstOrDefault(c => c.Component == preferred && c.MajorVersion == requiredMajor)
                ?? candidates.Where(c => c.MajorVersion == requiredMajor).OrderBy(c => ComponentOrder.ToList().IndexOf(c.Component)).FirstOrDefault()
                ?? candidates.FirstOrDefault(c => c.Component == preferred)
                ?? candidates.FirstOrDefault();

            if (chosen == null)
            {
                string bundled = FindBundledJava(gameDir, preferred ?? "");
                if (bundled != null)
                    return new RuntimeInfo { Component = preferred, JavaExe = bundled, JavaHome = Path.GetDirectoryName(Path.GetDirectoryName(bundled)), MajorVersion = requiredMajor };
                return null;
            }

            if (File.Exists(chosen.JavaExe))
            {
                progress("Среда Java " + chosen.VersionName + " уже установлена", null, "");
                return chosen;
            }

            string manifestUrl = "";
            Dictionary<string, object> platNode = Json.O(all, platform);
            if (platNode != null)
            {
                object[] entries = null;
                object arr = null;
                if (platNode.TryGetValue(chosen.Component, out arr)) entries = arr as object[];
                if (entries != null && entries.Length > 0)
                {
                    Dictionary<string, object> e = entries[0] as Dictionary<string, object>;
                    Dictionary<string, object> manifest = Json.O(e, "manifest");
                    manifestUrl = Json.S(manifest, "url");
                }
            }
            if (string.IsNullOrEmpty(manifestUrl)) return null;

            progress("Скачивание Java " + chosen.VersionName + "…", 0, "");
            string manifestJson = await HttpUtil.GetStringWithRetryAsync(manifestUrl, ct, 3).ConfigureAwait(false);
            Dictionary<string, object> manifestRoot = Json.Obj(manifestJson);
            Dictionary<string, object> files = Json.O(manifestRoot, "files");
            if (files == null) return null;

            List<DownloadItem> downloads = new List<DownloadItem>();
            List<string> execNames = new List<string>();
            foreach (KeyValuePair<string, object> kv in files)
            {
                Dictionary<string, object> f = kv.Value as Dictionary<string, object>;
                if (f == null) continue;
                string type = Json.S(f, "type");
                string rel = kv.Key.Replace('/', Path.DirectorySeparatorChar);
                string target = Path.GetFullPath(Path.Combine(chosen.JavaHome, rel));
                if (!target.StartsWith(Path.GetFullPath(chosen.JavaHome), StringComparison.OrdinalIgnoreCase)) continue;
                if (type == "directory") { Directory.CreateDirectory(target); continue; }
                if (type == "link")
                {
                    Directory.CreateDirectory(Path.GetDirectoryName(target));
                    continue;
                }
                Dictionary<string, object> dl = Json.O(f, "downloads");
                Dictionary<string, object> raw = dl != null ? Json.O(dl, "raw") : null;
                if (raw == null) continue;
                if (Json.B(f, "executable", false)) execNames.Add(target);
                downloads.Add(new DownloadItem
                {
                    Url = Json.S(raw, "url"),
                    TargetPath = target,
                    Sha1 = Json.S(raw, "sha1"),
                    Size = Json.L(raw, "size", 0),
                    Label = "Java " + chosen.VersionName
                });
            }

            long totalBytes = downloads.Sum(d => d.Size);
            long doneBytes = 0;
            int fileIndex = 0;
            int totalFiles = downloads.Count;
            object gate = new object();
            int next = 0;
            int lastReported = -1;
            string firstError = null;
            int errorCount = 0;

            Func<Task> worker = async () =>
            {
                while (true)
                {
                    int idx;
                    lock (gate)
                    {
                        if (next >= downloads.Count) return;
                        idx = next++;
                    }
                    DownloadItem item = downloads[idx];
                    try
                    {
                        if (File.Exists(item.TargetPath) && (item.Size == 0 || new FileInfo(item.TargetPath).Length == item.Size))
                        {
                            if (item.Sha1.Length != 40 || HttpUtil.Sha1File(item.TargetPath).Equals(item.Sha1, StringComparison.OrdinalIgnoreCase))
                            {
                                lock (gate) { doneBytes += item.Size; fileIndex++; }
                                continue;
                            }
                        }
                        using (HttpResponseMessage resp = await HttpUtil.Client.GetAsync(item.Url, HttpCompletionOption.ResponseHeadersRead, ct).ConfigureAwait(false))
                        {
                            resp.EnsureSuccessStatusCode();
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
                                        doneBytes += read;
                                        if (progress != null && totalBytes > 0)
                                        {
                                            int pct = (int)Math.Min(99, doneBytes * 100 / totalBytes);
                                            if (pct != lastReported)
                                            {
                                                lastReported = pct;
                                                progress("Скачивание Java " + chosen.VersionName + "…  (" + fileIndex + "/" + totalFiles + ")", pct / 100.0 * 70.0, item.Label);
                                            }
                                        }
                                    }
                                }
                            }
                            if (item.Sha1.Length == 40 && !HttpUtil.Sha1File(temp).Equals(item.Sha1, StringComparison.OrdinalIgnoreCase))
                            {
                                try { File.Delete(temp); } catch { }
                                throw new InvalidOperationException("контрольная сумма файла не совпала");
                            }
                            if (item.Size > 0 && written != item.Size)
                            {
                                try { File.Delete(temp); } catch { }
                                throw new InvalidOperationException("файл загружен не полностью");
                            }
                            if (File.Exists(item.TargetPath)) File.Replace(temp, item.TargetPath, null);
                            else File.Move(temp, item.TargetPath);
                            lock (gate) { fileIndex++; }
                        }
                    }
                    catch (OperationCanceledException) { throw; }
                    catch (Exception ex)
                    {
                        try { string stale = item.TargetPath + ".part"; if (File.Exists(stale)) File.Delete(stale); } catch { }
                        lock (gate)
                        {
                            doneBytes += item.Size;
                            fileIndex++;
                            errorCount++;
                            if (firstError == null) firstError = Path.GetFileName(item.TargetPath) + " — " + ex.Message;
                        }
                        progress("Предупреждение Java: " + Path.GetFileName(item.TargetPath) + " — " + ex.Message, null, "");
                    }
                }
            };

            int workers = Math.Min(8, Math.Max(1, downloads.Count));
            await Task.WhenAll(Enumerable.Range(0, workers).Select(_ => worker())).ConfigureAwait(false);

            foreach (string exec in execNames)
            {
                try { File.SetAttributes(exec, File.GetAttributes(exec) & ~FileAttributes.ReadOnly); } catch { }
            }

            if (!File.Exists(chosen.JavaExe))
            {
                string found = FindBundledJava(gameDir, chosen.Component);
                if (found != null) chosen.JavaExe = found;
            }
            if (!File.Exists(chosen.JavaExe) || errorCount > 0)
            {
                // Без части файлов среда выполнения не запустится: лучше честная ошибка, чем падение Java позже.
                if (!File.Exists(chosen.JavaExe))
                    throw new Exception("Среда Java " + chosen.VersionName + " не были загружены" + (firstError != null ? " (" + firstError + ")" : "") + ". Проверьте интернет и попробуйте снова.");
            }
            return chosen;
        }

        private static bool IsArm(string platform)
        {
            return platform == "windows-arm64";
        }

        private static int GuessMajor(string component, string versionName)
        {
            if (component == "jre-legacy") return 8;
            if (component == "java-runtime-alpha") return 16;
            if (component == "java-runtime-beta" || component == "java-runtime-gamma" || component == "java-runtime-gamma-snapshot") return 17;
            if (component == "java-runtime-delta") return 21;
            if (component == "java-runtime-epsilon") return 25;
            int dot = versionName.IndexOf('.');
            int n;
            if (dot > 0 && int.TryParse(versionName.Substring(0, dot), out n)) return n;
            return 17;
        }
    }
}
