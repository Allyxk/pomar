using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media.Imaging;

namespace Pomar
{
    /// <summary>Icone que um programa pos perto do relogio. Nao muda depois de publicado.</summary>
    public class TrayIcon
    {
        public IntPtr Owner; public uint Id, Callback, Version; public Guid Guid; public string Tip = "", Exe = "";
        public BitmapSource Image; public bool Hidden;
        public TrayIcon Copy() { return (TrayIcon)MemberwiseClone(); }
        public string Key { get { return Guid != Guid.Empty ? Guid.ToString() : Owner + ":" + Id; } }
    }

    /// <summary>
    /// Recebe os icones da bandeja. Os programas entregam o icone a primeira janela da classe
    /// Shell_TrayWnd; a nossa, invisivel, fica na frente da do Explorer, anota e repassa tudo a ele.
    /// Nao injeta nada em outros programas. Roda num fio proprio: a dock travada nao trava ninguem.
    /// </summary>
    public class Tray
    {
        delegate IntPtr WndProc(IntPtr h, uint m, IntPtr w, IntPtr l);
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        struct WNDCLASS { public uint Style; public WndProc Proc; public int A, B; public IntPtr Inst, Icon, Cursor, Back; public string Menu, Name; }
        [StructLayout(LayoutKind.Sequential)] struct COPYDATA { public IntPtr What; public int Size; public IntPtr Data; }
        [StructLayout(LayoutKind.Sequential)] struct MSG { public IntPtr H; public uint M; public IntPtr W, L; public uint T; public POINT P; }
        [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)] static extern ushort RegisterClassW(ref WNDCLASS c);
        [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)] static extern IntPtr CreateWindowExW(uint ex, string c, string t, uint st, int x, int y, int w, int h, IntPtr p, IntPtr m, IntPtr i, IntPtr z);
        [DllImport("user32.dll")] static extern IntPtr DefWindowProcW(IntPtr h, uint m, IntPtr w, IntPtr l);
        [DllImport("user32.dll")] static extern bool DestroyWindow(IntPtr h);
        [DllImport("user32.dll")] static extern int GetMessageW(out MSG m, IntPtr h, uint a, uint b);
        [DllImport("user32.dll")] static extern IntPtr DispatchMessageW(ref MSG m);
        [DllImport("user32.dll")] static extern void PostQuitMessage(int c);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr FindWindowW(string c, string t);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern uint RegisterWindowMessageW(string s);
        [DllImport("user32.dll")] static extern bool SendNotifyMessageW(IntPtr h, uint m, IntPtr w, IntPtr l);
        [DllImport("user32.dll")] static extern IntPtr SendMessageTimeoutW(IntPtr h, uint m, IntPtr w, IntPtr l, uint f, uint ms, out IntPtr r);
        [DllImport("user32.dll")] static extern bool AllowSetForegroundWindow(uint pid);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern IntPtr GetModuleHandleW(string n);

        const string Name = "Shell_TrayWnd";
        /// <summary>Fim do periodo em que o aviso TaskbarCreated e nosso, e nao do Explorer.</summary>
        public static long QuietUntil;
        public static bool OwnBroadcast { get { return DateTime.UtcNow.Ticks < Interlocked.Read(ref QuietUntil); } }

        readonly Action changed; readonly List<TrayIcon> icons = new List<TrayIcon>(); readonly Thread loop; volatile IntPtr hwnd; volatile bool stopped;
        // A classe da janela vale para o processo inteiro: o procedimento e um so, nunca coletado, e repassa a bandeja atual.
        static readonly WndProc proc = Route; static volatile Tray current;
        /// <summary>Copia pronta para desenhar, trocada inteira a cada mudanca.</summary>
        public volatile TrayIcon[] Icons = new TrayIcon[0];

        public Tray(Action onChange)
        {
            changed = onChange; current = this;
            loop = new Thread(Loop); loop.SetApartmentState(ApartmentState.STA); loop.IsBackground = true; loop.Start();
        }

        void Loop()
        {
            IntPtr inst = GetModuleHandleW(null);
            foreach (string c in new[] { Name, "TrayNotifyWnd" }) { WNDCLASS k = new WNDCLASS(); k.Proc = proc; k.Inst = inst; k.Name = c; RegisterClassW(ref k); }
            hwnd = CreateWindowExW(0x08000088, Name, "", 0x80000000, 0, 0, 0, 0, IntPtr.Zero, IntPtr.Zero, inst, IntPtr.Zero);
            if (stopped) { DestroyWindow(hwnd); return; }
            if (hwnd == IntPtr.Zero) { App.Log("bandeja: janela nao criada, erro " + Marshal.GetLastWin32Error()); return; }
            CreateWindowExW(0, "TrayNotifyWnd", "", 0x40000000, 0, 0, 0, 0, hwnd, IntPtr.Zero, inst, IntPtr.Zero);
            Raise();
            // Pede aos programas ja abertos que entreguem o icone de novo.
            Interlocked.Exchange(ref QuietUntil, DateTime.UtcNow.AddSeconds(3).Ticks);
            SendNotifyMessageW(new IntPtr(0xFFFF), RegisterWindowMessageW("TaskbarCreated"), IntPtr.Zero, IntPtr.Zero);
            MSG m; while (GetMessageW(out m, IntPtr.Zero, 0, 0) > 0) DispatchMessageW(ref m);
        }

        /// <summary>Espera a janela sumir: um pedido entregue a ela na saida se perderia.</summary>
        public void Stop() { stopped = true; IntPtr h = hwnd; hwnd = IntPtr.Zero; if (h != IntPtr.Zero) Native.PostMessage(h, 0x10, IntPtr.Zero, IntPtr.Zero); loop.Join(1500); if (current == this) current = null; }

        void Raise() { if (hwnd != IntPtr.Zero && FindWindowW(Name, null) != hwnd) Native.SetWindowPos(hwnd, new IntPtr(-1), 0, 0, 0, 0, 0x13); }

        /// <summary>De tempos em tempos: volta para a frente e tira icones de programas que sumiram.</summary>
        public void Check()
        {
            Raise(); bool gone;
            lock (icons) gone = icons.RemoveAll(delegate(TrayIcon i) { return !Native.IsWindow(i.Owner); }) > 0;
            if (gone) Publish();
        }

        void Publish()
        {
            lock (icons) Icons = icons.FindAll(delegate(TrayIcon i) { return !i.Hidden && i.Image != null; }).ToArray();
            changed();
        }

        static IntPtr Route(IntPtr h, uint m, IntPtr w, IntPtr l)
        {
            Tray t = current; if (t != null) return t.Handle(h, m, w, l);
            if (m == 2 && Native.ClassOf(h) == Name) PostQuitMessage(0);
            return DefWindowProcW(h, m, w, l);
        }

        IntPtr Handle(IntPtr h, uint m, IntPtr w, IntPtr l)
        {
            try
            {
                if (m == 0x4A)
                {
                    COPYDATA c = (COPYDATA)Marshal.PtrToStructure(l, typeof(COPYDATA)); bool mine = false;
                    if (c.What.ToInt64() == 1 && c.Data != IntPtr.Zero) { byte[] b = new byte[Math.Max(0, Math.Min(c.Size, 4096))]; Marshal.Copy(c.Data, b, 0, b.Length); mine = Notify(b); }
                    IntPtr r = Forward(m, w, l);
                    return mine ? new IntPtr(1) : r;
                }
                if (m == 0x10) { DestroyWindow(h); return IntPtr.Zero; }
                if (m == 2) { if (Native.ClassOf(h) == Name) PostQuitMessage(0); return IntPtr.Zero; }
                if (m == 0x111 || (m >= 0x400 && m < 0xC000)) return Forward(m, w, l);
            }
            catch (Exception e) { App.Log("bandeja: " + e.Message); }
            return DefWindowProcW(h, m, w, l);
        }

        static IntPtr Forward(uint m, IntPtr w, IntPtr l)
        {
            IntPtr t = Bar.First(), r; if (t == IntPtr.Zero) return IntPtr.Zero;
            return SendMessageTimeoutW(t, m, w, l, 2, 3000, out r) == IntPtr.Zero ? IntPtr.Zero : r;
        }

        static string Str(byte[] b, int at, int bytes)
        {
            if (at + bytes > b.Length) bytes = Math.Max(0, (b.Length - at) & ~1);
            string s = bytes == 0 ? "" : Encoding.Unicode.GetString(b, at, bytes); int z = s.IndexOf('\0');
            return (z < 0 ? s : s.Substring(0, z)).Trim();
        }

        // Pacote: assinatura, operacao e NOTIFYICONDATA de 32 bits, igual para programas de 32 e 64.
        bool Notify(byte[] b)
        {
            if (b.Length < 32 || BitConverter.ToUInt32(b, 0) != 0x34753423) return false;
            uint op = BitConverter.ToUInt32(b, 4), flags = BitConverter.ToUInt32(b, 20);
            IntPtr owner = new IntPtr((long)BitConverter.ToUInt32(b, 12)); uint id = BitConverter.ToUInt32(b, 16); Guid g = Guid.Empty;
            if ((flags & 0x20) != 0 && b.Length >= 960) { byte[] q = new byte[16]; Array.Copy(b, 944, q, 0, 16); g = new Guid(q); }
            bool show = false;
            lock (icons)
            {
                int n = icons.FindIndex(delegate(TrayIcon i) { return g != Guid.Empty ? i.Guid == g : i.Owner == owner && i.Id == id; });
                if (op == 2) { if (n < 0) return false; icons.RemoveAt(n); show = true; }
                else if (op == 4)
                {
                    if (n < 0) return false;
                    TrayIcon v = icons[n].Copy(); v.Version = b.Length >= 812 ? BitConverter.ToUInt32(b, 808) : 0; icons[n] = v; show = true;
                }
                else if (op == 0 || op == 1)
                {
                    TrayIcon i = n >= 0 ? icons[n].Copy() : new TrayIcon();
                    if (n < 0)
                    {
                        if (!Native.IsWindow(owner)) return false;
                        i.Exe = Native.ExeOf(owner) ?? "";
                        // Som, rede e energia do proprio Windows: a barra ja mostra os dela.
                        if (i.Exe.EndsWith("\\explorer.exe", StringComparison.OrdinalIgnoreCase)) return false;
                    }
                    i.Owner = owner; i.Id = id; i.Guid = g;
                    if ((flags & 1) != 0) i.Callback = BitConverter.ToUInt32(b, 24);
                    if ((flags & 2) != 0) i.Image = Picture(new IntPtr((long)BitConverter.ToUInt32(b, 28))) ?? i.Image;
                    if ((flags & 4) != 0) i.Tip = Str(b, 32, 256);
                    if ((flags & 8) != 0 && b.Length >= 296 && (BitConverter.ToUInt32(b, 292) & 1) != 0) i.Hidden = (BitConverter.ToUInt32(b, 288) & 1) != 0;
                    if (n >= 0) icons[n] = i; else icons.Add(i);
                    show = true;
                }
                else return false;
            }
            if (show) Publish();
            return true;
        }

        // Copia na hora: o programa pode apagar o icone assim que a chamada volta.
        static BitmapSource Picture(IntPtr icon)
        {
            if (icon == IntPtr.Zero) return null;
            try
            {
                BitmapSource s = Imaging.CreateBitmapSourceFromHIcon(icon, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions());
                byte[] p = new byte[s.PixelWidth * s.PixelHeight * 4]; s.CopyPixels(p, s.PixelWidth * 4, 0);
                BitmapSource r = BitmapSource.Create(s.PixelWidth, s.PixelHeight, 96, 96, s.Format, null, p, s.PixelWidth * 4); r.Freeze();
                return r;
            }
            catch { return null; }
        }

        /// <summary>Entrega o clique ao programa dono do icone, no formato da versao que ele pediu.</summary>
        public static void Click(TrayIcon i, bool right, bool twice)
        {
            uint pid; Native.GetWindowThreadProcessId(i.Owner, out pid); AllowSetForegroundWindow(pid);
            Send(i, 0x200);
            if (right) { Send(i, 0x204); Send(i, 0x205); if (i.Version >= 3) Send(i, 0x7B); }
            else { Send(i, twice ? 0x203u : 0x201u); Send(i, 0x202); if (i.Version >= 3 && !twice) Send(i, 0x400); }
        }

        static void Send(TrayIcon i, uint what)
        {
            if (i.Callback == 0) return;
            IntPtr w = new IntPtr((long)i.Id), l = new IntPtr((long)what);
            if (i.Version >= 4)
            {
                POINT p; Native.GetCursorPos(out p);
                w = new IntPtr((int)((uint)(p.X & 0xFFFF) | ((uint)(p.Y & 0xFFFF) << 16))); l = new IntPtr((int)(what | (i.Id << 16)));
            }
            SendNotifyMessageW(i.Owner, i.Callback, w, l);
        }
    }
}
