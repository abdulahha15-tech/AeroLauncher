using System;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace BlueLauncher
{
    public static class HttpUtil
    {
        public static readonly HttpClient Client = CreateClient();

        private static HttpClient CreateClient()
        {
            ServicePointManager.SecurityProtocol = SecurityProtocolType.Tls12 | SecurityProtocolType.Tls11 | SecurityProtocolType.Tls;
            ServicePointManager.DefaultConnectionLimit = 16;
            ServicePointManager.Expect100Continue = false;
            HttpClientHandler handler = new HttpClientHandler();
            handler.AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate;
            handler.UseCookies = false;
            HttpClient client = new HttpClient(handler);
            client.Timeout = TimeSpan.FromMinutes(10);
            client.DefaultRequestHeaders.TryAddWithoutValidation("User-Agent", "BlueLauncher/" + LaunchService.Version + " (Minecraft launcher; offline)");
            return client;
        }

        public static async Task<string> GetStringAsync(string url, CancellationToken ct)
        {
            if (string.IsNullOrWhiteSpace(url)) throw new ArgumentException("Пустой адрес запроса");
            string trimmed = url.Trim();
            bool hasScheme = trimmed.StartsWith("http://", StringComparison.OrdinalIgnoreCase) || trimmed.StartsWith("https://", StringComparison.OrdinalIgnoreCase);
            if (!hasScheme)
            {
                if (File.Exists(trimmed)) return File.ReadAllText(trimmed);
                throw new InvalidOperationException("Некорректный адрес (ожидается https://…): " + trimmed);
            }
            if (!trimmed.StartsWith("https://", StringComparison.OrdinalIgnoreCase) && !trimmed.StartsWith("http://", StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("Недопустимая схема адреса: " + trimmed);
            using (HttpResponseMessage resp = await Client.GetAsync(trimmed, HttpCompletionOption.ResponseHeadersRead, ct).ConfigureAwait(false))
            {
                resp.EnsureSuccessStatusCode();
                return await resp.Content.ReadAsStringAsync().ConfigureAwait(false);
            }
        }

        public static async Task<string> GetStringWithRetryAsync(string url, CancellationToken ct, int attempts)
        {
            Exception last = null;
            for (int i = 0; i < attempts; i++)
            {
                try
                {
                    return await GetStringAsync(url, ct).ConfigureAwait(false);
                }
                catch (OperationCanceledException) { throw; }
                catch (Exception ex)
                {
                    last = ex;
                }
                if (i < attempts - 1)
                {
                    bool tooMany = last != null && last.Message != null && last.Message.IndexOf("429", StringComparison.Ordinal) >= 0;
                    await Task.Delay(tooMany ? 1500 * (i + 1) : 400 * (i + 1), ct).ConfigureAwait(false);
                }
            }
            throw new Exception("Не удалось получить данные: " + url + " (" + (last != null ? last.Message : "нет ответа") + ")", last);
        }

        public static async Task<bool> DownloadToFileAsync(string url, string targetPath, CancellationToken ct, Action<int> onProgress)
        {
            string dir = Path.GetDirectoryName(targetPath);
            if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
            string temp = targetPath + ".part." + Guid.NewGuid().ToString("N");
            try
            {
                using (HttpResponseMessage resp = await Client.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, ct).ConfigureAwait(false))
                {
                    resp.EnsureSuccessStatusCode();
                    long total = resp.Content.Headers.ContentLength.HasValue ? resp.Content.Headers.ContentLength.Value : -1;
                    long done = 0;
                    int lastPercent = -1;
                    using (Stream input = await resp.Content.ReadAsStreamAsync().ConfigureAwait(false))
                    using (FileStream output = new FileStream(temp, FileMode.Create, FileAccess.Write, FileShare.None, 65536, true))
                    {
                        byte[] buffer = new byte[65536];
                        int read;
                        while ((read = await input.ReadAsync(buffer, 0, buffer.Length, ct).ConfigureAwait(false)) > 0)
                        {
                            await output.WriteAsync(buffer, 0, read, ct).ConfigureAwait(false);
                            done += read;
                            if (onProgress != null && total > 0)
                            {
                                int pct = (int)(done * 100 / total);
                                if (pct != lastPercent) { lastPercent = pct; onProgress(pct); }
                            }
                        }
                        output.Flush(true);
                    }
                    // Обрыв соединения: сервер обещал больше байт, чем пришло — файл битый, не подменяем цель.
                    if (total > 0 && done != total)
                        throw new IOException("Файл загружен не полностью (" + done + " из " + total + " байт): " + url);
                }
                if (File.Exists(targetPath)) File.Replace(temp, targetPath, null);
                else File.Move(temp, targetPath);
                if (onProgress != null) onProgress(100);
                return true;
            }
            finally
            {
                try { if (File.Exists(temp)) File.Delete(temp); } catch { }
            }
        }

        public static string Sha1File(string path)
        {
            using (SHA1 sha = SHA1.Create())
            using (FileStream fs = File.OpenRead(path))
            {
                byte[] hash = sha.ComputeHash(fs);
                StringBuilder sb = new StringBuilder(hash.Length * 2);
                foreach (byte b in hash) sb.Append(b.ToString("x2"));
                return sb.ToString();
            }
        }

        public static string Sha1String(string text)
        {
            using (SHA1 sha = SHA1.Create())
            {
                byte[] hash = sha.ComputeHash(Encoding.UTF8.GetBytes(text));
                StringBuilder sb = new StringBuilder(hash.Length * 2);
                foreach (byte b in hash) sb.Append(b.ToString("x2"));
                return sb.ToString();
            }
        }

        public static string Md5Hex(string text)
        {
            using (MD5 md5 = MD5.Create())
            {
                byte[] hash = md5.ComputeHash(Encoding.UTF8.GetBytes(text));
                StringBuilder sb = new StringBuilder(hash.Length * 2);
                foreach (byte b in hash) sb.Append(b.ToString("x2"));
                return sb.ToString();
            }
        }

        public static bool LooksLikeSha1(string value)
        {
            if (string.IsNullOrEmpty(value) || value.Length != 40) return false;
            foreach (char c in value)
            {
                bool ok = (c >= '0' && c <= '9') || (c >= 'a' && c <= 'f') || (c >= 'A' && c <= 'F');
                if (!ok) return false;
            }
            return true;
        }
    }
}
