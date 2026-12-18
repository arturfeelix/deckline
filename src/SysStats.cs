using System;
using System.Runtime.InteropServices;

namespace Deckline
{
    // CPU, RAM e rede por chamadas diretas ao Windows: custo de microssegundos por leitura
    public class SysStats
    {
        [StructLayout(LayoutKind.Sequential)]
        struct MEMORYSTATUSEX { public uint len, load; public ulong total, avail, a, b, c, d, e; }
        [DllImport("kernel32")] static extern bool GetSystemTimes(out long idle, out long kernel, out long user);
        [DllImport("kernel32")] static extern bool GlobalMemoryStatusEx(ref MEMORYSTATUSEX m);
        [DllImport("iphlpapi")] static extern int GetBestInterface(uint addr, out uint index);
        [DllImport("iphlpapi")] static extern int GetIfEntry2(byte[] row);

        long idle0, total0, rx0, tx0; uint if0; int tick0, ifAge = 99;
        readonly byte[] row = new byte[1352];   // MIB_IF_ROW2

        public int Cpu, Ram; public double RamUsedGb, RamTotalGb, Down, Up;

        public void Update()
        {
            long i, k, u;
            if (GetSystemTimes(out i, out k, out u))
            {
                long total = k + u, dt = total - total0;
                if (total0 != 0 && dt > 0) Cpu = (int)Math.Max(0, Math.Min(100, Math.Round(100.0 * (dt - (i - idle0)) / dt)));
                idle0 = i; total0 = total;
            }
            var m = new MEMORYSTATUSEX(); m.len = (uint)Marshal.SizeOf(m);
            if (GlobalMemoryStatusEx(ref m))
            {
                Ram = (int)m.load; RamTotalGb = m.total / 1073741824.0; RamUsedGb = (m.total - m.avail) / 1073741824.0;
            }
            Net();
        }

        void Net()
        {
            uint idx = if0;
            if (++ifAge > 10) { ifAge = 0; if (GetBestInterface(0x08080808, out idx) != 0) idx = 0; }
            int now = Environment.TickCount;
            if (idx == 0) { if0 = 0; Down = Up = 0; return; }
            Array.Clear(row, 0, row.Length);
            BitConverter.GetBytes(idx).CopyTo(row, 8);
            if (GetIfEntry2(row) != 0) { Down = Up = 0; if0 = 0; ifAge = 99; return; }
            long rx = BitConverter.ToInt64(row, 1208), tx = BitConverter.ToInt64(row, 1280);
            double s = unchecked(now - tick0) / 1000.0;
            if (idx == if0 && s > 0 && rx >= rx0 && tx >= tx0) { Down = (rx - rx0) / s; Up = (tx - tx0) / s; }
            else Down = Up = 0;
            if0 = idx; rx0 = rx; tx0 = tx; tick0 = now;
        }

        public static string Speed(double b)
        {
            if (b < 1000 * 1024) return Math.Round(b / 1024) + " KB/s";
            double mb = b / 1048576;
            return mb.ToString(mb < 10 ? "0.0" : "0", Lang.Numbers) + " MB/s";
        }
    }
}
