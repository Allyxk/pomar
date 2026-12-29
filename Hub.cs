using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Runtime.Versioning;
using System.Text;
using System.Threading;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

[assembly: AssemblyTitle("Pomar")]
[assembly: AssemblyProduct("Pomar")]
[assembly: AssemblyDescription("Dock e barra superior para o Windows")]
[assembly: AssemblyVersion("1.8.0.0")]
[assembly: AssemblyFileVersion("1.8.0.0")]
[assembly: TargetFramework(".NETFramework,Version=v4.8", FrameworkDisplayName = ".NET Framework 4.8")]

namespace Pomar
{
    /// <summary>Entrada do programa: dock, instalador, desinstalador e vigia no mesmo .exe.</summary>
    public static class App
    {
        public const string Version = "1.8.0";
        public const string Credit = "Feito via vibecoding com Claude Opus 5.6, pelo Allyck dos Santos.";
        public const string Notice = "Projeto independente, sem vínculo com Apple, Microsoft ou Anthropic. Oferecido como está, sem garantias.";
        public static string Id = "Pomar", Data;
        public static string Exe { get { return Assembly.GetExecutingAssembly().Location; } }
        public static string Title { get { return Id; } }
        public static bool Demo; public static double Freeze = -1; public static readonly List<string> Tests = new List<string>();

        static string Arg(string[] args, string name)
        {
            foreach (string a in args) if (a.StartsWith(name + "=")) return a.Substring(name.Length + 1).Trim('"');
            return null;
        }

        [STAThread]
        public static void Main(string[] args)
        {
            // Instalado em Programs\<nome>: o nome da pasta identifica a copia.
            DirectoryInfo dir = new DirectoryInfo(Path.GetDirectoryName(Exe));
            if (dir.Parent != null && dir.Parent.Name == "Programs") Id = dir.Name;
            Id = Arg(args, "--id") ?? Id;
            Data = Arg(args, "--dados") ?? Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData) + "\\" + Id;
            Data = Data.TrimEnd('\\') + "\\";
            List<string> l = new List<string>(args);
            AppDomain.CurrentDomain.UnhandledException += delegate(object s, UnhandledExceptionEventArgs e) { Log("fatal: " + e.ExceptionObject); };

            string g = Arg(args, "--vigia");
            if (g != null) { string[] p = g.Split(','); Bar.Guard(int.Parse(p[0]), new IntPtr(long.Parse(p[1]))); return; }
            if (l.Contains("--devolver")) { Bar.RestoreSoon(); return; }
            if (l.Contains("--desinstalar") || l.Contains("--remover")) { Environment.ExitCode = Setup.Uninstall(l, Arg(args, "--foto")); return; }
            if (Path.GetFileName(Exe).StartsWith("Instalar", StringComparison.OrdinalIgnoreCase)) { Environment.ExitCode = Setup.Install(l, Arg(args, "--foto")); return; }

            foreach (string a in args)
            {
                if (a.StartsWith("--travar=")) Freeze = double.Parse(a.Substring(9), CultureInfo.InvariantCulture);
                if (a.StartsWith("--sim=")) Dock.SimX = double.Parse(a.Substring(6), CultureInfo.InvariantCulture);
                if (a.StartsWith("--acima=")) Dock.Lift = int.Parse(a.Substring(8));
                if (a.StartsWith("--bateria=")) Sensors.FakeBattery = int.Parse(a.Substring(10));
                if (a.StartsWith("--fone=")) Extras.FakeEar = int.Parse(a.Substring(7));
                if (a.StartsWith("--aparelhos=")) { Extras.FakeHid = new List<Gadget>(); foreach (string q in a.Substring(12).Split('|')) { string[] f = q.Split(','); Extras.FakeHid.Add(new Gadget { Name = f[0], Kind = f[1], Word = f.Length > 4 ? f[4] : null, Battery = int.Parse(f[2]), Charging = f.Length > 3 && f[3] == "carregando", Rough = f.Length > 3 && f[3] == "estimada" }); } }
                if (a.StartsWith("--fonte=")) Update.TestSource(a.Substring(8));
                if (a.StartsWith("--atualizacao=")) Update.Result = a.Substring(14);
                if (a.StartsWith("--midia=")) Extras.OnlyApp = a.Substring(8);
                if (a.StartsWith("--faixa=")) { string[] f = a.Substring(8).Split('|'); Extras.FakeSong = new Track { Title = f[0], Artist = f[1], App = f[2], AppName = f[2], Playing = f[3] == "sim", Toggle = true, Prev = f[4] == "sim", Next = f[4] == "sim" }; }
                if (a == "--longe") TopBar.Away = true;
                if (a.StartsWith("--vitrine=")) { Demo = true; Native.DemoPaper = a.Substring(10); Native.Scale = 2; }
                if (a.StartsWith("--capa=")) Extras.FakeSong.Cover = new BitmapImage(new Uri(a.Substring(7)));
                if (a.StartsWith("--ocupa=")) TopBar.Fill = int.Parse(a.Substring(8));
                if (a == "--fixa") Dock.NoHide = true;
                if (a == "--diag") Hub.Diag = true;
                if (a.IndexOf('@') > 0) Tests.Add(a);
            }
            bool first;
            using (Mutex m = new Mutex(true, Id + ".unica", out first))
            {
                if (!first) { if (!l.Contains("--inicio")) Signal("ajustes"); return; }
                Directory.CreateDirectory(Data);
                Application app = new Application(); app.ShutdownMode = ShutdownMode.OnExplicitShutdown;
                app.DispatcherUnhandledException += delegate(object s, DispatcherUnhandledExceptionEventArgs e) { Log("erro: " + e.Exception); e.Handled = true; };
                app.SessionEnding += delegate { Hub.I.Closing = true; Bar.RestoreSoon(); };
                app.Startup += delegate { new Hub().Start(l.Contains("--ajustes")); };
                app.Run();
                Bar.RestoreSoon();
            }
        }

        public static bool Signal(string what) { return Signal(Id, what); }
        public static bool Signal(string id, string what)
        {
            try { using (EventWaitHandle h = EventWaitHandle.OpenExisting(id + "." + what)) return h.Set(); } catch { return false; }
        }

        public static void Log(string s)
        {
            try
            {
                FileInfo f = new FileInfo(Data + "dock.log");
                if (f.Exists && f.Length > 300000) f.Delete();
                File.AppendAllText(f.FullName, DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss ") + s + Environment.NewLine, Encoding.UTF8);
            }
            catch { }
        }

        public static bool IsExplorerLink(string p)
        {
            string n = Path.GetFileNameWithoutExtension(p);
            return n == "File Explorer" || n == "Explorador de Arquivos" || n == "Explorer";
        }
    }

    /// <summary>O centro: ajustes, janelas abertas, barra do Windows e uma dock por monitor.</summary>
    public class Hub
    {
        public static Hub I; public static bool Diag;
        public Config Cfg; public bool Light, Closing; public Sensors Sense; public Extras More; public Tray Tray; string front = "";
        public readonly List<Dock> Docks = new List<Dock>();
        public readonly BlockingCollection<Action> Shell = new BlockingCollection<Action>();
        readonly Dictionary<string, BitmapSource[]> art = new Dictionary<string, BitmapSource[]>();   // so no fio do shell
        readonly Dispatcher ui = Dispatcher.CurrentDispatcher;
        HwndSource center; Process guard; Timer scan; readonly int me = Process.GetCurrentProcess().Id; int scanning, barBusy, nScan; double msScan;
        DispatcherTimer saveT, artT; Settings settings; Tour tour;
        readonly List<object> alive = new List<object>();

        public Hub() { I = this; }

        public void Post(Action a) { ui.BeginInvoke(a); }

        public void Start(bool openSettings)
        {
            Cfg = Config.Load(); ReadTheme();
            // Janela fixa do programa: o vigia acompanha esta, que nao some quando um monitor e desligado.
            HwndSourceParameters p = new HwndSourceParameters("Pomar.central"); p.WindowStyle = unchecked((int)0x80000000); p.Width = 1; p.Height = 1;
            center = new HwndSource(p);

            Thread t = new Thread(delegate() { foreach (Action a in Shell.GetConsumingEnumerable()) { try { a(); } catch (Exception x) { App.Log("shell: " + x.Message); } } });
            t.SetApartmentState(ApartmentState.STA); t.IsBackground = true; t.Start();

            Listen("ajustes", OpenSettings); Listen("sair", Quit);
            saveT = Later(400, delegate { Cfg.Save(); });
            artT = Later(220, delegate { foreach (Dock d in Docks) d.ReloadArt(); });
            Microsoft.Win32.SystemEvents.UserPreferenceChanged += delegate { Post(delegate { ReadTheme(); foreach (Dock d in Docks) { d.LoadGlass(); if (d.Upper != null) { d.Upper.LoadGlass(); d.Upper.Changed(); } } }); };
            Microsoft.Win32.SystemEvents.DisplaySettingsChanged += delegate { Post(SyncMonitors); };
            Microsoft.Win32.SystemEvents.TimeChanged += delegate { TimeZoneInfo.ClearCachedData(); };
            Sense = new Sensors(delegate { Post(delegate { foreach (Dock d in Docks) if (d.Upper != null) d.Upper.Changed(); }); });
            More = new Extras(delegate { Post(delegate { foreach (Dock d in Docks) if (d.Upper != null) d.Upper.Changed(); }); });
            SyncMonitors(); SyncTray();
            if (openSettings) OpenSettings();
            if (!Cfg.Seen && !App.Demo) OpenTour();
            Update.Start();
            foreach (string q in App.Tests) RunTest(q);
            if (Diag) { DateTime was = DateTime.UtcNow; DispatcherTimer q = new DispatcherTimer(DispatcherPriority.Send); q.Interval = TimeSpan.FromMilliseconds(50); q.Tick += delegate { double ms = (DateTime.UtcNow - was).TotalMilliseconds; if (ms > 250) App.Log("interface parada ms " + (int)ms); was = DateTime.UtcNow; }; q.Start(); alive.Add(q); }
            if (App.Freeze > 0) { DispatcherTimer z = Later((int)(App.Freeze * 1000), delegate { Thread.Sleep(14000); }); z.Start(); }
            scan = new Timer(delegate { Scan(); }, null, 300, 700);
        }

        static DispatcherTimer Later(int ms, Action a)
        {
            DispatcherTimer t = new DispatcherTimer(); t.Interval = TimeSpan.FromMilliseconds(ms);
            t.Tick += delegate { t.Stop(); a(); };
            return t;
        }

        void Listen(string what, Action a)
        {
            EventWaitHandle h = new EventWaitHandle(false, EventResetMode.AutoReset, App.Id + "." + what);
            alive.Add(h); alive.Add(ThreadPool.RegisterWaitForSingleObject(h, delegate { Post(a); }, null, -1, false));
        }

        void ReadTheme()
        {
            object v = Microsoft.Win32.Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize", "SystemUsesLightTheme", 0);
            Light = Cfg.Theme == "claro" || (Cfg.Theme == "auto" && v is int && (int)v == 1);
        }

        public void SyncMonitors()
        {
            if (Closing) return;
            List<Mon> mons = Native.Monitors();
            if (!Cfg.AllMonitors) mons.RemoveAll(delegate(Mon m) { return !m.Primary; });
            foreach (Dock d in new List<Dock>(Docks))
            {
                Mon m = mons.Find(delegate(Mon x) { return x.Name == d.Mon.Name; });
                if (m == null) { Docks.Remove(d); d.Remove(); }
                else { mons.Remove(m); d.Mon = m; d.Place(); d.LoadGlass(); d.ReloadArt(); }
            }
            foreach (Mon m in mons) { Dock d = new Dock(m); Docks.Add(d); d.Show(); }
            foreach (Dock d in Docks) d.SyncTop();
        }

        void SyncTray()
        {
            bool want = Cfg.TopBar && Cfg.TopTray;
            if (want && Tray == null) Tray = new Tray(delegate { Post(delegate { foreach (Dock d in Docks) if (d.Upper != null) d.Upper.Changed(); }); });
            else if (!want && Tray != null) { Tray t = Tray; Tray = null; t.Stop(); t = null; if (Diag) { GC.Collect(); GC.WaitForPendingFinalizers(); } }
        }

        /// <summary>Um ajuste mudou: aplica na hora; grava e refaz os icones quando o usuario parar de mexer.</summary>
        public void Changed()
        {
            ReadTheme(); SyncTray();
            foreach (Dock d in Docks) { d.SyncItems(); d.Place(); d.Animate(); if (Cfg.TopBar != (d.Upper != null)) d.SyncTop(); else if (d.Upper != null) d.Upper.Changed(); }
            saveT.Stop(); saveT.Start(); artT.Stop(); artT.Start();
        }

        public void OpenSettings()
        {
            if (settings == null) { settings = new Settings(); settings.Closed += delegate { settings = null; }; settings.Show(); }
            settings.Activate(); Native.SetForegroundWindow(new WindowInteropHelper(settings).Handle);
        }

        /// <summary>O tour abre sozinho uma vez; depois, so pelos ajustes.</summary>
        public void OpenTour()
        {
            if (tour == null) { tour = new Tour(); tour.Closed += delegate { tour = null; if (!Cfg.Seen) { Cfg.Seen = true; Cfg.Save(); } }; tour.Show(); }
            tour.Activate();
        }

        public void UpdatesChanged() { if (settings != null) settings.ShowUpdates(); }

        public void SettingsChangedOutside() { if (settings != null) settings.Refresh(); }

        /// <summary>Volta os ajustes ao padrao. Os aplicativos fixados continuam.</summary>
        public void ResetSettings() { Cfg = new Config { Pins = Cfg.Pins, Seen = Cfg.Seen, Noted = Cfg.Noted, Updates = Cfg.Updates }; SyncMonitors(); Changed(); SettingsChangedOutside(); }

        public void Quit()
        {
            if (Closing) return;
            Closing = true; scan.Dispose();
            if (saveT.IsEnabled) Cfg.Save();
            if (settings != null) settings.Close();
            if (tour != null) tour.Close();
            Update.Close();
            foreach (Dock d in Docks) d.Remove();
            if (Tray != null) Tray.Stop();
            Application.Current.Shutdown();
        }

        public void GetArt(string source, int[] z, bool bare, Action<BitmapSource[]> done)
        {
            Shell.Add(delegate
            {
                string key = source + "|" + bare + "|" + string.Join(",", z); BitmapSource[] a;
                if (!art.TryGetValue(key, out a))
                {
                    a = Art.Tile(source, z, bare);
                    if (a == null) App.Log("sem icone: " + source);
                    else { if (art.Count > 60) art.Clear(); art[key] = a; }
                }
                Post(delegate { done(a); });
            });
        }

        readonly Dictionary<string, BitmapSource> glasses = new Dictionary<string, BitmapSource>();   // so no fio do shell

        /// <summary>Vidro do monitor, dividido entre a dock e a barra superior. Vazio se nada mudou.</summary>
        public void GetGlass(RECT m, string had, Action<BitmapSource, string> done)
        {
            int w = m.R - m.L, h = m.B - m.T;
            Shell.Add(delegate
            {
                string f = Native.Wallpaper(m), key = f + "|" + w + "x" + h + "|" + (f == null ? 0 : File.GetLastWriteTimeUtc(f).Ticks); BitmapSource g = null;
                if (key != had && !glasses.TryGetValue(key, out g)) { g = Art.Glass(f, w, h); if (glasses.Count > 4) glasses.Clear(); if (g != null) glasses[key] = g; }
                Post(delegate { done(g, key); });
            });
        }

        void Scan()
        {
            if (Interlocked.Exchange(ref scanning, 1) == 1) return;
            try
            {
                Stopwatch t = Stopwatch.StartNew(); Tray tr = Tray; if (tr != null) tr.Check();
                List<Win> w = App.Demo ? new List<Win>() : Native.OpenWindows(); bool tray = Bar.AnyVisible();
                List<Dock> ds = null; bool[] res = null; ui.Invoke(new Action(delegate { ds = new List<Dock>(Docks); res = new bool[ds.Count]; for (int i = 0; i < res.Length; i++) res[i] = ds[i].Upper != null && ds[i].Upper.Reserved; }));
                int[] c = new int[ds.Count]; IntPtr fg = Native.GetForegroundWindow(); uint pid; Native.GetWindowThreadProcessId(fg, out pid); string cls = Native.ClassOf(fg);
                for (int i = 0; i < c.Length; i++) c[i] = Native.Coverage(w, ds[i].Zone, ds[i].Mon.R, res[i]);
                msScan += t.Elapsed.TotalMilliseconds;
                if (Diag && ++nScan % 7 == 0) { App.Log("varredura ms " + (msScan / 7).ToString("0.0")); msScan = 0; }
                Post(delegate
                {
                    if (Closing) return;
                    if (!App.Demo) KeepBar(tray);
                    for (int i = 0; i < c.Length; i++) if (Docks.Contains(ds[i])) ds[i].Apply(w, c[i]);
                    // Com um painel ou os ajustes na frente, continua mostrando o aplicativo anterior.
                    // Uma caixa de dialogo conta como o aplicativo dono dela; o menu Iniciar nao muda o nome.
                    if (pid != me && Docks.Count > 0) front = Docks[0].NameOf(Native.GetAncestor(fg, 3)) ?? (cls == "Progman" || cls == "WorkerW" ? "Área de trabalho" : front);
                    if (App.Demo) front = "Explorador de Arquivos";
                    for (int i = 0; i < c.Length; i++) if (Docks.Contains(ds[i]) && ds[i].Upper != null) ds[i].Upper.Apply(c[i], front);
                });
            }
            catch (Exception e) { if (!Closing) App.Log("janelas: " + e.Message); }
            finally { Interlocked.Exchange(ref scanning, 0); }
        }

        // Roda no fio da interface de proposito: com a dock travada, ninguem volta a esconder a barra.
        void KeepBar(bool visible)
        {
            if (!Cfg.HideBar) { if (Bar.Owned) ThreadPool.QueueUserWorkItem(delegate { Bar.RestoreSoon(); }); return; }
            if ((visible || Bar.Owned) && (guard == null || guard.HasExited))
            {
                // Sem vigia, nao esconde.
                try { guard = Process.Start(new ProcessStartInfo(App.Exe, "--vigia=" + Process.GetCurrentProcess().Id + "," + center.Handle.ToInt64() + " --id=" + App.Id + " \"--dados=" + App.Data.TrimEnd('\\') + "\"") { UseShellExecute = false }); }
                catch (Exception e) { App.Log("vigia: " + e.Message); return; }
            }
            if (!visible || Interlocked.Exchange(ref barBusy, 1) == 1) return;
            ThreadPool.QueueUserWorkItem(delegate
            {
                try { if (!Closing && Cfg.HideBar) Bar.Hide(); } catch (Exception e) { App.Log("esconder barra: " + e.Message); }
                finally { Interlocked.Exchange(ref barBusy, 0); }
            });
        }

        // Testes sem mexer no mouse nem fotografar a tela: --acao=valor@segundos
        void RunTest(string q)
        {
            int eq = q.IndexOf('='), at = q.LastIndexOf('@'); string what = q.Substring(2, eq - 2), v = q.Substring(eq + 1, at - eq - 1);
            Later((int)(1000 * double.Parse(q.Substring(at + 1), CultureInfo.InvariantCulture)), delegate
            {
                if (what == "sair") Quit();
                else if (what == "explorer") { foreach (Dock d in Docks) if (d.Upper != null) d.Upper.TestExplorer(); }
                else if (what == "topomenu") Docks[0].Upper.TestMenu(v);
                else if (what == "barra") { Cfg.TopBar = v == "sim"; Changed(); }
                else if (what == "bandeja") { Cfg.TopTray = v == "sim"; Changed(); }
                else if (what == "clicabandeja") { int n = 0; if (Tray != null) foreach (TrayIcon i in Tray.Icons) if (i.Tip == v) { n++; Tray.Click(i, false, false); } App.Log("bandeja com " + (Tray == null ? -1 : Tray.Icons.Length) + ", teste achado " + n); }
                else if (what == "ajuste") { if (v == "abrir") OpenSettings(); else settings.Test(v); }
                else if (what == "novidade") { if (v == "instalar") Update.Install(); else if (v == "procurar") Update.Look(); else Update.Snap(v); }
                else if (what == "tour") { if (v == "abrir") OpenTour(); else if (tour == null) App.Log("tour fechado"); else if (v == "fechar") tour.Close(); else tour.Snap(v); }
                else if (what == "painel" && Docks[0].Upper != null) { Docks[0].Upper.Open(v); App.Log("painel " + v + " aberto " + (Docks[0].Upper.Current != null)); }
                else if (what == "toque" && Docks[0].Upper != null) Docks[0].Upper.Press(v);
                else if (what == "som") { App.Log("som antes " + Sense.Now.Volume + " mudo " + Sense.Now.Muted); if (v != "ler") Sense.SetVolume(int.Parse(v)); }
                else if (what == "foto")
                {
                    for (int i = 0; i < Docks.Count; i++) Save(Docks[i].Surf, v + "\\dock" + i + ".png", !App.Demo);
                    if (App.Demo) Docks[0].SnapMenu(v + "\\menu.png");
                    for (int i = 0; i < Docks.Count; i++) if (Docks[i].Upper != null) Save(Docks[i].Upper.Surf, v + "\\topo" + i + ".png", false);
                    if (Docks[0].Upper != null) foreach (string id in new[] { "som", "rede", "bateria", "relogio", "musica", "bluetooth", "fone", "aparelho" })
                    {
                        Docks[0].Upper.Open(id); Panel p = Docks[0].Upper.Current; if (p == null) { App.Log("painel nao abriu: " + id); continue; }
                        Save((FrameworkElement)p.Content, v + "\\painel-" + id + ".png", false); Docks[0].Upper.Open(id);
                        if (Docks[0].Upper.Current != null) App.Log("painel nao fechou: " + id);
                    }
                    OpenSettings();
                    settings.Snap(v);
                }
                else foreach (Dock d in Docks) { d.Test(what, v); if (what != "menu") break; }
            }).Start();
        }

        public static void Save(FrameworkElement e, string file, bool back)
        {
            e.UpdateLayout();
            DrawingVisual dv = new DrawingVisual(); Rect r = new Rect(0, 0, e.ActualWidth, e.ActualHeight);
            using (DrawingContext d = dv.RenderOpen())
            {
                if (back) d.DrawRectangle(new SolidColorBrush(Color.FromRgb(70, 78, 98)), null, r);
            }
            RenderTargetBitmap b = new RenderTargetBitmap((int)(r.Width * Native.Scale), (int)(r.Height * Native.Scale), 96 * Native.Scale, 96 * Native.Scale, PixelFormats.Pbgra32); b.Render(dv); b.Render(e);
            PngBitmapEncoder p = new PngBitmapEncoder(); p.Frames.Add(BitmapFrame.Create(b));
            using (FileStream f = File.Create(file)) p.Save(f);
        }
    }
}
