using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Security.Cryptography;
using System.Threading;
using System.Web.Script.Serialization;
using System.Windows;
using System.Windows.Controls;

namespace Pomar
{
    /// <summary>
    /// Procura versao nova nas Releases do GitHub e, so depois do clique, baixa, confere e instala por cima.
    /// Cada versao publicada precisa da etiqueta vX.Y.Z e de um arquivo chamado Instalar-Pomar.exe.
    /// </summary>
    public static class Update
    {
        /// <summary>"dono/repositorio" no GitHub. Vazio: nada e consultado e a tela nao fala de atualizacao.</summary>
        const string Repo = "Allyxk/pomar";
        const string FileName = "Instalar-Pomar.exe"; const long Most = 60000000;

        static string api = "https://api.github.com/repos/" + Repo + "/releases/latest", files = "https://github.com/" + Repo + "/releases/download/", page = "https://github.com/" + Repo + "/releases/latest";
        static bool test; static string link, digest; static long size; static int busy; static Card card; static Timer clock;
        public static string New, Say = "Versão " + App.Version + " instalada.", Result;

        public static bool On { get { return Repo.Length > 0 || test; } }

        /// <summary>Testes: um servidor neste mesmo computador no lugar do GitHub. Outro endereco e ignorado.</summary>
        public static void TestSource(string url) { Uri u; if (!Uri.TryCreate(url, UriKind.Absolute, out u) || !u.IsLoopback) return; test = true; api = url + "latest.json"; files = page = url; }

        public static void Start()
        {
            if (Result != null) Show(Result == "ok" ? "Pomar atualizado" : "A atualização não deu certo", Result == "ok" ? "Você está na versão " + App.Version + "." : "A versão " + App.Version + " continua funcionando. Tente de novo mais tarde.", null);
            if (On) clock = new Timer(delegate { Hub.I.Post(delegate { if (Hub.I.Cfg.Updates && !Hub.I.Closing) Check(false); }); }, null, test ? 1000 : 20000, 24 * 3600 * 1000);
        }

        public static void Close() { if (card != null) card.Close(); }
        public static void Look() { Check(true); }

        static void Tell(string s) { Hub.I.Post(delegate { Say = s; if (!Hub.I.Closing) Hub.I.UpdatesChanged(); }); }

        static void Check(bool asked)
        {
            if (!On || Interlocked.Exchange(ref busy, 1) == 1) return;
            if (asked) Tell("Procurando…");
            ThreadPool.QueueUserWorkItem(delegate
            {
                try
                {
                    string v = Parse(Text(api));
                    Hub.I.Post(delegate
                    {
                        New = v; Say = v == null ? "Você já tem a versão mais nova, " + App.Version + "." : "Você tem a versão " + App.Version + ".";
                        Hub.I.UpdatesChanged();
                        if (v != null && !asked && Hub.I.Cfg.Noted != v) { Hub.I.Cfg.Noted = v; Hub.I.Cfg.Save(); Show("Pomar " + v + " disponível", "Seus ajustes continuam como estão. A dock fecha e reabre em alguns segundos.", "Atualizar"); }
                    });
                }
                catch (Exception e)
                {
                    // 404: o repositorio ainda nao tem nenhuma versao publicada.
                    WebException w = e as WebException; HttpWebResponse r = w == null ? null : w.Response as HttpWebResponse;
                    App.Log("procurar atualizacao: " + e.Message);
                    if (asked) Tell(r != null && r.StatusCode == HttpStatusCode.NotFound ? "Nenhuma versão publicada ainda." : "Não consegui falar com o GitHub. Tente mais tarde.");
                }
                finally { busy = 0; }
            });
        }

        /// <summary>Le a resposta do GitHub. Devolve a versao, se for mais nova que esta e tiver um instalador que de para conferir.</summary>
        static string Parse(string json)
        {
            Dictionary<string, object> r = new JavaScriptSerializer { MaxJsonLength = 4000000 }.Deserialize<Dictionary<string, object>>(json); Version v; object o;
            if (!Version.TryParse(((string)r["tag_name"]).TrimStart('v', 'V'), out v)) throw new Exception("versao estranha: " + r["tag_name"]);
            v = new Version(v.Major, v.Minor, Math.Max(0, v.Build)); if (v <= new Version(App.Version)) return null;
            foreach (object x in (System.Collections.IEnumerable)r["assets"])
            {
                Dictionary<string, object> a = (Dictionary<string, object>)x; if ((string)a["name"] != FileName) continue;
                string u = (string)a["browser_download_url"], d = a.TryGetValue("digest", out o) ? o as string : null;
                if (!u.StartsWith(files, StringComparison.OrdinalIgnoreCase) || d == null || !d.StartsWith("sha256:")) throw new Exception("instalador sem conferencia na versao " + v);
                link = u; digest = d.Substring(7); size = Convert.ToInt64(a["size"]); if (size < 1 || size > Most) throw new Exception("tamanho estranho: " + size);
                return v.ToString();
            }
            throw new Exception("versao " + v + " sem " + FileName);
        }

        static HttpWebRequest Ask(string url)
        {
            // O GitHub exige um nome de programa; vai so este, sem nada da pessoa nem do computador.
            ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;   // o GitHub recusa as versoes mais antigas
            HttpWebRequest q = (HttpWebRequest)WebRequest.Create(url); q.UserAgent = "Pomar"; q.Timeout = q.ReadWriteTimeout = 20000; return q;
        }

        static string Text(string url)
        {
            HttpWebRequest q = Ask(url); q.Accept = "application/vnd.github+json";
            using (WebResponse r = q.GetResponse()) using (StreamReader s = new StreamReader(r.GetResponseStream())) return s.ReadToEnd();
        }

        /// <summary>Baixa, confere e troca. So e chamado por um clique.</summary>
        public static void Install()
        {
            if (New == null) return;
            if (!Setup.Installed) { TopBar.Run(page); return; }   // copia solta, fora da pasta de instalacao: a pessoa baixa e escolhe
            if (Interlocked.Exchange(ref busy, 1) == 1) return;
            string v = New, from = link, sum = digest; long n = size; Tell("Baixando a versão " + v + "…"); if (card != null) card.Busy("Baixando…");
            ThreadPool.QueueUserWorkItem(delegate
            {
                string dir = Path.Combine(Path.GetTempPath(), "Pomar-" + Guid.NewGuid().ToString("N")), exe = Path.Combine(dir, FileName);
                try
                {
                    Directory.CreateDirectory(dir); Download(from, exe, n);
                    // Mantem o arquivo aberto contra troca entre a conferencia e a abertura.
                    using (FileStream f = new FileStream(exe, FileMode.Open, FileAccess.Read, FileShare.Read))
                    {
                        string got; using (SHA256 h = SHA256.Create()) got = BitConverter.ToString(h.ComputeHash(f)).Replace("-", "");
                        if (!got.Equals(sum, StringComparison.OrdinalIgnoreCase)) throw new Exception("o arquivo baixado nao confere com o publicado");
                        FileVersionInfo i = FileVersionInfo.GetVersionInfo(exe); if (i.ProductName != "Pomar" || i.FileMajorPart + "." + i.FileMinorPart + "." + i.FileBuildPart != v) throw new Exception("o arquivo baixado e de outra versao: " + i.FileVersion);
                        Process.Start(new ProcessStartInfo(exe, Setup.UpdateArgs) { UseShellExecute = false, WorkingDirectory = Path.GetTempPath() });
                    }
                    Tell("Instalando a versão " + v + "…");   // o instalador fecha esta copia; se ele falhar cedo, da para tentar de novo
                    Thread.Sleep(30000); throw new Exception("o instalador nao fechou esta copia");
                }
                catch (Exception e)
                {
                    App.Log("atualizar: " + e.Message); try { if (File.Exists(exe)) File.Delete(exe); if (Directory.Exists(dir)) Directory.Delete(dir); } catch { }
                    Tell("Não consegui atualizar. Tente mais tarde."); Hub.I.Post(delegate { Show("A atualização não deu certo", "Nada mudou: a versão " + App.Version + " continua funcionando.", null); });
                }
                finally { busy = 0; }
            });
        }

        static void Download(string url, string to, long n)
        {
            using (WebResponse r = Ask(url).GetResponse()) using (Stream s = r.GetResponseStream()) using (FileStream f = File.Create(to))
            {
                byte[] b = new byte[65536]; long all = 0; int k;
                while ((k = s.Read(b, 0, b.Length)) > 0) { all += k; if (all > n) break; f.Write(b, 0, k); }
                if (all != n) throw new Exception("o arquivo veio com outro tamanho");
            }
        }

        static void Show(string title, string text, string go) { if (Hub.I.Closing) return; if (card != null) card.Close(); card = new Card(title, text, go); Card c = card; c.Closed += delegate { if (card == c) card = null; }; c.Show(); }

        public static void Snap(string file) { App.Log("novidade " + (New ?? "nenhuma") + ", cartao " + (card == null ? "nao" : card.Heading) + ", diz: " + Say); if (card != null) Hub.Save((FrameworkElement)card.Content, file, false); }

        /// <summary>Cartao no canto da tela. Nao toma o foco de quem esta digitando.</summary>
        class Card : Window
        {
            readonly TextBlock text; readonly StackPanel buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 14, 0, 0) }; public readonly string Heading;

            public Card(string title, string s, string go)
            {
                Heading = title; Title = "Pomar"; Width = 400; SizeToContent = SizeToContent.Height; ShowInTaskbar = false; Topmost = true; Ui.Theme(this, Hub.I.Light);
                DockPanel p = new DockPanel { Margin = new Thickness(16, 16, 16, 14) }; Ui.Pic l = new Ui.Pic(40) { VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0, 0, 12, 0) }; p.Children.Add(l);
                StackPanel b = new StackPanel(); TextBlock t = Ui.Text(title, 14, "Ink", true); b.Children.Add(t); text = Ui.Text(s, 12.5, "Sub", false); text.Margin = new Thickness(0, 3, 0, 0); b.Children.Add(text); b.Children.Add(buttons); p.Children.Add(b);
                Button later = Ui.Button(go == null ? "Fechar" : "Depois", false, Close); buttons.Children.Add(later);
                if (go != null)
                {
                    Button more = Ui.Button("O que mudou", false, delegate { TopBar.Run(page); }); more.Margin = new Thickness(0, 0, 8, 0); buttons.Children.Insert(0, more);
                    Button yes = Ui.Button(go, true, Install); yes.Margin = new Thickness(8, 0, 0, 0); buttons.Children.Add(yes);
                }
                Ui.Frame(this, p); ShowActivated = false; if (TopBar.Away) return;
                WindowStartupLocation = WindowStartupLocation.Manual; Left = SystemParameters.WorkArea.Right - Width - 12; Top = SystemParameters.WorkArea.Top + 12;
            }

            public void Busy(string s) { text.Text = s; buttons.Visibility = Visibility.Collapsed; }
        }
    }
}
