using System;
using System.Collections.Generic;
using System.IO;
using System.Windows.Media;

namespace BlueLauncher
{
    public static class SoundService
    {
        public static bool Enabled = true;
        private static string _dir;
        private static readonly List<MediaPlayer> Active = new List<MediaPlayer>();
        private static readonly Dictionary<string, DateTime> LastPlayed = new Dictionary<string, DateTime>(StringComparer.OrdinalIgnoreCase);
        private static readonly object ActiveLock = new object();

        public static string SoundsDir
        {
            get
            {
                if (_dir == null) _dir = Path.Combine(AppPaths.AssetsDirectory, "Sounds");
                return _dir;
            }
        }

        private static void Release(MediaPlayer player)
        {
            if (player == null) return;
            try { player.Stop(); player.Close(); } catch { }
            lock (ActiveLock) Active.Remove(player);
        }

        public static void Play(string name, double volume)
        {
            if (!Enabled || Perf.LowPower) return;
            try
            {
                string path = Path.Combine(SoundsDir, name + ".wav");
                if (!File.Exists(path)) return;
                DateTime now = DateTime.Now;
                lock (ActiveLock)
                {
                    DateTime last;
                    if (LastPlayed.TryGetValue(name, out last) && (now - last).TotalMilliseconds < 70) return;
                    LastPlayed[name] = now;
                }
                MediaPlayer player = new MediaPlayer();
                player.Volume = Math.Max(0.0, Math.Min(1.0, volume));
                player.Open(new Uri(path));
                player.MediaEnded += (s, e) => { Release(player); };
                player.MediaFailed += (s, e) => { Release(player); };
                MediaPlayer evicted = null;
                lock (ActiveLock)
                {
                    Active.Add(player);
                    if (Active.Count > 12) { evicted = Active[0]; Active.RemoveAt(0); }
                }
                if (evicted != null) { try { evicted.Stop(); evicted.Close(); } catch { } }
                player.Play();
            }
            catch { }
        }

        /// <summary>Останавливает и закрывает все проигрыватели при выходе из лаунчера.</summary>
        public static void Shutdown()
        {
            List<MediaPlayer> copy;
            lock (ActiveLock) { copy = new List<MediaPlayer>(Active); Active.Clear(); }
            foreach (MediaPlayer p in copy) { try { p.Stop(); p.Close(); } catch { } }
        }

        public static void Click() { Play("click", 0.34); }
        public static void Switch() { Play("switch", 0.20); }
        public static void Startup() { Play("startup", 0.46); }
        public static void Success() { Play("success", 0.34); }
        public static void Launch() { Play("launch", 0.5); }
        public static void Error() { Play("error", 0.42); }
        public static void Close() { Play("close", 0.32); }
        public static void Ding() { Play("ding", 0.22); }
        public static void UpdateReady() { Play("tada", 0.4); }
        public static void ChatSend() { Play("click", 0.30); }
        public static void ChatReceive() { Play("ding", 0.42); }
        public static void ChatRequest() { Play("success", 0.38); }
        public static void ChatAccept() { Play("tada", 0.36); }
    }
}
