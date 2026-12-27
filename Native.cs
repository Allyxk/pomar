using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text;

namespace Pomar
{
    [StructLayout(LayoutKind.Sequential)]
    public struct RECT { public int L, T, R, B; }

    [StructLayout(LayoutKind.Sequential)]
    public struct POINT { public int X, Y; }

    [StructLayout(LayoutKind.Sequential)]
    public struct SIZE { public int CX, CY; }

    [StructLayout(LayoutKind.Sequential, Pack = 4)]
    public struct PROPERTYKEY
    {
        public Guid Fmt; public uint Pid;
        public PROPERTYKEY(string g, uint p) { Fmt = new Guid(g); Pid = p; }
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct PROPVARIANT { public ushort Vt, R1, R2, R3; public IntPtr P; public IntPtr P2; }

    [StructLayout(LayoutKind.Sequential)]
    public struct BITMAPINFOHEADER
    {
        public int Size, Width, Height; public short Planes, BitCount;
        public int Compression, SizeImage, XPels, YPels, ClrUsed, ClrImportant;
        public int C0, C1, C2, C3;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct BITMAP { public int Type, Width, Height, WidthBytes; public short Planes, BitsPixel; public IntPtr Bits; }

    [ComImport, Guid("bcc18b79-ba16-442f-80c4-8a59c30c463b"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    public interface IShellItemImageFactory
    {
        [PreserveSig] int GetImage(SIZE size, int flags, out IntPtr hbm);
    }

    [ComImport, Guid("43826d1e-e718-42ee-bc55-a1e261c37bfe"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    public interface IShellItem
    {
        [PreserveSig] int BindToHandler(IntPtr a, ref Guid b, ref Guid c, out IntPtr d);
        [PreserveSig] int GetParent(out IntPtr p);
        [PreserveSig] int GetDisplayName(uint sigdn, out IntPtr name);
    }

    [ComImport, Guid("886D8EEB-8CF2-4446-8D02-CDBA1DBDCF99"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    public interface IPropertyStore
    {
        [PreserveSig] int GetCount(out uint c);
        [PreserveSig] int GetAt(uint i, out PROPERTYKEY k);
        [PreserveSig] int GetValue(ref PROPERTYKEY k, out PROPVARIANT v);
    }

    [ComImport, Guid("000214F9-0000-0000-C000-000000000046"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    public interface IShellLinkW
    {
        [PreserveSig] int GetPath([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder file, int cch, IntPtr fd, uint flags);
        void GetIDList(out IntPtr p); void SetIDList(IntPtr p);
        void GetDescription(IntPtr s, int n); void SetDescription([MarshalAs(UnmanagedType.LPWStr)] string s);
        void GetWorkingDirectory(IntPtr s, int n); void SetWorkingDirectory([MarshalAs(UnmanagedType.LPWStr)] string s);
        void GetArguments(IntPtr s, int n); void SetArguments([MarshalAs(UnmanagedType.LPWStr)] string s);
        void GetHotkey(out short k); void SetHotkey(short k); void GetShowCmd(out int c); void SetShowCmd(int c);
        void GetIconLocation(IntPtr s, int n, out int i); void SetIconLocation([MarshalAs(UnmanagedType.LPWStr)] string s, int i);
        void SetRelativePath([MarshalAs(UnmanagedType.LPWStr)] string s, uint r); void Resolve(IntPtr h, uint f);
        void SetPath([MarshalAs(UnmanagedType.LPWStr)] string s);
    }

    [ComImport, Guid("00021401-0000-0000-C000-000000000046")]
    public class ShellLink { }

    [ComImport, Guid("B92B56A9-8B55-4E14-9A89-0199BBB6F93B"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    public interface IDesktopWallpaper
    {
        [PreserveSig] int SetWallpaper([MarshalAs(UnmanagedType.LPWStr)] string id, [MarshalAs(UnmanagedType.LPWStr)] string path);
        [PreserveSig] int GetWallpaper([MarshalAs(UnmanagedType.LPWStr)] string id, out IntPtr path);
        [PreserveSig] int GetMonitorDevicePathAt(uint i, out IntPtr id);
        [PreserveSig] int GetMonitorDevicePathCount(out uint c);
        [PreserveSig] int GetMonitorRECT([MarshalAs(UnmanagedType.LPWStr)] string id, out RECT r);
    }

    [ComImport, Guid("C2CF3110-460E-4fc1-B9D0-8A1C0C9CC4BD")]
    public class DesktopWallpaper { }

    /// <summary>Um monitor, em pixels da area de trabalho inteira.</summary>
    public class Mon { public string Name; public RECT R; public double Dpi; public bool Primary; }

    /// <summary>Uma janela de aplicativo aberta.</summary>
    public class Win
    {
        public IntPtr H; public string Title, Exe, Aumid, Class;
        public bool Packaged;
    }

    public static class Native
    {
        public delegate bool EnumProc(IntPtr h, IntPtr l);
        [DllImport("user32.dll")] public static extern bool EnumWindows(EnumProc p, IntPtr l);
        [DllImport("user32.dll")] public static extern bool IsWindowVisible(IntPtr h);
        [DllImport("user32.dll")] public static extern bool IsWindow(IntPtr h);
        [DllImport("user32.dll")] public static extern bool IsIconic(IntPtr h);
        [DllImport("user32.dll")] public static extern bool IsZoomed(IntPtr h);
        [DllImport("user32.dll")] public static extern IntPtr GetWindow(IntPtr h, uint cmd);
        [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr h);
        [DllImport("user32.dll")] public static extern bool ShowWindowAsync(IntPtr h, int cmd);
        [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr h, out RECT r);
        [DllImport("user32.dll")] public static extern bool GetCursorPos(out POINT p);
        [DllImport("user32.dll")] public static extern int GetSystemMetrics(int i);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern int GetWindowText(IntPtr h, StringBuilder s, int n);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern int GetClassName(IntPtr h, StringBuilder s, int n);
        [DllImport("user32.dll")] public static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
        [DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW")] public static extern IntPtr GetWindowLongPtr(IntPtr h, int i);
        [DllImport("user32.dll", EntryPoint = "SetWindowLongPtrW")] public static extern IntPtr SetWindowLongPtr(IntPtr h, int i, IntPtr v);
        [DllImport("user32.dll")] public static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int w, int he, uint f);
        [DllImport("user32.dll")] public static extern bool PostMessage(IntPtr h, uint m, IntPtr w, IntPtr l);
        [DllImport("dwmapi.dll")] public static extern int DwmGetWindowAttribute(IntPtr h, int a, out int v, int cb);
        [DllImport("kernel32.dll")] static extern IntPtr OpenProcess(uint a, bool b, uint pid);
        [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr h);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern bool QueryFullProcessImageName(IntPtr h, uint f, StringBuilder s, ref int n);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern int GetApplicationUserModelId(IntPtr h, ref int n, StringBuilder s);
        [DllImport("shell32.dll")] static extern int SHGetPropertyStoreForWindow(IntPtr h, ref Guid iid, [MarshalAs(UnmanagedType.Interface)] out IPropertyStore s);
        [DllImport("shell32.dll", CharSet = CharSet.Unicode)] static extern int SHGetPropertyStoreFromParsingName(string p, IntPtr bc, int flags, ref Guid iid, [MarshalAs(UnmanagedType.Interface)] out IPropertyStore s);
        [DllImport("shell32.dll", CharSet = CharSet.Unicode)] static extern int SHCreateItemFromParsingName(string p, IntPtr bc, ref Guid iid, [MarshalAs(UnmanagedType.Interface)] out object o);
        [DllImport("ole32.dll")] static extern int PropVariantClear(ref PROPVARIANT v);
        [DllImport("gdi32.dll")] public static extern bool DeleteObject(IntPtr h);
        [DllImport("gdi32.dll")] static extern int GetObject(IntPtr h, int n, out BITMAP b);
        [DllImport("gdi32.dll")] static extern int GetDIBits(IntPtr dc, IntPtr bmp, uint start, uint lines, [Out] byte[] bits, ref BITMAPINFOHEADER bi, uint usage);
        [DllImport("user32.dll")] static extern IntPtr GetDC(IntPtr h);
        [DllImport("user32.dll")] static extern int ReleaseDC(IntPtr h, IntPtr dc);

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        struct MONITORINFOEX { public int Size; public RECT Mon, Work; public uint Flags; [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string Name; }
        delegate bool MonProc(IntPtr m, IntPtr dc, IntPtr r, IntPtr l);
        [DllImport("user32.dll")] static extern bool EnumDisplayMonitors(IntPtr dc, IntPtr clip, MonProc p, IntPtr l);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern bool GetMonitorInfo(IntPtr m, ref MONITORINFOEX i);
        [DllImport("shcore.dll")] static extern int GetDpiForMonitor(IntPtr m, int t, out uint x, out uint y);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern IntPtr GetModuleHandle(string n);
        [DllImport("user32.dll")] static extern IntPtr LoadImage(IntPtr h, IntPtr n, uint t, int w, int he, uint f);
        [DllImport("user32.dll")] static extern IntPtr SendMessageTimeout(IntPtr h, uint m, IntPtr w, IntPtr l, uint f, uint ms, out IntPtr r);

        [DllImport("user32.dll")] public static extern bool LockWorkStation();

        [DllImport("user32.dll")] public static extern IntPtr GetAncestor(IntPtr h, uint f);

        [DllImport("user32.dll")] public static extern short GetAsyncKeyState(int k);

        public static IntPtr OwnIcon() { return LoadImage(GetModuleHandle(null), new IntPtr(32512), 1, 48, 48, 0); }

        public static bool Answers(IntPtr h) { IntPtr r; return SendMessageTimeout(h, 0, IntPtr.Zero, IntPtr.Zero, 2, 800, out r) != IntPtr.Zero; }

        /// <summary>So para as imagens do tour: desenha com o dobro de detalhe e com outro papel de parede.</summary>
        public static double Scale = 1; public static string DemoPaper;

        public static List<Mon> Monitors()
        {
            List<Mon> l = new List<Mon>();
            EnumDisplayMonitors(IntPtr.Zero, IntPtr.Zero, delegate(IntPtr m, IntPtr dc, IntPtr r, IntPtr p)
            {
                MONITORINFOEX i = new MONITORINFOEX(); i.Size = Marshal.SizeOf(typeof(MONITORINFOEX));
                if (!GetMonitorInfo(m, ref i)) return true;
                uint x, y; if (GetDpiForMonitor(m, 0, out x, out y) != 0) x = 96;
                l.Add(new Mon { Name = i.Name, R = i.Mon, Dpi = x / 96.0 * Scale, Primary = (i.Flags & 1) != 0 });
                return true;
            }, IntPtr.Zero);
            return l;
        }

        public static void CloseWindowsOf(int pid)
        {
            EnumWindows(delegate(IntPtr h, IntPtr l) { uint p; GetWindowThreadProcessId(h, out p); if (p == pid && IsWindowVisible(h)) PostMessage(h, 0x10, IntPtr.Zero, IntPtr.Zero); return true; }, IntPtr.Zero);
        }

        public static void MakeLink(string file, string target, string text)
        {
            object o = new ShellLink();
            IShellLinkW s = (IShellLinkW)o; s.SetPath(target); s.SetWorkingDirectory(System.IO.Path.GetDirectoryName(target)); s.SetDescription(text); s.SetIconLocation(target, 0);
            ((System.Runtime.InteropServices.ComTypes.IPersistFile)o).Save(file, true);
            Marshal.ReleaseComObject(o);
        }

        static PROPERTYKEY KeyAumid = new PROPERTYKEY("9F4C2855-9F79-4B39-A8D0-E1D42DE1D5F3", 5);

        static string ReadAumid(IPropertyStore s) { return ReadText(s, KeyAumid); }

        public static string ReadText(IPropertyStore s, PROPERTYKEY key)
        {
            if (s == null) return null;
            PROPVARIANT v;
            string r = null;
            if (s.GetValue(ref key, out v) == 0)
            {
                if (v.Vt == 31 && v.P != IntPtr.Zero) r = Marshal.PtrToStringUni(v.P);
                PropVariantClear(ref v);
            }
            Marshal.ReleaseComObject(s);
            return string.IsNullOrEmpty(r) ? null : r;
        }

        public static string WindowAumid(IntPtr h)
        {
            try { Guid g = typeof(IPropertyStore).GUID; IPropertyStore s; return SHGetPropertyStoreForWindow(h, ref g, out s) == 0 ? ReadAumid(s) : null; }
            catch { return null; }
        }

        public static string FileAumid(string path)
        {
            try { Guid g = typeof(IPropertyStore).GUID; IPropertyStore s; return SHGetPropertyStoreFromParsingName(path, IntPtr.Zero, 0, ref g, out s) == 0 ? ReadAumid(s) : null; }
            catch { return null; }
        }

        /// <summary>Le o alvo do atalho sem "resolver" (resolver pode travar).</summary>
        public static string LinkTarget(string lnk)
        {
            object o = null;
            try
            {
                o = new ShellLink();
                ((System.Runtime.InteropServices.ComTypes.IPersistFile)o).Load(lnk, 0);
                StringBuilder sb = new StringBuilder(1024);
                ((IShellLinkW)o).GetPath(sb, sb.Capacity, IntPtr.Zero, 4);
                string s = Environment.ExpandEnvironmentVariables(sb.ToString());
                return s.Length == 0 ? null : s;
            }
            catch { return null; }
            finally { if (o != null) Marshal.ReleaseComObject(o); }
        }

        public static string DisplayName(string parsing)
        {
            try
            {
                Guid g = typeof(IShellItem).GUID; object o;
                if (SHCreateItemFromParsingName(parsing, IntPtr.Zero, ref g, out o) != 0) return null;
                IntPtr p; string r = null;
                if (((IShellItem)o).GetDisplayName(0, out p) == 0) { r = Marshal.PtrToStringUni(p); Marshal.FreeCoTaskMem(p); }
                Marshal.ReleaseComObject(o);
                return r;
            }
            catch { return null; }
        }

        /// <summary>Icone em BGRA premultiplicado, de cima para baixo.</summary>
        public static byte[] IconPixels(string parsing, int size, out int w, out int h)
        {
            w = h = 0;
            Guid g = typeof(IShellItemImageFactory).GUID; object o;
            if (SHCreateItemFromParsingName(parsing, IntPtr.Zero, ref g, out o) != 0) return null;
            IntPtr hbm = IntPtr.Zero;
            try
            {
                SIZE s; s.CX = size; s.CY = size;
                if (((IShellItemImageFactory)o).GetImage(s, 0x4 | 0x1, out hbm) != 0) return null;
                BITMAP b; GetObject(hbm, Marshal.SizeOf(typeof(BITMAP)), out b);
                w = b.Width; h = Math.Abs(b.Height);
                BITMAPINFOHEADER bi = new BITMAPINFOHEADER();
                bi.Size = 40; bi.Width = w; bi.Height = -h; bi.Planes = 1; bi.BitCount = 32;
                byte[] px = new byte[w * h * 4];
                IntPtr dc = GetDC(IntPtr.Zero);
                GetDIBits(dc, hbm, 0, (uint)h, px, ref bi, 0);
                ReleaseDC(IntPtr.Zero, dc);
                return px;
            }
            finally { if (hbm != IntPtr.Zero) DeleteObject(hbm); Marshal.ReleaseComObject(o); }
        }

        public static string ClassOf(IntPtr h) { StringBuilder s = new StringBuilder(256); GetClassName(h, s, 256); return s.ToString(); }

        public static string Wallpaper(RECT mon)
        {
            if (DemoPaper != null) return DemoPaper;
            object o = null;
            try
            {
                o = new DesktopWallpaper();
                IDesktopWallpaper d = (IDesktopWallpaper)o;
                uint n; d.GetMonitorDevicePathCount(out n);
                for (uint i = 0; i < n; i++)
                {
                    IntPtr p; if (d.GetMonitorDevicePathAt(i, out p) != 0) continue;
                    string id = Marshal.PtrToStringUni(p); Marshal.FreeCoTaskMem(p);
                    RECT r; if (d.GetMonitorRECT(id, out r) != 0 || r.L != mon.L || r.T != mon.T) continue;
                    if (d.GetWallpaper(id, out p) != 0) continue;
                    string s = Marshal.PtrToStringUni(p); Marshal.FreeCoTaskMem(p);
                    if (!string.IsNullOrEmpty(s) && System.IO.File.Exists(s)) return s;
                }
            }
            catch { }
            finally { if (o != null) Marshal.ReleaseComObject(o); }
            string t = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData) + @"\Microsoft\Windows\Themes\TranscodedWallpaper";
            return System.IO.File.Exists(t) ? t : null;
        }

        // ---- janelas abertas ----
        static readonly Dictionary<IntPtr, Win> cache = new Dictionary<IntPtr, Win>();
        static readonly int Me = System.Diagnostics.Process.GetCurrentProcess().Id;

        static bool IsShell(string c)
        {
            return c == "Progman" || c == "WorkerW" || c == "Shell_TrayWnd" || c == "Shell_SecondaryTrayWnd";
        }

        static bool IsVitral(string exe)
        {
            return exe != null && System.IO.Path.GetFileName(exe).StartsWith("vitral", StringComparison.OrdinalIgnoreCase);
        }

        public static string ExeOf(IntPtr h)
        {
            uint pid; GetWindowThreadProcessId(h, out pid); IntPtr p = OpenProcess(0x1000, false, pid); if (p == IntPtr.Zero) return null;
            StringBuilder s = new StringBuilder(1024); int n = 1024; bool ok = QueryFullProcessImageName(p, 0, s, ref n); CloseHandle(p);
            return ok ? s.ToString() : null;
        }

        static Win Describe(IntPtr h, string cls)
        {
            Win w = new Win(); w.H = h; w.Class = cls;
            uint pid; GetWindowThreadProcessId(h, out pid);
            if (pid == Me) return w;
            IntPtr p = OpenProcess(0x1000, false, pid);
            if (p != IntPtr.Zero)
            {
                StringBuilder s = new StringBuilder(1024); int n = 1024;
                if (QueryFullProcessImageName(p, 0, s, ref n)) w.Exe = s.ToString();
                n = 512; s = new StringBuilder(512);
                if (GetApplicationUserModelId(p, ref n, s) == 0) { w.Aumid = s.ToString(); w.Packaged = true; }
                CloseHandle(p);
            }
            if (cls == "ApplicationFrameWindow") { w.Aumid = WindowAumid(h); w.Packaged = w.Aumid != null; }
            else if (w.Aumid == null) w.Aumid = WindowAumid(h);
            return w;
        }

        public static List<Win> OpenWindows()
        {
            List<Win> r = new List<Win>();
            HashSet<IntPtr> seen = new HashSet<IntPtr>();
            EnumWindows(delegate(IntPtr h, IntPtr l)
            {
                if (!IsWindowVisible(h)) return true;
                long ex = GetWindowLongPtr(h, -20).ToInt64();
                bool app = (ex & 0x40000) != 0;
                if ((ex & 0x80) != 0 && !app) return true;
                if ((ex & 0x08000000) != 0 && !app) return true;
                if (GetWindow(h, 4) != IntPtr.Zero && !app) return true;
                int cloak; if (DwmGetWindowAttribute(h, 14, out cloak, 4) == 0 && cloak != 0) return true;
                StringBuilder t = new StringBuilder(300); GetWindowText(h, t, 300);
                if (t.Length == 0) return true;
                string cls = ClassOf(h);
                if (IsShell(cls)) return true;
                seen.Add(h);
                Win w;
                if (!cache.TryGetValue(h, out w) || w.Class != cls) { w = Describe(h, cls); cache[h] = w; }
                if (w.Exe == null || IsVitral(w.Exe)) return true;
                Win c = new Win(); c.H = h; c.Title = t.ToString(); c.Exe = w.Exe; c.Aumid = w.Aumid; c.Class = cls; c.Packaged = w.Packaged;
                r.Add(c);
                return true;
            }, IntPtr.Zero);
            foreach (IntPtr k in new List<IntPtr>(cache.Keys)) if (!seen.Contains(k)) cache.Remove(k);
            return r;
        }

        /// <summary>0 = livre, 1 = alguma janela encosta na dock, 2 = tela cheia no monitor dela.
        /// Olha todas as janelas, nao so a que tem foco: o foco pode estar no outro monitor.</summary>
        public static int Coverage(List<Win> wins, RECT dock, RECT mon, bool reserved)
        {
            IntPtr f = GetForegroundWindow();
            int front = Touch(f, dock, mon, reserved), c = 0;
            if (front == 2) return 2;
            foreach (Win w in wins)   // da frente para o fundo
            {
                int t = Touch(w.H, dock, mon, reserved);
                if (t == 2) return c == 0 ? 2 : 1;   // so vale como tela cheia se nada estiver por cima
                if (t == 1) c = 1;
            }
            return Math.Max(c, front);
        }

        static int Touch(IntPtr f, RECT dock, RECT mon, bool reserved)
        {
            if (f == IntPtr.Zero || IsIconic(f) || !IsWindowVisible(f) || IsShell(ClassOf(f))) return 0;
            uint pid; GetWindowThreadProcessId(f, out pid);
            if (pid == Me) return 0;
            int cloak; if (DwmGetWindowAttribute(f, 14, out cloak, 4) == 0 && cloak != 0) return 0;
            long ex = GetWindowLongPtr(f, -20).ToInt64();
            if ((ex & 0x80) != 0 || (ex & 0x20) != 0) return 0;   // ferramentas e sobreposicoes que deixam o clique passar
            RECT r; if (!GetWindowRect(f, out r)) return 0;
            // Sem espaco reservado no topo, uma janela so maximizada tambem cobre o monitor todo.
            // Com a barra superior ela comeca mais abaixo, entao cobrir tudo e mesmo tela cheia.
            if ((reserved || !IsZoomed(f)) && r.L <= mon.L && r.T <= mon.T && r.R >= mon.R && r.B >= mon.B) return 2;
            return r.L < dock.R && r.R > dock.L && r.T < dock.B && r.B > dock.T ? 1 : 0;
        }
    }
}
