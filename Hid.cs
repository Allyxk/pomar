using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.Win32.SafeHandles;

namespace Pomar
{
    /// <summary>Uma colecao HID: um mouse, um teclado ou um canal do fabricante. Um aparelho costuma ter varias.</summary>
    public class HidPort
    {
        public string Path, Group, Name = ""; public int Vid, Pid, Page, Usage, In, Out, Feature; public List<HidValue> Values = new List<HidValue>();
        public bool Bluetooth { get { return Path.IndexOf("{00001812", StringComparison.OrdinalIgnoreCase) >= 0 || Path.IndexOf("{00001124", StringComparison.OrdinalIgnoreCase) >= 0; } }
    }

    public class HidValue { public bool Feature; public int Page, Usage, Report, Min, Max; }

    /// <summary>
    /// Bateria de mouses, teclados e outros aparelhos de adaptador USB. So pergunta; nunca muda um ajuste do aparelho.
    /// Duas linguagens: a do padrao HID, igual para todas as marcas, e a HID++ 2.0 da Logitech.
    /// </summary>
    public static class Hid
    {
        [StructLayout(LayoutKind.Sequential)] struct IFACE { public int Size; public Guid Class; public int Flags; public IntPtr R; }
        [StructLayout(LayoutKind.Sequential)] struct ATTR { public int Size; public ushort Vid, Pid, Ver; }
        [DllImport("hid.dll")] static extern void HidD_GetHidGuid(out Guid g);
        [DllImport("hid.dll")] static extern bool HidD_GetAttributes(SafeFileHandle h, ref ATTR a);
        [DllImport("hid.dll")] static extern bool HidD_GetPreparsedData(SafeFileHandle h, out IntPtr p);
        [DllImport("hid.dll")] static extern bool HidD_FreePreparsedData(IntPtr p);
        [DllImport("hid.dll")] static extern bool HidD_GetProductString(SafeFileHandle h, byte[] b, int n);
        [DllImport("hid.dll")] public static extern bool HidD_GetFeature(SafeFileHandle h, byte[] b, int n);
        [DllImport("hid.dll")] static extern bool HidD_GetInputReport(SafeFileHandle h, byte[] b, int n);
        [DllImport("hid.dll")] static extern int HidP_GetCaps(IntPtr p, ushort[] caps);
        [DllImport("hid.dll")] static extern int HidP_GetValueCaps(int type, byte[] caps, ref ushort n, IntPtr p);
        [DllImport("hid.dll")] static extern int HidP_GetUsageValue(int type, ushort page, ushort link, ushort usage, out uint v, IntPtr p, byte[] report, int n);
        [DllImport("setupapi.dll", CharSet = CharSet.Unicode)] static extern IntPtr SetupDiGetClassDevs(ref Guid g, string e, IntPtr w, int f);
        [DllImport("setupapi.dll")] static extern bool SetupDiEnumDeviceInterfaces(IntPtr s, IntPtr d, ref Guid g, int i, ref IFACE o);
        [DllImport("setupapi.dll", CharSet = CharSet.Unicode)] static extern bool SetupDiGetDeviceInterfaceDetail(IntPtr s, ref IFACE i, IntPtr d, int n, out int need, IntPtr x);
        [DllImport("setupapi.dll")] static extern bool SetupDiDestroyDeviceInfoList(IntPtr s);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)] public static extern SafeFileHandle CreateFile(string n, uint a, int share, IntPtr s, int how, uint f, IntPtr t);
        const int Ok = 0x110000;

        /// <summary>Enderecos de todas as colecoes ligadas agora. Rapido: nao abre nenhuma.</summary>
        public static List<string> Paths()
        {
            List<string> r = new List<string>(); Guid g; HidD_GetHidGuid(out g); IntPtr s = SetupDiGetClassDevs(ref g, null, IntPtr.Zero, 0x12); if (s == new IntPtr(-1)) return r;
            try
            {
                IFACE f = new IFACE(); f.Size = Marshal.SizeOf(typeof(IFACE));
                for (int i = 0; SetupDiEnumDeviceInterfaces(s, IntPtr.Zero, ref g, i, ref f); i++)
                {
                    int n; SetupDiGetDeviceInterfaceDetail(s, ref f, IntPtr.Zero, 0, out n, IntPtr.Zero); if (n < 8) continue;
                    IntPtr b = Marshal.AllocHGlobal(n);
                    try { Marshal.WriteInt32(b, 8); if (SetupDiGetDeviceInterfaceDetail(s, ref f, b, n, out n, IntPtr.Zero)) r.Add(Marshal.PtrToStringUni(b + 4)); }
                    finally { Marshal.FreeHGlobal(b); }
                }
            }
            finally { SetupDiDestroyDeviceInfoList(s); }
            return r;
        }

        // Sem pedir leitura nem escrita: o Windows deixa consultar ate o mouse e o teclado, que ele mantem reservados.
        static SafeFileHandle Peek(string path) { return CreateFile(path, 0, 3, IntPtr.Zero, 3, 0, IntPtr.Zero); }

        public static HidPort Describe(string path)
        {
            using (SafeFileHandle h = Peek(path))
            {
                ATTR a = new ATTR(); a.Size = Marshal.SizeOf(typeof(ATTR)); IntPtr p; if (h.IsInvalid || !HidD_GetAttributes(h, ref a) || !HidD_GetPreparsedData(h, out p)) return null;
                try
                {
                    ushort[] c = new ushort[32]; if (HidP_GetCaps(p, c) != Ok) return null;
                    HidPort r = new HidPort { Path = path, Vid = a.Vid, Pid = a.Pid, Usage = c[0], Page = c[1], In = c[2], Out = c[3], Feature = c[4] };
                    // Mesma interface do mesmo aparelho: o endereco so muda no numero da colecao.
                    r.Group = Regex.Replace(path.ToLowerInvariant(), "&col[0-9a-f]+#(.*)&[0-9a-f]+#", "#$1#");
                    byte[] n = new byte[250]; if (HidD_GetProductString(h, n, n.Length)) { string s = Encoding.Unicode.GetString(n); int z = s.IndexOf('\0'); r.Name = (z < 0 ? s : s.Substring(0, z)).Trim(); }
                    foreach (int type in new[] { 0, 2 })   // entrada e ajuste
                    {
                        ushort many = c[type == 0 ? 24 : 30]; if (many == 0) continue;
                        byte[] v = new byte[72 * many]; if (HidP_GetValueCaps(type, v, ref many, p) != Ok) continue;
                        for (int i = 0; i < many * 72; i += 72) r.Values.Add(new HidValue { Feature = type == 2, Page = BitConverter.ToUInt16(v, i), Report = v[i + 2], Min = BitConverter.ToInt32(v, i + 40), Max = BitConverter.ToInt32(v, i + 44), Usage = BitConverter.ToUInt16(v, i + 56) });
                    }
                    return r;
                }
                finally { HidD_FreePreparsedData(p); }
            }
        }

        // ---------- padrao HID ----------
        /// <summary>Forca da bateria (0x06/0x20) ou carga em porcentagem (0x85/0x64 e 0x65).</summary>
        static bool IsCharge(HidValue v) { return (v.Page == 6 && v.Usage == 0x20) || (v.Page == 0x85 && (v.Usage == 0x64 || v.Usage == 0x65)); }

        /// <summary>De um valor cru para porcentagem; -1 se o aparelho nao informou. Zero conta como nao informado: sem carga ele nem responderia.</summary>
        public static int Percent(HidValue v, long raw)
        {
            long min = v.Min, max = v.Max; if (max < min) max &= v.Max >= -128 ? 0xFF : 0xFFFF;   // limite sem sinal, como 255, lido como -1
            if (max <= min || raw <= min || raw > max) return -1;
            if (v.Page == 0x85) return raw <= 100 ? (int)raw : -1;
            return Math.Max(1, (int)Math.Round((raw - min) * 100.0 / (max - min)));
        }

        static int ReadCharge(HidPort d)
        {
            using (SafeFileHandle h = Peek(d.Path))
            {
                IntPtr p; if (h.IsInvalid || !HidD_GetPreparsedData(h, out p)) return -1;
                try
                {
                    foreach (HidValue v in d.Values)
                    {
                        if (!IsCharge(v)) continue;
                        byte[] b = new byte[v.Feature ? d.Feature : d.In]; if (b.Length == 0) continue; b[0] = (byte)v.Report; uint raw;
                        if (!(v.Feature ? HidD_GetFeature(h, b, b.Length) : HidD_GetInputReport(h, b, b.Length)) || HidP_GetUsageValue(v.Feature ? 2 : 0, (ushort)v.Page, 0, (ushort)v.Usage, out raw, p, b, b.Length) != Ok) continue;
                        int n = Percent(v, raw); if (n >= 0) return n;
                    }
                }
                finally { HidD_FreePreparsedData(p); }
            }
            return -1;
        }

        static string KindOf(HidPort p) { return p.Page == 1 && p.Usage == 2 ? "mouse" : p.Page == 1 && p.Usage == 6 ? "teclado" : p.Page == 1 && (p.Usage == 4 || p.Usage == 5) ? "controle" : p.Page == 0x0B ? "fone" : ""; }

        // ---------- os dois juntos ----------
        /// <summary>Um aparelho conhecido nao respondeu na ultima vez, em geral por estar dormindo: vale perguntar de novo logo.</summary>
        public static bool Missing;
        class Kept { public Gadget G; public DateTime At; }
        static readonly Dictionary<string, Kept> kept = new Dictionary<string, Kept>();

        /// <summary>Le todos os aparelhos. Um que esteja dormindo continua com a ultima leitura enquanto o adaptador estiver ligado, por ate doze horas.</summary>
        public static List<Gadget> Read(List<string> paths)
        {
            Dictionary<string, List<HidPort>> all = new Dictionary<string, List<HidPort>>(); List<HidPort> ports = new List<HidPort>(); List<string> live = new List<string>(); bool missing = false;
            foreach (string s in paths)
            {
                HidPort p = Describe(s); if (p == null || p.Bluetooth) continue;   // os Bluetooth ja vem do Windows
                ports.Add(p); List<HidPort> l; if (!all.TryGetValue(p.Group, out l)) all[p.Group] = l = new List<HidPort>(); l.Add(p);
            }
            foreach (KeyValuePair<string, List<HidPort>> g in all)
            {
                try
                {
                    if (g.Value[0].Vid == 0x046D) using (LogiUsb u = LogiUsb.Open(g.Value)) if (u != null) { live.Add(g.Key + "|"); foreach (KeyValuePair<int, Gadget> x in Logi.Read(u, g.Value[0].Name)) Keep(g.Key + "|" + x.Key, x.Value); continue; }
                    HidPort nk = g.Value.Find(Nk.Is);
                    if (nk != null) { live.Add(g.Key + "|"); Gadget m = Nk.Read(nk); if (m == null) missing = true; else Keep(g.Key + "|", m); continue; }
                    foreach (HidPort p in g.Value)
                    {
                        // Fora: no-breaks (0x84) e telas de toque (0x0D), que declaram a bateria de uma caneta que pode nem existir.
                        if (p.Page == 0x84 || p.Page == 0x0D || !p.Values.Exists(IsCharge)) continue;
                        live.Add(g.Key + "|"); int n = ReadCharge(p); if (n < 0) continue;
                        string kind = KindOf(p); if (kind == "") foreach (HidPort q in ports) if (q.Vid == p.Vid && q.Pid == p.Pid && kind == "") kind = KindOf(q);
                        Keep(g.Key + "|", new Gadget { Name = p.Name.Length > 0 ? p.Name : "Aparelho USB", Battery = n, Kind = kind }); break;
                    }
                }
                catch (Exception e) { App.Log("aparelho " + g.Value[0].Vid.ToString("X4") + ":" + g.Value[0].Pid.ToString("X4") + ": " + e.Message); }
            }
            Missing = missing; List<Gadget> r = new List<Gadget>();
            foreach (string k in new List<string>(kept.Keys))
                if (DateTime.UtcNow - kept[k].At > TimeSpan.FromHours(12) || !live.Exists(delegate(string s) { return k.StartsWith(s); })) kept.Remove(k);
                else { if (DateTime.UtcNow - kept[k].At > TimeSpan.FromMinutes(11)) { Gadget o = kept[k].G; kept[k].G = new Gadget { Name = o.Name, Kind = o.Kind, Word = o.Word, Battery = o.Battery, Rough = o.Rough }; } r.Add(kept[k].G); }   // leitura antiga nao garante que ainda carrega
            return r;
        }

        static void Keep(string key, Gadget g) { kept[key] = new Kept { G = g, At = DateTime.UtcNow }; }
    }

    /// <summary>
    /// Mouses da ATK e da VXE com adaptador "NK mouse NANO dongle" e parentes. So duas perguntas, que nao mudam nada no mouse: nivel (7) e carga (15).
    /// Pedido: 08, soma, 72, 2, sequencia, 1 (o mouse, atras do adaptador), comando, 1. Resposta: 08 72 estado sequencia destino comando tamanho dados.
    /// </summary>
    public static class Nk
    {
        static readonly int[] Pids = { 0x1155, 0x11DC, 0x1216, 0x124F, 0x1290, 0x1291, 0x12AF, 0x12CD, 0x12D1, 0x12EA, 0x1302, 0x1315, 0x1332 };
        static byte seq;
        public static bool Is(HidPort p) { return p.Vid == 0x373B && p.Page == 0xFF05 && p.In == 64 && p.Out == 64 && Array.IndexOf(Pids, p.Pid) >= 0; }

        /// <summary>Nulo se o mouse nao respondeu: dormindo, desligado ou longe.</summary>
        public static Gadget Read(HidPort p)
        {
            SafeFileHandle h = Hid.CreateFile(p.Path, 0xC0000000, 3, IntPtr.Zero, 3, 0x40000000, IntPtr.Zero); if (h.IsInvalid) { h.Dispose(); return null; }
            using (FileStream f = new FileStream(h, FileAccess.ReadWrite, 1, true))
            {
                int n = Ask(f, 7); if (n < 1 || n > 100) return null;   // zero: nenhuma fonte diz se e bateria vazia ou mouse dormindo
                return new Gadget { Name = "Mouse sem fio", Kind = "mouse", Battery = n, Charging = Ask(f, 15) == 1 };
            }
        }

        static int Ask(FileStream f, byte cmd)
        {
            byte[] q = Request(cmd, ++seq); byte[] b = new byte[64]; IAsyncResult r = f.BeginRead(b, 0, 64, null, null); f.Write(q, 0, q.Length);
            System.Diagnostics.Stopwatch t = System.Diagnostics.Stopwatch.StartNew();
            while (t.ElapsedMilliseconds < 1200)
            {
                if (!r.AsyncWaitHandle.WaitOne((int)Math.Max(1, 1200 - t.ElapsedMilliseconds))) return -1;
                int v = Parse(b, f.EndRead(r), cmd); if (v >= 0) return v;
                b = new byte[64]; r = f.BeginRead(b, 0, 64, null, null);   // aviso de outra coisa: continua ouvindo
            }
            return -1;
        }

        public static byte[] Request(byte cmd, byte seq)
        {
            byte[] q = new byte[64]; q[0] = 8; q[2] = 0x72; q[3] = 2; q[4] = seq; q[5] = 1; q[6] = cmd; q[7] = 1;
            int sum = 0; for (int i = 2; i < 64; i++) sum += q[i]; q[1] = (byte)sum; return q;
        }

        public static int Parse(byte[] b, int n, byte cmd) { return n < 8 || b[0] != 8 || b[1] != 0x72 || b[2] != 0 || b[5] != cmd || b[6] < 1 ? -1 : b[7]; }
    }

    /// <summary>
    /// Controle de PS4. No cabo, a bateria vem junto com os botoes. Por Bluetooth ele comeca num modo simples, sem ela;
    /// um pedido o leva ao modo completo, onde fica ate ser desligado. So e feito se a pessoa ligar a opcao:
    /// nesse modo, jogos de DirectInput deixam de ver o controle.
    /// </summary>
    public static class Ds4
    {
        static readonly Regex Mine = new Regex("054c[_&]pid[_&](05c4|09cc|0ba0)", RegexOptions.IgnoreCase);
        public static bool Is(string path) { return Mine.IsMatch(path); }

        /// <summary>Um controle por endereco. Os desligados, que o Windows continua listando, ficam de fora.</summary>
        public static List<Gadget> Read(List<string> paths, bool wake)
        {
            List<Gadget> r = new List<Gadget>();
            foreach (string s in paths) if (Is(s)) try { Gadget g = One(s, wake); if (g != null) r.Add(g); } catch (Exception e) { App.Log("controle de PS4: " + e.Message); }
            return r;
        }

        static Gadget One(string path, bool wake)
        {
            HidPort p = Hid.Describe(path); if (p == null || p.Page != 1 || p.In < 64) return null;
            SafeFileHandle h = Hid.CreateFile(path, 0x80000000, 3, IntPtr.Zero, 3, 0x40000000, IntPtr.Zero); if (h.IsInvalid) { h.Dispose(); return null; }   // outro programa pode te-lo reservado
            using (FileStream f = new FileStream(h, FileAccess.Read, 1, true))
            {
                bool asked = false; System.Diagnostics.Stopwatch t = System.Diagnostics.Stopwatch.StartNew();
                while (t.ElapsedMilliseconds < 2500)
                {
                    byte[] b = new byte[p.In]; IAsyncResult w = f.BeginRead(b, 0, b.Length, null, null);
                    if (!w.AsyncWaitHandle.WaitOne(1000)) return null;
                    int n = f.EndRead(w); Gadget g = Parse(b, n, p.Bluetooth, p.Pid == 0x0BA0); if (g != null) return g.Battery < 0 && !g.Charging ? null : g;
                    if (!p.Bluetooth || b[0] != 1) continue;
                    if (!wake) return null;
                    if (!asked) { asked = true; byte[] q = new byte[Math.Max(p.Feature, 37)]; q[0] = 2; if (!Hid.HidD_GetFeature(h, q, q.Length)) return null; }
                }
            }
            return null;
        }

        /// <summary>Nulo se a mensagem nao traz a bateria. O controle conta de dez em dez; vale o meio da faixa.</summary>
        public static Gadget Parse(byte[] b, int n, bool blue, bool dongle)
        {
            int at = blue ? 32 : 30; if (n < 64 || b[0] != (blue ? 0x11 : 1) || (blue && (b[1] & 0x80) == 0)) return null;
            Gadget g = new Gadget { Name = "Controle de PS4", Kind = "controle" }; if (dongle && (b[at + 1] & 4) != 0) return g;   // adaptador sem controle
            int v = b[at] & 15; bool cable = (b[at] & 16) != 0; if (v > 11) return g;
            g.Charging = cable && v < 11; g.Battery = v >= 10 ? 100 : v * 10 + 5; g.Rough = v < 10; return g;
        }
    }

    /// <summary>Por onde as mensagens da Logitech passam: o adaptador de verdade ou um de mentira, nos testes.</summary>
    public interface ILogiLine { bool HasShort { get; } bool HasLong { get; } void Send(byte[] m); byte[] Next(int ms); }

    /// <summary>
    /// HID++ 2.0, a linguagem da Logitech. Cada aparelho diz em que posicao guarda cada recurso; depois se pergunta por ela.
    /// So usa funcoes de consulta. Descricao publica do protocolo: github.com/Logitech/cpg-docs.
    /// </summary>
    public static class Logi
    {
        const byte Me = 0x0A;   // marca as nossas perguntas: o programa da Logitech usa o mesmo canal
        const int Silent = -1, NotLogi2 = -2, Refused = -3;

        /// <summary>Resposta de uma funcao: os dados, ou nulo com o motivo.</summary>
        static byte[] Ask(ILogiLine l, byte dev, byte index, byte fn, byte[] args, out int why)
        {
            bool longer = !l.HasShort; byte[] m = new byte[longer ? 20 : 7]; m[0] = (byte)(longer ? 0x11 : 0x10); m[1] = dev; m[2] = index; m[3] = (byte)(fn << 4 | Me); Array.Copy(args, 0, m, 4, args.Length);
            while (l.Next(0) != null) { }   // sobras de antes
            l.Send(m); why = Silent; System.Diagnostics.Stopwatch t = System.Diagnostics.Stopwatch.StartNew();
            while (t.ElapsedMilliseconds < 700)
            {
                byte[] r = l.Next(Math.Max(1, 700 - (int)t.ElapsedMilliseconds)); if (r == null) break;
                if (r.Length < 7 || r[1] != dev) continue;
                if (r[2] == 0x8F && r[3] == index && r[4] == m[3]) { why = r[5] == 1 ? NotLogi2 : Refused; return null; }   // erro antigo; 1: nao conhece a pergunta
                if (r[2] == 0xFF && r[3] == index && r[4] == m[3]) { why = Refused; return null; }
                if (r[2] != index || r[3] != m[3]) continue;   // aviso de outro assunto
                byte[] d = new byte[16]; Array.Copy(r, 4, d, 0, Math.Min(16, r.Length - 4)); why = 0; return d;
            }
            return null;
        }

        static byte Find(ILogiLine l, byte dev, int feature) { int why; byte[] r = Ask(l, dev, 0, 0, new[] { (byte)(feature >> 8), (byte)feature }, out why); return r == null ? (byte)0 : r[0]; }

        /// <summary>Aparelhos que responderam e tem bateria, pela posicao no adaptador. Ligado direto no USB: posicao 255.</summary>
        public static Dictionary<int, Gadget> Read(ILogiLine l, string name)
        {
            Dictionary<int, Gadget> r = new Dictionary<int, Gadget>(); int why;
            byte[] ping = Ask(l, 0xFF, 0, 1, new byte[] { 0, 0, 0x5A }, out why);
            if (ping != null) { Gadget g = Battery(l, 0xFF, name); if (g != null) r[0xFF] = g; return r; }
            if (why != NotLogi2) return r;   // so um adaptador responde assim
            for (byte i = 1; i <= 6; i++) if (Ask(l, i, 0, 1, new byte[] { 0, 0, 0x5A }, out why) != null) { Gadget g = Battery(l, i, "Aparelho Logitech"); if (g != null) r[i] = g; }
            return r;
        }

        static Gadget Battery(ILogiLine l, byte dev, string name)
        {
            Gadget g = new Gadget { Name = name }; byte at; byte[] b; int why;
            if ((at = Find(l, dev, 0x1004)) != 0)
            {
                byte[] can = Ask(l, dev, at, 0, new byte[0], out why); b = Ask(l, dev, at, 1, new byte[0], out why); if (can == null || b == null) return null;
                g.Charging = b[2] == 1 || b[2] == 2; bool full = b[2] == 3;
                if ((can[1] & 2) != 0) { if (b[0] >= 1 && b[0] <= 100) g.Battery = b[0]; }
                else g.Word = full || (b[1] & 8) != 0 ? "cheia" : (b[1] & 4) != 0 ? "boa" : (b[1] & 2) != 0 ? "baixa" : (b[1] & 1) != 0 ? "quase vazia" : null;
            }
            else if ((at = Find(l, dev, 0x1000)) != 0)
            {
                b = Ask(l, dev, at, 0, new byte[0], out why); if (b == null) return null;
                // Carregando, o aparelho manda 0 no lugar da porcentagem.
                g.Charging = b[2] == 1 || b[2] == 2 || b[2] == 4; if (b[2] == 3) g.Battery = 100; else if (b[0] >= 1 && b[0] <= 100) g.Battery = b[0];
            }
            else if ((at = Find(l, dev, 0x1001)) != 0)
            {
                b = Ask(l, dev, at, 0, new byte[0], out why); if (b == null) return null;
                bool cable = (b[2] & 0x80) != 0; g.Charging = cable && (b[2] & 7) == 0; if (cable && (b[2] & 7) == 1) g.Battery = 100; else if (!g.Charging) { g.Battery = FromVolts(b[0] << 8 | b[1]); g.Rough = true; }
            }
            else return null;
            if (g.Battery < 0 && g.Word == null && !g.Charging) return null;
            Naming(l, dev, g); return g;
        }

        /// <summary>Estimativa pela tensao de uma bateria de litio comum, de cinco em cinco. A descarga nao e uma linha reta.</summary>
        public static int FromVolts(int mv)
        {
            int[] v = { 3400, 3600, 3700, 3760, 3820, 3920, 4040, 4160 }, p = { 0, 5, 15, 30, 50, 70, 85, 100 };
            if (mv < 3000 || mv > 4500) return -1; if (mv <= v[0]) return 1; if (mv >= v[7]) return 100;
            int i = 1; while (mv > v[i]) i++;
            return Math.Max(1, (int)Math.Round((p[i - 1] + (p[i] - p[i - 1]) * (mv - v[i - 1]) / (double)(v[i] - v[i - 1])) / 5) * 5);
        }

        static void Naming(ILogiLine l, byte dev, Gadget g)
        {
            int why; byte at = Find(l, dev, 5); if (at == 0) return;
            byte[] n = Ask(l, dev, at, 0, new byte[0], out why); StringBuilder s = new StringBuilder();
            for (int i = 0; n != null && i < n[0] && i < 48; )
            {
                byte[] c = Ask(l, dev, at, 1, new[] { (byte)i }, out why); if (c == null) break;
                int had = i; for (int k = 0; k < 16 && i < n[0] && c[k] != 0; k++, i++) s.Append((char)c[k]);
                if (i == had) break;
            }
            if (s.Length > 0) g.Name = s.ToString().Trim();
            byte[] t = Ask(l, dev, at, 2, new byte[0], out why); if (t != null) g.Kind = t[0] == 0 || t[0] == 2 ? "teclado" : t[0] == 3 || t[0] == 4 || t[0] == 5 ? "mouse" : t[0] == 8 ? "fone" : "";
        }
    }

    /// <summary>O canal da Logitech num adaptador de verdade. As mensagens curtas e as longas chegam por colecoes separadas.</summary>
    public class LogiUsb : ILogiLine, IDisposable
    {
        FileStream small, big; readonly BlockingCollection<byte[]> got = new BlockingCollection<byte[]>(); volatile bool over;
        public bool HasShort { get { return small != null; } }
        public bool HasLong { get { return big != null; } }

        /// <summary>Nada, se a interface nao tiver esse canal ou o Windows nao deixar abrir.</summary>
        public static LogiUsb Open(List<HidPort> l)
        {
            LogiUsb u = new LogiUsb();
            foreach (HidPort p in l)
            {
                if (p.Page < 0xFF00 || !(p.In == 7 && p.Out == 7 || p.In == 20 && p.Out == 20) || (p.In == 7 ? u.small : u.big) != null) continue;
                SafeFileHandle h = Hid.CreateFile(p.Path, 0xC0000000, 3, IntPtr.Zero, 3, 0x40000000, IntPtr.Zero); if (h.IsInvalid) { h.Dispose(); continue; }
                FileStream f = new FileStream(h, FileAccess.ReadWrite, 1, true);   // sem reserva: com ela, a pergunta ficaria parada aqui dentro
                if (p.In == 7) u.small = f; else u.big = f; u.Listen(f, p.In);
            }
            if (u.small == null && u.big == null) { u.Dispose(); return null; }
            return u;
        }

        void Listen(FileStream f, int n)
        {
            byte[] b = new byte[n];
            try { f.BeginRead(b, 0, n, delegate(IAsyncResult r) { try { if (f.EndRead(r) > 0 && !over) got.Add(b); } catch { return; } if (!over) Listen(f, n); }, null); } catch { }
        }

        public void Send(byte[] m)
        {
            FileStream f = m.Length == 7 ? small : big; IAsyncResult r = f.BeginWrite(m, 0, m.Length, null, null);
            if (!r.AsyncWaitHandle.WaitOne(700)) { Dispose(); throw new TimeoutException("o adaptador nao aceitou a pergunta"); }
            f.EndWrite(r);
        }

        public byte[] Next(int ms) { byte[] b; return got.TryTake(out b, ms) ? b : null; }

        public void Dispose() { over = true; foreach (FileStream f in new[] { small, big }) if (f != null) try { f.Dispose(); } catch { } }
    }
}
