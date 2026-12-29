using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

namespace Pomar
{
    public class Config
    {
        public double Icon = 46, Zoom = 1.75, Tint = 0.40;
        public bool Magnify = true, HideBar = true, AllMonitors = true, Downloads = true, Trash = true, Labels = true;
        public bool TopBar = true, TopApp = true, TopVolume = true, TopNet = true, TopBattery = true, TopDate = true, TopTray = true, TrayOpen = true, TopSong = true, TopBlue = true, TopEar = true, Ps4;
        public bool Updates = true; public string Noted = "";   // procurar versao nova; ultima versao ja avisada
        public bool Seen;   // o tour de boas-vindas ja apareceu
        public string Hide = "auto", Theme = "auto";
        public List<string> Pins = new List<string>();

        static string Ini { get { return App.Data + "dock.ini"; } }
        static string PinDir { get { return App.Data + @"Fixos\"; } }

        public static Config Load()
        {
            Config c = new Config();
            if (!File.Exists(Ini)) { c.ImportTaskbar(); c.Save(); return c; }
            foreach (string line in File.ReadAllLines(Ini, Encoding.UTF8))
            {
                int i = line.IndexOf('='); if (i < 1 || line[0] == '#') continue;
                string k = line.Substring(0, i).Trim(), v = line.Substring(i + 1).Trim(); double n;
                bool num = double.TryParse(v, NumberStyles.Float, CultureInfo.InvariantCulture, out n), on = v != "nao";
                switch (k)
                {
                    case "fixo": if (!c.Pins.Contains(v)) c.Pins.Add(v); break;
                    case "icone": if (num) c.Icon = Clamp(n, 28, 84); break;
                    case "zoom": if (num) c.Zoom = Clamp(n, 1.1, 2.4); break;
                    case "vidro": if (num) c.Tint = Clamp(n, 0, 1); break;
                    case "ampliar": c.Magnify = on; break;
                    case "nomes": c.Labels = on; break;
                    case "esconder_barra": c.HideBar = on; break;
                    case "todos_monitores": c.AllMonitors = on; break;
                    case "downloads": c.Downloads = on; break;
                    case "lixeira": c.Trash = on; break;
                    case "barra_superior": c.TopBar = on; break;
                    case "topo_app": c.TopApp = on; break;
                    case "topo_som": c.TopVolume = on; break;
                    case "topo_rede": c.TopNet = on; break;
                    case "topo_bateria": c.TopBattery = on; break;
                    case "topo_musica": c.TopSong = on; break;
                    case "topo_bluetooth": c.TopBlue = on; break;
                    case "topo_fone": c.TopEar = on; break;
                    case "controle_ps4": c.Ps4 = on; break;
                    case "topo_bandeja": c.TopTray = on; break;
                    case "bandeja_aberta": c.TrayOpen = on; break;
                    case "topo_data": c.TopDate = on; break;
                    case "atualizacoes": c.Updates = on; break;
                    case "versao_avisada": c.Noted = v; break;
                    case "tour_visto": c.Seen = on; break;
                    case "ocultar": if (v == "auto" || v == "nunca" || v == "sempre") c.Hide = v; break;
                    case "tema": if (v == "auto" || v == "claro" || v == "escuro") c.Theme = v; break;
                }
            }
            return c;
        }

        static double Clamp(double n, double a, double b) { return Math.Max(a, Math.Min(b, n)); }

        /// <summary>Primeira vez: comeca com o que esta fixado na barra do Windows.</summary>
        void ImportTaskbar()
        {
            string d = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData) + @"\Microsoft\Internet Explorer\Quick Launch\User Pinned\TaskBar";
            if (!Directory.Exists(d)) return;
            List<string> l = new List<string>(Directory.GetFiles(d, "*.lnk"));
            l.Sort(delegate(string a, string b)
            {
                bool ea = App.IsExplorerLink(a), eb = App.IsExplorerLink(b);
                return ea == eb ? string.Compare(a, b, StringComparison.CurrentCultureIgnoreCase) : (ea ? -1 : 1);
            });
            foreach (string p in l) Pins.Add(Keep(p));
        }

        /// <summary>Guarda uma copia do atalho, para a dock nao quebrar se o original for apagado.</summary>
        public static string Keep(string path)
        {
            if (!path.EndsWith(".lnk", StringComparison.OrdinalIgnoreCase) || path.StartsWith(PinDir, StringComparison.OrdinalIgnoreCase)) return path;
            try
            {
                Directory.CreateDirectory(PinDir);
                string to = PinDir + Path.GetFileName(path);
                File.Copy(path, to, true);
                return to;
            }
            catch (Exception e) { App.Log("copiar atalho: " + e.Message); return path; }
        }

        /// <summary>Programas do menu Iniciar e da loja: nome e como abrir. Lento; chamar no fio do shell.</summary>
        public static List<KeyValuePair<string, string>> InstalledApps()
        {
            Dictionary<string, string> r = new Dictionary<string, string>(StringComparer.CurrentCultureIgnoreCase);
            foreach (Environment.SpecialFolder s in new[] { Environment.SpecialFolder.Programs, Environment.SpecialFolder.CommonPrograms })
            {
                Stack<string> dirs = new Stack<string>(); dirs.Push(Environment.GetFolderPath(s));
                while (dirs.Count > 0)
                {
                    string d = dirs.Pop();
                    try
                    {
                        foreach (string x in Directory.GetDirectories(d)) dirs.Push(x);
                        foreach (string f in Directory.GetFiles(d, "*.lnk"))
                        {
                            string n = App.IsExplorerLink(f) ? "Explorador de Arquivos" : Path.GetFileNameWithoutExtension(f), t = Native.LinkTarget(f), low = n.ToLowerInvariant();
                            if (r.ContainsKey(n) || low.Contains("uninstall") || low.Contains("desinstalar") || (t != null && !t.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)) || string.Equals(t, App.Exe, StringComparison.OrdinalIgnoreCase)) continue;
                            r[n] = f;
                        }
                    }
                    catch { }   // pasta sem permissao
                }
            }
            // Aplicativos da loja nao tem atalho: vem da pasta virtual de aplicativos.
            try
            {
                dynamic shell = Activator.CreateInstance(Type.GetTypeFromProgID("Shell.Application"));
                foreach (dynamic i in shell.NameSpace("shell:AppsFolder").Items()) { string n = i.Name, id = i.Path; if (id.IndexOf('!') > 0 && !r.ContainsKey(n)) r[n] = "shell:AppsFolder\\" + id; }
            }
            catch (Exception e) { App.Log("aplicativos da loja: " + e.Message); }
            List<KeyValuePair<string, string>> l = new List<KeyValuePair<string, string>>(r);
            l.Sort(delegate(KeyValuePair<string, string> a, KeyValuePair<string, string> b) { return string.Compare(a.Key, b.Key, StringComparison.CurrentCultureIgnoreCase); });
            return l;
        }

        static string Yes(bool b) { return b ? "sim" : "nao"; }

        public void Save()
        {
            CultureInfo inv = CultureInfo.InvariantCulture;
            StringBuilder s = new StringBuilder();
            s.AppendLine("# Ajustes do Pomar. A tela de ajustes grava este arquivo.");
            s.AppendLine("icone=" + Icon.ToString("0.#", inv));
            s.AppendLine("zoom=" + Zoom.ToString("0.##", inv));
            s.AppendLine("vidro=" + Tint.ToString("0.##", inv));
            s.AppendLine("ampliar=" + Yes(Magnify));
            s.AppendLine("nomes=" + Yes(Labels));
            s.AppendLine("ocultar=" + Hide);
            s.AppendLine("tema=" + Theme);
            s.AppendLine("todos_monitores=" + Yes(AllMonitors));
            s.AppendLine("esconder_barra=" + Yes(HideBar));
            s.AppendLine("downloads=" + Yes(Downloads));
            s.AppendLine("lixeira=" + Yes(Trash));
            s.AppendLine("barra_superior=" + Yes(TopBar));
            s.AppendLine("topo_app=" + Yes(TopApp));
            s.AppendLine("topo_som=" + Yes(TopVolume));
            s.AppendLine("topo_rede=" + Yes(TopNet));
            s.AppendLine("topo_bateria=" + Yes(TopBattery));
            s.AppendLine("topo_musica=" + Yes(TopSong));
            s.AppendLine("topo_bluetooth=" + Yes(TopBlue));
            s.AppendLine("topo_fone=" + Yes(TopEar));
            s.AppendLine("controle_ps4=" + Yes(Ps4));
            s.AppendLine("topo_bandeja=" + Yes(TopTray));
            s.AppendLine("bandeja_aberta=" + Yes(TrayOpen));
            s.AppendLine("topo_data=" + Yes(TopDate));
            s.AppendLine("atualizacoes=" + Yes(Updates));
            if (Noted.Length > 0) s.AppendLine("versao_avisada=" + Noted);
            s.AppendLine("tour_visto=" + Yes(Seen));
            foreach (string p in Pins) s.AppendLine("fixo=" + p);
            try
            {
                Directory.CreateDirectory(App.Data);
                // Grava ao lado e troca: uma queda no meio nao estraga os ajustes.
                File.WriteAllText(Ini + ".novo", s.ToString(), Encoding.UTF8);
                if (File.Exists(Ini)) File.Replace(Ini + ".novo", Ini, null); else File.Move(Ini + ".novo", Ini);
            }
            catch (Exception e) { App.Log("ajustes: " + e.Message); }
        }
    }
}
