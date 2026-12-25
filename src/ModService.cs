using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace BlueLauncher
{
    public static class ModService
    {
        public static string ModsDir(string gameDir, string versionId)
        {
            string vdir = Path.Combine(gameDir, "versions", versionId);
            if (!Directory.Exists(vdir)) return Path.Combine(vdir, "mods");
            return Path.Combine(vdir, "mods");
        }

        /// <summary>Ресурспаки Minecraft читает из &lt;gameDir&gt;\resourcepacks (общая папка для всех версий).</summary>
        public static string ResourcePacksDir(string gameDir)
        {
            return Path.Combine(gameDir, "resourcepacks");
        }

        public static List<ModItem> ListMods(string gameDir, string versionId)
        {
            List<ModItem> result = new List<ModItem>();
            string[] files;
            try
            {
                string dir = ModsDir(gameDir, versionId);
                if (!Directory.Exists(dir)) return result;
                files = Directory.GetFiles(dir);
            }
            catch { return result; }
            foreach (string f in files)
            {
                string ext = Path.GetExtension(f).ToLowerInvariant();
                if (ext != ".jar" && ext != ".disabled") continue;
                if (f.EndsWith(".part", StringComparison.OrdinalIgnoreCase)) continue;
                string name = Path.GetFileName(f);
                string display = name;
                if (name.EndsWith(".disabled", StringComparison.OrdinalIgnoreCase)) display = name.Substring(0, name.Length - ".disabled".Length).TrimEnd('.');
                if (display.ToLowerInvariant().EndsWith(".jar")) display = display.Substring(0, display.Length - 4);
                bool enabled = name.EndsWith(".jar", StringComparison.OrdinalIgnoreCase) && !name.EndsWith(".disabled", StringComparison.OrdinalIgnoreCase);
                long size = 0;
                try { size = new FileInfo(f).Length; } catch { }
                result.Add(new ModItem
                {
                    Name = display,
                    FileName = name,
                    FullPath = f,
                    IsEnabled = enabled,
                    Size = size
                });
            }
            return result.OrderBy(m => m.Name, StringComparer.OrdinalIgnoreCase).ToList();
        }

        /// <summary>Отключённые моды лежат рядом с обычными как *.jar.disabled — ищем их в той же папке версии.</summary>
        public static List<ModItem> ListDisabled(string gameDir, string versionId)
        {
            List<ModItem> result = new List<ModItem>();
            string[] files;
            try
            {
                string dir = ModsDir(gameDir, versionId);
                if (!Directory.Exists(dir)) return result;
                files = Directory.GetFiles(dir, "*.disabled");
            }
            catch { return result; }
            foreach (string f in files)
            {
                long size = 0;
                try { size = new FileInfo(f).Length; } catch { }
                string name = Path.GetFileName(f);
                string display = name.EndsWith(".disabled", StringComparison.OrdinalIgnoreCase) ? name.Substring(0, name.Length - ".disabled".Length).TrimEnd('.') : name;
                if (display.ToLowerInvariant().EndsWith(".jar")) display = display.Substring(0, display.Length - 4);
                result.Add(new ModItem
                {
                    Name = display,
                    FileName = name,
                    FullPath = f,
                    IsEnabled = false,
                    Size = size
                });
            }
            return result.OrderBy(m => m.Name, StringComparer.OrdinalIgnoreCase).ToList();
        }

        public static bool SetEnabled(ModItem mod, bool enabled)
        {
            if (mod == null || string.IsNullOrEmpty(mod.FullPath)) return false;
            try
            {
                if (!File.Exists(mod.FullPath)) return false;
                if (mod.IsEnabled == enabled) return true;
                if (enabled)
                {
                    string target = mod.FullPath.EndsWith(".disabled", StringComparison.OrdinalIgnoreCase)
                        ? mod.FullPath.Substring(0, mod.FullPath.Length - ".disabled".Length)
                        : mod.FullPath;
                    if (string.Equals(target, mod.FullPath, StringComparison.OrdinalIgnoreCase)) return true;
                    if (File.Exists(target)) return false;
                    File.Move(mod.FullPath, target);
                    mod.FullPath = target;
                    mod.FileName = Path.GetFileName(target);
                }
                else
                {
                    string target = mod.FullPath.EndsWith(".disabled", StringComparison.OrdinalIgnoreCase) ? mod.FullPath : mod.FullPath + ".disabled";
                    if (string.Equals(target, mod.FullPath, StringComparison.OrdinalIgnoreCase)) { mod.IsEnabled = false; return true; }
                    if (File.Exists(target)) File.Delete(target);
                    File.Move(mod.FullPath, target);
                    mod.FullPath = target;
                    mod.FileName = Path.GetFileName(target);
                }
                mod.IsEnabled = enabled;
                return true;
            }
            catch { return false; }
        }

        public static void Delete(ModItem mod)
        {
            try { if (mod != null && File.Exists(mod.FullPath)) File.Delete(mod.FullPath); } catch { }
        }

        public static void ToggleAll(string gameDir, string versionId, bool enabled)
        {
            try
            {
                string dir = ModsDir(gameDir, versionId);
                if (!Directory.Exists(dir)) return;
                if (!enabled)
                {
                    foreach (string f in Directory.GetFiles(dir, "*.jar"))
                    {
                        try { if (!File.Exists(f + ".disabled")) File.Move(f, f + ".disabled"); } catch { }
                    }
                }
                else
                {
                    foreach (string f in Directory.GetFiles(dir, "*.disabled"))
                    {
                        try
                        {
                            string target = f.Substring(0, f.Length - ".disabled".Length);
                            if (!File.Exists(target)) File.Move(f, target);
                        }
                        catch { }
                    }
                }
            }
            catch { }
        }
    }
}
