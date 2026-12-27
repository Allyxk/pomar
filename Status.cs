using System;
using System.Collections.Concurrent;
using System.Net.NetworkInformation;
using System.Runtime.InteropServices;
using System.Threading;
using Windows.Networking.Connectivity;

namespace Pomar
{
    [ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IMMDeviceEnumerator
    {
        [PreserveSig] int EnumAudioEndpoints(int flow, int mask, out IntPtr c);
        [PreserveSig] int GetDefaultAudioEndpoint(int flow, int role, out IMMDevice d);
    }

    [ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IMMDevice
    {
        [PreserveSig] int Activate(ref Guid iid, int ctx, IntPtr p, [MarshalAs(UnmanagedType.IUnknown)] out object o);
        [PreserveSig] int OpenPropertyStore(int access, out IPropertyStore s);
        [PreserveSig] int GetId([MarshalAs(UnmanagedType.LPWStr)] out string id);
    }

    [ComImport, Guid("5CDF2C82-841E-4546-9722-0CF74078229A"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IAudioEndpointVolume
    {
        [PreserveSig] int RegisterControlChangeNotify(IntPtr n);
        [PreserveSig] int UnregisterControlChangeNotify(IntPtr n);
        [PreserveSig] int GetChannelCount(out uint n);
        [PreserveSig] int SetMasterVolumeLevel(float v, ref Guid c);
        [PreserveSig] int SetMasterVolumeLevelScalar(float v, ref Guid c);
        [PreserveSig] int GetMasterVolumeLevel(out float v);
        [PreserveSig] int GetMasterVolumeLevelScalar(out float v);
        [PreserveSig] int SetChannelVolumeLevel(uint n, float v, ref Guid c);
        [PreserveSig] int SetChannelVolumeLevelScalar(uint n, float v, ref Guid c);
        [PreserveSig] int GetChannelVolumeLevel(uint n, out float v);
        [PreserveSig] int GetChannelVolumeLevelScalar(uint n, out float v);
        [PreserveSig] int SetMute(int on, ref Guid c);
        [PreserveSig] int GetMute(out int on);
    }

    [ComImport, Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")]
    class MMDeviceEnumerator { }

    public enum Net { None, Cable, Wifi }

    /// <summary>Som, rede e bateria num instante. Nao muda depois de publicado.</summary>
    public class Status
    {
        public int Volume = -1; public bool Muted; public string Device = "";      // -1: sem saida de som
        public Net Net; public int Bars; public string NetName = ""; public bool HasWifi, Online;
        public int Battery = -1; public bool Charging;                            // -1: sem bateria

        public bool Same(Status o)
        {
            return Volume == o.Volume && Muted == o.Muted && Device == o.Device && Net == o.Net && Bars == o.Bars && NetName == o.NetName
                && HasWifi == o.HasWifi && Online == o.Online && Battery == o.Battery && Charging == o.Charging;
        }
    }

    /// <summary>Le o estado num fio proprio e avisa so quando algo muda.</summary>
    public class Sensors
    {
        [StructLayout(LayoutKind.Sequential)]
        struct POWER { public byte Ac, Flag, Percent, Saver; public int Life, Full; }
        [DllImport("kernel32.dll")] static extern bool GetSystemPowerStatus(out POWER p);

        public static int FakeBattery = -1;   // so para testar o desenho num PC sem bateria
        public volatile Status Now = new Status();
        readonly BlockingCollection<Action<IAudioEndpointVolume>> todo = new BlockingCollection<Action<IAudioEndpointVolume>>();
        readonly Action changed;
        IMMDeviceEnumerator devices; IAudioEndpointVolume volume; string deviceId, deviceName = "", lastError; Guid none = Guid.Empty;

        public Sensors(Action onChange)
        {
            changed = onChange;
            Thread t = new Thread(Loop); t.SetApartmentState(ApartmentState.MTA); t.IsBackground = true; t.Start();
        }

        public void SetVolume(int v) { v = Math.Max(0, Math.Min(100, v)); todo.Add(delegate(IAudioEndpointVolume a) { a.SetMasterVolumeLevelScalar(v / 100f, ref none); if (v > 0) a.SetMute(0, ref none); }); }
        public void SetMute(bool on) { todo.Add(delegate(IAudioEndpointVolume a) { a.SetMute(on ? 1 : 0, ref none); }); }

        void Loop()
        {
            Status slow = new Status(); DateTime next = DateTime.MinValue;
            while (true)
            {
                Action<IAudioEndpointVolume> a;
                bool any = todo.TryTake(out a, 500);
                while (any)
                {
                    Action<IAudioEndpointVolume> run = a;
                    if (volume != null) Try("som", delegate { run(volume); });
                    any = todo.TryTake(out a);
                }
                if (DateTime.UtcNow >= next || next > DateTime.UtcNow.AddSeconds(5))
                {
                    Status w = new Status(); Try("rede", delegate { ReadNet(w); }); ReadBattery(w);
                    slow = w; next = DateTime.UtcNow.AddSeconds(3);
                }
                Status s = new Status { Net = slow.Net, Bars = slow.Bars, NetName = slow.NetName, HasWifi = slow.HasWifi, Online = slow.Online, Battery = slow.Battery, Charging = slow.Charging };
                Try("som", delegate { ReadSound(s); });
                if (App.Demo) s = new Status { Volume = 60, Device = "Alto-falantes", Net = Net.Wifi, Bars = 4, NetName = "Casa", HasWifi = true, Online = true, Battery = s.Battery };
                if (!s.Same(Now)) { Now = s; changed(); }
            }
        }

        void Try(string what, Action a)
        {
            try { a(); }
            catch (Exception e) { string m = what + ": " + e.Message; if (m != lastError) { lastError = m; App.Log(m); } }
        }

        void ReadSound(Status s)
        {
            if (devices == null) devices = (IMMDeviceEnumerator)new MMDeviceEnumerator();
            IMMDevice d; string id = null;
            if (devices.GetDefaultAudioEndpoint(0, 1, out d) != 0 || d == null) { Drop(); return; }
            try
            {
                d.GetId(out id);
                if (id != deviceId || volume == null)   // trocou de saida: caixas, fones, AirPods
                {
                    Drop(); Guid g = typeof(IAudioEndpointVolume).GUID; object o;
                    if (d.Activate(ref g, 23, IntPtr.Zero, out o) != 0) return;
                    volume = (IAudioEndpointVolume)o; deviceId = id;
                    IPropertyStore p; deviceName = d.OpenPropertyStore(0, out p) == 0 ? Native.ReadText(p, new PROPERTYKEY("a45c254e-df1c-4efd-8020-67d146a850e0", 14)) ?? "" : "";
                }
            }
            finally { Marshal.ReleaseComObject(d); }
            float v; int m;
            if (volume.GetMasterVolumeLevelScalar(out v) != 0 || volume.GetMute(out m) != 0) { Drop(); return; }
            s.Volume = (int)Math.Round(v * 100); s.Muted = m != 0; s.Device = deviceName;
        }

        void Drop() { if (volume != null) Marshal.ReleaseComObject(volume); volume = null; deviceId = null; }

        static void ReadNet(Status s)
        {
            foreach (NetworkInterface n in NetworkInterface.GetAllNetworkInterfaces()) if (n.NetworkInterfaceType == NetworkInterfaceType.Wireless80211) s.HasWifi = true;
            ConnectionProfile p = NetworkInformation.GetInternetConnectionProfile();
            if (p == null) return;
            s.Net = p.IsWlanConnectionProfile ? Net.Wifi : Net.Cable; s.NetName = p.ProfileName ?? "";
            s.Online = p.GetNetworkConnectivityLevel() == NetworkConnectivityLevel.InternetAccess;
            if (s.Net == Net.Wifi) { byte? b = p.GetSignalBars(); s.Bars = b.HasValue ? b.Value : 4; }
        }

        static void ReadBattery(Status s)
        {
            if (FakeBattery >= 0) { s.Battery = FakeBattery; return; }
            POWER p; if (!GetSystemPowerStatus(out p) || p.Flag == 255 || (p.Flag & 128) != 0 || p.Percent > 100) return;
            s.Battery = p.Percent; s.Charging = p.Ac == 1;
        }
    }
}
