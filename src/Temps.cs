using System;
using System.Collections.Generic;
using System.IO;
using System.IO.MemoryMappedFiles;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;

namespace Deckline
{
    // Temperaturas sem administrador e sem instalar driver (driver de sensor costuma ser barrado por anti-cheat).
    // GPU: o mesmo dado do Gerenciador de Tarefas, vale para qualquer marca.
    // CPU: o Windows nao fornece; aproveita o que o MSI Afterburner publica para outros programas, se estiver aberto.
    public class Temps
    {
        [StructLayout(LayoutKind.Sequential)] struct ENUM2 { public uint count; public IntPtr list; }
        [StructLayout(LayoutKind.Sequential)] struct QUERY { public uint adapter, type; public IntPtr data; public uint size; }
        [DllImport("gdi32")] static extern int D3DKMTEnumAdapters2(ref ENUM2 e);
        [DllImport("gdi32")] static extern int D3DKMTQueryAdapterInfo(ref QUERY q);
        [DllImport("gdi32")] static extern int D3DKMTCloseAdapter(ref uint h);

        public class Sensor
        {
            public volatile int Value = -1;         // -1 = sem leitura
            public volatile int Level;              // 0 normal, 1 quente, 2 quente demais
            int above1, above2;

            // So avisa depois de duas leituras seguidas, e so apaga 4 graus abaixo: pico rapido nao pisca o icone
            public void Put(int v, int warm, int hot)
            {
                Value = v;
                if (v < 0) { Level = above1 = above2 = 0; return; }
                int l = Level;
                above1 = v >= warm ? above1 + 1 : 0; above2 = v >= hot ? above2 + 1 : 0;
                if (above2 >= 2) l = 2;
                else if (l == 2 && v < hot - 4) l = 1;
                if (l == 0 && above1 >= 2) l = 1;
                if (l == 1 && v < warm - 4) l = 0;
                Level = l;
            }
        }

        public readonly Sensor Cpu = new Sensor(), Gpu = new Sensor();
        readonly List<uint> gpus = new List<uint>();
        int tick, busy, gpuWait, cpuWait, gpuWarm = 85, gpuHot = 92;

        // Chamado a cada segundo; le a cada 3, fora da thread da interface
        public void Update()
        {
            if (tick++ % 3 != 0 || Interlocked.Exchange(ref busy, 1) == 1) return;
            ThreadPool.QueueUserWorkItem(delegate
            {
                try { Read(); }
                catch (Exception ex) { App.Log(ex); gpuWait = cpuWait = 100; }
                finally { Interlocked.Exchange(ref busy, 0); }
            });
        }

        public void Read()
        {
            if (gpuWait > 0) gpuWait--;
            else
            {
                int g = ReadGpu();
                if (g < 0) gpuWait = 10;            // sem sensor: tenta de novo a cada meio minuto
                Gpu.Put(g, Config.Int("temp.gpu.laranja", gpuWarm), Config.Int("temp.gpu.vermelho", gpuHot));
            }
            if (cpuWait > 0) cpuWait--;
            else
            {
                int c = ReadCpu();
                if (c < 0) cpuWait = 10;
                Cpu.Put(c, Config.Int("temp.cpu.laranja", 85), Config.Int("temp.cpu.vermelho", 92));
            }
        }

        // ---------- GPU ----------

        static int Query(uint adapter, uint type, IntPtr buf, int size)
        {
            for (int i = 0; i < size; i += 4) Marshal.WriteInt32(buf, i, 0);
            var q = new QUERY { adapter = adapter, type = type, data = buf, size = (uint)size };
            return D3DKMTQueryAdapterInfo(ref q);
        }

        // D3DKMT_ADAPTER_PERFDATA: temperatura em decimos de grau na posicao 56
        static int GpuTemp(uint adapter, IntPtr buf)
        {
            if (Query(adapter, 62, buf, 64) != 0) return -1;
            int t = Marshal.ReadInt32(buf, 56);
            return t > 0 && t < 1300 ? (t + 5) / 10 : -1;
        }

        int ReadGpu()
        {
            IntPtr buf = Marshal.AllocHGlobal(64);
            try
            {
                if (gpus.Count == 0) OpenGpus(buf);
                int max = -1;
                foreach (uint h in gpus) max = Math.Max(max, GpuTemp(h, buf));
                if (max < 0) CloseGpus();           // driver atualizado ou placa removida: procura de novo depois
                return max;
            }
            finally { Marshal.FreeHGlobal(buf); }
        }

        void OpenGpus(IntPtr buf)
        {
            var e = new ENUM2();
            if (D3DKMTEnumAdapters2(ref e) != 0 || e.count == 0) return;
            e.list = Marshal.AllocHGlobal((int)e.count * 20);
            try
            {
                if (D3DKMTEnumAdapters2(ref e) != 0) return;
                for (int i = 0; i < e.count; i++)
                {
                    uint h = (uint)Marshal.ReadInt32(e.list, i * 20);
                    if (GpuTemp(h, buf) < 0) { D3DKMTCloseAdapter(ref h); continue; }
                    gpus.Add(h);
                    // D3DKMT_ADAPTER_PERFDATACAPS: limites que o fabricante informa (maximo em 28, aviso em 32)
                    if (gpus.Count > 1 || Query(h, 63, buf, 40) != 0) continue;
                    int top = Marshal.ReadInt32(buf, 28) / 10, warn = Marshal.ReadInt32(buf, 32) / 10;
                    if (warn >= 70 && warn <= 105 && top > warn && top <= 120) { gpuWarm = warn; gpuHot = Math.Max(warn + 2, top - 3); }
                }
            }
            finally { Marshal.FreeHGlobal(e.list); }
        }

        void CloseGpus()
        {
            foreach (uint x in gpus) { uint h = x; D3DKMTCloseAdapter(ref h); }
            gpus.Clear();
        }

        // ---------- CPU (MSI Afterburner) ----------

        static int ReadCpu()
        {
            try
            {
                using (var map = MemoryMappedFile.OpenExisting("MAHMSharedMemory", MemoryMappedFileRights.Read))
                using (var v = map.CreateViewAccessor(0, 0, MemoryMappedFileAccess.Read))
                {
                    if (v.ReadUInt32(0) != 0x4D41484D) return -1;       // "MAHM"; muda quando o Afterburner fecha
                    uint head = v.ReadUInt32(8), n = v.ReadUInt32(12), size = v.ReadUInt32(16);
                    double age = (DateTime.UtcNow - new DateTime(1970, 1, 1)).TotalSeconds - v.ReadUInt32(20);
                    if (size < 1324 || n > 512 || Math.Abs(age) > 90) return -1;
                    float max = -1; var unit = new byte[16];
                    for (uint i = 0; i < n; i++)
                    {
                        long at = head + (long)i * size;
                        if (at + 1324 > v.Capacity) break;
                        if (v.ReadUInt32(at + 1320) != 0x80) continue;  // MONITORING_SOURCE_ID_CPU_TEMPERATURE
                        float t = v.ReadSingle(at + 1300);
                        v.ReadArray(at + 260, unit, 0, unit.Length);
                        if (Encoding.ASCII.GetString(unit).Split('\0')[0].EndsWith("F")) t = (t - 32) / 1.8f;
                        if (t > 0 && t < 130 && t > max) max = t;
                    }
                    return max < 0 ? -1 : (int)Math.Round(max);
                }
            }
            catch (FileNotFoundException) { return -1; }
            catch (UnauthorizedAccessException) { return -1; }
        }
    }
}
