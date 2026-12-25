using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace BlueLauncher
{
    public static class ModrinthService
    {
        public const string Api = "https://api.modrinth.com/v2";

        public static async Task<List<CatalogMod>> SearchAsync(string query, string loader, string gameVersion, CancellationToken ct, string projectType = "mod")
        {
            bool resourcePack = string.Equals(projectType, "resourcepack", StringComparison.OrdinalIgnoreCase);
            List<string> facets = new List<string>();
            facets.Add("[\"project_type:" + (resourcePack ? "resourcepack" : "mod") + "\"]");
            // У ресурспаков нет загрузчиков Fabric/Forge — фильтр по загрузчику не добавляем.
            if (!resourcePack && !string.IsNullOrEmpty(loader) && loader != "any") facets.Add("[\"categories:" + loader + "\"]");
            if (!string.IsNullOrEmpty(gameVersion))
            {
                string v = gameVersion.Trim();
                facets.Add("[\"versions:" + v + "\"]");
            }
            string url = Api + "/search?limit=20&index=relevance&query=" + Uri.EscapeDataString(query ?? "")
                + "&facets=" + Uri.EscapeDataString("[" + string.Join(",", facets) + "]");
            string json = await HttpUtil.GetStringWithRetryAsync(url, ct, 2).ConfigureAwait(false);
            Dictionary<string, object> root = Json.Obj(json);
            List<CatalogMod> result = new List<CatalogMod>();
            foreach (object o in Json.List(root, "hits"))
            {
                Dictionary<string, object> h = o as Dictionary<string, object>;
                if (h == null) continue;
                CatalogMod m = new CatalogMod
                {
                    ProjectId = Json.S(h, "project_id"),
                    Slug = Json.S(h, "slug"),
                    Title = Json.S(h, "title"),
                    Description = Json.S(h, "description"),
                    Author = Json.S(h, "author"),
                    IconUrl = Json.S(h, "icon_url"),
                    Downloads = Json.L(h, "downloads", 0)
                };
                List<string> versions = new List<string>();
                foreach (object v in Json.List(h, "versions")) if (v != null) versions.Add(v.ToString());
                int start = Math.Max(0, versions.Count - 3);
                m.VersionsText = versions.Count > 0 ? string.Join(", ", versions.GetRange(start, versions.Count - start)) : "";
                List<string> loads = new List<string>();
                foreach (object c in Json.List(h, "categories")) if (c != null) loads.Add(c.ToString());
                m.Loaders = string.Join(" · ", loads.GetRange(0, Math.Min(3, loads.Count)));
                result.Add(m);
            }
            return result;
        }

        public static async Task<CatalogMod> ResolveFileAsync(CatalogMod mod, string loader, string gameVersion, CancellationToken ct)
        {
            List<string> loaders = new List<string>();
            if (loader == "fabric") { loaders.Add("fabric"); loaders.Add("quilt"); }
            else loaders.Add(loader == "any" || string.IsNullOrEmpty(loader) ? "fabric" : loader);
            System.Web.Script.Serialization.JavaScriptSerializer ser = new System.Web.Script.Serialization.JavaScriptSerializer();
            string loaderParam = "[" + string.Join(",", loaders.ConvertAll(l => "\"" + l + "\"")) + "]";
            string url = Api + "/project/" + Uri.EscapeDataString(mod.ProjectId) + "/version?loaders=" + Uri.EscapeDataString(loaderParam)
                + "&game_versions=" + Uri.EscapeDataString("[\"" + (gameVersion ?? "").Trim() + "\"]");
            string json = "[]";
            try
            {
                json = await HttpUtil.GetStringWithRetryAsync(url, ct, 2).ConfigureAwait(false);
            }
            catch { }
            List<object> versions = Json.FromObject(ser.DeserializeObject(json));
            if (versions.Count == 0)
            {
                return null;
            }
            Dictionary<string, object> chosen = null;
            foreach (object o in versions)
            {
                Dictionary<string, object> v = o as Dictionary<string, object>;
                if (v == null) continue;
                if (chosen == null) chosen = v;
                List<object> vloaders = Json.List(v, "loaders");
                bool hasFabric = false;
                foreach (object l in vloaders) if (l != null && (l.ToString() == "fabric" || l.ToString() == "quilt")) hasFabric = true;
                if (hasFabric) { chosen = v; break; }
            }
            if (chosen == null) return null;
            mod.VersionId = Json.S(chosen, "id");
            mod.VersionNumber = Json.S(chosen, "version_number");
            Dictionary<string, object> file = null;
            foreach (object f in Json.List(chosen, "files"))
            {
                Dictionary<string, object> fo = f as Dictionary<string, object>;
                if (fo == null) continue;
                if (Json.B(fo, "primary", false) || file == null) file = fo;
                if (Json.B(fo, "primary", false)) break;
            }
            if (file == null) return null;
            Dictionary<string, object> hashes = Json.O(file, "hashes");
            mod.FileName = SanitizeFileName(Json.S(file, "filename"));
            mod.FileUrl = Json.S(file, "url");
            mod.FileSize = Json.L(file, "size", 0);
            mod.Sha1 = hashes != null ? Json.S(hashes, "sha1") : "";
            if (string.IsNullOrEmpty(mod.FileUrl)) return null;
            return mod;
        }

        public static string SanitizeFileName(string name)
        {
            if (string.IsNullOrWhiteSpace(name)) return "mod-" + DateTime.Now.Ticks + ".jar";
            foreach (char c in System.IO.Path.GetInvalidFileNameChars()) name = name.Replace(c, '_');
            name = name.Replace(" ", "_");
            // Ресурспаки обычно .zip — не превращаем их в .zip.jar.
            if (!name.EndsWith(".jar", StringComparison.OrdinalIgnoreCase) && !name.EndsWith(".zip", StringComparison.OrdinalIgnoreCase)) name += ".jar";
            return name;
        }

        public static async Task<bool> DownloadToModsAsync(CatalogMod mod, string gameDir, string versionId, CancellationToken ct)
        {
            string dir = ModService.ModsDir(gameDir, versionId);
            System.IO.Directory.CreateDirectory(dir);
            string target = System.IO.Path.Combine(dir, mod.FileName);
            if (System.IO.File.Exists(target) && (mod.FileSize == 0 || new System.IO.FileInfo(target).Length == mod.FileSize))
                return true;
            await HttpUtil.DownloadToFileAsync(mod.FileUrl, target, ct, null).ConfigureAwait(false);
            return true;
        }
    }
}
