using System;
using System.Runtime.InteropServices;

namespace BlueLauncher
{
    public static class Perf
    {
        public static bool LowPower { get; private set; }
        public static bool SoftwareRendering { get; private set; }
        public static string Reason { get; private set; }

        [StructLayout(LayoutKind.Sequential)]
        private struct MEMORYSTATUSEX
        {
            public uint dwLength;
            public uint dwMemoryLoad;
            public ulong ullTotalPhys;
            public ulong ullAvailPhys;
            public ulong ullTotalPageFile;
            public ulong ullAvailPageFile;
            public ulong ullTotalVirtual;
            public ulong ullAvailVirtual;
            public ulong ullAvailExtendedVirtual;
        }

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool GlobalMemoryStatusEx(ref MEMORYSTATUSEX lpBuffer);

        public static long RamTotalMb
        {
            get
            {
                try
                {
                    MEMORYSTATUSEX m = new MEMORYSTATUSEX();
                    m.dwLength = (uint)Marshal.SizeOf(typeof(MEMORYSTATUSEX));
                    if (GlobalMemoryStatusEx(ref m)) return (long)(m.ullTotalPhys / 1048576UL);
                    return (long)(new Microsoft.VisualBasic.Devices.ComputerInfo().TotalPhysicalMemory / 1048576UL);
                }
                catch { }
                return 0;
            }
        }

        public static void Init(string[] args)
        {
            Reason = "";
            bool forceLow = false;
            bool forceHigh = false;
            if (args != null)
            {
                foreach (string a in args)
                {
                    if (string.Equals(a, "--low-power", StringComparison.OrdinalIgnoreCase)) forceLow = true;
                    if (string.Equals(a, "--high-perf", StringComparison.OrdinalIgnoreCase)) forceHigh = true;
                }
            }
            int tier = 2;
            try { tier = System.Windows.Media.RenderCapability.Tier >> 16; } catch { }
            bool rdp = false;
            bool battery = false;
            bool hwOff = false;
            try
            {
                rdp = System.Windows.Forms.SystemInformation.TerminalServerSession;
                System.Windows.Forms.PowerStatus ps = System.Windows.Forms.SystemInformation.PowerStatus;
                battery = ps.PowerLineStatus == System.Windows.Forms.PowerLineStatus.Offline;
            }
            catch { }
            try
            {
                using (Microsoft.Win32.RegistryKey key = Microsoft.Win32.Registry.CurrentUser.OpenSubKey("Software\\Microsoft\\Avalon.Graphics"))
                {
                    if (key != null)
                    {
                        object v = key.GetValue("DisableHWAcceleration");
                        if (v != null && Convert.ToInt32(v) == 1) hwOff = true;
                    }
                }
            }
            catch { }
            SoftwareRendering = tier == 0 || rdp || hwOff;
            if (forceLow) { LowPower = true; Reason = "флаг --low-power"; }
            else if (forceHigh) { LowPower = false; Reason = "флаг --high-perf"; }
            else if (SoftwareRendering) { LowPower = true; Reason = rdp ? "удалённый сеанс" : (hwOff && tier != 0 ? "аппаратный рендер отключён" : "программный рендеринг"); }
            else if (battery) { LowPower = true; Reason = "питание от батареи"; }
        }
    }
}
