using System;
using System.IO;
using System.Text;
using System.Windows;
using System.Windows.Media.Animation;

namespace BlueLauncher
{
    public static class Entry
    {
        [STAThread]
        public static void Main(string[] args)
        {
            for (int i = 0; i < args.Length; i++)
            {
                if (args[i] == "--selftest")
                {
                    int code = SelfTest.Run(args);
                    Environment.Exit(code);
                    return;
                }
                if (args[i] == "--promptshot" && i + 1 < args.Length)
                {
                    int pcode;
                    try { pcode = UpdatePrompt.RunPreview(args[i + 1]); }
                    catch (Exception pex)
                    {
                        try { File.AppendAllText(Path.Combine(Path.GetTempPath(), "aerolauncher-promptshot.log"), pex.ToString() + "\r\n", Encoding.UTF8); } catch { }
                        pcode = 9;
                    }
                    Environment.Exit(pcode);
                    return;
                }
            }
            try
            {
                Application app = new Application();
                app.ShutdownMode = ShutdownMode.OnMainWindowClose;
                Perf.Init(args);
                try
                {
                    Timeline.DesiredFrameRateProperty.OverrideMetadata(typeof(Timeline), new FrameworkPropertyMetadata(Perf.LowPower ? 24 : 60));
                }
                catch { }
                int uiFaults = 0;
                app.DispatcherUnhandledException += (s, e) =>
                {
                    uiFaults++;
                    try
                    {
                        System.IO.Directory.CreateDirectory(AppPaths.LogsDirectory);
                        System.IO.File.AppendAllText(System.IO.Path.Combine(AppPaths.LogsDirectory, "launcher-error.log"),
                            DateTime.Now + " UI: " + e.Exception + "\r\n", System.Text.Encoding.UTF8);
                    }
                    catch { }
                    // После серии повторяющихся сбоев подряд логика уже сломана — не крутим бесконечные диалоги.
                    if (uiFaults >= 5)
                    {
                        e.Handled = true;
                        try { Environment.Exit(1); } catch { }
                        return;
                    }
                    e.Handled = true;
                    MessageBox.Show("Ошибка AeroLauncher:\n" + e.Exception.Message, "AeroLauncher", MessageBoxButton.OK, MessageBoxImage.Error);
                };
                AeroMainWindow window = new AeroMainWindow();
                app.Run(window);
            }
            catch (Exception ex)
            {
                try
                {
                    System.IO.Directory.CreateDirectory(AppPaths.LogsDirectory);
                    System.IO.File.AppendAllText(System.IO.Path.Combine(AppPaths.LogsDirectory, "launcher-error.log"),
                        DateTime.Now + " START: " + ex.ToString() + "\r\n", System.Text.Encoding.UTF8);
                }
                catch { }
                try { MessageBox.Show("Критическая ошибка запуска AeroLauncher:\n" + ex, "AeroLauncher", MessageBoxButton.OK, MessageBoxImage.Error); } catch { }
            }
        }
    }
}
