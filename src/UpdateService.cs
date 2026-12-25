using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace BlueLauncher
{
    public class UpdateInfo
    {
        public string Version { get; set; }
        public string Notes { get; set; }
        public string Url { get; set; }
        public string Sha256 { get; set; }
        public long Size { get; set; }
        public bool Mandatory { get; set; }
        public string FeedUrl { get; set; }
        public string Published { get; set; }
        // Архив с интерфейсом и ресурсами (Assets.zip): кладётся рядом с exe и распаковывается при обновлении,
        // иначе новый exe со старым Aero.xaml может не запуститься.
        public string AssetsUrl { get; set; }
        public string AssetsSha256 { get; set; }
        public long AssetsSize { get; set; }

        public bool HasAssets { get { return !string.IsNullOrEmpty(AssetsUrl); } }

        public string SizeText
        {
            get
            {
                if (Size <= 0) return "";
                if (Size >= 1048576) return (Size / 1048576.0).ToString("0.0", CultureInfo.InvariantCulture) + " МБ";
                if (Size >= 1024) return (Size / 1024.0).ToString("0", CultureInfo.InvariantCulture) + " КБ";
                return Size + " Б";
            }
        }
    }

    public static class UpdateService
    {
        public static string CurrentVersion
        {
            get { return LaunchService.Version; }
        }

        public static string UpdatesDirectory
        {
            get { return Path.Combine(AppPaths.AppDirectory, "Updates"); }
        }

        public const string RawFeedFileName = "news-feed.json";

        public static bool IsHttp(string url)
        {
            if (string.IsNullOrWhiteSpace(url)) return false;
            string u = url.Trim();
            return u.StartsWith("https://", StringComparison.OrdinalIgnoreCase) || u.StartsWith("http://", StringComparison.OrdinalIgnoreCase);
        }

        public static int[] ParseVersion(string version)
        {
            string v = (version ?? "").Trim();
            if (v.StartsWith("v", StringComparison.OrdinalIgnoreCase)) v = v.Substring(1);
            int dash = v.IndexOfAny(new[] { '-', '+', ' ' });
            if (dash >= 0) v = v.Substring(0, dash);
            string[] parts = v.Split('.');
            int[] nums = new int[4];
            for (int i = 0; i < nums.Length; i++)
            {
                int n = 0;
                if (i < parts.Length) int.TryParse(parts[i].Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out n);
                nums[i] = n;
            }
            return nums;
        }

        public static bool IsNewer(string candidate, string current)
        {
            int[] a = ParseVersion(candidate);
            int[] b = ParseVersion(current);
            for (int i = 0; i < 4; i++)
            {
                if (a[i] != b[i]) return a[i] > b[i];
            }
            return false;
        }

        public static string ResolveUrl(string feedUrl, string url)
        {
            if (string.IsNullOrWhiteSpace(url)) return "";
            string u = url.Trim();
            if (IsHttp(u)) return u;
            string feed = (feedUrl ?? "").Trim();
            if (IsHttp(feed))
            {
                Uri baseUri;
                if (Uri.TryCreate(feed, UriKind.Absolute, out baseUri))
                {
                    Uri resolved;
                    if (Uri.TryCreate(baseUri, u, out resolved)) return resolved.AbsoluteUri;
                }
                return u;
            }
            if (Path.IsPathRooted(u)) return u;
            try
            {
                string feedPath = Path.GetFullPath(feed);
                string dir = Path.GetDirectoryName(feedPath);
                if (string.IsNullOrEmpty(dir)) return u;
                return Path.GetFullPath(Path.Combine(dir, u));
            }
            catch { return u; }
        }

        public static UpdateInfo ParseFeed(string json, string feedUrl)
        {
            Dictionary<string, object> o = Json.Obj(json);
            if (o == null) throw new InvalidOperationException("Пустой ответ канала обновлений.");
            UpdateInfo info = new UpdateInfo();
            info.Version = (Json.S(o, "version", "") ?? "").Trim();
            info.Notes = Json.S(o, "notes", "");
            info.Url = ResolveUrl(feedUrl, Json.S(o, "url", ""));
            info.Sha256 = (Json.S(o, "sha256", "") ?? "").Trim().ToLowerInvariant();
            info.Size = Json.L(o, "size", 0);
            info.Mandatory = Json.B(o, "mandatory", false);
            info.FeedUrl = feedUrl ?? "";
            info.Published = (Json.S(o, "published", "") ?? "").Trim();
            if (info.Size < 0) info.Size = 0;
            info.AssetsUrl = ResolveUrl(feedUrl, Json.S(o, "assets", ""));
            info.AssetsSha256 = (Json.S(o, "assetsSha256", "") ?? "").Trim().ToLowerInvariant();
            info.AssetsSize = Json.L(o, "assetsSize", 0);
            if (info.Version.Length == 0) throw new InvalidOperationException("В канале обновлений не указана версия (version).");
            if (info.Url.Length == 0) throw new InvalidOperationException("В канале обновлений не указан адрес файла (url).");
            return info;
        }

        public static bool IsValidSha256(string sha)
        {
            if (string.IsNullOrEmpty(sha) || sha.Length != 64) return false;
            foreach (char c in sha)
            {
                bool ok = (c >= '0' && c <= '9') || (c >= 'a' && c <= 'f') || (c >= 'A' && c <= 'F');
                if (!ok) return false;
            }
            return true;
        }

        public static string PreparedAssetsPath(UpdateInfo info)
        {
            return Path.Combine(UpdatesDirectory, "BlueLauncher-" + SafeVersion(info.Version) + "-assets.zip");
        }

        public static async Task<UpdateInfo> CheckAsync(string feedUrl, CancellationToken ct)
        {
            if (string.IsNullOrWhiteSpace(feedUrl)) return null;
            string feed = feedUrl.Trim();
            string json = await HttpUtil.GetStringWithRetryAsync(feed, ct, 2).ConfigureAwait(false);
            UpdateInfo info = ParseFeed(json, feed);
            if (!IsNewer(info.Version, CurrentVersion)) return null;
            return info;
        }

        /// <summary>Канал по умолчанию: update.json рядом с exe или в папке Assets установленного лаунчера.</summary>
        public static string DiscoverFeedUrl()
        {
            try
            {
                string[] candidates =
                {
                    Path.Combine(AppPaths.AppDirectory, "update.json"),
                    Path.Combine(AppPaths.AssetsDirectory, "update.json")
                };
                foreach (string path in candidates)
                {
                    try { if (File.Exists(path)) return path; } catch { }
                }
            }
            catch { }
            return "";
        }

        public static string SafeVersion(string version)
        {
            string v = (version ?? "").Trim();
            if (v.Length == 0) v = "new";
            foreach (char c in Path.GetInvalidFileNameChars()) v = v.Replace(c, '_');
            return v;
        }

        public static string PreparedPath(UpdateInfo info)
        {
            return Path.Combine(UpdatesDirectory, "BlueLauncher-" + SafeVersion(info.Version) + ".exe");
        }

        public static string Sha256File(string path)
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

        public static async Task DownloadAsync(UpdateInfo info, string targetPath, CancellationToken ct, Action<int> progress)
        {
            if (info == null) throw new ArgumentNullException("info");
            string dir = Path.GetDirectoryName(targetPath);
            if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
            if (IsHttp(info.Url))
            {
                await HttpUtil.DownloadToFileAsync(info.Url, targetPath, ct, progress).ConfigureAwait(false);
            }
            else
            {
                string src = info.Url;
                if (!File.Exists(src)) throw new FileNotFoundException("Файл обновления не найден: " + src);
                await Task.Run(() =>
                {
                    string temp = targetPath + ".part";
                    try
                    {
                        using (FileStream input = new FileStream(src, FileMode.Open, FileAccess.Read, FileShare.Read, 65536))
                        using (FileStream output = new FileStream(temp, FileMode.Create, FileAccess.Write, FileShare.None, 65536))
                        {
                            long total = input.Length;
                            long done = 0;
                            int last = -1;
                            byte[] buffer = new byte[65536];
                            int read;
                            while ((read = input.Read(buffer, 0, buffer.Length)) > 0)
                            {
                                ct.ThrowIfCancellationRequested();
                                output.Write(buffer, 0, read);
                                done += read;
                                if (progress != null && total > 0)
                                {
                                    int pct = (int)(done * 100 / total);
                                    if (pct != last) { last = pct; progress(pct); }
                                }
                                if (total > 0 && total <= 16 * 1024 * 1024) Thread.Sleep(12);
                            }
                        }
                        if (File.Exists(targetPath)) File.Replace(temp, targetPath, null);
                        else File.Move(temp, targetPath);
                        if (progress != null) progress(100);
                    }
                    finally
                    {
                        try { if (File.Exists(temp)) File.Delete(temp); } catch { }
                    }
                }, ct).ConfigureAwait(false);
            }
            if (info.Size > 0)
            {
                long actualSize = new FileInfo(targetPath).Length;
                if (actualSize != info.Size)
                {
                    try { File.Delete(targetPath); } catch { }
                    throw new InvalidOperationException("Размер загруженного файла не совпал (" + actualSize + " вместо " + info.Size + ") — обновление отменено.");
                }
            }
            if (!string.IsNullOrEmpty(info.Sha256))
            {
                if (!IsValidSha256(info.Sha256))
                {
                    try { File.Delete(targetPath); } catch { }
                    throw new InvalidOperationException("В канале обновлений указана некорректная контрольная сумма — обновление отменено.");
                }
                string actual = Sha256File(targetPath);
                if (!string.Equals(actual, info.Sha256, StringComparison.OrdinalIgnoreCase))
                {
                    try { File.Delete(targetPath); } catch { }
                    throw new InvalidOperationException("Контрольная сумма загруженного файла не совпала — обновление отменено.");
                }
            }
        }

        /// <summary>Скачивает архив Assets.zip для обновления и проверяет его хэш/размер.</summary>
        public static async Task DownloadAssetsAsync(UpdateInfo info, string targetPath, CancellationToken ct, Action<int> progress)
        {
            if (info == null || !info.HasAssets) return;
            string dir = Path.GetDirectoryName(targetPath);
            if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
            if (IsHttp(info.AssetsUrl))
            {
                await HttpUtil.DownloadToFileAsync(info.AssetsUrl, targetPath, ct, progress).ConfigureAwait(false);
            }
            else
            {
                string src = info.AssetsUrl;
                if (!File.Exists(src)) throw new FileNotFoundException("Архив обновления не найден: " + src);
                await Task.Run(() =>
                {
                    string temp = targetPath + ".part";
                    try
                    {
                        File.Copy(src, temp, true);
                        if (File.Exists(targetPath)) File.Replace(temp, targetPath, null);
                        else File.Move(temp, targetPath);
                        if (progress != null) progress(100);
                    }
                    finally { try { if (File.Exists(temp)) File.Delete(temp); } catch { } }
                }, ct).ConfigureAwait(false);
            }
            if (info.AssetsSize > 0 && new FileInfo(targetPath).Length != info.AssetsSize)
            {
                try { File.Delete(targetPath); } catch { }
                throw new InvalidOperationException("Размер архива обновления не совпал — обновление отменено.");
            }
            if (!string.IsNullOrEmpty(info.AssetsSha256))
            {
                if (!IsValidSha256(info.AssetsSha256))
                {
                    try { File.Delete(targetPath); } catch { }
                    throw new InvalidOperationException("Некорректная контрольная сумма архива обновления — обновление отменено.");
                }
                string actual = Sha256File(targetPath);
                if (!string.Equals(actual, info.AssetsSha256, StringComparison.OrdinalIgnoreCase))
                {
                    try { File.Delete(targetPath); } catch { }
                    throw new InvalidOperationException("Контрольная сумма архива обновления не совпала — обновление отменено.");
                }
            }
        }

        /// <summary>Проверяет, что архив обновления — корректный zip с папкой Assets (интерфейс и ресурсы).</summary>
        public static bool ValidateAssetsZip(string zipPath)
        {
            if (string.IsNullOrEmpty(zipPath) || !File.Exists(zipPath)) return false;
            try
            {
                using (System.IO.Compression.ZipArchive zip = System.IO.Compression.ZipFile.OpenRead(zipPath))
                {
                    bool hasXaml = false, hasAssetsDir = false;
                    foreach (System.IO.Compression.ZipArchiveEntry e in zip.Entries)
                    {
                        string n = (e.FullName ?? "").Replace('\\', '/');
                        if (n.StartsWith("Assets/", StringComparison.OrdinalIgnoreCase) || n.StartsWith("Assets\\", StringComparison.OrdinalIgnoreCase)) hasAssetsDir = true;
                        if (n.EndsWith("Aero.xaml", StringComparison.OrdinalIgnoreCase) && e.Length > 1000) hasXaml = true;
                    }
                    return hasAssetsDir && hasXaml;
                }
            }
            catch { return false; }
        }

        /// <summary>Экранирует % для .cmd-файла, чтобы пути вида C:\Users\100%%\... не ломали скрипт.</summary>
        private static string CmdEscape(string s)
        {
            return (s ?? "").Replace("%", "%%");
        }

        public static string PrepareUpdateScript(string downloadedPath, string assetsZipPath)
        {
            Directory.CreateDirectory(UpdatesDirectory);
            string pending = Path.Combine(UpdatesDirectory, "pending.exe");
            string tempPending = pending + ".part";
            File.Copy(downloadedPath, tempPending, true);
            if (File.Exists(pending)) File.Replace(tempPending, pending, null);
            else File.Move(tempPending, pending);
            string pendingAssets = "";
            if (!string.IsNullOrEmpty(assetsZipPath) && File.Exists(assetsZipPath))
            {
                pendingAssets = Path.Combine(UpdatesDirectory, "pending-assets.zip");
                string tempAssets = pendingAssets + ".part";
                File.Copy(assetsZipPath, tempAssets, true);
                if (File.Exists(pendingAssets)) File.Replace(tempAssets, pendingAssets, null);
                else File.Move(tempAssets, pendingAssets);
            }
            string target = Process.GetCurrentProcess().MainModule.FileName;
            string targetDir = Path.GetDirectoryName(target) ?? AppPaths.AppDirectory;
            int pid = Process.GetCurrentProcess().Id;
            string script = Path.Combine(UpdatesDirectory, "apply-update.cmd");
            StringBuilder sb = new StringBuilder();
            sb.AppendLine("@echo off");
            sb.AppendLine("chcp 65001 >nul");
            sb.AppendLine("setlocal");
            sb.AppendLine("set \"TARGET=" + CmdEscape(target) + "\"");
            sb.AppendLine("set \"TARGETDIR=" + CmdEscape(targetDir) + "\"");
            sb.AppendLine("set \"SOURCEEXE=" + CmdEscape(pending) + "\"");
            sb.AppendLine("set \"SOURCEASSETS=" + CmdEscape(pendingAssets) + "\"");
            sb.AppendLine("set \"ASSETSTMP=" + CmdEscape(Path.Combine(targetDir, "Assets.new")) + "\"");
            sb.AppendLine("set \"ASSETSOLD=" + CmdEscape(Path.Combine(targetDir, "Assets.old")) + "\"");
            sb.AppendLine("set \"ASSETSBAK=" + CmdEscape(Path.Combine(targetDir, "Assets.bak")) + "\"");
            sb.AppendLine("set \"PROCESSID=" + pid.ToString(CultureInfo.InvariantCulture) + "\"");
            sb.AppendLine("set \"PSSCRIPT=" + CmdEscape(Path.Combine(UpdatesDirectory, "apply-assets.ps1")) + "\"");
            sb.AppendLine(":wait");
            sb.AppendLine("tasklist /FI \"PID eq %PROCESSID%\" /NH 2>nul | find /I \"%PROCESSID%\" >nul");
            sb.AppendLine("if not errorlevel 1 (");
            sb.AppendLine("  ping -n 2 127.0.0.1 >nul");
            sb.AppendLine("  goto wait");
            sb.AppendLine(")");
            sb.AppendLine("if exist \"%TARGETDIR%\\Assets.bak\" rd /S /Q \"%TARGETDIR%\\Assets.bak\" >nul 2>&1");
            if (pendingAssets.Length > 0)
            {
                // Распаковка и подмена Assets вынесены в отдельный .ps1: cmd не трогает $, скобки и кавычки.
                // Сначала распаковка во временную папку, затем подмена Assets (с откатом при сбое).
                string psFile = Path.Combine(UpdatesDirectory, "apply-assets.ps1");
                StringBuilder pb = new StringBuilder();
                pb.AppendLine("$ErrorActionPreference = 'Stop'");
                pb.AppendLine("try {");
                pb.AppendLine("  Add-Type -AssemblyName System.IO.Compression.FileSystem");
                pb.AppendLine("  $zip = [System.IO.Compression.ZipFile]::OpenRead($env:SOURCEASSETS)");
                pb.AppendLine("  $ok = $false");
                pb.AppendLine("  foreach ($e in $zip.Entries) { if ($e.FullName -replace '\\\\','/' -like 'Assets/UI/Aero.xaml') { $ok = $true } }");
                pb.AppendLine("  $zip.Dispose()");
                pb.AppendLine("  if (-not $ok) { exit 2 }");
                pb.AppendLine("  if (Test-Path -LiteralPath $env:ASSETSTMP) { Remove-Item -LiteralPath $env:ASSETSTMP -Recurse -Force }");
                pb.AppendLine("  Expand-Archive -LiteralPath $env:SOURCEASSETS -DestinationPath $env:ASSETSTMP -Force");
                pb.AppendLine("  if (-not (Test-Path -LiteralPath (Join-Path $env:ASSETSTMP 'Assets\\UI\\Aero.xaml'))) { exit 3 }");
                pb.AppendLine("  if (Test-Path -LiteralPath $env:ASSETSOLD) { Remove-Item -LiteralPath $env:ASSETSOLD -Recurse -Force }");
                pb.AppendLine("  Move-Item -LiteralPath $env:TARGETASSETS -Destination $env:ASSETSOLD -Force");
                pb.AppendLine("  try {");
                pb.AppendLine("    Move-Item -LiteralPath (Join-Path $env:ASSETSTMP 'Assets') -Destination $env:TARGETASSETS -Force");
                pb.AppendLine("    if (-not (Test-Path -LiteralPath (Join-Path $env:TARGETASSETS 'UI\\Aero.xaml'))) { throw 'no xaml' }");
                pb.AppendLine("  } catch {");
                pb.AppendLine("    if (Test-Path -LiteralPath $env:TARGETASSETS) { Remove-Item -LiteralPath $env:TARGETASSETS -Recurse -Force }");
                pb.AppendLine("    if (Test-Path -LiteralPath $env:ASSETSOLD) { Move-Item -LiteralPath $env:ASSETSOLD -Destination $env:TARGETASSETS -Force }");
                pb.AppendLine("    exit 4");
                pb.AppendLine("  }");
                pb.AppendLine("  if (Test-Path -LiteralPath $env:ASSETSOLD) { Remove-Item -LiteralPath $env:ASSETSOLD -Recurse -Force }");
                pb.AppendLine("  if (Test-Path -LiteralPath $env:ASSETSTMP) { Remove-Item -LiteralPath $env:ASSETSTMP -Recurse -Force }");
                pb.AppendLine("  exit 0");
                pb.AppendLine("} catch { exit 1 }");
                try { File.WriteAllText(psFile, pb.ToString(), new UTF8Encoding(false)); } catch { }
                sb.AppendLine("if not exist \"%SOURCEASSETS%\" goto copy");
                sb.AppendLine("if not exist \"%TARGETDIR%\\Assets\" goto copy");
                sb.AppendLine("if not exist \"%PSSCRIPT%\" goto copy");
                sb.AppendLine("where powershell >nul 2>&1");
                sb.AppendLine("if errorlevel 1 goto copy");
                sb.AppendLine("set \"TARGETASSETS=%TARGETDIR%\\Assets\"");
                sb.AppendLine("powershell -NoProfile -ExecutionPolicy Bypass -File \"%PSSCRIPT%\" >nul 2>&1");
                sb.AppendLine("del \"%PSSCRIPT%\" >nul 2>&1");
                sb.AppendLine(":copy");
            }
            sb.AppendLine("copy /Y \"%SOURCEEXE%\" \"%TARGET%\" >nul 2>&1");
            sb.AppendLine("if errorlevel 1 (");
            sb.AppendLine("  ping -n 2 127.0.0.1 >nul");
            sb.AppendLine("  goto copy");
            sb.AppendLine(")");
            sb.AppendLine("start \"\" \"%TARGET%\"");
            if (pendingAssets.Length > 0) sb.AppendLine("del \"%SOURCEASSETS%\" >nul 2>&1");
            sb.AppendLine("del \"%~f0\"");
            File.WriteAllText(script, sb.ToString(), new UTF8Encoding(false));
            return script;
        }

        public static string PrepareUpdateScript(string downloadedPath)
        {
            return PrepareUpdateScript(downloadedPath, null);
        }

        public static bool ApplyAndRestart(string downloadedPath, string assetsZipPath, out string error)
        {
            error = "";
            try
            {
                string script = PrepareUpdateScript(downloadedPath, assetsZipPath);
                ProcessStartInfo psi = new ProcessStartInfo("cmd.exe", "/c \"\"" + script + "\"\"");
                psi.CreateNoWindow = true;
                psi.UseShellExecute = false;
                psi.WindowStyle = ProcessWindowStyle.Hidden;
                Process.Start(psi);
                return true;
            }
            catch (Exception ex)
            {
                error = ex.Message;
                return false;
            }
        }

        public static bool ApplyAndRestart(string downloadedPath, out string error)
        {
            return ApplyAndRestart(downloadedPath, null, out error);
        }
    }
}
