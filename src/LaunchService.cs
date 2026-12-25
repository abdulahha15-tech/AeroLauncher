using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace BlueLauncher
{
    public class LaunchOptions
    {
        public string VersionId { get; set; }
        public string GameDir { get; set; }
        public string JavaPath { get; set; }
        public int MemoryMb { get; set; }
        public int Width { get; set; }
        public int Height { get; set; }
        public bool Fullscreen { get; set; }
        public string JvmArgs { get; set; }
        public string PlayerName { get; set; }
        public string Uuid { get; set; }
        public string AccessToken { get; set; }
        public string UserType { get; set; }
    }

    public class LaunchResult
    {
        public bool Success { get; set; }
        public string Error { get; set; }
        public Process Process { get; set; }
        public string JavaPath { get; set; }
        public string LogPath { get; set; }
    }

    public static class LaunchService
    {
        public const string Version = "1.0.2";

        private static bool IsSafeVersionId(string id)
        {
            if (string.IsNullOrWhiteSpace(id) || id.Length > 128) return false;
            if (id == "." || id == ".." || id.IndexOf("..", StringComparison.Ordinal) >= 0) return false;
            foreach (char c in id)
            {
                bool ok = (c >= 'a' && c <= 'z') || (c >= 'A' && c <= 'Z') || (c >= '0' && c <= '9') || c == '.' || c == '_' || c == '-';
                if (!ok) return false;
            }
            if (id.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0) return false;
            return true;
        }

        public static async Task<LaunchResult> LaunchAsync(LaunchOptions opts, CancellationToken ct, Action<string, double?, string> progress, Action<string> log)
        {
            if (opts == null) throw new ArgumentNullException("opts");
            if (string.IsNullOrWhiteSpace(opts.GameDir)) throw new Exception("Не указана папка игры. Задайте её в настройках лаунчера.");
            string gameDir;
            try { gameDir = Path.GetFullPath(opts.GameDir.Trim()); }
            catch { throw new Exception("Некорректный путь к папке игры: " + opts.GameDir); }
            Directory.CreateDirectory(gameDir);
            string versionId = (opts.VersionId ?? "").Trim();
            if (!IsSafeVersionId(versionId)) throw new Exception("Недопустимый идентификатор версии: " + versionId);
            string versionJsonPath = VersionService.VersionJsonPath(gameDir, versionId);
            if (!File.Exists(versionJsonPath) && versionId.IndexOf("fabric-loader-", StringComparison.OrdinalIgnoreCase) == 0)
            {
                throw new Exception("Профиль Fabric ещё не установлен. Выберите версию и нажмите «Установить».");
            }
            progress("Чтение профиля версии " + versionId + "…", 5, "");

            Dictionary<string, object> versionRoot = await VersionService.LoadVersionJsonAsync(gameDir, versionId, ct).ConfigureAwait(false);
            if (versionRoot == null)
            {
                // Try local only
                if (File.Exists(versionJsonPath)) versionRoot = Json.Obj(File.ReadAllText(versionJsonPath));
            }
            if (versionRoot == null) throw new Exception("Версия " + versionId + " не найдена ни локально, ни в каталоге Minecraft.");

            List<Dictionary<string, object>> chain = new List<Dictionary<string, object>>();
            chain.Add(versionRoot);
            string parentId = Json.S(versionRoot, "inheritsFrom");
            HashSet<string> visited = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            visited.Add(versionId);
            while (!string.IsNullOrEmpty(parentId) && visited.Add(parentId))
            {
                Dictionary<string, object> parent = await VersionService.LoadVersionJsonAsync(gameDir, parentId, ct).ConfigureAwait(false);
                if (parent == null) throw new Exception("Не найден базовый профиль версии: " + parentId);
                chain.Add(parent);
                parentId = Json.S(parent, "inheritsFrom");
            }
            Dictionary<string, object> baseVersion = chain[chain.Count - 1];
            string baseId = Json.S(baseVersion, "id");

            // Write vanilla json if it was downloaded from network
            try
            {
                string bdir = Path.Combine(VersionService.VersionsDir(gameDir), baseId);
                string bjson = Path.Combine(bdir, baseId + ".json");
                if (!File.Exists(bjson) && baseVersion != null)
                {
                    Directory.CreateDirectory(bdir);
                    File.WriteAllText(bjson, Json.ToJson(baseVersion), new UTF8Encoding(false));
                }
            }
            catch { }

            // Ensure base jar exists
            string baseJar = VersionService.VersionJarPath(gameDir, baseId);
            Dictionary<string, object> downloads = Json.O(baseVersion, "downloads");
            Dictionary<string, object> client = downloads != null ? Json.O(downloads, "client") : null;
            double done = 8;
            if (!File.Exists(baseJar) || (client != null && Json.L(client, "size", 0) > 0 && new FileInfo(baseJar).Length != Json.L(client, "size", 0)))
            {
                string url = client != null ? Json.S(client, "url") : "";
                if (string.IsNullOrEmpty(url))
                {
                    VersionManifest manifest = await VersionService.FetchManifestAsync(ct).ConfigureAwait(false);
                    VersionEntry e = manifest.Versions.FirstOrDefault(v => v.Id == baseId);
                    if (e != null)
                    {
                        Dictionary<string, object> fresh = Json.Obj(await HttpUtil.GetStringWithRetryAsync(e.Url, ct, 3).ConfigureAwait(false));
                        Dictionary<string, object> dl2 = Json.O(fresh, "downloads");
                        client = dl2 != null ? Json.O(dl2, "client") : null;
                        if (client != null) url = Json.S(client, "url");
                    }
                }
                if (string.IsNullOrEmpty(url)) throw new Exception("Не найден адрес client jar для версии " + baseId);
                Directory.CreateDirectory(Path.GetDirectoryName(baseJar));
                progress("Скачивание клиента Minecraft " + baseId + "…", 8, baseJar);
                await HttpUtil.DownloadToFileAsync(url, baseJar, ct, p =>
                {
                    done = 8 + p * 0.10;
                }).ConfigureAwait(false);
            }
            done = Math.Max(done, 18);
            progress(null, done, null);
            ProgressBox pbox = new ProgressBox(done);

            // Libraries
            progress("Проверка библиотек…", done, "");
            List<Fixup> fixups = await VersionService.DownloadLibrariesAsync(gameDir, chain, versionRoot, ct, progress, pbox, done).ConfigureAwait(false);
            double afterLibs = pbox.Value;

            // Assets
            progress("Проверка ресурсов игры…", afterLibs, "");
            await VersionService.DownloadAssetsAsync(gameDir, baseVersion, ct, progress, pbox, afterLibs).ConfigureAwait(false);
            done = Math.Max(pbox.Value, 58);

            // Natives
            string nativesDir = Path.Combine(VersionService.VersionsDir(gameDir), versionId, "natives");
            Directory.CreateDirectory(nativesDir);
            ExtractNatives(gameDir, chain, nativesDir);

            // Java
            string javaPath = opts.JavaPath;
            string componentHint = "";
            Dictionary<string, object> javaVersion = Json.O(baseVersion, "javaVersion");
            int requiredMajor = javaVersion != null ? Json.I(javaVersion, "majorVersion", 8) : 8;
            componentHint = Json.S(javaVersion, "component", "");
            if (string.IsNullOrEmpty(componentHint))
            {
                if (requiredMajor >= 21) componentHint = "java-runtime-delta";
                else if (requiredMajor >= 17) componentHint = "java-runtime-gamma";
                else if (requiredMajor >= 16) componentHint = "java-runtime-alpha";
                else componentHint = "jre-legacy";
            }

            if (string.IsNullOrWhiteSpace(javaPath) || !File.Exists(javaPath) || !IsJavaCompatible(javaPath, requiredMajor))
            {
                javaPath = null;
                if (!string.IsNullOrEmpty(componentHint))
                    javaPath = RuntimeService.FindBundledJava(gameDir, componentHint);
                if (javaPath == null)
                {
                    foreach (string comp in new[] { componentHint, "java-runtime-delta", "java-runtime-gamma", "java-runtime-beta", "jre-legacy", "java-runtime-alpha" })
                    {
                        if (string.IsNullOrEmpty(comp)) continue;
                        string candidate = RuntimeService.FindBundledJava(gameDir, comp);
                        if (candidate != null && IsJavaCompatible(candidate, requiredMajor)) { javaPath = candidate; break; }
                    }
                }
                if (javaPath == null)
                {
                    progress("Подготовка среды Java " + requiredMajor + "…", 60, "");
                    try
                    {
                        RuntimeInfo rt = await RuntimeService.EnsureRuntimeAsync(gameDir, requiredMajor, componentHint, ct, (t, p, d) =>
                        {
                            double? pct = p.HasValue ? (double?)(60 + p.Value * 0.35) : null;
                            progress(t, pct, d);
                        }).ConfigureAwait(false);
                        if (rt != null && File.Exists(rt.JavaExe)) javaPath = rt.JavaExe;
                    }
                    catch (OperationCanceledException) { throw; }
                    catch (Exception ex)
                    {
                        progress("Java " + requiredMajor + " не скачалась: " + ex.Message, null, "");
                    }
                }
            }

            if (string.IsNullOrEmpty(javaPath) || !File.Exists(javaPath) || !IsJavaCompatible(javaPath, requiredMajor))
            {
                // Last chance: check system Java versions
                string system = FindSystemJavaFor(requiredMajor);
                if (system != null) javaPath = system;
            }
            if (string.IsNullOrEmpty(javaPath) || !File.Exists(javaPath))
                throw new Exception("Не найдена Java " + requiredMajor + " и не удалось скачать среду выполнения. Укажите путь к java.exe в настройках.");
            if (!IsJavaCompatible(javaPath, requiredMajor))
                throw new Exception("Для этой версии нужна Java " + requiredMajor + " или новее, а выбрана неподходящая: " + javaPath + ". Укажите нужную Java в настройках или нажмите «Авто».");
            progress("Java " + requiredMajor + "+ найдена: " + javaPath, null, "");

            done = Math.Max(done, 96);
            progress("Формирование команды запуска…", done, "");

            // Build classpath
            List<string> classpath = new List<string>();
            classpath.AddRange(VersionService.ClasspathEntries(gameDir, chain, versionRoot));
            classpath.Add(baseJar);
            string classpathStr = string.Join(";", classpath.Distinct());

            // Main class
            string mainClass = Json.S(versionRoot, "mainClass");
            if (string.IsNullOrEmpty(mainClass)) mainClass = Json.S(baseVersion, "mainClass");

            // Arguments
            List<string> cmdArgs = new List<string>();
            int mem = opts.MemoryMb;
            if (mem <= 0)
            {
                long totalMb = GetTotalPhysicalMemoryMb();
                mem = (int)Math.Min(8192, Math.Max(1024, totalMb / 2));
                if (mem < 2048) mem = 1024;
                mem = (mem / 256) * 256;
            }
            cmdArgs.Add("-Xms" + Math.Min(512, mem) + "M");
            cmdArgs.Add("-Xmx" + mem + "M");
            cmdArgs.Add("-XX:+UnlockExperimentalVMOptions");
            cmdArgs.Add("-XX:+UseG1GC");
            cmdArgs.Add("-XX:G1NewSizePercent=20");
            cmdArgs.Add("-XX:G1ReservePercent=20");
            cmdArgs.Add("-XX:MaxGCPauseMillis=50");
            cmdArgs.Add("-XX:G1HeapRegionSize=32M");
            cmdArgs.Add("-Dfile.encoding=UTF-8");
            cmdArgs.Add("-Dstdout.encoding=UTF-8");
            cmdArgs.Add("-Dstderr.encoding=UTF-8");
            cmdArgs.Add("-Djava.library.path=" + nativesDir);
            cmdArgs.Add("-Dminecraft.launcher.brand=BlueLauncher");
            cmdArgs.Add("-Dminecraft.launcher.version=" + Version);

            Dictionary<string, object> logging = Json.O(baseVersion, "logging");
            if (logging != null)
            {
                Dictionary<string, object> loggingClient = Json.O(logging, "client");
                if (loggingClient != null)
                {
                    string arg = Json.S(loggingClient, "argument");
                    Dictionary<string, object> fileObj = Json.O(loggingClient, "file");
                    string logId = Json.S(fileObj, "id");
                    string logUrl = Json.S(fileObj, "url");
                    if (!string.IsNullOrEmpty(arg) && !string.IsNullOrEmpty(logId) && !string.IsNullOrEmpty(logUrl))
                    {
                        string logPath = Path.Combine(VersionService.AssetsDir(gameDir), "log_configs", logId);
                        try
                        {
                            if (!File.Exists(logPath))
                            {
                                Directory.CreateDirectory(Path.GetDirectoryName(logPath));
                                await HttpUtil.DownloadToFileAsync(logUrl, logPath, ct, null).ConfigureAwait(false);
                            }
                            cmdArgs.Add(arg.Replace("${path}", logPath));
                        }
                        catch { }
                    }
                }
            }

            string playerName = string.IsNullOrWhiteSpace(opts.PlayerName) ? "Player" : opts.PlayerName.Trim();
            // Sanitize nickname
            StringBuilder cleanName = new StringBuilder();
            foreach (char c in playerName) if (char.IsLetterOrDigit(c) || c == '_') cleanName.Append(c);
            playerName = cleanName.Length > 0 ? cleanName.ToString() : "Player";
            if (playerName.Length > 16) playerName = playerName.Substring(0, 16);

            string assetsIndexName = "legacy";
            Dictionary<string, object> ai = Json.O(baseVersion, "assetIndex");
            if (ai != null) assetsIndexName = Json.S(ai, "id", "legacy");

            // User-supplied extra JVM args
            if (!string.IsNullOrWhiteSpace(opts.JvmArgs))
            {
                foreach (string a in SplitArgs(opts.JvmArgs)) cmdArgs.Add(a);
            }

            string assetRoot = VersionService.AssetsDir(gameDir);
            string gameAssets = Path.Combine(assetRoot, "virtual");
            string launcherProfilesDir = Path.Combine(gameDir, "launcher");
            string versionType = Json.S(baseVersion, "type", "release");
            string versionName = Json.S(baseVersion, "id", baseId);

            // JVM args from version json
            List<Dictionary<string, object>> allRoots = new List<Dictionary<string, object>>();
            allRoots.AddRange(chain);

            // Лицензия Microsoft: настоящие UUID, токен и тип пользователя msa
            bool licensed = !string.IsNullOrWhiteSpace(opts.AccessToken) && !string.IsNullOrWhiteSpace(opts.Uuid);
            string authUuid = licensed ? opts.Uuid.Trim() : HttpUtil.Md5Hex(playerName);
            string authToken = licensed ? opts.AccessToken.Trim() : "0";
            string authUserType = licensed ? (string.IsNullOrWhiteSpace(opts.UserType) ? "msa" : opts.UserType) : "legacy";

            // Add substitution map helper
            Func<string, string> sub = s => s
                .Replace("${auth_player_name}", playerName)
                .Replace("${version_name}", versionId)
                .Replace("${game_directory}", gameDir)
                .Replace("${assets_root}", assetRoot)
                .Replace("${game_assets}", gameAssets)
                .Replace("${assets_index_name}", assetsIndexName)
                .Replace("${auth_uuid}", authUuid)
                .Replace("${auth_access_token}", authToken)
                .Replace("${auth_session}", authToken)
                .Replace("${clientid}", "0")
                .Replace("${auth_xuid}", "0")
                .Replace("${user_type}", authUserType)
                .Replace("${version_type}", versionType)
                .Replace("${user_properties}", "{}")
                .Replace("${launcher_name}", "BlueLauncher")
                .Replace("${launcher_version}", Version)
                .Replace("${natives_directory}", nativesDir)
                .Replace("${classpath}", classpathStr)
                .Replace("${classpath_separator}", ";")
                .Replace("${library_directory}", VersionService.LibrariesDir(gameDir))
                .Replace("${resolution_width}", opts.Width.ToString())
                .Replace("${resolution_height}", opts.Height.ToString())
                .Replace("${quickPlayPath}", "")
                .Replace("${quickPlaySingleplayer}", "")
                .Replace("${quickPlayMultiplayer}", "")
                .Replace("${quickPlayRealms}", "");

            // JVM-style args appearing in json arguments (for older versions)
            bool usedJsonArgs = false;
            bool hasFullscreenArg = false;
            foreach (Dictionary<string, object> root in chain)
            {
                Dictionary<string, object> arguments = Json.O(root, "arguments");
                if (arguments == null) continue;
                if (Json.List(arguments, "game").Count > 0) usedJsonArgs = true;
                bool skipNextJvmValue = false;
                foreach (object o in Json.List(arguments, "jvm"))
                {
                    List<string> expanded = ExpandArg(o, sub, "windows", Environment.Is64BitOperatingSystem ? "64" : "32");
                    foreach (string a in expanded)
                    {
                        if (skipNextJvmValue) { skipNextJvmValue = false; continue; }
                        if (a == "-Djava.library.path=${natives_directory}" || a.StartsWith("-Djava.library.path=")) continue;
                        if (a == "-Djava.library.path") { skipNextJvmValue = true; continue; }
                        if (a.StartsWith("-Dminecraft.launcher")) continue;
                        if (a == "-cp" || a == "-classpath") { skipNextJvmValue = true; continue; }
                        if (a == classpathStr && a.IndexOf(';') >= 0) continue;
                        cmdArgs.Add(a);
                    }
                }
            }
            // Моды Fabric хранятся в папке выбранной версии: versions\<id>\mods
            if (versionId.IndexOf("fabric-loader-", StringComparison.OrdinalIgnoreCase) == 0)
            {
                string versionModsDir = ModService.ModsDir(gameDir, versionId);
                try { Directory.CreateDirectory(versionModsDir); } catch { }
                cmdArgs.Add("-Dfabric.addMods=" + versionModsDir);
            }
            // Remove NBT / custom -Djava.library.path duplicates not included above
            cmdArgs.Add("-cp");
            cmdArgs.Add(classpathStr);
            cmdArgs.Add(mainClass);

            // Game arguments
            if (usedJsonArgs)
            {
                foreach (Dictionary<string, object> root in chain)
                {
                    Dictionary<string, object> arguments = Json.O(root, "arguments");
                    if (arguments == null) continue;
                    foreach (object o in Json.List(arguments, "game"))
                    {
                        foreach (string a in ExpandArg(o, sub, "windows", Environment.Is64BitOperatingSystem ? "64" : "32"))
                        {
                            if (a == "--fullscreen") hasFullscreenArg = true;
                            cmdArgs.Add(a);
                        }
                    }
                }
                if (opts.Fullscreen && !hasFullscreenArg) cmdArgs.Add("--fullscreen");
                if (opts.Width > 0 && opts.Height > 0)
                {
                    cmdArgs.Add("--width"); cmdArgs.Add(opts.Width.ToString());
                    cmdArgs.Add("--height"); cmdArgs.Add(opts.Height.ToString());
                }
            }
            else
            {
                // Old versions: legacy arguments
                Dictionary<string, object> mcArgs = Json.O(baseVersion, "minecraftArguments");
                if (mcArgs != null)
                {
                    string legacy = Json.S(baseVersion, "minecraftArguments");
                    bool addedResolution = false;
                    foreach (string a in SplitArgs(legacy))
                    {
                        string a2 = sub(a);
                        if (a2 == "--width" || a2 == "--height")
                        {
                            // Старые версии: --width/--height уже есть в шаблоне — подставляем один раз и только валидные значения.
                            if (!addedResolution && opts.Width > 0 && opts.Height > 0)
                            {
                                cmdArgs.Add("--width"); cmdArgs.Add(opts.Width.ToString());
                                cmdArgs.Add("--height"); cmdArgs.Add(opts.Height.ToString());
                                addedResolution = true;
                            }
                            continue;
                        }
                        cmdArgs.Add(a2);
                    }
                }
                else
                {
                    cmdArgs.Add("--username"); cmdArgs.Add(playerName);
                    cmdArgs.Add("--version"); cmdArgs.Add(versionId);
                    cmdArgs.Add("--gameDir"); cmdArgs.Add(gameDir);
                    cmdArgs.Add("--assetsDir"); cmdArgs.Add(assetRoot);
                    cmdArgs.Add("--assetIndex"); cmdArgs.Add(assetsIndexName);
                    cmdArgs.Add("--uuid"); cmdArgs.Add(authUuid);
                    cmdArgs.Add("--accessToken"); cmdArgs.Add(authToken);
                    cmdArgs.Add("--userType"); cmdArgs.Add(authUserType);
                    cmdArgs.Add("--userProperties"); cmdArgs.Add("{}");
                }
                if (opts.Fullscreen) cmdArgs.Add("--fullscreen");
            }

            // Legacy asset virtual dir
            try
            {
                string virtualDir = Path.Combine(assetRoot, "virtual", assetsIndexName);
                if (!Directory.Exists(virtualDir) && File.Exists(Path.Combine(assetRoot, "indexes", assetsIndexName + ".json")))
                {
                    ExtractVirtualAssets(assetRoot, assetsIndexName);
                }
            }
            catch { }

            string launchLogPath = Path.Combine(AppPaths.LogsDirectory, "launch-" + DateTime.Now.ToString("yyyyMMdd-HHmmss") + ".log");
            Directory.CreateDirectory(AppPaths.LogsDirectory);
            // Токены лицензии в журнал не пишем.
            List<string> logArgs = new List<string>();
            for (int li = 0; li < cmdArgs.Count; li++)
            {
                string la = cmdArgs[li];
                if (la == "--accessToken" || la == "--refreshToken")
                {
                    logArgs.Add(la);
                    if (li + 1 < cmdArgs.Count) logArgs.Add("***");
                    li++;
                    continue;
                }
                if (la.StartsWith("--accessToken=", StringComparison.OrdinalIgnoreCase)) { logArgs.Add("--accessToken=***"); continue; }
                logArgs.Add(la);
            }
            string cmdLog = "JAVA: " + javaPath + "\r\n" + "ARGS: " + string.Join(" ", logArgs.Select(QuoteForLog)) + "\r\n\r\n";
            try { File.WriteAllText(launchLogPath, cmdLog, new UTF8Encoding(false)); } catch { }

            ProcessStartInfo psi = new ProcessStartInfo();
            psi.FileName = javaPath;
            psi.WorkingDirectory = gameDir;
            psi.UseShellExecute = false;
            psi.CreateNoWindow = true;
            psi.RedirectStandardOutput = true;
            psi.RedirectStandardError = true;
            psi.StandardOutputEncoding = Encoding.UTF8;
            psi.StandardErrorEncoding = Encoding.UTF8;
            StringBuilder argBuilder = new StringBuilder();
            foreach (string a in cmdArgs)
            {
                if (argBuilder.Length > 0) argBuilder.Append(' ');
                argBuilder.Append(QuoteArg(a));
            }
            psi.Arguments = argBuilder.ToString();

            progress("Запуск Minecraft " + versionId + "…", 100, "Java: " + javaPath);
            Process proc = new Process();
            proc.StartInfo = psi;
            proc.OutputDataReceived += (s, e) => { if (e.Data != null) { try { File.AppendAllText(launchLogPath, e.Data + "\r\n", new UTF8Encoding(false)); } catch { } } };
            proc.ErrorDataReceived += (s, e) => { if (e.Data != null) { try { File.AppendAllText(launchLogPath, e.Data + "\r\n", new UTF8Encoding(false)); } catch { } } };
            proc.EnableRaisingEvents = true;
            proc.Start();
            proc.BeginOutputReadLine();
            proc.BeginErrorReadLine();
            return new LaunchResult { Success = true, Process = proc, JavaPath = javaPath, LogPath = launchLogPath };
        }

        private static List<string> ExpandArg(object o, Func<string, string> sub, string osName, string arch)
        {
            List<string> result = new List<string>();
            string s = o as string;
            if (s != null) { result.Add(sub(s)); return result; }
            Dictionary<string, object> ruleObj = o as Dictionary<string, object>;
            if (ruleObj == null) return result;
            List<object> rules = Json.FromObject(ruleObj.ContainsKey("rules") ? ruleObj["rules"] : null);
            if (rules.Count > 0)
            {
                if (!VersionService.RulesAllowed(rules, osName, arch)) return result;
            }
            object val = ruleObj.ContainsKey("value") ? ruleObj["value"] : null;
            List<string> raw = new List<string>();
            if (val is string) raw.Add((string)val);
            else
            {
                foreach (object v in Json.FromObject(val)) if (v is string) raw.Add((string)v);
            }
            foreach (string r in raw)
            {
                if (r.IndexOf(' ') >= 0 && r.IndexOf("${", StringComparison.Ordinal) >= 0 && r.IndexOf("${classpath}", StringComparison.Ordinal) < 0)
                {
                    foreach (string p in SplitPlain(r)) result.Add(sub(p));
                }
                else result.Add(sub(r));
            }
            return result;
        }

        private static List<string> SplitPlain(string text)
        {
            List<string> parts = new List<string>();
            if (string.IsNullOrEmpty(text)) return parts;
            StringBuilder cur = new StringBuilder();
            foreach (char c in text)
            {
                if (char.IsWhiteSpace(c))
                {
                    if (cur.Length > 0) { parts.Add(cur.ToString()); cur.Length = 0; }
                    continue;
                }
                cur.Append(c);
            }
            if (cur.Length > 0) parts.Add(cur.ToString());
            return parts;
        }

        private static void ExtractNatives(string gameDir, List<Dictionary<string, object>> chain, string nativesDir)
        {
            foreach (Dictionary<string, object> root in chain)
            {
                foreach (object o in Json.List(root, "libraries"))
                {
                    Dictionary<string, object> lib = o as Dictionary<string, object>;
                    if (lib == null) continue;
                    if (!VersionService.RulesAllowed(Json.List(lib, "rules"), "windows", Environment.Is64BitOperatingSystem ? "64" : "32")) continue;
                    string classifier = VersionService.ClassifierForPlatform(lib);
                    if (classifier == null) continue;
                    Dictionary<string, object> downloads = Json.O(lib, "downloads");
                    if (downloads == null) continue;
                    Dictionary<string, object> classifiers = Json.O(downloads, "classifiers");
                    Dictionary<string, object> artifact = null;
                    if (classifiers != null && classifiers.ContainsKey(classifier)) artifact = Json.O(classifiers, classifier);
                    if (artifact == null) continue;
                    string path = Path.Combine(VersionService.LibrariesDir(gameDir), VersionService.MavenToPath(Json.S(lib, "name"), classifier));
                    if (!File.Exists(path)) continue;
                    try
                    {
                        using (ZipArchive zip = ZipFile.OpenRead(path))
                        {
                            foreach (ZipArchiveEntry entry in zip.Entries)
                            {
                                if (entry.FullName.EndsWith("/")) continue;
                                string name = entry.Name;
                                if (string.IsNullOrEmpty(name)) continue;
                                if (name.EndsWith(".META-INF", StringComparison.OrdinalIgnoreCase) && !name.EndsWith(".dll", StringComparison.OrdinalIgnoreCase)) continue;
                                // skip manifest / signature files
                                if (name.Equals("MANIFEST.MF", StringComparison.OrdinalIgnoreCase)) continue;
                                string ext = Path.GetExtension(name).ToLowerInvariant();
                                if (ext != ".dll" && ext != ".so" && ext != ".dylib" && ext != ".jnilib") continue;
                                string target = Path.Combine(nativesDir, name);
                                if (!File.Exists(target)) entry.ExtractToFile(target, false);
                            }
                        }
                    }
                    catch { }
                }
            }
        }

        private static void ExtractVirtualAssets(string assetRoot, string indexName)
        {
            string indexPath = Path.Combine(assetRoot, "indexes", indexName + ".json");
            if (!File.Exists(indexPath)) return;
            Dictionary<string, object> indexRoot = Json.Obj(File.ReadAllText(indexPath));
            Dictionary<string, object> objects = Json.O(indexRoot, "objects");
            if (objects == null) return;
            bool virtualOnly = Json.B(indexRoot, "virtual", false) || !Json.Has(indexRoot, "map_to_resources");
            foreach (KeyValuePair<string, object> kv in objects)
            {
                Dictionary<string, object> o = kv.Value as Dictionary<string, object>;
                if (o == null) continue;
                string hash = Json.S(o, "hash");
                if (hash.Length < 2) continue;
                string src = Path.Combine(assetRoot, "objects", hash.Substring(0, 2), hash);
                if (!File.Exists(src)) continue;
                string dst = Path.Combine(assetRoot, "virtual", indexName, kv.Key.Replace('/', Path.DirectorySeparatorChar));
                Directory.CreateDirectory(Path.GetDirectoryName(dst));
                if (!File.Exists(dst)) File.Copy(src, dst, true);
            }
        }

        private static List<string> SplitArgs(string text)
        {
            List<string> args = new List<string>();
            if (string.IsNullOrEmpty(text)) return args;
            StringBuilder current = new StringBuilder();
            bool inQuotes = false;
            foreach (char c in text)
            {
                if (c == '"') { inQuotes = !inQuotes; continue; }
                if (char.IsWhiteSpace(c) && !inQuotes)
                {
                    if (current.Length > 0) { args.Add(current.ToString()); current.Length = 0; }
                    continue;
                }
                current.Append(c);
            }
            if (current.Length > 0) args.Add(current.ToString());
            return args;
        }

        private static string QuoteArg(string a)
        {
            if (a.Length == 0) return "\"\"";
            if (a.IndexOfAny(new[] { ' ', '\t', '"', '\\' }) < 0) return a;
            StringBuilder sb = new StringBuilder();
            sb.Append('"');
            int backslashes = 0;
            foreach (char c in a)
            {
                if (c == '\\') { backslashes++; continue; }
                if (c == '"')
                {
                    sb.Append('\\', backslashes * 2 + 1);
                    sb.Append('"');
                    backslashes = 0;
                    continue;
                }
                if (backslashes > 0) { sb.Append('\\', backslashes); backslashes = 0; }
                sb.Append(c);
            }
            if (backslashes > 0) sb.Append('\\', backslashes * 2);
            sb.Append('"');
            return sb.ToString();
        }

        private static string QuoteForLog(string a)
        {
            return a.IndexOf(' ') >= 0 ? "\"" + a + "\"" : a;
        }

        private static long GetTotalPhysicalMemoryMb()
        {
            try
            {
                long bytes = 0;
                using (Microsoft.Win32.RegistryKey key = Microsoft.Win32.Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Control\Session Manager\Memory Management"))
                {
                    object v = key != null ? key.GetValue("TotalPhysicalMemory") : null;
                    if (v != null) bytes = Convert.ToInt64(v);
                }
                if (bytes > 0) return bytes / (1024 * 1024);
            }
            catch { }
            return 8192;
        }

        public static bool IsJavaCompatible(string javaExe, int requiredMajor)
        {
            if (string.IsNullOrEmpty(javaExe) || !File.Exists(javaExe)) return false;
            string home = Path.GetDirectoryName(Path.GetDirectoryName(javaExe));
            string release = Path.Combine(home, "release");
            try
            {
                if (File.Exists(release))
                {
                    foreach (string line in File.ReadAllLines(release))
                    {
                        if (line.StartsWith("JAVA_VERSION=", StringComparison.OrdinalIgnoreCase))
                        {
                            string v = line.Substring("JAVA_VERSION=".Length).Trim().Trim('"');
                            int m = ParseJavaMajor(v);
                            if (m > 0) return m >= requiredMajor;
                        }
                    }
                }
            }
            catch { }
            string name = Path.GetFileName(home) ?? "";
            int guessed = ParseJavaMajorFromName(name);
            if (guessed > 0) return guessed >= requiredMajor;
            // Нет release-файла и имя папки не помогло (например, javapath-обёртка Oracle из PATH):
            // спрашиваем версию у самой java.exe.
            int probed = ProbeJavaMajor(javaExe);
            if (probed > 0) return probed >= requiredMajor;
            return false;
        }

        private static int ProbeJavaMajor(string javaExe)
        {
            try
            {
                ProcessStartInfo psi = new ProcessStartInfo();
                psi.FileName = javaExe;
                psi.Arguments = "-version";
                psi.UseShellExecute = false;
                psi.CreateNoWindow = true;
                psi.RedirectStandardError = true;
                psi.RedirectStandardOutput = true;
                using (Process p = Process.Start(psi))
                {
                    if (p == null) return 0;
                    string err = p.StandardError.ReadToEnd();
                    string outp = p.StandardOutput.ReadToEnd();
                    string all = (err ?? "") + "\n" + (outp ?? "");
                    int idx = all.IndexOf("version \"", StringComparison.OrdinalIgnoreCase);
                    if (idx < 0) return 0;
                    int start = idx + "version \"".Length;
                    int end = all.IndexOf('"', start);
                    if (end <= start) return 0;
                    return ParseJavaMajor(all.Substring(start, end - start));
                }
            }
            catch { return 0; }
        }

        private static int ParseJavaMajor(string version)
        {
            try
            {
                string v = version.Trim();
                if (v.StartsWith("1."))
                {
                    string rest = v.Substring(2);
                    int dot = rest.IndexOf('.');
                    int n;
                    return int.TryParse(dot >= 0 ? rest.Substring(0, dot) : rest, out n) ? n : 0;
                }
                int dot2 = v.IndexOfAny(new[] { '.', '-', '_', '+' });
                int major;
                return int.TryParse(dot2 >= 0 ? v.Substring(0, dot2) : v, out major) ? major : 0;
            }
            catch { return 0; }
        }

        private static int ParseJavaMajorFromName(string name)
        {
            try
            {
                if (string.IsNullOrEmpty(name)) return 0;
                if (name.IndexOf("1.8", StringComparison.OrdinalIgnoreCase) >= 0) return 8;
                foreach (System.Text.RegularExpressions.Match m in System.Text.RegularExpressions.Regex.Matches(name, @"(?:jdk|jre|java|jre-)?[-_]?(\d{1,2})(?:\.|$|[-_])"))
                {
                    int n;
                    if (int.TryParse(m.Groups[1].Value, out n) && n >= 8 && n <= 30) return n;
                }
            }
            catch { }
            return 0;
        }

        public static string FindSystemJavaFor(int requiredMajor)
        {
            List<string> candidates = new List<string>();
            foreach (string root in new[] { @"C:\Program Files\Java", @"C:\Program Files\Eclipse Adoptium", @"C:\Program Files\AdoptOpenJDK", @"C:\Program Files\Microsoft", @"C:\Program Files (x86)\Java", @"C:\Program Files\Zulu", @"C:\Program Files\BellSoft", @"C:\Program Files\Amazon Corretto" })
            {
                try
                {
                    if (!Directory.Exists(root)) continue;
                    foreach (string dir in Directory.GetDirectories(root))
                    {
                        string exe = Path.Combine(dir, "bin", "java.exe");
                        if (File.Exists(exe)) candidates.Add(exe);
                    }
                }
                catch { }
            }
            // Prefer exact match, then the closest newer version
            string best = null;
            int bestScore = int.MaxValue;
            foreach (string c in candidates)
            {
                string home = Path.GetDirectoryName(Path.GetDirectoryName(c));
                int major = 0;
                string release = Path.Combine(home, "release");
                try
                {
                    if (File.Exists(release))
                    {
                        foreach (string line in File.ReadAllLines(release))
                            if (line.StartsWith("JAVA_VERSION=", StringComparison.OrdinalIgnoreCase))
                                major = ParseJavaMajor(line.Substring("JAVA_VERSION=".Length).Trim().Trim('"'));
                    }
                }
                catch { }
                if (major == 0) major = ParseJavaMajorFromName(Path.GetFileName(home) ?? "");
                if (major < requiredMajor) continue;
                int score = major - requiredMajor;
                if (score < bestScore) { bestScore = score; best = c; }
            }
            return best;
        }

        public static string FindSystemJava(string major)
        {
            return FindSystemJavaFor(21);
        }
    }
}
