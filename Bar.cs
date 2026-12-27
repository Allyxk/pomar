using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;

namespace Pomar
{
    /// <summary>
    /// Esconde a barra do Windows e a devolve. O estado original fica em barra.estado:
    /// enquanto o arquivo existir, a barra esta sob nossa responsabilidade.
    /// </summary>
    public static class Bar
    {
        [StructLayout(LayoutKind.Sequential)]
        struct APPBARDATA { public int Size; public IntPtr H; public uint Msg, Edge; public RECT R; public IntPtr L; }

        [DllImport("shell32.dll")] static extern IntPtr SHAppBarMessage(uint m, ref APPBARDATA d);

        static string file { get { return App.Data + "barra.estado"; } }

        public static bool Owned { get { return File.Exists(file); } }

        // Consultar o nome do processo e lento; guarda a resposta por janela e processo.
        static readonly Dictionary<string, bool> known = new Dictionary<string, bool>();

        static bool FromExplorer(IntPtr h)
        {
            uint pid; Native.GetWindowThreadProcessId(h, out pid);
            string key = h + ":" + pid;
            lock (known)
            {
                bool ok; if (known.TryGetValue(key, out ok)) return ok;
                try { using (Process p = Process.GetProcessById((int)pid)) ok = p.ProcessName.Equals("explorer", StringComparison.OrdinalIgnoreCase); }
                catch { return false; }
                known[key] = ok;
                return ok;
            }
        }

        /// <summary>As barras do Explorer. O Vitral cria uma falsa com o mesmo nome, que fica de fora.</summary>
        static List<IntPtr> Trays()
        {
            List<IntPtr> r = new List<IntPtr>();
            Native.EnumWindows(delegate(IntPtr h, IntPtr l)
            {
                string c = Native.ClassOf(h);
                if (c != "Shell_TrayWnd" && c != "Shell_SecondaryTrayWnd") return true;
                if (!FromExplorer(h)) return true;
                if (c == "Shell_TrayWnd") r.Insert(0, h); else r.Add(h);
                return true;
            }, IntPtr.Zero);
            return r;
        }

        static IntPtr main;
        /// <summary>A barra principal do Explorer, ou zero enquanto ele reinicia.</summary>
        public static IntPtr First()
        {
            IntPtr m = main;
            if (m == IntPtr.Zero || !Native.IsWindow(m)) { List<IntPtr> t = Trays(); main = m = t.Count > 0 && Native.ClassOf(t[0]) == "Shell_TrayWnd" ? t[0] : IntPtr.Zero; }
            return m;
        }

        public static bool AnyVisible() { return Trays().Exists(delegate(IntPtr h) { return Native.IsWindowVisible(h); }); }

        static int State(IntPtr tray, int set)
        {
            APPBARDATA d = new APPBARDATA(); d.Size = Marshal.SizeOf(typeof(APPBARDATA)); d.H = tray;
            if (set < 0) return SHAppBarMessage(4, ref d).ToInt32();
            d.L = new IntPtr(set); SHAppBarMessage(10, ref d);
            return set;
        }

        static void Locked(Action a)
        {
            using (Mutex m = new Mutex(false, "Pomar.barra"))
            {
                bool got; try { got = m.WaitOne(3000); } catch (AbandonedMutexException) { got = true; }
                if (!got) return;
                try { a(); } finally { m.ReleaseMutex(); }
            }
        }

        public static void Hide()
        {
            Locked(delegate
            {
                List<IntPtr> t = Trays(); if (t.Count == 0) return;
                int st = State(t[0], -1);
                // So esconde depois de conseguir anotar como devolver.
                if (!Owned) File.WriteAllText(file, st.ToString(), Encoding.ASCII);
                // Com "ocultar automaticamente" o Windows libera o espaco reservado da barra.
                if ((st & 1) == 0) State(t[0], st | 1);
                foreach (IntPtr h in t) Native.ShowWindowAsync(h, 0);
            });
        }

        public static void Restore()
        {
            Locked(delegate
            {
                if (!Owned) return;
                List<IntPtr> t = Trays(); if (t.Count == 0) return;   // Explorer reiniciando: tenta de novo depois
                int st; if (!int.TryParse(File.ReadAllText(file).Trim(), out st)) st = 0;
                foreach (IntPtr h in t) Native.ShowWindowAsync(h, 8);
                State(t[0], st);
                File.Delete(file);
            });
        }

        /// <summary>Devolve a barra sem deixar um Explorer travado prender quem chamou.</summary>
        public static void RestoreSoon()
        {
            Thread t = new Thread(delegate() { try { Restore(); } catch (Exception e) { App.Log("devolver barra: " + e.Message); } });
            t.IsBackground = true; t.Start(); t.Join(4000);
        }

        /// <summary>Processo vigia: devolve a barra se a dock sumir ou parar de responder.</summary>
        public static void Guard(int pid, IntPtr window)
        {
            Process p; try { p = Process.GetProcessById(pid); } catch { p = null; }
            int hung = 0;
            while (p != null && !p.WaitForExit(500))
            {
                hung = Native.Answers(window) ? 0 : hung + 1;
                if (hung >= 4 && Owned) { App.Log("vigia: dock sem resposta, barra devolvida"); RestoreSoon(); }
            }
            for (int i = 0; i < 60 && Owned; i++)
            {
                App.Log("vigia: dock encerrada sem devolver a barra; devolvendo");
                RestoreSoon();
                if (Owned) Thread.Sleep(1000);
            }
        }
    }
}
