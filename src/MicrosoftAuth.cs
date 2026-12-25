using System;
using System.Collections.Generic;
using System.Net.Http;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;

namespace BlueLauncher
{
    /// <summary>
    /// Вход по лицензии Minecraft через официальный client_id лаунчера Minecraft (00000000402b5328).
    /// Поток как в официальном лаунчере: браузер -> login.live.com/oauth20_authorize.srf -> редирект на oauth20_desktop.srf?code=... ->
    /// пользователь копирует ссылку из адресной строки, лаунчер меняет code на токен и получает профиль Minecraft.
    /// </summary>
    public static class MicrosoftAuth
    {
        public const string ClientId = "00000000402b5328";
        public const string RedirectUri = "https://login.live.com/oauth20_desktop.srf";
        public const string Scope = "service::user.auth.xboxlive.com::MBI_SSL offline_access";
        private static readonly HttpClient Http = CreateHttp();
        private static readonly JavaScriptSerializer Ser = new JavaScriptSerializer { MaxJsonLength = int.MaxValue, RecursionLimit = 64 };

        private static HttpClient CreateHttp()
        {
            try { System.Net.ServicePointManager.SecurityProtocol = (System.Net.SecurityProtocolType)(3072 | 768 | 192); } catch { }
            System.Net.ServicePointManager.Expect100Continue = false;
            HttpClient c = new HttpClient();
            c.Timeout = TimeSpan.FromSeconds(30);
            c.DefaultRequestHeaders.TryAddWithoutValidation("User-Agent", "AeroLauncher/" + LaunchService.Version);
            return c;
        }

        public static string AuthorizeUrl
        {
            get
            {
                return "https://login.live.com/oauth20_authorize.srf?client_id=" + ClientId
                    + "&response_type=code&scope=" + Uri.EscapeDataString(Scope)
                    + "&redirect_uri=" + Uri.EscapeDataString(RedirectUri) + "&display=touch&locale=ru";
            }
        }

        public static string SignOutUrl
        {
            get { return "https://login.live.com/oauth20_logout.srf?client_id=" + ClientId + "&redirect_uri=" + Uri.EscapeDataString(RedirectUri); }
        }

        private static Dictionary<string, object> Obj(string s)
        {
            try { return Ser.DeserializeObject(s ?? "") as Dictionary<string, object>; } catch { return null; }
        }

        private static string Str(Dictionary<string, object> d, string key)
        {
            object v;
            if (d != null && d.TryGetValue(key, out v) && v != null) return v.ToString() ?? "";
            return "";
        }

        private static string JsonEscape(string s)
        {
            return (s ?? "").Replace("\\", "\\\\").Replace("\"", "\\\"");
        }

        private static async Task<Dictionary<string, object>> PostFormAsync(string url, string form, CancellationToken ct)
        {
            using (StringContent content = new StringContent(form, Encoding.UTF8, "application/x-www-form-urlencoded"))
            using (HttpResponseMessage resp = await Http.PostAsync(url, content, ct).ConfigureAwait(false))
            {
                string text = await resp.Content.ReadAsStringAsync().ConfigureAwait(false);
                return Obj(text);
            }
        }

        private static async Task<Dictionary<string, object>> PostJsonAsync(string url, string json, CancellationToken ct)
        {
            using (HttpRequestMessage req = new HttpRequestMessage(HttpMethod.Post, url))
            {
                req.Content = new StringContent(json, Encoding.UTF8, "application/json");
                req.Headers.TryAddWithoutValidation("Accept", "application/json");
                using (HttpResponseMessage resp = await Http.SendAsync(req, ct).ConfigureAwait(false))
                {
                    string text = await resp.Content.ReadAsStringAsync().ConfigureAwait(false);
                    return Obj(text);
                }
            }
        }

        private static string Failure(Dictionary<string, object> d, string fallback)
        {
            string msg = Str(d, "error_description");
            if (msg.Length == 0) msg = Str(d, "message");
            if (msg.Length == 0) msg = Str(d, "error");
            if (msg.Length > 240) msg = msg.Substring(0, 240) + "…";
            return msg.Length > 0 ? msg : fallback;
        }

        /// <summary>Достаёт код авторизации из вставленной пользователем ссылки (или из просто кода).</summary>
        public static string ExtractCode(string input)
        {
            string s = (input ?? "").Trim();
            if (s.Length == 0) return "";
            int q = s.IndexOf('?');
            if (q >= 0) s = s.Substring(q + 1);
            int hash = s.IndexOf('#');
            if (hash >= 0) s = s.Substring(0, hash);
            foreach (string part in s.Split('&'))
            {
                string p = part.Trim();
                int eq = p.IndexOf('=');
                if (eq > 0)
                {
                    string k = p.Substring(0, eq).Trim();
                    if (string.Equals(k, "code", StringComparison.OrdinalIgnoreCase))
                        return Uri.UnescapeDataString(p.Substring(eq + 1).Replace('+', ' ')).Trim();
                }
            }
            // Пользователь вставил сам код: M.C501_BAY.2.U.xxx или M.R3_BAY.xxx
            if (s.StartsWith("M.", StringComparison.Ordinal) || s.StartsWith("M%2E", StringComparison.OrdinalIgnoreCase))
                return Uri.UnescapeDataString(s);
            return "";
        }

        /// <summary>Меняет код авторизации на токен Microsoft и получает профиль лицензии Minecraft.</summary>
        public static async Task<Account> LoginWithCodeAsync(string pastedLinkOrCode, CancellationToken ct)
        {
            string code = ExtractCode(pastedLinkOrCode);
            if (code.Length == 0)
                throw new Exception("Не вижу код в ссылке. После входа скопируйте всю ссылку из адресной строки браузера (она начинается с https://login.live.com/oauth20_desktop.srf?code=…) и вставьте сюда.");
            string form = "grant_type=authorization_code&client_id=" + Uri.EscapeDataString(ClientId)
                + "&code=" + Uri.EscapeDataString(code)
                + "&redirect_uri=" + Uri.EscapeDataString(RedirectUri)
                + "&scope=" + Uri.EscapeDataString(Scope);
            Dictionary<string, object> tok = await PostFormAsync("https://login.live.com/oauth20_token.srf", form, ct).ConfigureAwait(false);
            string access = Str(tok, "access_token");
            if (access.Length == 0)
                throw new Exception("Microsoft не принял код: " + Failure(tok, "возможно, ссылка уже использована или устарела — нажмите «Войти через Microsoft» ещё раз."));
            string refresh = Str(tok, "refresh_token");
            Account acc = await FinishAsync(access, refresh, ct).ConfigureAwait(false);
            return acc;
        }

        private static async Task<Account> FinishAsync(string msAccess, string msRefresh, CancellationToken ct)
        {
            // 1. Xbox Live (старый Sisu-поток: RpsTicket = t=<токен Microsoft>)
            string xblBody = "{\"Properties\":{\"AuthMethod\":\"RPS\",\"SiteName\":\"user.auth.xboxlive.com\",\"RpsTicket\":\"t=" + JsonEscape(msAccess) + "\"},\"RelyingParty\":\"http://auth.xboxlive.com\",\"TokenType\":\"JWT\"}";
            Dictionary<string, object> xbl = await PostJsonAsync("https://user.auth.xboxlive.com/user/authenticate", xblBody, ct).ConfigureAwait(false);
            string xblToken = Str(xbl, "Token");
            string uhs = "";
            object claimsObj;
            if (xbl != null && xbl.TryGetValue("DisplayClaims", out claimsObj))
            {
                Dictionary<string, object> dc = claimsObj as Dictionary<string, object>;
                object xuiObj;
                if (dc != null && dc.TryGetValue("xui", out xuiObj) && xuiObj is System.Collections.IEnumerable)
                {
                    foreach (object o in (System.Collections.IEnumerable)xuiObj)
                    {
                        Dictionary<string, object> x = o as Dictionary<string, object>;
                        if (x != null && x.ContainsKey("uhs")) { uhs = Str(x, "uhs"); break; }
                    }
                }
            }
            if (xblToken.Length == 0 || uhs.Length == 0)
                throw new Exception("Xbox Live не принял вход: " + Failure(xbl, "неизвестная ошибка"));
            // 2. XSTS
            string xstsBody = "{\"Properties\":{\"SandboxId\":\"RETAIL\",\"UserTokens\":[\"" + JsonEscape(xblToken) + "\"]},\"RelyingParty\":\"rp://api.minecraftservices.com/\",\"TokenType\":\"JWT\"}";
            Dictionary<string, object> xsts = await PostJsonAsync("https://xsts.auth.xboxlive.com/xsts/authorize", xstsBody, ct).ConfigureAwait(false);
            string xstsToken = Str(xsts, "Token");
            if (xstsToken.Length == 0)
            {
                string xerr = Str(xsts, "XErr");
                string extra = xerr == "2148916233" ? "У вашей учётной записи Xbox нет профиля — создайте его на xbox.com и войдите снова."
                    : xerr == "2148916238" ? "Это детская учётная запись: вход возможен только вместе с семейной группой Microsoft."
                    : Failure(xsts, "неизвестная ошибка");
                throw new Exception("Xbox Live не выдал токен: " + extra);
            }
            // 3. Minecraft
            string mcBody = "{\"identityToken\":\"XBL3.0 x=" + JsonEscape(uhs) + ";" + JsonEscape(xstsToken) + "\"}";
            Dictionary<string, object> mc = await PostJsonAsync("https://api.minecraftservices.com/authentication/login_with_xbox", mcBody, ct).ConfigureAwait(false);
            string access = Str(mc, "access_token");
            if (access.Length == 0) throw new Exception("Minecraft не принял токен: " + Failure(mc, "неизвестная ошибка"));
            // 4. Профиль
            string name = "";
            string uuid = "";
            bool owns = false;
            using (HttpRequestMessage req = new HttpRequestMessage(HttpMethod.Get, "https://api.minecraftservices.com/minecraft/profile"))
            {
                req.Headers.TryAddWithoutValidation("Authorization", "Bearer " + access);
                using (HttpResponseMessage resp = await Http.SendAsync(req, ct).ConfigureAwait(false))
                {
                    string text = await resp.Content.ReadAsStringAsync().ConfigureAwait(false);
                    Dictionary<string, object> prof = Obj(text);
                    if ((int)resp.StatusCode == 200 && prof != null)
                    {
                        name = Str(prof, "name");
                        uuid = Str(prof, "id");
                        owns = name.Length > 0 && uuid.Length > 0;
                    }
                }
            }
            if (!owns)
            {
                throw new Exception("У этой учётной записи Microsoft нет лицензии Minecraft: Java Edition (или профиль ещё не создан). Купите игру или зайдите в официальный лаунчер один раз и повторите вход.");
            }
            Account acc = new Account();
            acc.Name = name;
            acc.Kind = "licensed";
            acc.Created = DateTime.Now.ToString("dd.MM.yyyy");
            acc.Uuid = uuid.Replace("-", "").ToLowerInvariant();
            acc.AccessToken = access;
            acc.RefreshToken = msRefresh;
            return acc;
        }

        /// <summary>Обновляет истёкший игровой токен по refresh_token Microsoft.</summary>
        public static async Task<bool> RefreshAsync(Account acc, CancellationToken ct)
        {
            if (acc == null || string.IsNullOrEmpty(acc.RefreshToken)) return false;
            try
            {
                string form = "grant_type=refresh_token&client_id=" + Uri.EscapeDataString(ClientId)
                    + "&refresh_token=" + Uri.EscapeDataString(acc.RefreshToken)
                    + "&redirect_uri=" + Uri.EscapeDataString(RedirectUri)
                    + "&scope=" + Uri.EscapeDataString(Scope);
                Dictionary<string, object> tok = await PostFormAsync("https://login.live.com/oauth20_token.srf", form, ct).ConfigureAwait(false);
                string access = Str(tok, "access_token");
                if (access.Length == 0) return false;
                string newRefresh = Str(tok, "refresh_token");
                Account fresh = await FinishAsync(access, newRefresh.Length > 0 ? newRefresh : acc.RefreshToken, ct).ConfigureAwait(false);
                acc.AccessToken = fresh.AccessToken;
                acc.RefreshToken = fresh.RefreshToken;
                acc.Uuid = fresh.Uuid;
                acc.Name = fresh.Name;
                return true;
            }
            catch { return false; }
        }
    }
}
