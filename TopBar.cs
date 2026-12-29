using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Pomar
{
    /// <summary>
    /// Barra no topo de um monitor. Reserva o espaco no Windows (AppBar), para que
    /// janelas maximizadas comecem abaixo dela em vez de ficarem cobertas.
    /// </summary>
    public class TopBar : Window
    {
        [StructLayout(LayoutKind.Sequential)]
        struct APPBARDATA { public int Size; public IntPtr H; public uint Msg, Edge; public RECT R; public IntPtr L; }
        [DllImport("shell32.dll")] static extern IntPtr SHAppBarMessage(uint m, ref APPBARDATA d);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern uint RegisterWindowMessage(string s);

        class Spot { public string Id; public double X, W; public TrayIcon Icon; public string Act, Tip; public bool Off; }   // Act: botao que age direto, sem painel

        const double High = 28; const int Callback = 0x8001;
        static readonly CultureInfo Pt = new CultureInfo("pt-BR");
        static readonly uint ExplorerBack = RegisterWindowMessage("TaskbarCreated");

        public static bool Away; public static double Fill;   // so para testes: longe da tela e sem reservar espaco; largura ja ocupada
        public Mon Mon; public readonly Surface Surf = new Surface(); DateTime since;
        /// <summary>So depois de um instante: as janelas maximizadas demoram a descer para o novo espaco.</summary>
        public bool Reserved { get { return registered && (DateTime.UtcNow - since).TotalSeconds > 2.5; } }
        readonly List<Spot> spots = new List<Spot>();
        IntPtr hwnd; double dpi = 1; bool registered, dropping, menuOpen; RECT at;
        BitmapSource glass; string glassKey, app = "", clock = "", hover;
        readonly Dictionary<BitmapSource, BitmapSource> small = new Dictionary<BitmapSource, BitmapSource>(); bool twice;
        readonly System.Windows.Threading.DispatcherTimer tipWait = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromMilliseconds(450) }; System.Windows.Controls.Primitives.Popup tip;
        Panel panel; string closedId; DateTime closedAt;
        Config cfg { get { return Hub.I.Cfg; } }

        public TopBar(Mon m)
        {
            Mon = m; Title = "Pomar - barra superior"; WindowStyle = WindowStyle.None; AllowsTransparency = true; Background = Brushes.Transparent;
            ResizeMode = ResizeMode.NoResize; ShowInTaskbar = false; ShowActivated = false; Topmost = true; UseLayoutRounding = true;
            WindowStartupLocation = WindowStartupLocation.Manual; Left = 0; Top = 0; Width = 10; Height = 10; Content = Surf; Surf.Paint = Paint;
            Loaded += OnLoaded;
            MouseMove += delegate(object o, MouseEventArgs e) { Hover(At(e.GetPosition(Surf).X)); };
            MouseLeave += delegate { Hover(null); };
            MouseLeftButtonDown += delegate(object o, MouseButtonEventArgs e) { Spot s = At(e.GetPosition(Surf).X); ShowTip(null); if (s == null) ClosePanel(true); else if (s.Act != null) { if (!s.Off) Hub.I.More.Command(s.Act); } else if (s.Icon != null) { twice = e.ClickCount == 2; ClosePanel(false); } else Open(s.Id); };
            MouseLeftButtonUp += delegate(object o, MouseButtonEventArgs e) { Spot s = At(e.GetPosition(Surf).X); if (s != null && s.Icon != null) Tray.Click(s.Icon, false, twice); };
            MouseRightButtonUp += delegate(object o, MouseButtonEventArgs e)
            {
                Spot s = At(e.GetPosition(Surf).X); ClosePanel(true); ShowTip(null);
                if (s != null && s.Icon != null) Tray.Click(s.Icon, true, false); else OpenMenu();
            };
            tipWait.Tick += delegate { tipWait.Stop(); ShowTip(spots.Find(delegate(Spot s) { return s.Id == hover; })); };
            MouseWheel += delegate(object o, MouseWheelEventArgs e)
            {
                Spot s = At(e.GetPosition(Surf).X); Status n = Hub.I.Sense.Now;
                if (s != null && s.Id == "som" && n.Volume >= 0) Hub.I.Sense.SetVolume(n.Volume + (e.Delta > 0 ? 2 : -2));
            };
            Closing += delegate(object o, System.ComponentModel.CancelEventArgs e) { if (!dropping) { e.Cancel = true; Hub.I.Post(Hub.I.Quit); } };
        }

        void OnLoaded(object o, RoutedEventArgs e)
        {
            hwnd = new WindowInteropHelper(this).Handle;
            Native.SetWindowLongPtr(hwnd, -20, new IntPtr(Native.GetWindowLongPtr(hwnd, -20).ToInt64() | 0x08000000 | 0x80));
            HwndSource.FromHwnd(hwnd).AddHook(Hook);
            Place(); LoadGlass(); Update(app);
        }

        public void Remove() { dropping = true; ClosePanel(false); ShowTip(null); tipWait.Stop(); Unregister(); Close(); }

        // ---------- espaco reservado ----------
        APPBARDATA Data() { APPBARDATA d = new APPBARDATA(); d.Size = Marshal.SizeOf(typeof(APPBARDATA)); d.H = hwnd; d.Msg = Callback; d.Edge = 1; return d; }
        void Unregister() { if (!registered) return; APPBARDATA d = Data(); SHAppBarMessage(1, ref d); registered = false; at = new RECT(); }

        IntPtr Hook(IntPtr h, int m, IntPtr w, IntPtr l, ref bool handled)
        {
            if (m == Callback && w.ToInt32() == 1) { handled = true; Hub.I.Post(Place); }
            else if (m == (int)ExplorerBack && !Tray.OwnBroadcast) { registered = true; Unregister(); Hub.I.Post(Place); }   // Explorer reiniciou ou a escala mudou: reserva de novo do zero
            return IntPtr.Zero;
        }

        protected override void OnDpiChanged(DpiScale a, DpiScale b) { base.OnDpiChanged(a, b); Hub.I.Post(Place); }

        public void Place()
        {
            if (hwnd == IntPtr.Zero || dropping) return;
            dpi = Mon.Dpi; int px = (int)Math.Ceiling(High * dpi);
            APPBARDATA d = Data();
            if (!registered && !Away) registered = SHAppBarMessage(0, ref d) != IntPtr.Zero;
            d.R = Mon.R; d.R.B = d.R.T + px;
            if (registered)
            {
                SHAppBarMessage(2, ref d); d.R.B = d.R.T + px;
                // So confirma se mudou: confirmar sempre faria o Windows avisar de novo, sem fim.
                if (d.R.L != at.L || d.R.T != at.T || d.R.R != at.R || d.R.B != at.B) { at = d.R; since = DateTime.UtcNow; SHAppBarMessage(3, ref d); }
            }
            Width = (Mon.R.R - Mon.R.L) / dpi; Height = High;
            Native.SetWindowPos(hwnd, new IntPtr(-1), d.R.L, Away ? -9000 : d.R.T, (int)((Mon.R.R - Mon.R.L) / Native.Scale), (int)Math.Ceiling(px / Native.Scale), 0x10);
            Surf.InvalidateVisual();
        }

        public void LoadGlass()
        {
            Hub.I.GetGlass(Mon.R, glassKey, delegate(BitmapSource g, string k) { if (g != null) glass = g; glassKey = k; Surf.InvalidateVisual(); });
        }

        // ---------- estado ----------
        public void Apply(int cover, string name)
        {
            Visibility want = cover == 2 && !Dock.NoHide ? Visibility.Hidden : Visibility.Visible;
            if (Visibility != want) { if (want == Visibility.Hidden) ClosePanel(false); Visibility = want; }
            Update(name);
        }

        void Update(string name)
        {
            DateTime n = DateTime.Now; string c = (cfg.TopDate ? n.ToString("ddd. d 'de' MMM", Pt).Replace("..", ".").TrimEnd('.') + ".   " : "") + n.ToString("HH:mm");
            if (c == clock && name == app) return;
            clock = c; app = name; Surf.InvalidateVisual();
        }

        public void Changed() { clock = ""; Update(app); if (panel != null) panel.Refresh(); Surf.InvalidateVisual(); }

        // ---------- desenho ----------
        static readonly FontFamily Glyphs = new FontFamily("Segoe Fluent Icons, Segoe MDL2 Assets");
        static readonly FontFamily Words = new FontFamily("Segoe UI Variable Text, Segoe UI");

        FormattedText Text(string s, bool icon, double size, bool bold, Brush ink)
        {
            Typeface f = new Typeface(icon ? Glyphs : Words, FontStyles.Normal, bold ? FontWeights.SemiBold : icon ? FontWeights.Normal : FontWeights.Medium, FontStretches.Normal);
            return new FormattedText(s, Pt, FlowDirection.LeftToRight, f, size, ink, dpi);
        }

        /// <summary>Letra clara ou escura conforme o papel de parede atras da barra.</summary>
        bool DarkInk(double th)
        {
            double tint = Hub.I.Light ? 0.96 : 0.14, l = Hub.I.Light ? 0.82 : 0.24;
            if (glass != null)
            {
                int w = glass.PixelWidth, h = Math.Max(1, (int)(glass.PixelHeight * High / th)); byte[] p = new byte[w * h * 4]; double sum = 0;
                glass.CopyPixels(new Int32Rect(0, 0, w, h), p, w * 4, 0);
                for (int i = 0; i < p.Length; i += 4) sum += 0.114 * p[i] + 0.587 * p[i + 1] + 0.299 * p[i + 2];
                l = sum / (w * h * 255.0);
            }
            return l * (1 - cfg.Tint) + tint * cfg.Tint > 0.56;
        }

        static Brush Alpha(bool dark, byte a) { Color c = dark ? Color.FromArgb(a, 0, 0, 0) : Color.FromArgb(a, 255, 255, 255); Brush b = new SolidColorBrush(c); b.Freeze(); return b; }

        public static string SoundGlyph(Status s) { return s.Volume < 0 || s.Muted ? "\uE74F" : s.Volume == 0 ? "\uE992" : s.Volume < 34 ? "\uE993" : s.Volume < 67 ? "\uE994" : "\uE995"; }
        public static string NetGlyph(Status s) { return s.Net == Net.None ? "\uF384" : s.Net == Net.Cable ? "\uE839" : s.Bars <= 1 ? "\uE872" : s.Bars == 2 ? "\uE873" : s.Bars == 3 ? "\uE874" : "\uE701"; }

        void Paint(DrawingContext d)
        {
            double W = ActualWidth, th = (Mon.R.B - Mon.R.T) / dpi; if (W < 100) return;
            Rect all = new Rect(0, 0, W, High); bool light = Hub.I.Light;
            d.PushClip(new RectangleGeometry(all));
            if (glass != null) d.DrawImage(glass, new Rect(0, 0, W, th)); else d.DrawRectangle(new SolidColorBrush(light ? Color.FromRgb(205, 208, 216) : Color.FromRgb(58, 60, 68)), null, all);
            byte ta = (byte)(255 * cfg.Tint);
            d.DrawRectangle(new SolidColorBrush(light ? Color.FromArgb(ta, 246, 246, 250) : Color.FromArgb(ta, 34, 34, 42)), null, all);
            bool dark = DarkInk(th); Brush ink = Alpha(dark, 235), soft = Alpha(dark, 38);
            Status s = Hub.I.Sense.Now; spots.Clear();

            double x = W - 6;
            FormattedText t = Text(clock, false, 13, false, ink);
            x = Slot(d, "relogio", x, t.Width, soft, delegate(double q) { Center(d, t, q); });
            if (cfg.TopNet) { FormattedText g = Text(NetGlyph(s), true, 15, false, s.Net != Net.None && !s.Online ? Alpha(dark, 120) : ink); x = Slot(d, "rede", x, g.Width, soft, delegate(double q) { Center(d, g, q); }); }
            if (cfg.TopBattery && s.Battery >= 0)
            {
                FormattedText g = Text(s.Battery + "%", false, 12.5, false, ink);
                x = Slot(d, "bateria", x, g.Width + 32, soft, delegate(double q)
                {
                    Center(d, g, q); double bx = q + g.Width + 6, by = High / 2 - 6;
                    d.DrawRoundedRectangle(null, new Pen(Alpha(dark, 130), 1), new Rect(bx + 0.5, by + 0.5, 22, 11), 3.5, 3.5);
                    d.DrawRoundedRectangle(Alpha(dark, 130), null, new Rect(bx + 23.5, by + 4, 1.8, 4), 0.9, 0.9);
                    Brush f = s.Charging ? new SolidColorBrush(Color.FromRgb(52, 199, 89)) : s.Battery <= 20 ? new SolidColorBrush(Color.FromRgb(255, 69, 58)) : ink;
                    d.DrawRoundedRectangle(f, null, new Rect(bx + 2, by + 2, Math.Max(2, 19 * s.Battery / 100.0), 8), 2, 2);
                });
            }
            Extras more = Hub.I.More; Wireless air = more.Air; Gadget ear = cfg.TopEar ? more.Ear : null; Track song = cfg.TopSong ? more.Song : null;
            if (cfg.TopBlue && air.HasBlue) { FormattedText g = Text("\uE702", true, 14, false, air.BlueOn ? ink : Alpha(dark, 90)); x = Slot(d, "bluetooth", x, g.Width, soft, delegate(double q) { Center(d, g, q); }); }
            if (ear != null || (cfg.TopEar && more.EarBusy))
            {
                Brush b = ear != null && ear.Charging ? new SolidColorBrush(Color.FromRgb(52, 199, 89)) : ear != null && ear.Battery <= 20 ? new SolidColorBrush(Color.FromRgb(255, 69, 58)) : ink;
                FormattedText i = Text("\uE7F6", true, 14, false, b), g = Text(ear == null ? "" : ear.Battery + "%", false, 12.5, false, ink); double gap = ear == null ? 0 : 6;
                x = Slot(d, "fone", x, i.Width + gap + g.Width, soft, delegate(double q) { Center(d, i, q); Center(d, g, q + i.Width + gap); });
            }
            Gadget low = cfg.TopEar ? more.Low : null;
            if (low != null)
            {
                Brush b = low.Charging ? new SolidColorBrush(Color.FromRgb(52, 199, 89)) : low.Rank <= 20 ? new SolidColorBrush(Color.FromRgb(255, 69, 58)) : ink;
                // Estimada: ~50%. Sem porcentagem: o nivel por extenso ou, carregando, so o icone verde.
                FormattedText i = Text(low.Icon, true, 14, false, b), g = Text(low.Battery >= 0 ? (low.Rough ? "~" : "") + low.Battery + "%" : low.Word ?? "", false, 12.5, false, ink);
                x = Slot(d, "aparelho", x, i.Width + (g.Width > 0 ? 6 + g.Width : 0), soft, delegate(double q) { Center(d, i, q); Center(d, g, q + i.Width + 6); });
            }
            if (cfg.TopVolume) { FormattedText g = Text(SoundGlyph(s), true, 15, false, ink); x = Slot(d, "som", x, g.Width, soft, delegate(double q) { Center(d, g, q); }); }

            // Com musica na barra, os icones dos programas param antes do meio.
            FormattedText name = cfg.TopApp && app.Length > 0 ? Text(app, false, 13, true, ink) : null;
            double left = 50 + (name == null ? 0 : Math.Min(name.Width, song == null ? W : W * 0.22) + 10);
            if (cfg.TopTray && Hub.I.Tray != null) x = DrawTray(d, x, song == null ? W * 0.4 : Math.Max(W * 0.4, left + 250), ink, soft);

            x -= Fill;
            Spot m = new Spot { Id = "menu", X = 6, W = 36 }; spots.Add(m); Mark(d, m, soft);
            Logo.Mark(d, new Rect(6 + (36 - 20) / 2.0, (High - 20) / 2, 20, 20), ink);
            if (name != null && x > 90)
            {
                name.MaxTextWidth = Math.Max(20, song == null ? x - 60 : Math.Min(x - 60, W * 0.22)); name.MaxLineCount = 1; name.Trimming = TextTrimming.CharacterEllipsis;
                Center(d, name, 50);
            }
            if (song != null) DrawSong(d, song, left, x - 6, W, ink, soft, Alpha(dark, 80));
            d.Pop();
        }

        /// <summary>O que esta tocando: no meio da tela, ou ao lado se os vizinhos ocuparem o meio. O titulo encolhe antes dos botoes.</summary>
        void DrawSong(DrawingContext d, Track t, double from, double to, double W, Brush ink, Brush soft, Brush off)
        {
            const double B = 26, Most = 330; double room = to - from - 3 * B; if (room < 0) return;
            FormattedText g = Text(t.Artist.Length > 0 ? t.Title + "  –  " + t.Artist : t.Title, false, 12.5, false, ink);
            if (t.Artist.Length > 0) g.SetFontWeight(FontWeights.SemiBold, 0, t.Title.Length);
            double w = Math.Min(Math.Min(g.WidthIncludingTrailingWhitespace + 1, Most), room - 18); bool words = w >= 50; double all = (words ? w + 18 : 0) + 3 * B;
            double x = Math.Max(from, Math.Min(to - all, (W - all) / 2));
            if (words)
            {
                g.MaxTextWidth = w; g.MaxLineCount = 1; g.Trimming = TextTrimming.CharacterEllipsis;
                Spot s = new Spot { Id = "musica", X = x, W = w + 18 }; spots.Add(s); Mark(d, s, soft); Center(d, g, x + 9); x += w + 18;
            }
            string[] act = { "voltar", "tocar", "avancar" }, tip = { "Anterior", t.Playing ? "Pausar" : "Tocar", "Próxima" }, pic = { "\uE892", t.Playing ? "\uE769" : "\uE768", "\uE893" }; bool[] can = { t.Prev, t.Toggle, t.Next };
            for (int i = 0; i < 3; i++, x += B)
            {
                Spot s = new Spot { Id = "musica-" + act[i], X = x, W = B, Act = act[i], Tip = tip[i], Off = !can[i] }; spots.Add(s); if (can[i]) Mark(d, s, soft);
                FormattedText p = Text(pic[i], true, 12, false, can[i] ? ink : off); Center(d, p, x + (B - p.Width) / 2);
            }
        }

        /// <summary>Teste: aperta um botao da barra pelo nome, sem mexer no mouse.</summary>
        public void Press(string act)
        {
            Spot s = spots.Find(delegate(Spot q) { return q.Act == act; }); App.Log("toque " + act + ": " + (s == null ? "nao achei" : s.Off ? "apagado" : "ok"));
            if (s != null && !s.Off) Hub.I.More.Command(s.Act);
        }

        /// <summary>Icones dos outros programas, com uma seta que recolhe todos.</summary>
        double DrawTray(DrawingContext d, double x, double stop, Brush ink, Brush soft)
        {
            TrayIcon[] l = Hub.I.Tray.Icons; if (l.Length == 0) { small.Clear(); return x; }
            foreach (BitmapSource k in new List<BitmapSource>(small.Keys)) if (!Array.Exists(l, delegate(TrayIcon i) { return i.Image == k; })) small.Remove(k);
            int px = (int)Math.Round(16 * dpi); double w = px / dpi;
            if (cfg.TrayOpen)
                for (int n = l.Length - 1; n >= 0 && x > stop; n--)
                {
                    TrayIcon i = l[n]; BitmapSource b;
                    if (!small.TryGetValue(i.Image, out b) || b.PixelWidth != px) small[i.Image] = b = Art.Resize(i.Image, px, px);
                    Spot s = new Spot { Id = "icone:" + i.Key, X = x - w - 10, W = w + 10, Icon = i }; spots.Add(s); Mark(d, s, soft);
                    d.DrawImage(b, new Rect(Math.Round((s.X + 5) * dpi) / dpi, Math.Round((High - w) / 2 * dpi) / dpi, w, w)); x = s.X;
                }
            FormattedText g = Text(cfg.TrayOpen ? "\uE76C" : "\uE76B", true, 9, false, ink);
            Spot c = new Spot { Id = "seta", X = x - 20, W = 20 }; spots.Add(c); Mark(d, c, soft); Center(d, g, c.X + (20 - g.Width) / 2);
            return c.X;
        }

        void ShowTip(Spot s)
        {
            if (tip != null) { tip.IsOpen = false; tip = null; }
            if (s == null || (s.Icon == null && s.Tip == null) || dropping) return;
            string t = s.Icon == null ? s.Tip : s.Icon.Tip.Length > 0 ? s.Icon.Tip : System.IO.Path.GetFileNameWithoutExtension(s.Icon.Exe);
            Border b = new Border { CornerRadius = new CornerRadius(7), Padding = new Thickness(9, 5, 9, 6), MaxWidth = 320, BorderThickness = new Thickness(1) };
            Ui.Theme(b, Hub.I.Light); b.SetResourceReference(Border.BackgroundProperty, "Card"); b.SetResourceReference(Border.BorderBrushProperty, "Edge"); b.Child = Ui.Text(t, 12, "Ink", false);
            tip = new System.Windows.Controls.Primitives.Popup { AllowsTransparency = true, Child = b, PlacementTarget = Surf, Placement = System.Windows.Controls.Primitives.PlacementMode.Bottom, PlacementRectangle = new Rect(s.X, 0, s.W, High + 4), IsHitTestVisible = false, IsOpen = true };
        }

        static void Center(DrawingContext d, FormattedText t, double x) { d.DrawText(t, new Point(x, (High - t.Height) / 2)); }

        double Slot(DrawingContext d, string id, double right, double w, Brush soft, Action<double> draw)
        {
            Spot s = new Spot { Id = id, X = right - w - 18, W = w + 18 }; spots.Add(s); Mark(d, s, soft); draw(s.X + 9);
            return s.X;
        }

        void Mark(DrawingContext d, Spot s, Brush soft) { if (hover == s.Id || (panel != null && panel.Id == s.Id) || (menuOpen && s.Id == "menu")) d.DrawRoundedRectangle(soft, null, new Rect(s.X, 2.5, s.W, High - 5), 5, 5); }

        // ---------- cliques ----------
        Spot At(double x)
        {
            Spot r = spots.Find(delegate(Spot s) { return x >= s.X && x < s.X + s.W; });
            // Canto da tela: o mouse jogado para o lado ainda acerta.
            if (r == null && x >= ActualWidth - 6) r = spots.Find(delegate(Spot s) { return s.Id == "relogio"; });
            return r ?? (x < 6 ? spots.Find(delegate(Spot s) { return s.Id == "menu"; }) : null);
        }

        void Hover(Spot s)
        {
            string id = s == null ? null : s.Id; if (id == hover) return;
            hover = id; Surf.InvalidateVisual(); ShowTip(null); tipWait.Stop(); if (s != null && (s.Icon != null || s.Tip != null)) tipWait.Start();
            if (panel != null && id != null && id != "menu" && id != "seta" && s.Icon == null && s.Act == null && id != panel.Id) Open(id);   // com um painel aberto, passar o mouse troca
        }

        public void Open(string id)
        {
            bool same = panel != null && panel.Id == id;
            bool justClosed = panel == null && closedId == id && (DateTime.UtcNow - closedAt).TotalMilliseconds < 250;
            ClosePanel(same);
            if (same || justClosed) return;
            if (id == "menu") { OpenMenu(); return; }
            if (id == "seta") { cfg.TrayOpen = !cfg.TrayOpen; Hub.I.Changed(); return; }
            Spot s = spots.Find(delegate(Spot q) { return q.Id == id; }); if (s == null) return;
            Panel p = new Panel(id, Mon, Away ? -9000 : at.B > at.T ? at.B : Mon.R.T + (int)(High * dpi), Mon.R.L + (int)((s.X + s.W / 2) * dpi));
            panel = p;
            p.Closed += delegate { if (Hub.Diag) App.Log("painel fechou: " + id); };
            p.Closed += delegate { if (panel == p) { panel = null; closedId = id; closedAt = DateTime.UtcNow; Surf.InvalidateVisual(); } };
            p.Show(); p.Activate(); Native.SetForegroundWindow(new WindowInteropHelper(p).Handle);
            Surf.InvalidateVisual();
        }

        public Panel Current { get { return panel; } }

        void ClosePanel(bool giveBack) { Panel p = panel; if (p == null) return; panel = null; p.End(giveBack); Surf.InvalidateVisual(); }

        public void TestExplorer() { Native.PostMessage(hwnd, ExplorerBack, IntPtr.Zero, IntPtr.Zero); }

        public void TestMenu(string dir)
        {
            ContextMenu m = OpenMenu();
            System.Windows.Threading.DispatcherTimer t = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromMilliseconds(500) };
            t.Tick += delegate
            {
                t.Stop(); App.Log("menu aberto " + m.IsOpen); if (!m.IsOpen) return;
                Point p = m.PointToScreen(new Point(0, 0)); App.Log("menu em " + p + " tamanho " + m.ActualWidth + "x" + m.ActualHeight);
                Hub.Save(m, dir + "\\menu.png", true); m.IsOpen = false;
            };
            t.Start();
        }

        ContextMenu OpenMenu()
        {
            ContextMenu m = Dock.NewMenu();
            Dock.Add(m, "Ajustes da dock…", false, Hub.I.OpenSettings);
            if (Pomar.Update.New != null) Dock.Add(m, "Atualizar para a versão " + Pomar.Update.New + "…", false, Pomar.Update.Install);
            m.Items.Add(new Separator());
            Dock.Add(m, "Configurações do Windows…", false, delegate { Run("ms-settings:"); });
            Dock.Add(m, "Gerenciador de Tarefas", false, delegate { Run("taskmgr.exe"); });
            Dock.Add(m, "Bloquear a tela", false, delegate { Native.LockWorkStation(); });
            m.Items.Add(new Separator());
            Dock.Add(m, "Sair da dock", false, Hub.I.Quit);
            m.Placement = System.Windows.Controls.Primitives.PlacementMode.Custom; m.PlacementTarget = Surf; m.PlacementRectangle = new Rect(0, 0, 36, High);
            m.CustomPopupPlacementCallback = delegate(Size pop, Size target, Point off)
            {
                return new System.Windows.Controls.Primitives.CustomPopupPlacement[] { new System.Windows.Controls.Primitives.CustomPopupPlacement(new Point(0, target.Height - 5), System.Windows.Controls.Primitives.PopupPrimaryAxis.Horizontal) };
            };
            m.Closed += delegate { menuOpen = false; Surf.InvalidateVisual(); };
            menuOpen = true; Surf.InvalidateVisual();
            Native.SetForegroundWindow(hwnd); m.IsOpen = true;
            return m;
        }

        public static void Run(string what)
        {
            try { Process.Start(new ProcessStartInfo(what) { UseShellExecute = true }); } catch (Exception e) { App.Log("abrir " + what + ": " + e.Message); }
        }
    }

    /// <summary>Painel que desce da barra: som, rede, bateria ou calendario. Fecha ao clicar fora.</summary>
    public class Panel : Window
    {
        public readonly string Id; readonly Mon mon; readonly int top, center; readonly StackPanel body = new StackPanel();
        readonly IntPtr before = Native.GetForegroundWindow();
        Slider slider; TextBlock percent, glyph, device; DateTime month = new DateTime(DateTime.Today.Year, DateTime.Today.Month, 1); bool ending, filling;

        public Panel(string id, Mon m, int y, int cx)
        {
            Id = id; mon = m; top = y; center = cx; Title = "Pomar"; Width = id == "relogio" ? 280 : 300; SizeToContent = SizeToContent.Height;
            ShowInTaskbar = false; Topmost = true;
            Ui.Theme(this, Hub.I.Light); body.Margin = new Thickness(14, 12, 14, 14); Ui.Frame(this, body); WindowStartupLocation = WindowStartupLocation.Manual; Left = mon.R.L / mon.Dpi; Top = mon.R.T / mon.Dpi;
            Build();
            Loaded += delegate { IntPtr h = new WindowInteropHelper(this).Handle; Native.SetWindowLongPtr(h, -20, new IntPtr(Native.GetWindowLongPtr(h, -20).ToInt64() | 0x80)); Put(); };
            SizeChanged += delegate { Put(); };
            Deactivated += delegate { if (!ending) End(false); };
            Closing += delegate { ending = true; };
        }

        void Put()
        {
            IntPtr h = new WindowInteropHelper(this).Handle; if (h == IntPtr.Zero) return;
            int w = (int)(ActualWidth * mon.Dpi), gap = (int)(8 * mon.Dpi);
            int x = Math.Max(mon.R.L + gap, Math.Min(mon.R.R - gap - w, center - w / 2));
            Native.SetWindowPos(h, new IntPtr(-1), x, top + (int)(6 * mon.Dpi), 0, 0, 0x11);
        }

        public void End(bool giveBack) { if (ending) return; ending = true; Close(); if (giveBack && Native.IsWindow(before)) Native.SetForegroundWindow(before); }

        public void Refresh() { Ui.Theme(this, Hub.I.Light); if (Id == "som" && slider != null && Hub.I.Sense.Now.Volume >= 0) ShowSound(); else if (Id != "relogio") Build(); }

        void Title2(string s) { TextBlock t = Ui.Text(s, 13, "Ink", true); t.Margin = new Thickness(2, 0, 0, 10); body.Children.Add(t); }
        void Link(string s, string uri) { Button b = Ui.Button(s, false, delegate { End(false); TopBar.Run(uri); }); b.Margin = new Thickness(0, 10, 0, 0); body.Children.Add(b); }

        void Build()
        {
            body.Children.Clear(); slider = null; Status s = Hub.I.Sense.Now;
            if (Id == "som")
            {
                Title2("Som");
                if (s.Volume < 0) { body.Children.Add(Ui.Text("Nenhuma saída de som conectada.", 12.5, "Sub", false)); Link("Ajustes de som…", "ms-settings:sound"); return; }
                DockPanel p = new DockPanel();
                Button mute = Ui.Button("", false, delegate { Hub.I.Sense.SetMute(!Hub.I.Sense.Now.Muted); }); mute.Padding = new Thickness(8, 6, 8, 6); mute.ToolTip = "Ligar ou desligar o som"; System.Windows.Automation.AutomationProperties.SetName(mute, "Mudo");
                glyph = (TextBlock)mute.Content; glyph.FontFamily = new FontFamily("Segoe Fluent Icons, Segoe MDL2 Assets"); glyph.FontSize = 15; p.Children.Add(mute);
                percent = Ui.Text("", 12, "Sub", false); percent.Width = 40; percent.TextAlignment = TextAlignment.Right; percent.VerticalAlignment = VerticalAlignment.Center; DockPanel.SetDock(percent, System.Windows.Controls.Dock.Right); p.Children.Add(percent);
                slider = new Slider { Minimum = 0, Maximum = 100, SmallChange = 2, LargeChange = 10, Margin = new Thickness(10, 0, 0, 0) }; System.Windows.Automation.AutomationProperties.SetName(slider, "Volume");
                slider.ValueChanged += delegate { percent.Text = Math.Round(slider.Value) + "%"; if (!filling) Hub.I.Sense.SetVolume((int)Math.Round(slider.Value)); };
                p.Children.Add(slider); body.Children.Add(p);
                device = Ui.Text("", 11.5, "Sub", false); device.Margin = new Thickness(2, 8, 0, 0); body.Children.Add(device);
                ShowSound(); Link("Ajustes de som…", "ms-settings:sound");
            }
            else if (Id == "rede")
            {
                Title2("Rede");
                string t = s.Net == Net.None ? "Sem conexão" : s.Net == Net.Cable ? "Conectado por cabo" : "Conectado ao Wi-Fi";
                string u = s.Net == Net.None ? "" : s.Online ? s.NetName : "Sem acesso à internet";
                StackPanel r = new StackPanel { Orientation = Orientation.Horizontal }; TextBlock g = Ui.Text(TopBar.NetGlyph(s), 20, "Ink", false); g.FontFamily = new FontFamily("Segoe Fluent Icons, Segoe MDL2 Assets"); g.VerticalAlignment = VerticalAlignment.Center; g.Margin = new Thickness(2, 0, 12, 0); r.Children.Add(g);
                StackPanel c = new StackPanel(); c.Children.Add(Ui.Text(t, 13, "Ink", false)); if (u.Length > 0) { TextBlock n = Ui.Text(u, 11.5, "Sub", false); n.MaxWidth = 220; c.Children.Add(n); } r.Children.Add(c); body.Children.Add(r);
                Wireless air = Hub.I.More.Air;
                if (air.HasWifi && s.Net != Net.Wifi) { TextBlock n = Ui.Text(air.WifiOn ? "Wi-Fi ligado, sem rede conectada" : "Wi-Fi desligado", 11.5, "Sub", false); n.Margin = new Thickness(2, 10, 0, 0); body.Children.Add(n); }
                if (s.HasWifi) Link("Redes Wi-Fi…", "ms-availablenetworks:");
                Link("Ajustes de rede…", "ms-settings:network");
            }
            else if (Id == "bateria")
            {
                Title2("Bateria");
                body.Children.Add(Ui.Text(s.Battery + "%" + (s.Charging ? ", na tomada" : ""), 13, "Ink", false));
                Link("Ajustes de energia…", "ms-settings:powersleep");
            }
            else if (Id == "bluetooth")
            {
                Title2("Bluetooth"); Wireless air = Hub.I.More.Air;
                if (!air.BlueOn || air.Linked.Count == 0) body.Children.Add(Ui.Text(air.BlueOn ? "Ligado, nenhum aparelho conectado." : "Desligado", 12.5, "Sub", false));
                else foreach (Gadget g in Hub.I.More.Blue) body.Children.Add(Device(g));
                Link("Ajustes de Bluetooth…", "ms-settings:bluetooth");
            }
            else if (Id == "fone" || Id == "aparelho")
            {
                Title2("Bateria dos aparelhos"); Gadget g = Hub.I.More.Ear; List<Gadget> all = Hub.I.More.Packs;
                foreach (Gadget q in all) body.Children.Add(Device(q));
                if (Hub.I.More.EarBusy) { TextBlock n = Ui.Text("O programa do fabricante está usando o fone. Feche-o para atualizar a bateria aqui.", 11.5, "Sub", false); n.Margin = new Thickness(2, g == null ? 0 : 8, 0, 0); body.Children.Add(n); }
                else if (all.Count == 0) body.Children.Add(Ui.Text("Nenhum aparelho informou a bateria.", 12.5, "Sub", false));
                Link("Bluetooth e dispositivos…", "ms-settings:connecteddevices");
            }
            else if (Id == "musica") Song();
            else Calendar();
        }

        static FrameworkElement Device(Gadget g)
        {
            DockPanel p = new DockPanel { Margin = new Thickness(2, 0, 2, 6) };
            TextBlock i = Ui.Text(g.Kind.Length > 0 || g.Text.Length > 0 ? g.Icon : "\uE702", 16, "Ink", false); i.FontFamily = new FontFamily("Segoe Fluent Icons, Segoe MDL2 Assets"); i.VerticalAlignment = VerticalAlignment.Center; i.Margin = new Thickness(0, 0, 10, 0); p.Children.Add(i);
            if (g.Text.Length > 0) { TextBlock b = Ui.Text(g.Text, 12.5, g.Rank <= 20 && !g.Charging ? "#FF453A" : "Sub", false); b.VerticalAlignment = VerticalAlignment.Center; b.Margin = new Thickness(10, 0, 0, 0); DockPanel.SetDock(b, System.Windows.Controls.Dock.Right); p.Children.Add(b); }
            TextBlock n = Ui.Text(g.Name, 13, "Ink", false); n.VerticalAlignment = VerticalAlignment.Center; n.TextWrapping = TextWrapping.NoWrap; n.TextTrimming = TextTrimming.CharacterEllipsis; p.Children.Add(n);
            return p;
        }

        void Song()
        {
            Track t = Hub.I.More.Song; if (t == null) { body.Children.Add(Ui.Text("Nada tocando agora.", 12.5, "Sub", false)); return; }
            DockPanel p = new DockPanel(); Border c = new Border { Width = 64, Height = 64, CornerRadius = new CornerRadius(8), Margin = new Thickness(0, 0, 12, 0) };
            if (t.Cover != null) c.Background = new ImageBrush(t.Cover) { Stretch = Stretch.UniformToFill };
            else { c.SetResourceReference(Border.BackgroundProperty, "Btn"); TextBlock n = Ui.Text("\uE8D6", 24, "Sub", false); n.FontFamily = new FontFamily("Segoe Fluent Icons, Segoe MDL2 Assets"); n.HorizontalAlignment = HorizontalAlignment.Center; n.VerticalAlignment = VerticalAlignment.Center; c.Child = n; }
            p.Children.Add(c); StackPanel w = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            TextBlock a = Ui.Text(t.Title, 13, "Ink", true); a.MaxHeight = 36; a.TextTrimming = TextTrimming.CharacterEllipsis; w.Children.Add(a);
            foreach (string s in new[] { t.Artist, t.AppName }) if (s.Length > 0) { TextBlock b = Ui.Text(s, 11.5, "Sub", false); b.TextWrapping = TextWrapping.NoWrap; b.TextTrimming = TextTrimming.CharacterEllipsis; b.Margin = new Thickness(0, 2, 0, 0); w.Children.Add(b); }
            p.Children.Add(w); body.Children.Add(p);
            StackPanel r = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 12, 0, 0) };
            string[] act = { "voltar", "tocar", "avancar" }, tip = { "Anterior", t.Playing ? "Pausar" : "Tocar", "Próxima" }, pic = { "\uE892", t.Playing ? "\uE769" : "\uE768", "\uE893" }; bool[] can = { t.Prev, t.Toggle, t.Next };
            for (int i = 0; i < 3; i++)
            {
                string x = act[i]; Button b = Ui.Button(pic[i], false, delegate { Hub.I.More.Command(x); }); TextBlock g = (TextBlock)b.Content; g.FontFamily = new FontFamily("Segoe Fluent Icons, Segoe MDL2 Assets"); g.FontSize = 15;
                b.Padding = new Thickness(16, 8, 16, 8); b.Margin = new Thickness(4, 0, 4, 0); b.IsEnabled = can[i]; b.ToolTip = tip[i]; System.Windows.Automation.AutomationProperties.SetName(b, tip[i]); r.Children.Add(b);
            }
            body.Children.Add(r);
        }

        void ShowSound()
        {
            Status s = Hub.I.Sense.Now; glyph.Text = TopBar.SoundGlyph(s); device.Text = s.Device;
            if (!slider.IsMouseCaptureWithin) { filling = true; slider.Value = s.Volume; filling = false; percent.Text = s.Volume + "%"; }
        }

        void Calendar()
        {
            CultureInfo pt = new CultureInfo("pt-BR"); DateTime today = DateTime.Today;
            DockPanel h = new DockPanel(); h.Margin = new Thickness(2, 0, 0, 8);
            foreach (int by in new[] { 1, -1 })
            {
                int n = by; Button b = Ui.Button(by > 0 ? "\uE76C" : "\uE76B", false, delegate { month = month.AddMonths(n); body.Children.Clear(); Calendar(); });
                ((TextBlock)b.Content).FontFamily = new FontFamily("Segoe Fluent Icons, Segoe MDL2 Assets"); ((TextBlock)b.Content).FontSize = 9; b.Padding = new Thickness(8, 6, 8, 6); b.Margin = new Thickness(5, 0, 0, 0);
                b.ToolTip = by > 0 ? "Próximo mês" : "Mês anterior"; System.Windows.Automation.AutomationProperties.SetName(b, (string)b.ToolTip); DockPanel.SetDock(b, System.Windows.Controls.Dock.Right); h.Children.Add(b);
            }
            string name = month.ToString("MMMM 'de' yyyy", pt); TextBlock t = Ui.Text(char.ToUpper(name[0], pt) + name.Substring(1), 14, "Ink", true); t.VerticalAlignment = VerticalAlignment.Center; h.Children.Add(t); body.Children.Add(h);
            System.Windows.Controls.Primitives.UniformGrid g = new System.Windows.Controls.Primitives.UniformGrid { Columns = 7 };
            foreach (char c in "DSTQQSS") { TextBlock d = Ui.Text(c.ToString(), 11, "Sub", true); d.TextAlignment = TextAlignment.Center; d.Margin = new Thickness(0, 0, 0, 4); g.Children.Add(d); }
            DateTime day = month.AddDays(-(int)month.DayOfWeek);
            for (int i = 0; i < 42; i++, day = day.AddDays(1))
            {
                bool now = day == today; TextBlock d = Ui.Text(day.Day.ToString(), 12.5, now ? "#FFFFFF" : day.Month == month.Month ? "Ink" : "Sub", now); d.HorizontalAlignment = HorizontalAlignment.Center; d.VerticalAlignment = VerticalAlignment.Center;
                if (day.Month != month.Month) d.Opacity = 0.5;
                Border b = new Border { Width = 28, Height = 28, CornerRadius = new CornerRadius(14), Child = d, Margin = new Thickness(0, 1, 0, 1) }; if (now) b.Background = new SolidColorBrush(Color.FromRgb(255, 59, 48));
                g.Children.Add(b);
            }
            body.Children.Add(g);
            Link("Data e hora…", "ms-settings:dateandtime");
        }
    }
}
