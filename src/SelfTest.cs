using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;

namespace BlueLauncher
{
    public static class SelfTest
    {
        public static int Run(string[] args)
        {
            string gameDir = null;
            string baseVer = "1.21.11";
            for (int i = 0; i < args.Length - 1; i++)
            {
                if (args[i] == "--selftest-dir") gameDir = args[i + 1];
                if (args[i] == "--selftest-ver") baseVer = args[i + 1];
            }
            if (string.IsNullOrEmpty(gameDir)) gameDir = ConfigStore.DefaultGameDir;
            try
            {
                Console.WriteLine("selftest gameDir=" + gameDir + " base=" + baseVer);
                // 1. Config round trip with builds
                LauncherConfig cfg = new LauncherConfig();
                cfg.Nickname = "Steve"; cfg.ActiveAccount = "Steve"; cfg.GameDir = gameDir;
                cfg.Accounts.Add(new Account { Name = "Steve", Kind = "offline", Created = "20.12.2026" });
                cfg.Builds.Add(new BuildItem { Name = "Мои приключения", VersionId = baseVer, Kind = "fabric", Created = "20.12.2026" });
                string json = Json.ToJson(cfg);
                Console.WriteLine("config json ok, len=" + json.Length);
                LauncherConfig back = Json.FromJson<LauncherConfig>(json);
                Console.WriteLine("config back builds=" + back.Builds.Count + " name=" + back.Builds[0].Name + " ver=" + back.Builds[0].VersionId);

                // 2. Fabric loader list
                CancellationToken ct = CancellationToken.None;
                List<string> loaders = VersionService.GetFabricLoadersAsync(baseVer, ct).GetAwaiter().GetResult();
                Console.WriteLine("fabric loaders for " + baseVer + ": " + loaders.Count + (loaders.Count > 0 ? " latest=" + loaders[0] : ""));
                if (loaders.Count == 0) { Console.WriteLine("FAIL: no loaders"); return 2; }

                // 3. Install Fabric profile (existing local json must be read locally)
                VersionService.InstallFabricAsync(gameDir, baseVer, loaders[0], ct, (t, p, d) => { if (!string.IsNullOrEmpty(t)) Console.WriteLine("  progress: " + t); }).GetAwaiter().GetResult();
                string vid = "fabric-loader-" + loaders[0] + "-" + baseVer;
                string pj = VersionService.VersionJsonPath(gameDir, vid);
                Console.WriteLine("profile created: " + File.Exists(pj) + " -> " + pj);
                Dictionary<string, object> profile = Json.Obj(File.ReadAllText(pj));
                Console.WriteLine("profile id=" + Json.S(profile, "id") + " inheritsFrom=" + Json.S(profile, "inheritsFrom") + " mainClass=" + Json.S(profile, "mainClass"));
                return File.Exists(pj) ? 0 : 3;
            }
            catch (Exception ex)
            {
                Console.WriteLine("SELFTEST EXCEPTION: " + ex);
                return 1;
            }
        }
    }
}
