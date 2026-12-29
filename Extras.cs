using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Windows.Media.Imaging;
using Windows.Devices.Bluetooth;
using Windows.Devices.Enumeration;
using Windows.Devices.Radios;
using Windows.Foundation;
using Windows.Media.Control;
using Windows.Storage.Streams;

namespace Pomar
{
    /// <summary>O que esta tocando, em qualquer programa que avise o Windows: Spotify, navegadores, players.</summary>
    public class Track
    {
        public string Title = "", Artist = "", App = "", AppName = ""; public bool Playing, Prev, Next, Toggle; public BitmapSource Cover;
        public bool Same(Track o) { return o != null && Title == o.Title && Artist == o.Artist && App == o.App && AppName == o.AppName && Playing == o.Playing && Prev == o.Prev && Next == o.Next && Toggle == o.Toggle && Cover == o.Cover; }
    }

    /// <summary>Um aparelho com bateria. Kind: fone, mouse, teclado, controle ou vazio.</summary>
    public class Gadget
    {
        public string Name = "", Kind = "", Word; public int Battery = -1; public bool Charging, Rough;   // Word: nivel por extenso, de quem nao da porcentagem; Rough: porcentagem estimada
        public bool Audio { get { return Kind == "fone"; } }
        public string Icon { get { return Kind == "fone" ? "\uE7F6" : Kind == "mouse" ? "\uE962" : Kind == "teclado" ? "\uE765" : Kind == "controle" ? "\uE7FC" : "\uE83F"; } }
        public string Text { get { string s = Battery >= 0 ? (Rough ? "cerca de " : "") + Battery + "%" : Word ?? ""; return s + (Charging ? (s.Length > 0 ? ", " : "") + "carregando" : ""); } }
        /// <summary>Para ordenar do mais vazio ao mais cheio, tambem sem porcentagem. So carregando, sem nivel: por ultimo.</summary>
        public int Rank { get { return Battery >= 0 ? Battery : Word == "quase vazia" ? 5 : Word == "baixa" ? 20 : Word == "boa" ? 60 : Word == "cheia" ? 100 : 101; } }
        public bool Same(Gadget o) { return Name == o.Name && Kind == o.Kind && Text == o.Text; }
    }

    /// <summary>Radios e aparelhos Bluetooth conectados.</summary>
    public class Wireless
    {
        public bool HasBlue, BlueOn, HasWifi, WifiOn; public List<Gadget> Linked = new List<Gadget>();
        public bool Same(Wireless o)
        {
            if (HasBlue != o.HasBlue || BlueOn != o.BlueOn || HasWifi != o.HasWifi || WifiOn != o.WifiOn || Linked.Count != o.Linked.Count) return false;
            for (int i = 0; i < Linked.Count; i++) if (!Linked[i].Same(o.Linked[i])) return false;
            return true;
        }
    }

    /// <summary>
    /// Le musica, Bluetooth e headset, cada um no seu fio: um aparelho lento nao segura os outros nem a barra.
    /// Avisa so quando algo muda.
    /// </summary>
    public class Extras
    {
        public static Track FakeSong; public static int FakeEar = -1; public static string OnlyApp;   // so para testes
        public volatile Track Song; public volatile Wireless Air = new Wireless(); volatile Gadget usb; volatile List<Gadget> hid = new List<Gadget>();
        /// <summary>O headset esta ligado ao PC, mas outro programa ocupa a porta dele.</summary>
        public volatile bool EarBusy;

        readonly Action changed; readonly BlockingCollection<string> todo = new BlockingCollection<string>();
        static Config Cfg { get { return Hub.I.Cfg; } }

        public Extras(Action onChange)
        {
            changed = onChange;
            Run("musica", delegate { ReadSong(); });
            Run("bluetooth", delegate { if (Cfg.TopBar && (Cfg.TopBlue || Cfg.TopEar || Cfg.TopNet)) ReadAir(); Thread.Sleep(8000); });
            Run("headset", ReadEar);
            Run("aparelhos", ReadHid);
        }

        static void Run(string what, Action a)
        {
            Thread t = new Thread(delegate()
            {
                string last = null;
                while (true)
                {
                    try { a(); }
                    catch (Exception e)
                    {
                        string m = what + ": " + e.GetType().Name + " " + e.Message;
                        if (m != last) { last = m; App.Log(m); }
                        Thread.Sleep(5000);
                    }
                }
            });
            t.SetApartmentState(ApartmentState.MTA); t.IsBackground = true; t.Start();
        }

        static T Get<T>(IAsyncOperation<T> op)
        {
            // Espera direta: o AsTask exige um pacote de metadados que so vem com o SDK.
            for (int ms = 0; op.Status == AsyncStatus.Started; ms += 10) { if (ms > 4000) { op.Cancel(); throw new TimeoutException("o Windows nao respondeu"); } Thread.Sleep(10); }
            if (op.Status == AsyncStatus.Error) throw op.ErrorCode;
            return op.GetResults();
        }

        /// <summary>Fone para mostrar na barra: o headset USB ou, sem ele, um fone Bluetooth que informe a bateria.</summary>
        public Gadget Ear { get { Predicate<Gadget> ear = delegate(Gadget g) { return g.Audio && g.Battery >= 0; }; return usb ?? Air.Linked.Find(ear) ?? hid.Find(ear); } }

        /// <summary>Todos os aparelhos que disseram alguma coisa da bateria, com o fone da barra na frente.</summary>
        public List<Gadget> Packs
        {
            get
            {
                List<Gadget> r = new List<Gadget>(); Gadget e = Ear; if (e != null) r.Add(e);
                foreach (List<Gadget> l in new[] { Air.Linked, hid }) foreach (Gadget g in l) if (g != e && g.Text.Length > 0) r.Add(g);
                return r;
            }
        }

        /// <summary>Aparelhos Bluetooth para o painel. O Windows nao sabe a bateria do controle de PS4; entra a que nos lemos.</summary>
        public List<Gadget> Blue
        {
            get
            {
                List<Gadget> r = new List<Gadget>(), p = hid.FindAll(delegate(Gadget g) { return g.Name == "Controle de PS4"; });
                foreach (Gadget g in Air.Linked) if (p.Count > 0 && g.Text.Length == 0 && g.Name == "Wireless Controller") { r.Add(p[0]); p.RemoveAt(0); } else r.Add(g);
                return r;
            }
        }

        /// <summary>Para a barra: todos menos o fone, que tem lugar proprio. Se houver mais de cinco, os com menos carga.</summary>
        public List<Gadget> Rest
        {
            get
            {
                Gadget e = Ear; List<Gadget> r = Packs; r.Remove(e);
                while (r.Count > 5) { int full = 0; for (int i = 1; i < r.Count; i++) if (r[i].Rank > r[full].Rank) full = i; r.RemoveAt(full); }
                return r;
            }
        }

        // ---------- musica ----------
        GlobalSystemMediaTransportControlsSessionManager media; string coverOf; int coverTry; BitmapSource cover; readonly Dictionary<string, string> names = new Dictionary<string, string>();

        /// <summary>"voltar", "tocar" ou "avancar" no programa que aparece na barra.</summary>
        public void Command(string what) { todo.Add(what); }

        void ReadSong()
        {
            string cmd; bool any = todo.TryTake(out cmd, 1000);
            if (FakeSong != null) { if (any) App.Log("musica de teste: " + cmd); Put(FakeSong); return; }
            if (!Cfg.TopBar || !Cfg.TopSong) { Put(null); return; }
            if (media == null) media = Get(GlobalSystemMediaTransportControlsSessionManager.RequestAsync());
            GlobalSystemMediaTransportControlsSession s = Choose();
            if (any && s != null)
            {
                bool ok = Get(cmd == "voltar" ? s.TrySkipPreviousAsync() : cmd == "avancar" ? s.TrySkipNextAsync() : s.TryTogglePlayPauseAsync());
                if (!ok) App.Log("musica: o programa recusou " + cmd);
                Thread.Sleep(250);   // o programa leva um instante para avisar a mudanca
            }
            if (s == null) { Put(null); return; }
            GlobalSystemMediaTransportControlsSessionMediaProperties p = Get(s.TryGetMediaPropertiesAsync()); GlobalSystemMediaTransportControlsSessionPlaybackInfo i = s.GetPlaybackInfo();
            if (p == null || i == null || string.IsNullOrWhiteSpace(p.Title)) { Put(null); return; }
            Track t = new Track { Title = p.Title.Trim(), Artist = (p.Artist ?? "").Trim(), App = s.SourceAppUserModelId ?? "" };
            t.Playing = i.PlaybackStatus == GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing;
            t.Prev = i.Controls.IsPreviousEnabled; t.Next = i.Controls.IsNextEnabled; t.Toggle = i.Controls.IsPlayPauseToggleEnabled || (t.Playing ? i.Controls.IsPauseEnabled : i.Controls.IsPlayEnabled);
            t.AppName = NameOf(t.App);
            // A capa costuma chegar um pouco depois do titulo: tenta de novo nas leituras seguintes.
            string key = t.App + "|" + t.Title + "|" + t.Artist; if (key != coverOf) { coverOf = key; coverTry = 0; cover = null; }
            if (coverTry < 3) { if (coverTry != 1) { BitmapSource c = Picture(p); if (c != null) cover = c; } coverTry++; }
            t.Cover = cover; Put(t);
        }

        void Put(Track t)
        {
            Track o = Song; if (t == null ? o == null : t.Same(o)) return;
            Song = t; changed();
        }

        /// <summary>Quem esta tocando; se ninguem, continua no ultimo mostrado, para dar para retomar.</summary>
        GlobalSystemMediaTransportControlsSession Choose()
        {
            GlobalSystemMediaTransportControlsSession play = null, last = null, first = null; string was = Song == null ? null : Song.App;
            foreach (GlobalSystemMediaTransportControlsSession s in media.GetSessions())
            {
                string id = s.SourceAppUserModelId; if (OnlyApp != null && id != OnlyApp) continue;
                GlobalSystemMediaTransportControlsSessionPlaybackInfo i = s.GetPlaybackInfo(); if (i == null) continue;
                bool on = i.PlaybackStatus == GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing;
                if (on && (play == null || id == was)) play = s;
                if (id == was && last == null) last = s;
                if (first == null) first = s;
            }
            if (play != null || last != null || OnlyApp != null) return play ?? last ?? first;
            return media.GetCurrentSession() ?? first;
        }

        string NameOf(string id)
        {
            string n; if (names.TryGetValue(id, out n)) return n;
            try { n = Native.DisplayName("shell:AppsFolder\\" + id); } catch { n = null; }
            if (string.IsNullOrEmpty(n))
            {
                n = id.IndexOf('!') > 0 ? id.Substring(0, id.IndexOf('_') > 0 ? id.IndexOf('_') : id.IndexOf('!')) : id;
                if (n.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)) n = Path.GetFileNameWithoutExtension(n);
                if (n.Length > 0) n = char.ToUpper(n[0]) + n.Substring(1);
            }
            return names[id] = n;
        }

        static BitmapSource Picture(GlobalSystemMediaTransportControlsSessionMediaProperties p)
        {
            try
            {
                if (p.Thumbnail == null) return null;
                using (var r = Get(p.Thumbnail.OpenReadAsync()))
                using (DataReader d = new DataReader(r))
                {
                    if (r.Size == 0 || r.Size > 8000000) return null;
                    byte[] raw = new byte[Get(d.LoadAsync((uint)r.Size))]; d.ReadBytes(raw); MemoryStream m = new MemoryStream(raw);
                    BitmapImage b = new BitmapImage(); b.BeginInit(); b.CacheOption = BitmapCacheOption.OnLoad; b.DecodePixelHeight = 144; b.StreamSource = m; b.EndInit(); b.Freeze(); return b;
                }
            }
            catch { return null; }   // sem capa
        }

        // ---------- radios e Bluetooth ----------
        const string BatteryKey = "{104EA319-6EE2-4701-BD47-8DDBF425BBE5} 2", Box = "System.Devices.Aep.ContainerId";

        void ReadAir()
        {
            Wireless w = new Wireless();
            if (App.Demo)
            {
                w.HasBlue = w.BlueOn = w.HasWifi = w.WifiOn = true; w.Linked.Add(new Gadget { Name = "Fones Bluetooth", Battery = 85, Kind = "fone" }); w.Linked.Add(new Gadget { Name = "Mouse sem fio", Battery = 60, Kind = "mouse" }); w.Linked.Add(new Gadget { Name = "Teclado sem fio", Battery = 90, Kind = "teclado" });
                if (!w.Same(Air)) { Air = w; changed(); } return;
            }
            foreach (Radio r in Get(Radio.GetRadiosAsync()))
            {
                if (r.Kind == RadioKind.Bluetooth) { w.HasBlue = true; w.BlueOn |= r.State == RadioState.On; }
                if (r.Kind == RadioKind.WiFi) { w.HasWifi = true; w.WifiOn |= r.State == RadioState.On; }
            }
            if (w.BlueOn)
            {
                Dictionary<string, Gadget> seen = new Dictionary<string, Gadget>();   // o mesmo aparelho pode aparecer nos dois tipos de Bluetooth
                foreach (bool low in new[] { false, true })
                {
                    string q = low ? BluetoothLEDevice.GetDeviceSelectorFromConnectionStatus(BluetoothConnectionStatus.Connected) : BluetoothDevice.GetDeviceSelectorFromConnectionStatus(BluetoothConnectionStatus.Connected);
                    foreach (DeviceInformation d in Get(DeviceInformation.FindAllAsync(q, new[] { Box })))
                    {
                        object box; d.Properties.TryGetValue(Box, out box); string key = box == null ? d.Id : box.ToString();
                        if (string.IsNullOrEmpty(d.Name) || seen.ContainsKey(key)) continue;
                        Gadget g = new Gadget { Name = d.Name }; seen[key] = g; w.Linked.Add(g);
                        if (box != null) g.Battery = BatteryOf(key);
                        try
                        {
                            if (low) using (BluetoothLEDevice b = Get(BluetoothLEDevice.FromIdAsync(d.Id))) { int c = b == null || b.Appearance == null ? 0 : b.Appearance.RawValue; g.Kind = c == 0x3C1 ? "teclado" : c == 0x3C2 ? "mouse" : c == 0x3C3 || c == 0x3C4 ? "controle" : c >> 6 == 0x25 ? "fone" : ""; }
                            else using (BluetoothDevice b = Get(BluetoothDevice.FromIdAsync(d.Id)))
                            {
                                // Aparelho de entrada: os bits 6 e 7 da classe dizem teclado e mouse; os de baixo, controle de jogo.
                                uint c = b == null ? 0 : b.ClassOfDevice.RawValue; uint big = c >> 8 & 31, tiny = c >> 2 & 63;
                                g.Kind = big == 4 ? "fone" : big != 5 ? "" : (tiny & 16) != 0 ? "teclado" : (tiny & 32) != 0 ? "mouse" : (tiny & 15) == 1 || (tiny & 15) == 2 ? "controle" : "";
                            }
                        }
                        catch { }
                    }
                }
            }
            if (!w.Same(Air)) { Air = w; changed(); }
        }

        static int BatteryOf(string container)
        {
            foreach (DeviceInformation d in Get(DeviceInformation.FindAllAsync("System.Devices.ContainerId:=\"{" + container.Trim('{', '}') + "}\"", new[] { BatteryKey }, DeviceInformationKind.Device)))
            {
                object v; if (d.Properties.TryGetValue(BatteryKey, out v) && v != null) { int n = Convert.ToInt32(v); if (n >= 0 && n <= 100) return n; }
            }
            return -1;
        }

        // ---------- mouses, teclados e outros por adaptador USB ----------
        public static List<Gadget> FakeHid; string hidSeen; DateTime hidAt, padAt; bool padWake; List<Gadget> others = new List<Gadget>(), pads = new List<Gadget>();

        void ReadHid()
        {
            if (App.Demo || !Cfg.TopBar || !Cfg.TopEar) { PutHid(new List<Gadget>()); hidSeen = null; Thread.Sleep(5000); return; }
            if (FakeHid != null) { PutHid(FakeHid); Thread.Sleep(5000); return; }
            // Olhar a lista e barato; perguntar a bateria, so de cinco em cinco minutos, quando algo e ligado ou desligado, ou logo se um aparelho nao respondeu.
            List<string> l = Hid.Paths(); l.Sort(StringComparer.Ordinal); string now = string.Join("|", l); bool full = false;
            if (now != hidSeen || DateTime.UtcNow - hidAt > (Hid.Missing ? TimeSpan.FromSeconds(25) : TimeSpan.FromMinutes(5)) || hidAt > DateTime.UtcNow) { if (hidSeen != null && now != hidSeen) Thread.Sleep(2000); hidSeen = now; hidAt = DateTime.UtcNow; others = Hid.Read(l); full = true; }
            // O controle liga e desliga sem mudar a lista; por isso e visto a cada meio minuto.
            if (full || padWake != Cfg.Ps4 || DateTime.UtcNow - padAt > TimeSpan.FromSeconds(25) || padAt > DateTime.UtcNow) { padWake = Cfg.Ps4; padAt = DateTime.UtcNow; pads = Ds4.Read(l, padWake); }
            List<Gadget> all = new List<Gadget>(others); all.AddRange(pads); PutHid(all);
            Thread.Sleep(10000);
        }

        void PutHid(List<Gadget> l)
        {
            List<Gadget> o = hid; bool same = l.Count == o.Count; for (int i = 0; same && i < l.Count; i++) same = l[i].Same(o[i]);
            hid = l; if (!same) changed();
        }

        // ---------- headset USB ----------
        DateTime earAt; string earName;

        void ReadEar()
        {
            if (FakeEar == 0) { PutEar(null, false); Thread.Sleep(5000); return; }   // testes: sem headset
            if (FakeEar > 0) { PutEar(new Gadget { Name = "H2015 Pro", Battery = FakeEar, Kind = "fone" }, false); Thread.Sleep(5000); return; }
            string port = Cfg.TopBar && Cfg.TopEar ? Fone.Port() : null;
            if (port == null) { earName = null; PutEar(null, false); Thread.Sleep(5000); return; }
            bool charging; int v;
            try { v = Fone.Read(port, out charging); }
            catch (UnauthorizedAccessException)
            {
                // O programa do fabricante usa a mesma porta. A ultima leitura vale por alguns minutos.
                PutEar(DateTime.UtcNow - earAt < TimeSpan.FromMinutes(5) ? usb : null, true); Thread.Sleep(20000); return;
            }
            if (earName == null) earName = Fone.Name() ?? "Headset";
            if (v >= 0) earAt = DateTime.UtcNow;
            PutEar(v < 0 ? null : new Gadget { Name = earName, Battery = v, Charging = charging, Kind = "fone" }, false);
            Thread.Sleep(v < 0 ? 15000 : 45000);
        }

        void PutEar(Gadget g, bool busy)
        {
            Gadget o = usb; bool same = busy == EarBusy && (g == null ? o == null : o != null && g.Name == o.Name && g.Battery == o.Battery && g.Charging == o.Charging);
            usb = g; EarBusy = busy; if (!same) changed();
        }
    }
}
