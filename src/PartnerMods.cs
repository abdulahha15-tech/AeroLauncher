using System;
using System.Collections.Generic;
using System.IO;

namespace BlueLauncher
{
    /// <summary>Партнёрские моды (коллаборации), которых нет в Modrinth.
    /// Показываются в каталоге только при совпадении загрузчика и версии Minecraft.</summary>
    public static class PartnerMods
    {
        public const string DarkXVisualsId = "partner:darkx-visuals";

        public static List<CatalogMod> For(string loader, string gameVersion)
        {
            List<CatalogMod> list = new List<CatalogMod>();
            string l = (loader ?? "").Trim();
            string v = (gameVersion ?? "").Trim();
            if (string.Equals(l, "fabric", StringComparison.OrdinalIgnoreCase)
                && string.Equals(v, "1.21.11", StringComparison.OrdinalIgnoreCase))
            {
                list.Add(DarkXVisuals());
            }
            return list;
        }

        private static CatalogMod DarkXVisuals()
        {
            string localIcon = Path.Combine(AppPaths.AssetsDirectory, "images", "darkx-visuals.png");
            return new CatalogMod
            {
                ProjectId = DarkXVisualsId,
                Slug = "darkx-visuals",
                Title = "DarkX Visuals",
                Description = "Визуальный мод от tr3atxd (DarkX): HUD, BetterGUI, скины DarkX, маркеры. Коллаборация с DarkX Launcher. Только Minecraft 1.21.11 · Fabric (нужен Fabric API).",
                Author = "tr3atxd · DarkX · коллаборация",
                IconUrl = "https://raw.githubusercontent.com/darkey-labs/darkx/main/src/main/resources/assets/darkx/icon.png",
                LocalIconPath = File.Exists(localIcon) ? localIcon : null,
                Downloads = 0,
                Loaders = "Fabric",
                VersionsText = "1.21.11",
                VersionNumber = "1.4.0",
                FileName = "darkx-visuals-1.21.11-1.4.0.jar",
                FileUrl = "https://github.com/darkey-labs/darkx/releases/download/1.4.0/darkx-visuals-1.21.11-1.4.0.jar",
                FileSize = 1190221,
                IsPartner = true
            };
        }
    }
}
