using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Threading;

namespace Deckline
{
    // Uso da GPU pelos contadores do Windows (os mesmos do Gerenciador de Tarefas): vale para NVIDIA, AMD e Intel.
    // Cada programa aparece separado por motor da placa; soma por motor e mostra o mais ocupado.
    public class GpuStats
    {
        [DllImport("pdh", CharSet = CharSet.Unicode)] static extern int PdhOpenQueryW(string src, IntPtr user, out IntPtr q);
        [DllImport("pdh", CharSet = CharSet.Unicode)] static extern int PdhAddEnglishCounterW(IntPtr q, string path, IntPtr user, out IntPtr c);
        [DllImport("pdh")] static extern int PdhCollectQueryData(IntPtr q);
        [DllImport("pdh")] static extern int PdhGetFormattedCounterArrayW(IntPtr c, uint fmt, ref int size, out int n, IntPtr buf);

        const uint FMT_DOUBLE = 0x200; const int MORE_DATA = unchecked((int)0x800007D2);

        IntPtr query, counter, buf; int bufSize, busy, skip; bool failed;
        readonly Dictionary<string, double> engines = new Dictionary<string, double>();
        public volatile int Usage = -1;             // -1 = ainda sem leitura ou placa sem suporte

        // Chamado a cada segundo; le um segundo sim, outro nao, fora da thread da interface
        public void Update()
        {
            if (failed || (skip++ & 1) != 0 || Interlocked.Exchange(ref busy, 1) == 1) return;
            ThreadPool.QueueUserWorkItem(delegate
            {
                try { Read(); }
                catch (Exception ex) { failed = true; App.Log(ex); }
                finally { Interlocked.Exchange(ref busy, 0); }
            });
        }

        void Read()
        {
            if (query == IntPtr.Zero)
            {
                if (PdhOpenQueryW(null, IntPtr.Zero, out query) != 0 ||
                    PdhAddEnglishCounterW(query, @"\GPU Engine(*)\Utilization Percentage", IntPtr.Zero, out counter) != 0)
                {
                    failed = true; App.Log("gpu: contador indisponivel"); return;
                }
                PdhCollectQueryData(query); return;     // o uso sai da diferenca entre duas coletas
            }
            if (PdhCollectQueryData(query) != 0) return;
            int n, size = bufSize, r = PdhGetFormattedCounterArrayW(counter, FMT_DOUBLE, ref size, out n, buf);
            if (r == MORE_DATA)
            {
                if (buf != IntPtr.Zero) Marshal.FreeHGlobal(buf);
                bufSize = size + size / 4; buf = Marshal.AllocHGlobal(bufSize); size = bufSize;
                r = PdhGetFormattedCounterArrayW(counter, FMT_DOUBLE, ref size, out n, buf);
            }
            if (r != 0) return;
            engines.Clear();
            double max = 0;
            for (int i = 0; i < n; i++)
            {
                // PDH_FMT_COUNTERVALUE_ITEM: nome (8), status (4 + 4), valor (8)
                IntPtr item = buf + i * 24;
                int status = Marshal.ReadInt32(item, 8);
                double v = BitConverter.Int64BitsToDouble(Marshal.ReadInt64(item, 16)), old;
                if (status > 1 || status < 0 || !(v > 0)) continue;
                string name = Marshal.PtrToStringUni(Marshal.ReadIntPtr(item));
                int at = name.IndexOf("luid", StringComparison.Ordinal); if (at < 0) continue;
                name = name.Substring(at);
                engines.TryGetValue(name, out old);
                engines[name] = v += old;
                if (v > max) max = v;
            }
            Usage = (int)Math.Min(100, Math.Round(max));
        }
    }
}
