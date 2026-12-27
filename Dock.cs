using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Pomar
{
    public enum Kind { App, Separator, Downloads, Trash }

    public class Item
    {
        public Kind Kind; public string Name, Launch, Exe, Aumid, Key;
        public bool Pinned, Leaving;
        public BitmapSource[] Art;
        public List<Win> Wins = new List<Win>();
        public double W;               // 0..1: largura animada ao entrar e sair
        public double X, Size;         // ultimo desenho
        public double BounceAt = -1;   // inicio do pulo, em segundos
        public int WinsAtLaunch;
        public double Shift;           // deslize ate o lugar novo, em unidades da barra
    }
    public class Surface : FrameworkElement
    {
        public Action<DrawingContext> Paint;
        protected override void OnRender(DrawingContext d) { if (Paint != null) Paint(d); }
    }

    /// <summary>A dock de um monitor. Cada uma tem seus proprios itens, porque posicao e animacao sao dela.</summary>
    public class Dock : Window
    {
        const double Margin0 = 6, PadX = 6, PadTop = 5, PadBottom = 8, LabelH = 28, Head = 14, SepW = 15, Reach = 2.9;
        public static double SimX = -1; public static int Lift; public static bool NoHide;

        public Mon Mon; public readonly Surface Surf = new Surface(); public RECT Zone; public TopBar Upper;
        readonly List<Item> items = new List<Item>();
        readonly Stopwatch clock = Stopwatch.StartNew();
        IntPtr hwnd; double dpi = 1, ic; int sw, sh, lastCover = -1;
        BitmapSource glass; string glassKey;
        double k, hide = 0, cx, last, barL, barR; bool active, running, menuOpen, covered, loaded, dropping;
        Item hover; double labelA; bool settled; double began, slowest, paintMs; int frames, paints;
        Item press, drag; double pressX, pressY, dragX; bool outside, elsewhere, shuffled; List<Item> order; Ghost ghost;
        public static POINT? SimAt;   // cursor simulado nos testes
        Config cfg { get { return Hub.I.Cfg; } }
        bool lightTheme { get { return Hub.I.Light; } }

        public Dock(Mon m)
        {
            Mon = m; ic = cfg.Icon;
            Title = "Pomar"; WindowStyle = WindowStyle.None; AllowsTransparency = true; Background = Brushes.Transparent;
            ResizeMode = ResizeMode.NoResize; ShowInTaskbar = false; ShowActivated = false; Topmost = true;
            UseLayoutRounding = true; Content = Surf; Surf.Paint = delegate(DrawingContext g) { if (!Hub.Diag) { Paint(g); return; } double t = Now; Paint(g); paintMs += (Now - t) * 1000; paints++; };
            WindowStartupLocation = WindowStartupLocation.Manual; Left = 0; Top = 0; Width = 10; Height = 10;
            Loaded += OnLoaded;
            MouseMove += delegate { Wake(); };
            MouseEnter += delegate { Wake(); };
            MouseLeftButtonDown += OnDown;
            MouseLeftButtonUp += OnClick;
            LostMouseCapture += delegate { if (drag != null) EndDrag(true); press = null; };
            MouseRightButtonUp += OnRight;
            Closing += delegate(object o, System.ComponentModel.CancelEventArgs e) { if (!dropping) { e.Cancel = true; Hub.I.Post(Hub.I.Quit); } };
        }

        /// <summary>Cria, reposiciona ou retira a barra superior deste monitor.</summary>
        public void SyncTop()
        {
            if (!cfg.TopBar) { if (Upper != null) { Upper.Remove(); Upper = null; } return; }
            if (Upper == null) { Upper = new TopBar(Mon); Upper.Show(); return; }
            Upper.Mon = Mon; Upper.Place(); Upper.LoadGlass();
        }

        /// <summary>Nome do aplicativo dono de uma janela, ou nada se ela nao for de um item.</summary>
        public string NameOf(IntPtr h)
        {
            Item it = items.Find(delegate(Item x) { return x.Wins.Exists(delegate(Win w) { return w.H == h; }); });
            return it == null ? null : it.Name;
        }

        public void Remove() { dropping = true; if (ghost != null) { ghost.Close(); ghost = null; } if (Upper != null) { Upper.Remove(); Upper = null; } if (running) { running = false; CompositionTarget.Rendering -= Tick; } Close(); }

        protected override void OnDpiChanged(DpiScale a, DpiScale b) { base.OnDpiChanged(a, b); Dispatcher.BeginInvoke(new Action(delegate { if (!dropping) { Place(); ReloadArt(); } })); }

        void OnLoaded(object o, RoutedEventArgs e)
        {
            hwnd = new WindowInteropHelper(this).Handle;
            long ex = Native.GetWindowLongPtr(hwnd, -20).ToInt64();
            Native.SetWindowLongPtr(hwnd, -20, new IntPtr(ex | 0x08000000 | 0x80));
            SyncItems(); Place(); LoadGlass();
            Hub.I.Shell.Add(delegate { Hub.I.Post(delegate { loaded = true; }); });
        }

        // ---------- posicao e fundo ----------
        double Slot { get { return Math.Round(ic / Art.TileFrac * dpi) / dpi; } }   // pixels inteiros, para o icone nao ser borrado
        double BarH { get { return ic + PadTop + PadBottom; } }

        /// <summary>Num monitor estreito ou com muitos apps, encolhe os icones ate a dock ampliada caber.</summary>
        double Fit()
        {
            int n = 0; foreach (Item it in items) if (it.Kind != Kind.Separator && !it.Leaving) n++;
            double room = (Mon.R.R - Mon.R.L) / Mon.Dpi - 24 - 2 * PadX - SepW, zoom = cfg.Magnify ? Reach * (cfg.Zoom - 1) : 0;
            return Math.Max(20, Math.Min(cfg.Icon, room / (n + zoom) * Art.TileFrac));
        }

        public void Place()
        {
            if (hwnd == IntPtr.Zero || dropping) return;
            sw = Mon.R.R - Mon.R.L; sh = Mon.R.B - Mon.R.T; dpi = Mon.Dpi; ic = Fit();
            double h = Margin0 + BarH + ic * (cfg.Zoom - 1) + LabelH + Head + 24;
            Width = sw / dpi; Height = h;
            int ph = (int)Math.Ceiling(h * dpi / Native.Scale);
            Native.SetWindowPos(hwnd, new IntPtr(-1), Mon.R.L, Mon.R.B - ph - Lift, (int)(sw / Native.Scale), ph, 0x10);
            Repaint();
        }

        public void LoadGlass()
        {
            Hub.I.GetGlass(Mon.R, glassKey, delegate(BitmapSource g, string key) { if (g != null) glass = g; glassKey = key; Repaint(); });
        }

        // ---------- itens ----------
        int[] Sizes()
        {
            // De dois em dois pixels: a ampliacao sempre tem uma imagem quase do tamanho exato.
            int s = (int)Math.Round(Slot * dpi), e = cfg.Magnify ? (int)Math.Ceiling(Slot * dpi * cfg.Zoom) : s, step = Math.Max(2, (e - s) / 24);
            List<int> l = new List<int>(); for (int i = s; i < e + step; i += step) l.Add(i);
            return l.ToArray();
        }

        void LoadArt(Item it)
        {
            Hub.I.GetArt(it.Launch, Sizes(), it.Kind != Kind.App, delegate(BitmapSource[] a) { if (a != null) it.Art = a; Repaint(); Animate(); });
        }

        public void ReloadArt() { foreach (Item it in items) if (it.Kind != Kind.Separator) LoadArt(it); }

        /// <summary>Ajusta os itens aos fixados e as pastas escolhidas, aproveitando os que ja existem.</summary>
        public void SyncItems()
        {
            Dictionary<Item, double> was = Rest();
            List<Item> old = new List<Item>(items); items.Clear();
            foreach (string p in cfg.Pins)
            {
                Item f = old.Find(delegate(Item x) { return x.Kind == Kind.App && !x.Leaving && string.Equals(x.Launch, p, StringComparison.OrdinalIgnoreCase); });
                if (f != null) { old.Remove(f); f.Pinned = true; } else f = NewPin(p);
                if (f != null) items.Add(f);
            }
            foreach (Item x in old)
            {
                if (x.Kind != Kind.App) continue;
                if (x.Pinned) { x.Pinned = false; if (x.Wins.Count > 0) x.Key = KeyOf(x.Wins[0]); else x.Leaving = true; }
                items.Add(x);
            }
            items.Add(old.Find(delegate(Item x) { return x.Kind == Kind.Separator; }) ?? new Item { Kind = Kind.Separator, Key = "|" });
            if (cfg.Downloads) items.Add(Fixed(old, Kind.Downloads, "Downloads", "shell:Downloads"));
            if (cfg.Trash) items.Add(Fixed(old, Kind.Trash, "Lixeira", "shell:RecycleBinFolder"));
            Glide(was);
        }

        /// <summary>Onde cada item fica com a dock em repouso.</summary>
        Dictionary<Item, double> Rest()
        {
            Dictionary<Item, double> r = new Dictionary<Item, double>(); if (ActualWidth < 50) return r;
            double total, x = RestLeft(out total) + PadX;
            foreach (Item it in items) { r[it] = x; x += (it.Kind == Kind.Separator ? SepW : Slot) * it.W; }
            return r;
        }

        /// <summary>Quem mudou de lugar desliza ate la em vez de pular.</summary>
        void Glide(Dictionary<Item, double> was) { double x; foreach (KeyValuePair<Item, double> p in Rest()) if (was.TryGetValue(p.Key, out x)) p.Key.Shift += x - p.Value; }

        Item Fixed(List<Item> old, Kind kind, string name, string launch)
        {
            Item it = old.Find(delegate(Item x) { return x.Kind == kind; });
            if (it == null) { it = new Item { Kind = kind, Name = name, Launch = launch, Key = launch, Pinned = true }; LoadArt(it); }
            return it;
        }

        static readonly HashSet<string> absent = new HashSet<string>();   // anota cada atalho perdido uma vez so

        Item NewPin(string path)
        {
            bool virt = path.StartsWith("shell:", StringComparison.OrdinalIgnoreCase);
            if (!virt && !System.IO.File.Exists(path)) { if (absent.Add(path)) App.Log("fixo ausente: " + path); return null; }
            Item it = new Item(); it.Kind = Kind.App; it.Pinned = true; it.Launch = path; it.Key = path;
            it.Name = virt ? path.Substring(path.LastIndexOf('\\') + 1) : Path.GetFileNameWithoutExtension(path);
            if (App.IsExplorerLink(path)) { it.Name = "Explorador de Arquivos"; it.Exe = Environment.GetEnvironmentVariable("WINDIR") + @"\explorer.exe"; }
            if (path.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)) it.Exe = path;
            Hub.I.Shell.Add(delegate
            {
                string exe = null, id = null, nm = null;
                if (virt) { id = path.Substring(path.LastIndexOf('\\') + 1); nm = Native.DisplayName(path); }
                else if (path.EndsWith(".lnk", StringComparison.OrdinalIgnoreCase)) { exe = Native.LinkTarget(path); id = Native.FileAumid(path); }
                else { exe = path; nm = Describe(path); }
                Dispatcher.BeginInvoke(new Action(delegate { if (it.Exe == null) it.Exe = exe; it.Aumid = id; if (nm != null) it.Name = nm; }));
            });
            LoadArt(it);
            return it;
        }

        static string Describe(string exe)
        {
            try { string d = FileVersionInfo.GetVersionInfo(exe).FileDescription; if (!string.IsNullOrWhiteSpace(d)) return d.Trim(); } catch { }
            return Path.GetFileNameWithoutExtension(exe);
        }

        static string Plain(string s)
        {
            StringBuilder b = new StringBuilder();
            foreach (char c in s ?? "") if (char.IsLetterOrDigit(c)) b.Append(char.ToLowerInvariant(c));
            return b.ToString();
        }

        static bool Same(string a, string b) { return a != null && b != null && string.Equals(a, b, StringComparison.OrdinalIgnoreCase); }

        static bool Matches(Item it, Win w)
        {
            if (it.Kind != Kind.App) return false;
            if (!it.Pinned) return it.Key == KeyOf(w);
            if (Same(it.Aumid, w.Aumid)) return true;
            if (w.Class == "ApplicationFrameWindow") return false;
            if (Same(it.Exe, w.Exe)) return true;
            // Atalhos que abrem por um iniciador (jogos, apps da loja): compara pelo nome.
            string n = Plain(it.Name);
            return n.Length >= 5 && Plain(Path.GetFileNameWithoutExtension(w.Exe)).StartsWith(n, StringComparison.Ordinal);
        }

        static string KeyOf(Win w) { return w.Packaged ? "shell:AppsFolder\\" + w.Aumid : w.Exe.ToLowerInvariant(); }

        public void Apply(List<Win> wins, int cover)
        {
            Visibility want = cover == 2 && !NoHide ? Visibility.Hidden : Visibility.Visible;
            if (Visibility != want) Visibility = want;
            bool cov = !NoHide && (cfg.Hide == "sempre" || (cfg.Hide == "auto" && cover == 1));
            bool changed = cov != covered; covered = cov;
            if (Hub.Diag && cover != lastCover) { App.Log("dock " + Mon.Name + " cobertura " + cover + ", visivel " + IsVisible); lastCover = cover; }
            if (!loaded) { if (changed) Animate(); return; }

            Dictionary<Item, List<Win>> map = new Dictionary<Item, List<Win>>();
            foreach (Item it in items) map[it] = new List<Win>();
            foreach (Win w in wins)
            {
                Item f = null;
                foreach (Item it in items) if (!it.Leaving && Matches(it, w)) { f = it; break; }
                if (f == null)
                {
                    f = new Item(); f.Kind = Kind.App; f.Key = KeyOf(w); f.Exe = w.Exe; f.Aumid = w.Aumid;
                    f.Launch = w.Packaged ? f.Key : w.Exe; f.Name = Path.GetFileNameWithoutExtension(w.Exe);
                    items.Insert(items.FindIndex(delegate(Item x) { return x.Kind == Kind.Separator; }), f);
                    map[f] = new List<Win>();
                    Item g = f; bool pk = w.Packaged; string exe = w.Exe;
                    Hub.I.Shell.Add(delegate
                    {
                        string nm = pk ? Native.DisplayName(g.Launch) : Describe(exe);
                        Dispatcher.BeginInvoke(new Action(delegate { if (!string.IsNullOrEmpty(nm)) g.Name = nm; }));
                    });
                    LoadArt(f);
                    changed = true;
                }
                map[f].Add(w);
            }
            if (App.Demo) foreach (int n in new[] { 0, 1, 3 }) if (n < items.Count && items[n].Kind == Kind.App) map[items[n]].Add(new Win { Title = items[n].Name });
            foreach (Item it in items)
            {
                if (it.Kind != Kind.App) continue;
                if ((it.Wins.Count == 0) != (map[it].Count == 0)) changed = true;
                it.Wins = map[it];
                if (!it.Pinned && it.Wins.Count == 0 && !it.Leaving) { it.Leaving = true; changed = true; }
            }
            if (changed) { Refit(); Animate(); }
        }

        void Refit() { if (Math.Abs(Fit() - ic) > 0.4) { Place(); ReloadArt(); } }

        // ---------- animacao ----------
        double Now { get { return clock.Elapsed.TotalSeconds; } }
        void Repaint() { Surf.InvalidateVisual(); }
        void Wake() { if (!active) Animate(); }

        public void Animate()
        {
            if (running || dropping) return;
            running = true; last = began = Now; frames = paints = 0; slowest = paintMs = 0;
            CompositionTarget.Rendering += Tick;
        }

        double RestLeft(out double total)
        {
            total = 2 * PadX;
            foreach (Item it in items) total += (it.Kind == Kind.Separator ? SepW : Slot) * it.W;
            return (ActualWidth - total) / 2;
        }

        // Posicao de um ponto da barra com a ampliacao. O ponto sob o cursor nunca sai do lugar,
        // por isso os icones nao tremem quando o mouse anda.
        double Map(double x)
        {
            double R = Slot * Reach, u = x - cx, a = Math.Min(Math.Abs(u), R);
            double grow = (cfg.Zoom - 1) * k * (a / 2 + R / (2 * Math.PI) * Math.Sin(Math.PI * a / R));
            return cx + u + Math.Sign(u) * grow;
        }

        static double Ease(double v, double to, double dt, double tau)
        {
            double r = to + (v - to) * Math.Exp(-dt / tau);
            return Math.Abs(r - to) < 0.002 ? to : r;
        }

        void Tick(object s, EventArgs e)
        {
            double now = Now, dt = Math.Min(0.05, now - last); if (dt <= 0) return;
            if (Hub.Diag) { frames++; slowest = Math.Max(slowest, now - last); }
            last = now;
            double total, left = RestLeft(out total);
            double H = ActualHeight, barTop = H - Margin0 - BarH, mx, my;
            if (SimX >= 0) { mx = left + total * SimX; my = hide > 0.5 && !active ? H - 2 : barTop + BarH / 2; }
            else
            {
                POINT p = Pointer();
                mx = (p.X - Mon.R.L) / dpi; my = (p.Y - (Mon.R.B - Lift)) / dpi + H;
            }
            if (press != null) Dragging(mx, my);
            double top = barTop;
            if (active) foreach (Item it in items) if (mx >= it.X && mx < it.X + it.Size) top = Math.Min(top, H - Margin0 - PadBottom - it.Size);
            if (hide > 0.5 && !active) top = H - 3;
            bool inside = IsVisible && mx >= barL && mx <= barR && my >= top && my < H + 1;
            bool moved = inside && Math.Abs(mx - cx) > 0.01;
            bool was = active; active = inside && !menuOpen && drag == null;
            if (active) { if (k < 0.02 || !was) { if (k < 0.02) cx = mx; } cx = Math.Max(left, Math.Min(left + total, mx)); }

            double k0 = k, h0 = hide, l0 = labelA; bool busy = false;
            k = Ease(k, active && cfg.Magnify ? 1 : 0, dt, 0.065);
            hide = Ease(hide, covered && !active && !menuOpen && drag == null ? 1 : 0, dt, 0.09);
            for (int i = items.Count - 1; i >= 0; i--)
            {
                Item it = items[i]; double w0 = it.W;
                it.W = Ease(it.W, it.Leaving || (it == drag && (outside || elsewhere)) ? 0 : (it.Kind == Kind.Separator ? (cfg.Downloads || cfg.Trash ? 1 : 0) : it.Art != null ? 1 : 0), dt, 0.09);
                if (it.W != w0) busy = true;
                if (it.Shift != 0) { it.Shift = Ease(it.Shift, 0, dt, 0.075); busy = true; }
                if (it.Leaving && it.W == 0) { items.RemoveAt(i); busy = true; continue; }
                if (it.BounceAt >= 0)
                {
                    busy = true; double t = now - it.BounceAt;
                    // Pula ate a janela aparecer; no maximo oito vezes, e sempre termina no chao.
                    bool done = it.Wins.Count > it.WinsAtLaunch || t > 5.4;
                    double n = Math.Floor(t / 0.68);
                    if (done && n >= 1 && t - n * 0.68 < dt * 1.5) it.BounceAt = -1;
                }
            }
            Item hv = null;
            if (active) foreach (Item it in items) if (it.Kind != Kind.Separator && mx >= it.X && mx < it.X + it.Size) hv = it;
            bool hc = hv != null && hv != hover; if (hv != null) hover = hv;
            labelA = Ease(labelA, hv != null ? 1 : 0, dt, 0.05);
            if (busy || moved || hc || k != k0 || hide != h0 || labelA != l0) { settled = false; Repaint(); }
            else if (!settled) { settled = true; Repaint(); }   // parou: redesenha no pixel exato
            else if (!active && press == null) { if (Hub.Diag && frames > 20) App.Log("animacao " + Mon.Name + ": " + (frames / (now - began)).ToString("0") + " quadros/s, pior " + (slowest * 1000).ToString("0") + " ms, desenho " + (paintMs / Math.Max(1, paints)).ToString("0.00") + " ms"); running = false; CompositionTarget.Rendering -= Tick; }
        }

        // ---------- desenho ----------
        static SolidColorBrush B(byte a, byte r, byte g, byte b) { SolidColorBrush x = new SolidColorBrush(Color.FromArgb(a, r, g, b)); x.Freeze(); return x; }
        static readonly Brush Hit = B(1, 0, 0, 0);
        static readonly Brush ShadowB = B(7, 0, 0, 0);
        static readonly Typeface Face = new Typeface(new FontFamily("Segoe UI Variable Text, Segoe UI"), FontStyles.Normal, FontWeights.Medium, FontStretches.Normal);

        void Paint(DrawingContext d)
        {
            if (ActualWidth < 50) return;
            double total, left = RestLeft(out total), H = ActualHeight, W = ActualWidth;
            if (total < 2 * PadX + SepW + 1) return;
            barL = Map(left); barR = Map(left + total);
            Zone.L = Mon.R.L + (int)(left * dpi); Zone.R = Mon.R.L + (int)((left + total) * dpi); Zone.B = Mon.R.B - Lift; Zone.T = (int)(Zone.B - (Margin0 + BarH) * dpi);
            double off = hide * (Margin0 + BarH + 10);
            Rect bar = new Rect(barL, H - Margin0 - BarH + off, barR - barL, BarH);
            double rad = BarH * 0.33;

            // Faixa quase invisivel ate a borda da tela: o mouse jogado para baixo ainda acerta a dock.
            if (hide < 0.5) d.DrawRectangle(Hit, null, new Rect(bar.X, H - Margin0 - 2, bar.Width, Margin0 + 2));
            else d.DrawRectangle(Hit, null, new Rect(bar.X, H - 3, bar.Width, 3));

            for (int i = 8; i >= 1; i--) { Rect q = bar; q.Inflate(i * 1.6, i * 1.6); q.Offset(0, 2); d.DrawRoundedRectangle(ShadowB, null, q, rad + i * 1.6, rad + i * 1.6); }
            RectangleGeometry g = new RectangleGeometry(bar, rad, rad);
            d.PushClip(g);
            double th = sh / dpi;
            if (glass != null) d.DrawImage(glass, new Rect(0, H + Math.Max(0, Lift) / dpi - th, W, th));
            else d.DrawRectangle(lightTheme ? B(255, 205, 208, 216) : B(255, 58, 60, 68), null, bar);
            d.DrawRectangle(lightTheme ? B((byte)(255 * cfg.Tint), 246, 246, 250) : B((byte)(255 * cfg.Tint), 34, 34, 42), null, bar);
            d.DrawRectangle(new LinearGradientBrush(Color.FromArgb(40, 255, 255, 255), Color.FromArgb(6, 255, 255, 255), 90), null, bar);
            d.Pop();
            Rect o = bar; o.Inflate(0.5, 0.5);
            d.DrawRoundedRectangle(null, new Pen(B(70, 0, 0, 0), 1), o, rad + 0.5, rad + 0.5);
            Rect n = bar; n.Inflate(-0.5, -0.5);
            d.DrawRoundedRectangle(null, new Pen(new LinearGradientBrush(Color.FromArgb(130, 255, 255, 255), Color.FromArgb(45, 255, 255, 255), 90), 1), n, rad - 0.5, rad - 0.5);

            double x = left + PadX, now = Now, baseY = bar.Bottom - PadBottom;
            Brush ink = lightTheme ? B(190, 20, 20, 24) : B(225, 255, 255, 255);
            foreach (Item it in items)
            {
                double w = (it.Kind == Kind.Separator ? SepW : Slot) * it.W;
                double a = Map(x + it.Shift), b = Map(x + w + it.Shift); x += w;
                it.X = a; it.Size = b - a;
                if (it.Kind == Kind.Separator)
                {
                    d.DrawRectangle(lightTheme ? B(60, 0, 0, 0) : B(75, 255, 255, 255), null, new Rect((a + b) / 2 - 0.5, bar.Y + BarH * 0.2, 1, BarH * 0.6));
                    continue;
                }
                if (it.Art == null || it.Size < 1 || it == drag) continue;
                double z = it.Size, m = z * (1 - Art.TileFrac) / 2;
                double ix = a, iy = baseY - z + m; BitmapSource img = null;
                if (settled && it.W == 1)
                {
                    foreach (BitmapSource c in it.Art) if (img == null || Math.Abs(c.PixelWidth - z * dpi) < Math.Abs(img.PixelWidth - z * dpi)) img = c;
                    if (Math.Abs(img.PixelWidth - z * dpi) > 1.6) img = null;
                    else { double r = img.PixelWidth / dpi; ix += (z - r) / 2; iy += (z - r) * (1 + Art.TileFrac) / 2; z = r; ix = Math.Round(ix * dpi) / dpi; iy = Math.Round(iy * dpi) / dpi; }
                }
                if (it.BounceAt >= 0) { double t = (now - it.BounceAt) / 0.68; iy -= Math.Abs(Math.Sin(Math.PI * t)) * ic * 0.42; }
                if (img == null)
                {
                    img = it.Art[it.Art.Length - 1];
                    foreach (BitmapSource c in it.Art) if (c.PixelWidth >= z * dpi - 0.6) { img = c; break; }
                }
                if (it.W < 1) d.PushOpacity(it.W);
                d.DrawImage(img, new Rect(ix, iy, z, z));
                if (it.W < 1) d.Pop();
                if (it.Wins.Count > 0) d.DrawEllipse(ink, null, new Point((a + b) / 2, bar.Bottom - 4), 1.9, 1.9);
            }

            if (cfg.Labels && hover != null && labelA > 0 && hide < 0.5 && items.Contains(hover))
            {
                FormattedText f = new FormattedText(hover.Name, CultureInfo.CurrentUICulture, FlowDirection.LeftToRight, Face, 13.5, lightTheme ? B(235, 20, 20, 24) : B(245, 255, 255, 255), dpi);
                f.MaxTextWidth = 360; f.MaxLineCount = 1; f.Trimming = TextTrimming.CharacterEllipsis;
                double c = hover.X + hover.Size / 2, lw = f.Width + 24, y = baseY - hover.Size * (1 + Art.TileFrac) / 2 - 13 - LabelH;
                double lx = Math.Max(4, Math.Min(W - lw - 4, c - lw / 2));
                StreamGeometry tip = new StreamGeometry();
                using (StreamGeometryContext q = tip.Open()) { q.BeginFigure(new Point(c - 7, y + LabelH - 0.5), true, true); q.LineTo(new Point(c, y + LabelH + 6), true, true); q.LineTo(new Point(c + 7, y + LabelH - 0.5), true, true); }
                Geometry shape = new CombinedGeometry(GeometryCombineMode.Union, new RectangleGeometry(new Rect(lx, y, lw, LabelH), 9, 9), tip);
                d.PushOpacity(labelA);
                d.DrawGeometry(lightTheme ? B(240, 246, 246, 249) : B(238, 44, 44, 50), new Pen(lightTheme ? B(40, 0, 0, 0) : B(60, 255, 255, 255), 1), shape);
                d.DrawText(f, new Point(lx + 12, y + (LabelH - f.Height) / 2));
                d.Pop();
            }
        }

        // ---------- cliques ----------
        Item At(Point p)
        {
            foreach (Item it in items) if (it.Kind != Kind.Separator && p.X >= it.X && p.X < it.X + it.Size) return it;
            return null;
        }

        void Launch(Item it)
        {
            it.WinsAtLaunch = it.Wins.Count;
            if (it.Kind == Kind.App) { it.BounceAt = Now; Animate(); }
            string path = it.Launch;
            Thread t = new Thread(delegate()
            {
                try
                {
                    ProcessStartInfo i = path.StartsWith("shell:") ? new ProcessStartInfo("explorer.exe", path) : new ProcessStartInfo(path);
                    i.UseShellExecute = true; Process.Start(i);
                }
                catch (Exception e) { App.Log("abrir " + path + ": " + e.Message); Dispatcher.BeginInvoke(new Action(delegate { it.WinsAtLaunch = -1; })); }
            });
            t.SetApartmentState(ApartmentState.STA); t.IsBackground = true; t.Start();
        }

        static void Focus(IntPtr h)
        {
            if (Native.IsIconic(h)) Native.ShowWindowAsync(h, 9);
            Native.SetForegroundWindow(h);
        }

        void OnClick(object s, MouseButtonEventArgs e)
        {
            if (drag != null) { EndDrag(false); return; }
            Item it = At(e.GetPosition(Surf)), p = press; press = null; ReleaseMouseCapture();
            if (it != null && it == p) Activate(it);
        }

        // ---------- arrastar ----------
        static POINT Pointer() { if (SimAt.HasValue) return SimAt.Value; POINT p; Native.GetCursorPos(out p); return p; }
        double AtX(POINT p) { return (p.X - Mon.R.L) / dpi; }
        double AtY(POINT p) { return (p.Y - (Mon.R.B - Lift)) / dpi + ActualHeight; }
        bool Covers(POINT p) { return IsVisible && p.X >= Zone.L && p.X < Zone.R && p.Y >= Zone.T - ic * dpi && p.Y <= Zone.B; }

        void OnDown(object s, MouseButtonEventArgs e) { Press(At(e.GetPosition(Surf))); if (press != null) CaptureMouse(); }

        void Press(Item it) { press = it; POINT p = Pointer(); pressX = AtX(p); pressY = AtY(p); if (it != null) Animate(); }

        void Dragging(double mx, double my)
        {
            if (drag == null)
            {
                if (press.Kind != Kind.App || press.Art == null || press.Leaving || (Math.Abs(mx - pressX) < 5 && Math.Abs(my - pressY) < 5)) return;
                drag = press; order = new List<Item>(items); shuffled = outside = elsewhere = false;
                ghost = new Ghost(drag.Art, Slot * dpi); ghost.Show();
            }
            if (Native.GetAsyncKeyState(0x1B) < 0 || !items.Contains(drag) || drag.Leaving || !IsVisible) { EndDrag(true); return; }
            POINT p = Pointer(); dragX = mx;
            elsewhere = Hub.I.Docks.Exists(delegate(Dock d) { return d != this && d.Covers(p); });
            outside = !elsewhere && (my < ActualHeight - Margin0 - BarH - ic * 0.9 || p.X < Mon.R.L || p.X >= Mon.R.R);
            ghost.MoveTo(p, outside && drag.Pinned);
            if (outside || elsewhere) return;
            // Troca com o vizinho quando o cursor passa do meio dele.
            for (int n = 0; n < items.Count; n++)
            {
                int i = items.IndexOf(drag); Dictionary<Item, double> r = Rest();
                Item a = i > 0 ? items[i - 1] : null, b = i + 1 < items.Count && items[i + 1].Kind == Kind.App ? items[i + 1] : null;
                Item w = a != null && mx < r[a] + Slot * a.W / 2 ? a : b != null && mx > r[b] + Slot * b.W / 2 ? b : null;
                if (w == null) break;
                items.RemoveAt(i); items.Insert(w == a ? i - 1 : i + 1, drag); w.Shift += w == a ? -Slot * drag.W : Slot * drag.W; shuffled = true;
            }
        }

        void EndDrag(bool cancel)
        {
            Item it = drag; if (it == null) return;
            List<Item> before = order; drag = press = null; order = null; ghost.Close(); ghost = null; ReleaseMouseCapture();
            double x; if (!outside && !elsewhere && Rest().TryGetValue(it, out x)) it.Shift = dragX - Slot / 2 - x;   // volta voando de onde foi solto
            Animate();
            if (cancel || outside || elsewhere)
            {
                Dictionary<Item, double> was = Rest(); List<Item> apps = items.FindAll(delegate(Item q) { return q.Kind == Kind.App; }), rest = items.FindAll(delegate(Item q) { return q.Kind != Kind.App; }), sorted = new List<Item>();
                foreach (Item q in before) if (apps.Remove(q)) sorted.Add(q);
                items.Clear(); items.AddRange(sorted); items.AddRange(apps); items.AddRange(rest); Glide(was);
                if (cancel || !outside || !it.Pinned) return;
                cfg.Pins.RemoveAll(delegate(string s) { return Same(s, it.Launch); }); FromMenu();
                return;
            }
            if (!shuffled) return;
            if (!it.Pinned)
            {
                // Aberto e nao fixado: so passa a ser fixo se foi solto entre os fixos.
                if (items.FindLastIndex(delegate(Item q) { return q.Kind == Kind.App && q.Pinned; }) < items.IndexOf(it)) return;
                it.Pinned = true;
            }
            List<string> pins = new List<string>();
            foreach (Item q in items) if (q.Kind == Kind.App && q.Pinned && !q.Leaving) pins.Add(q.Launch);
            foreach (string s in cfg.Pins) if (!pins.Exists(delegate(string q) { return Same(q, s); })) pins.Add(s);   // atalhos ausentes no momento
            cfg.Pins = pins; FromMenu();
        }

        void Activate(Item it)
        {
            it.Wins.RemoveAll(delegate(Win w) { return !Native.IsWindow(w.H); });
            if (it.Wins.Count == 0) { Launch(it); return; }
            IntPtr fg = Native.GetForegroundWindow();
            bool front = it.Wins.Exists(delegate(Win w) { return w.H == fg && !Native.IsIconic(fg); });
            if (!front) Focus(it.Wins[0].H);
            else if (it.Wins.Count == 1) Native.ShowWindowAsync(fg, 6);
            else Focus(it.Wins[it.Wins.Count - 1].H);   // a mais ao fundo: cliques seguidos percorrem todas
        }

        const string MenuXaml = @"
<ResourceDictionary xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml'>
 <Style TargetType='ContextMenu'><Setter Property='Template'><Setter.Value><ControlTemplate TargetType='ContextMenu'>
  <Border Background='#F22C2C32' BorderBrush='#40FFFFFF' BorderThickness='1' CornerRadius='11' Padding='5' Margin='8'><StackPanel IsItemsHost='True'/></Border>
 </ControlTemplate></Setter.Value></Setter></Style>
 <Style TargetType='MenuItem'><Setter Property='Foreground' Value='#F2FFFFFF'/><Setter Property='FontSize' Value='13'/><Setter Property='FontFamily' Value='Segoe UI Variable Text, Segoe UI'/>
  <Setter Property='Template'><Setter.Value><ControlTemplate TargetType='MenuItem'>
   <Border x:Name='b' CornerRadius='6' Padding='6,5,16,5' Background='Transparent'><DockPanel>
    <TextBlock x:Name='c' Text='&#x2713;' Width='18' Visibility='Hidden'/><ContentPresenter ContentSource='Header' RecognizesAccessKey='False'/></DockPanel></Border>
   <ControlTemplate.Triggers><Trigger Property='IsHighlighted' Value='True'><Setter TargetName='b' Property='Background' Value='#0A6CFF'/></Trigger>
    <Trigger Property='IsChecked' Value='True'><Setter TargetName='c' Property='Visibility' Value='Visible'/></Trigger></ControlTemplate.Triggers>
  </ControlTemplate></Setter.Value></Setter></Style>
 <Style x:Key='{x:Static MenuItem.SeparatorStyleKey}' TargetType='Separator'><Setter Property='Template'><Setter.Value><ControlTemplate TargetType='Separator'><Border Height='1' Margin='10,5' Background='#30FFFFFF'/></ControlTemplate></Setter.Value></Setter></Style>
</ResourceDictionary>";

        public static void Add(ContextMenu m, string text, bool check, Action a)
        {
            TextBlock t = new TextBlock { Text = text, MaxWidth = 320, TextTrimming = TextTrimming.CharacterEllipsis };
            MenuItem i = new MenuItem { Header = t, IsChecked = check };
            i.Click += delegate { a(); };
            m.Items.Add(i);
        }

        public static ContextMenu NewMenu()
        {
            ContextMenu m = new ContextMenu();
            m.Resources.MergedDictionaries.Add((ResourceDictionary)XamlReader.Parse(MenuXaml));
            m.Style = (Style)m.Resources.MergedDictionaries[0][typeof(ContextMenu)];
            m.HasDropShadow = false;
            return m;
        }

        void FromMenu() { Hub.I.Changed(); Hub.I.SettingsChangedOutside(); }

        void OnRight(object s, MouseButtonEventArgs e)
        {
            Point p = e.GetPosition(Surf); OpenMenu(At(p), p.X);
        }

        ContextMenu MenuFor(Item it)
        {
            ContextMenu m = NewMenu();
            if (it != null)
            {
                foreach (Win w in it.Wins) { Win v = w; Add(m, v.Title, v.H == Native.GetForegroundWindow(), delegate { Focus(v.H); }); }
                if (it.Wins.Count > 0) m.Items.Add(new Separator());
                Add(m, it.Wins.Count > 0 ? "Abrir de novo" : "Abrir", false, delegate { Launch(it); });
                if (it.Kind == Kind.App)
                {
                    Add(m, "Manter na dock", it.Pinned, delegate { TogglePin(it); });
                    if (it.Wins.Count > 0) Add(m, it.Wins.Count > 1 ? "Fechar todas as janelas" : "Fechar janela", false, delegate { foreach (Win w in it.Wins) Native.PostMessage(w.H, 0x10, IntPtr.Zero, IntPtr.Zero); });
                }
            }
            else
            {
                Add(m, "Ajustes da dock…", false, Hub.I.OpenSettings);
                if (Update.New != null) Add(m, "Atualizar para a versão " + Update.New + "…", false, Update.Install);
                m.Items.Add(new Separator());
                Add(m, "Ampliar ao passar o mouse", cfg.Magnify, delegate { cfg.Magnify = !cfg.Magnify; FromMenu(); });
                Add(m, "Ocultar com janelas", cfg.Hide == "auto", delegate { cfg.Hide = cfg.Hide == "auto" ? "nunca" : "auto"; FromMenu(); });
                Add(m, "Esconder a barra do Windows", cfg.HideBar, delegate { cfg.HideBar = !cfg.HideBar; FromMenu(); });
                m.Items.Add(new Separator());
                Add(m, "Sair da dock", false, Hub.I.Quit);
            }
            return m;
        }

        /// <summary>Teste: desenha o menu sem abrir na tela.</summary>
        public void SnapMenu(string file)
        {
            ContextMenu m = MenuFor(null); m.Measure(new Size(400, 400)); m.Arrange(new Rect(m.DesiredSize)); Hub.Save(m, file, false);
        }

        void OpenMenu(Item it, double px)
        {
            ContextMenu m = MenuFor(it);
            m.Placement = System.Windows.Controls.Primitives.PlacementMode.Custom;
            double mt = ActualHeight - Margin0 - BarH;
            m.PlacementRectangle = it != null ? new Rect(it.X, Math.Min(mt, ActualHeight - Margin0 - PadBottom - it.Size), it.Size, 10) : new Rect(px - 5, mt, 10, 10);
            m.CustomPopupPlacementCallback = delegate(Size pop, Size target, Point off)
            {
                return new System.Windows.Controls.Primitives.CustomPopupPlacement[] { new System.Windows.Controls.Primitives.CustomPopupPlacement(new Point((target.Width - pop.Width) / 2, -pop.Height), System.Windows.Controls.Primitives.PopupPrimaryAxis.Horizontal) };
            };
            m.PlacementTarget = Surf;
            m.Closed += delegate { menuOpen = false; Animate(); };
            menuOpen = true;
            Native.SetForegroundWindow(hwnd);   // sem isto o menu nao fecha ao clicar fora
            m.IsOpen = true;
        }

        /// <summary>Teste sem o mouse real: nome>dx,dy com fim "solta" ou "cancela".</summary>
        void TestDrag(string v)
        {
            string[] a = v.Split('>'), b = a[1].Split(','); Item it = items.Find(delegate(Item x) { return x.Name != null && x.Name.IndexOf(a[0], StringComparison.CurrentCultureIgnoreCase) >= 0; });
            if (it == null) { App.Log("arrastar: nao achei " + a[0]); return; }
            POINT o; o.X = Mon.R.L + (int)((it.X + it.Size / 2) * dpi); o.Y = Mon.R.B - (int)(30 * dpi); SimAt = o; Press(it); int n = 0;
            System.Windows.Threading.DispatcherTimer t = new System.Windows.Threading.DispatcherTimer(System.Windows.Threading.DispatcherPriority.Send) { Interval = TimeSpan.FromMilliseconds(25) };
            t.Tick += delegate
            {
                n++; double f = Math.Min(1, n / 20.0); POINT p; p.X = o.X + (int)(int.Parse(b[0]) * f * dpi); p.Y = o.Y + (int)(int.Parse(b[1]) * f * dpi); SimAt = p;
                if (n < 40) return;
                t.Stop(); bool on = drag != null, off = outside, oth = elsewhere;
                if (b.Length > 3) { Hub.Save(Surf, b[3] + "\\arrasta-dock.png", true); if (ghost != null) Hub.Save(ghost.Face, b[3] + "\\arrasta-icone.png", true); }
                if (on) EndDrag(b[2] == "cancela"); press = null; SimAt = null;
                string s = ""; foreach (Item q in items) if (q.Kind == Kind.App && !q.Leaving) s += q.Name + (q.Pinned ? "" : "*") + "; ";
                App.Log("arrastar " + it.Name + " " + a[1] + " iniciou " + on + " fora " + off + " outra " + oth + " -> " + s + "fixos no arquivo " + cfg.Pins.Count);
            };
            t.Start();
        }

        public void Test(string what, string name)
        {
            if (what == "arrastar") { TestDrag(name); return; }
            if (what == "passear")   // cursor simulado vai e volta sobre a dock por 3 segundos
            {
                double from = Now; System.Windows.Threading.DispatcherTimer t = new System.Windows.Threading.DispatcherTimer(System.Windows.Threading.DispatcherPriority.Send) { Interval = TimeSpan.FromMilliseconds(8) };
                t.Tick += delegate { double q = Now - from; if (q > 3) { t.Stop(); SimAt = null; return; } POINT p; p.X = Mon.R.L + (int)((ActualWidth / 2 + 260 * Math.Sin(q * 3)) * dpi); p.Y = Mon.R.B - (int)(30 * dpi); SimAt = p; Animate(); };
                t.Start(); return;
            }
            Item it = items.Find(delegate(Item x) { return x.Name != null && x.Name.IndexOf(name, StringComparison.CurrentCultureIgnoreCase) >= 0; });
            App.Log("teste " + what + " " + name + " -> " + (it == null ? "nao achei" : it.Name + ", janelas " + it.Wins.Count));
            if (what == "menu") OpenMenu(it, ActualWidth / 2);
            else if (it != null) { if (what == "clicar") Activate(it); else if (what == "abrir") Launch(it); else if (what == "fixar") TogglePin(it); }
        }

        void TogglePin(Item it)
        {
            if (it.Pinned) cfg.Pins.Remove(it.Launch); else cfg.Pins.Add(it.Launch);
            Hub.I.Changed(); Hub.I.SettingsChangedOutside();
        }
    }

    /// <summary>O icone que acompanha o cursor. Os cliques passam por ele.</summary>
    class Ghost : Window
    {
        public readonly Surface Face = new Surface(); readonly BitmapSource img; bool gone; IntPtr h; double dpi = 1;

        public Ghost(BitmapSource[] art, double px)
        {
            img = art[0]; foreach (BitmapSource b in art) if (b.PixelWidth <= px * 1.12) img = b;
            WindowStyle = WindowStyle.None; AllowsTransparency = true; Background = Brushes.Transparent; ResizeMode = ResizeMode.NoResize; ShowInTaskbar = false; ShowActivated = false; Topmost = true;
            IsHitTestVisible = false; WindowStartupLocation = WindowStartupLocation.Manual; Left = Top = -32000; Width = 160; Height = img.PixelHeight + 80; Content = Face; Face.Paint = Paint;
            Loaded += delegate { h = new WindowInteropHelper(this).Handle; Native.SetWindowLongPtr(h, -20, new IntPtr(Native.GetWindowLongPtr(h, -20).ToInt64() | 0x080000A0)); };
        }

        public void MoveTo(POINT p, bool remove)
        {
            dpi = VisualTreeHelper.GetDpi(this).DpiScaleX; if (remove != gone) { gone = remove; Face.InvalidateVisual(); }
            Native.SetWindowPos(h, new IntPtr(-1), p.X - (int)(ActualWidth * dpi / 2), p.Y - (int)(ActualHeight * dpi / 2), 0, 0, 0x11);
        }

        void Paint(DrawingContext d)
        {
            double z = img.PixelWidth / dpi, x = Math.Round((ActualWidth - z) / 2 * dpi) / dpi, y = Math.Round((ActualHeight - z) / 2 * dpi) / dpi;
            if (gone) d.PushOpacity(0.72);
            d.DrawImage(img, new Rect(x, y, z, z));
            if (!gone) return;
            d.Pop();
            FormattedText f = new FormattedText("Remover", CultureInfo.CurrentUICulture, FlowDirection.LeftToRight, new Typeface(new FontFamily("Segoe UI Variable Text, Segoe UI"), FontStyles.Normal, FontWeights.Medium, FontStretches.Normal), 13, Brushes.White, dpi);
            Rect r = new Rect((ActualWidth - f.Width) / 2 - 11, 4, f.Width + 22, 26);
            d.DrawRoundedRectangle(new SolidColorBrush(Color.FromArgb(238, 44, 44, 50)), new Pen(new SolidColorBrush(Color.FromArgb(60, 255, 255, 255)), 1), r, 8, 8);
            d.DrawText(f, new Point(r.X + 11, r.Y + (26 - f.Height) / 2));
        }
    }
}
