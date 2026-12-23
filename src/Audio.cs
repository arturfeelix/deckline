using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;

namespace Deckline
{
    [StructLayout(LayoutKind.Sequential)]
    public struct PROPERTYKEY
    {
        public Guid fmt; public int pid;
        public PROPERTYKEY(string g, int p) { fmt = new Guid(g); pid = p; }
    }

    [StructLayout(LayoutKind.Explicit, Size = 24)]
    public struct PROPVARIANT
    {
        [FieldOffset(0)] public short vt;
        [FieldOffset(8)] public IntPtr p;
        [FieldOffset(8)] public int i;
    }

    [ComImport, Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")] class MMDeviceEnumeratorCom { }
    [ComImport, Guid("870AF99C-171D-4F9E-AF0D-E63DF40C2BC9")] class PolicyConfigCom { }

    [ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    public interface IMMDeviceEnumerator
    {
        [PreserveSig] int EnumAudioEndpoints(int flow, int mask, out IMMDeviceCollection c);
        [PreserveSig] int GetDefaultAudioEndpoint(int flow, int role, out IMMDevice d);
        [PreserveSig] int GetDevice([MarshalAs(UnmanagedType.LPWStr)] string id, out IMMDevice d);
        [PreserveSig] int RegisterEndpointNotificationCallback(IMMNotificationClient c);
        [PreserveSig] int UnregisterEndpointNotificationCallback(IMMNotificationClient c);
    }

    [ComImport, Guid("0BD7A1BE-7A1A-44DB-8397-CC5392387B5E"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    public interface IMMDeviceCollection
    {
        [PreserveSig] int GetCount(out int n);
        [PreserveSig] int Item(int i, out IMMDevice d);
    }

    [ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    public interface IMMDevice
    {
        [PreserveSig] int Activate(ref Guid iid, int ctx, IntPtr p, [MarshalAs(UnmanagedType.IUnknown)] out object o);
        [PreserveSig] int OpenPropertyStore(int access, out IPropertyStore s);
        [PreserveSig] int GetId([MarshalAs(UnmanagedType.LPWStr)] out string id);
        [PreserveSig] int GetState(out int s);
    }

    [ComImport, Guid("886D8EEB-8CF2-4446-8D02-CDBA1DBDCF99"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    public interface IPropertyStore
    {
        [PreserveSig] int GetCount(out int n);
        [PreserveSig] int GetAt(int i, out PROPERTYKEY k);
        [PreserveSig] int GetValue(ref PROPERTYKEY k, out PROPVARIANT v);
    }

    [ComImport, Guid("7991EEC9-7E89-4D85-8390-6C703CEC60C0"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    public interface IMMNotificationClient
    {
        void OnDeviceStateChanged([MarshalAs(UnmanagedType.LPWStr)] string id, int state);
        void OnDeviceAdded([MarshalAs(UnmanagedType.LPWStr)] string id);
        void OnDeviceRemoved([MarshalAs(UnmanagedType.LPWStr)] string id);
        void OnDefaultDeviceChanged(int flow, int role, [MarshalAs(UnmanagedType.LPWStr)] string id);
        void OnPropertyValueChanged([MarshalAs(UnmanagedType.LPWStr)] string id, PROPERTYKEY key);
    }

    [ComImport, Guid("657804FA-D6AD-4496-8A60-352752AF4F89"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    public interface IAudioEndpointVolumeCallback { void OnNotify(IntPtr data); }

    [ComImport, Guid("5CDF2C82-841E-4546-9722-0CF74078229A"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    public interface IAudioEndpointVolume
    {
        [PreserveSig] int RegisterControlChangeNotify(IAudioEndpointVolumeCallback c);
        [PreserveSig] int UnregisterControlChangeNotify(IAudioEndpointVolumeCallback c);
        [PreserveSig] int GetChannelCount(out int n);
        [PreserveSig] int SetMasterVolumeLevel(float db, ref Guid ctx);
        [PreserveSig] int SetMasterVolumeLevelScalar(float v, ref Guid ctx);
        [PreserveSig] int GetMasterVolumeLevel(out float db);
        [PreserveSig] int GetMasterVolumeLevelScalar(out float v);
        [PreserveSig] int SetChannelVolumeLevel(int c, float db, ref Guid ctx);
        [PreserveSig] int SetChannelVolumeLevelScalar(int c, float v, ref Guid ctx);
        [PreserveSig] int GetChannelVolumeLevel(int c, out float db);
        [PreserveSig] int GetChannelVolumeLevelScalar(int c, out float v);
        [PreserveSig] int SetMute([MarshalAs(UnmanagedType.Bool)] bool m, ref Guid ctx);
        [PreserveSig] int GetMute([MarshalAs(UnmanagedType.Bool)] out bool m);
    }

    [ComImport, Guid("F8679F50-850A-41CF-9C72-430F290290C8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IPolicyConfig
    {
        void m0(); void m1(); void m2(); void m3(); void m4(); void m5(); void m6(); void m7(); void m8(); void m9();
        [PreserveSig] int SetDefaultEndpoint([MarshalAs(UnmanagedType.LPWStr)] string id, int role);
    }

    public class AudioDevice : IAudioEndpointVolumeCallback
    {
        public string Id, Name = "", FullName = "", Glyph;
        public bool IsInput, IsDefault;
        // O que o aparelho e, segundo o Windows: "Alto-falantes", "Microfone"... Uma saida pode se chamar "Microphone"
        // (entrada de fone de um microfone USB), e so o nome curto confundiria
        public string Kind
        {
            get
            {
                int p = FullName.IndexOf(" (", StringComparison.Ordinal); if (p <= 0) return "";
                string kind = FullName.Substring(0, p);
                return kind == Name ? FullName.Substring(p + 2).TrimEnd(')') : kind;
            }
        }
        internal IAudioEndpointVolume Vol;
        internal Action Notify;
        static Guid ctx = Guid.Empty;

        public int Volume
        {
            get { float f = 0; if (Vol != null) Vol.GetMasterVolumeLevelScalar(out f); return (int)Math.Round(f * 100); }
            set { if (Vol != null) Vol.SetMasterVolumeLevelScalar(Math.Max(0, Math.Min(100, value)) / 100f, ref ctx); }
        }
        public bool Muted
        {
            get { bool m = false; if (Vol != null) Vol.GetMute(out m); return m; }
            set { if (Vol != null) Vol.SetMute(value, ref ctx); }
        }
        void IAudioEndpointVolumeCallback.OnNotify(IntPtr data) { Action n = Notify; if (n != null) n(); }
        internal void Close()
        {
            Notify = null;
            if (Vol != null) { try { Vol.UnregisterControlChangeNotify(this); } catch { } Vol = null; }
        }
    }

    public class AudioManager : IMMNotificationClient
    {
        readonly IMMDeviceEnumerator en = (IMMDeviceEnumerator)new MMDeviceEnumeratorCom();
        public List<AudioDevice> Devices = new List<AudioDevice>();
        public event Action DevicesChanged;   // chamado em thread de segundo plano
        public event Action VolumeChanged;    // idem

        static PROPERTYKEY kFriendly = new PROPERTYKEY("A45C254E-DF1C-4EFD-8020-67D146A850E0", 14);
        static PROPERTYKEY kDesc = new PROPERTYKEY("A45C254E-DF1C-4EFD-8020-67D146A850E0", 2);
        static PROPERTYKEY kIface = new PROPERTYKEY("026E516E-B814-414B-83CD-856D6FEF4822", 2);
        static PROPERTYKEY kForm = new PROPERTYKEY("1DA5D803-D492-4EDD-8C23-E0C0FFEE7F0E", 0);

        [DllImport("ole32")] static extern int PropVariantClear(ref PROPVARIANT v);

        public bool Listening;
        // Quem cria chama Refresh e Listen: no login o servico de som pode demorar, e a barra nao espera por ele
        public void Listen() { if (!Listening) Listening = en.RegisterEndpointNotificationCallback(this) == 0; }

        public AudioDevice Output { get { return Devices.FirstOrDefault(d => !d.IsInput && d.IsDefault); } }
        public AudioDevice Mic { get { return Devices.FirstOrDefault(d => d.IsInput && d.IsDefault); } }

        // Dispositivos que entram no rodizio da rodinha do mouse
        // Dispositivos que o usuario deixou ligados nas configuracoes. O que esta em uso entra sempre:
        // sem ele nao daria para ver nem ajustar o volume atual
        public List<AudioDevice> Shown(bool input)
        {
            return Devices.Where(d => d.IsInput == input && (d.IsDefault || !Config.DeviceHidden(d.Id))).ToList();
        }
        public List<AudioDevice> Cycle() { return Shown(false); }

        static string Str(IPropertyStore s, PROPERTYKEY k)
        {
            PROPVARIANT v; if (s.GetValue(ref k, out v) != 0) return "";
            string r = v.vt == 31 ? Marshal.PtrToStringUni(v.p) : "";
            PropVariantClear(ref v); return r ?? "";
        }

        public void Refresh()
        {
            foreach (AudioDevice d in Devices) d.Close();
            var list = new List<AudioDevice>();
            for (int flow = 0; flow < 2; flow++)
            {
                string def = DefaultId(flow);
                IMMDeviceCollection c; if (en.EnumAudioEndpoints(flow, 1, out c) != 0) continue;
                int n; c.GetCount(out n);
                for (int i = 0; i < n; i++)
                {
                    IMMDevice dev; if (c.Item(i, out dev) != 0) continue;
                    list.Add(Describe(dev, flow == 1, def));
                }
            }
            Devices = list;
        }

        AudioDevice Describe(IMMDevice dev, bool input, string defaultId)
        {
            var d = new AudioDevice { IsInput = input, Glyph = input ? "" : "" };
            dev.GetId(out d.Id);
            d.IsDefault = d.Id == defaultId;
            IPropertyStore ps;
            if (dev.OpenPropertyStore(0, out ps) == 0)
            {
                d.FullName = Str(ps, kFriendly);
                d.Name = ShortName(Str(ps, kDesc), Str(ps, kIface), d.FullName);
                PROPVARIANT v; int form = -1; PROPERTYKEY fk = kForm;
                if (ps.GetValue(ref fk, out v) == 0 && v.vt == 19) form = v.i;
                if (!input)
                {
                    if (form == 3 || form == 5 || Regex.IsMatch(d.FullName, "headset|headphone|fone|buds", RegexOptions.IgnoreCase)) d.Glyph = "";
                    else if (form == 8 || form == 9) d.Glyph = "";
                }
            }
            object o; Guid iid = typeof(IAudioEndpointVolume).GUID;
            if (dev.Activate(ref iid, 23, IntPtr.Zero, out o) == 0)
            {
                d.Vol = (IAudioEndpointVolume)o;
                d.Notify = delegate { Action h = VolumeChanged; if (h != null) h(); };
                d.Vol.RegisterControlChangeNotify(d);
            }
            return d;
        }

        static string ShortName(string desc, string iface, string full)
        {
            bool generic = Regex.IsMatch(desc, @"^(alto-?falantes?|speakers?|microfone|microphone|fones?( de ouvido)?|headphones?|headset|line|linha|digital|interface de)\b", RegexOptions.IgnoreCase);
            string s = generic && iface.Length > 0 ? iface : desc.Length > 0 ? desc : full;
            s = Regex.Replace(s, @"^\d+- ", "");
            return Regex.Replace(s, @"\s+", " ").Trim();
        }

        string DefaultId(int flow)
        {
            IMMDevice d; string id = null;
            if (en.GetDefaultAudioEndpoint(flow, 1, out d) == 0) d.GetId(out id);
            return id;
        }

        public bool SetDefault(AudioDevice d)
        {
            var pc = (IPolicyConfig)new PolicyConfigCom();
            int hr = 0;
            for (int role = 0; role < 3; role++) hr |= pc.SetDefaultEndpoint(d.Id, role);
            Marshal.ReleaseComObject(pc);
            if (hr == 0) foreach (AudioDevice x in Devices) if (x.IsInput == d.IsInput) x.IsDefault = x == d;
            return hr == 0;
        }

        void Raise() { Action h = DevicesChanged; if (h != null) h(); }
        void IMMNotificationClient.OnDeviceStateChanged(string id, int state) { Raise(); }
        void IMMNotificationClient.OnDeviceAdded(string id) { Raise(); }
        void IMMNotificationClient.OnDeviceRemoved(string id) { Raise(); }
        void IMMNotificationClient.OnDefaultDeviceChanged(int flow, int role, string id) { if (role == 1) Raise(); }
        void IMMNotificationClient.OnPropertyValueChanged(string id, PROPERTYKEY key) { }
    }
}
