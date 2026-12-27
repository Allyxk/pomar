using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;

namespace Pomar
{
    /// <summary>Instala e remove so para o usuario atual, sem pedir administrador.</summary>
    public static class Setup
    {
        const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
        const string UninstallRoot = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\";
        static string Folder(string id) { return Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData) + @"\Programs\" + id; }
        static string Menu(string title) { return Environment.GetFolderPath(Environment.SpecialFolder.Programs) + "\\" + title + ".lnk"; }
        static string Desk(string title) { return Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory) + "\\" + title + ".lnk"; }
        static string Dir { get { return Folder(App.Id); } }
        static string Target { get { return Dir + @"\Pomar.exe"; } }
        static string MenuLink { get { return Menu(App.Title); } }
        static string DeskLink { get { return Desk(App.Title); } }

        public static bool Installed { get { return string.Equals(App.Exe, Target, StringComparison.OrdinalIgnoreCase); } }

        /// <summary>Argumentos para o instalador atualizar esta copia sozinho, sem mudar as escolhas da pessoa.</summary>
        public static string UpdateArgs { get { return "--silencioso --reabrir --id=" + App.Id + (AutoStart ? "" : " --sem-inicio") + (File.Exists(DeskLink) ? "" : " --sem-atalho"); } }

        public static bool AutoStart
        {
            get { return Runs(App.Id); }
            set { SetRun(value, App.Exe); }
        }

        static bool Runs(string id) { using (RegistryKey k = Registry.CurrentUser.OpenSubKey(RunKey)) return k != null && k.GetValue(id) != null; }

        static void SetRun(bool on, string exe)
        {
            using (RegistryKey k = Registry.CurrentUser.CreateSubKey(RunKey))
                if (on) k.SetValue(App.Id, "\"" + exe + "\" --inicio"); else k.DeleteValue(App.Id, false);
        }

        /// <summary>Processos abertos a partir da pasta instalada.</summary>
        static List<Process> Running(string id)
        {
            List<Process> r = new List<Process>(); int me = Process.GetCurrentProcess().Id; string dir = Folder(id) + "\\";
            foreach (Process p in Process.GetProcesses())
            {
                if (p.Id == me || !p.ProcessName.Equals("Pomar", StringComparison.OrdinalIgnoreCase)) continue;
                try
                {
                    if (p.MainModule.FileName.StartsWith(dir, StringComparison.OrdinalIgnoreCase)) { DateTime ignore = p.StartTime; r.Add(p); }
                }
                catch { }
            }
            // A dock nasce antes do vigia dela: encerrando a mais velha primeiro, o vigia ainda devolve a barra.
            r.Sort(delegate(Process a, Process b) { return a.StartTime.CompareTo(b.StartTime); });
            return r;
        }

        static bool WaitGone(string id, int ms)
        {
            Stopwatch t = Stopwatch.StartNew();
            while (t.ElapsedMilliseconds < ms) { if (Running(id).Count == 0) return true; Thread.Sleep(200); }
            return Running(id).Count == 0;
        }

        static void StopRunning(string id)
        {
            if (Running(id).Count == 0) return;
            App.Signal(id, "sair");
            if (WaitGone(id, 6000)) return;
            foreach (Process p in Running(id)) Native.CloseWindowsOf(p.Id);   // nao atendeu ao aviso: pede para fechar as janelas
            if (WaitGone(id, 4000)) return;
            for (int i = 0; i < 6; i++)
            {
                List<Process> l = Running(id); if (l.Count == 0) return;
                try { l[0].Kill(); } catch { }
                if (WaitGone(id, 5000)) return;
            }
            throw new Exception("A dock que está aberta não fechou. Feche-a e tente de novo.");
        }

        static void DoInstall(bool desktop, bool start)
        {
            StopRunning(App.Id);
            Directory.CreateDirectory(Dir);
            File.Copy(App.Exe, Target, true);
            Native.MakeLink(MenuLink, Target, App.Title);
            if (desktop) Native.MakeLink(DeskLink, Target, App.Title); else if (File.Exists(DeskLink)) File.Delete(DeskLink);
            SetRun(start, Target);
            using (RegistryKey k = Registry.CurrentUser.CreateSubKey(UninstallRoot + App.Id))
            {
                k.SetValue("DisplayName", App.Title); k.SetValue("DisplayVersion", App.Version); k.SetValue("DisplayIcon", Target);
                k.SetValue("InstallLocation", Dir); k.SetValue("UninstallString", "\"" + Target + "\" --desinstalar");
                k.SetValue("QuietUninstallString", "\"" + Target + "\" --desinstalar --silencioso");
                k.SetValue("EstimatedSize", (int)(new FileInfo(Target).Length / 1024), RegistryValueKind.DWord);
                k.SetValue("NoModify", 1, RegistryValueKind.DWord); k.SetValue("NoRepair", 1, RegistryValueKind.DWord);
            }
        }

        static void Clear(string id, string exe, string title)
        {
            for (int i = 0; File.Exists(exe); i++)
            {
                try { File.Delete(exe); } catch { if (i > 20) throw; Thread.Sleep(250); }
            }
            foreach (string l in new[] { Menu(title), Desk(title) }) if (File.Exists(l)) File.Delete(l);
            using (RegistryKey k = Registry.CurrentUser.CreateSubKey(RunKey)) k.DeleteValue(id, false);
            Registry.CurrentUser.DeleteSubKeyTree(UninstallRoot + id, false);
            try { if (Directory.Exists(Folder(id))) Directory.Delete(Folder(id)); } catch { }   // so sai se estiver vazia
        }

        static void ClearData(string data)
        {
            if (!Directory.Exists(data)) return;
            foreach (string f in new[] { "dock.ini", "dock.ini.novo", "dock.log", "barra.estado" }) File.Delete(data + f);
            if (Directory.Exists(data + "Fixos")) { foreach (string f in Directory.GetFiles(data + "Fixos", "*.lnk")) File.Delete(f); try { Directory.Delete(data + "Fixos"); } catch { } }
            try { Directory.Delete(data); } catch { }
        }

        static void DoRemove(bool settings)
        {
            StopRunning(App.Id);
            Bar.RestoreSoon();
            if (Bar.Owned) throw new Exception("Não consegui devolver a barra do Windows. Tente de novo.");
            Clear(App.Id, Target, App.Title);
            if (settings) ClearData(App.Data);
        }

        public static int Install(List<string> args, string photo)
        {
            if (args.Contains("--silencioso"))
            {
                int r = 0; try { DoInstall(!args.Contains("--sem-atalho"), !args.Contains("--sem-inicio")); }
                catch (Exception e) { App.Log("instalar: " + e); Console.Error.WriteLine(e.Message); r = 1; }
                if (args.Contains("--reabrir"))
                {
                    // Deu certo ou nao, a pessoa volta a ter a dock: a nova ou a que ja estava.
                    try { if (File.Exists(Target) && Running(App.Id).Count == 0) Process.Start(new ProcessStartInfo(Target, "--atualizacao=" + (r == 0 ? "ok" : "falhou")) { WorkingDirectory = Dir, UseShellExecute = false }); } catch (Exception e) { App.Log("reabrir: " + e.Message); }
                    CleanSelf();
                }
                return r;
            }
            bool upgrade = File.Exists(Target), desk = !upgrade || File.Exists(DeskLink), start = !upgrade || AutoStart;
            string sub = "O Pomar coloca no Windows uma dock com os seus aplicativos e uma barra no topo da tela, com o que está tocando, som, rede, bateria e relógio. Funciona em todos os seus monitores." + (upgrade ? "\n\nSeus ajustes e aplicativos fixados continuam como estão." : "");
            return Show(upgrade ? "Atualizar " + App.Title : "Instalar " + App.Title, sub, upgrade ? "Atualizar" : "Instalar",
                Ui.Card(Ui.Row("Iniciar com o Windows", null, Ui.Switch(start, delegate(bool b) { start = b; })),
                        Ui.Row("Atalho na área de trabalho", null, Ui.Switch(desk, delegate(bool b) { desk = b; }))),
                "Instala só para o seu usuário, sem pedir administrador. A barra do Windows fica escondida enquanto o Pomar estiver aberto; dá para mudar nos ajustes.",
                delegate { DoInstall(desk, start); }, "Tudo pronto", "Na primeira vez, um tour rápido mostra o que dá para fazer.", "Abrir o Pomar",
                delegate { Process.Start(new ProcessStartInfo(Target) { WorkingDirectory = Dir, UseShellExecute = true }); }, App.Credit + "\n" + App.Notice, photo);
        }

        public static int Uninstall(List<string> args, string photo)
        {
            bool quiet = args.Contains("--silencioso");
            if (!args.Contains("--remover") && photo == null)
            {
                // Um programa aberto nao apaga a si mesmo: continua a partir de uma copia temporaria.
                string tmp = Path.Combine(Path.GetTempPath(), "Pomar-" + Guid.NewGuid().ToString("N")); Directory.CreateDirectory(tmp);
                string exe = Path.Combine(tmp, "Desinstalar.exe"); File.Copy(App.Exe, exe);
                Process.Start(new ProcessStartInfo(exe, "--remover --id=" + App.Id + (quiet ? " --silencioso" : "") + (args.Contains("--apagar-ajustes") ? " --apagar-ajustes" : "")) { UseShellExecute = false });
                return 0;
            }
            int code; bool wipe = false;
            if (quiet)
            {
                try { DoRemove(args.Contains("--apagar-ajustes")); code = 0; } catch (Exception e) { App.Log("remover: " + e); code = 1; }
            }
            else code = Show("Remover " + App.Title + "?", "A barra do Windows volta ao normal.", "Remover",
                Ui.Card(Ui.Row("Apagar também meus ajustes", "Tamanho, aparência e aplicativos fixados.", Ui.Switch(false, delegate(bool b) { wipe = b; }))), "",
                delegate { DoRemove(wipe); }, "Tudo certo", "O " + App.Title + " foi removido deste computador.", "Fechar", delegate { }, null, photo);
            if (photo == null) CleanSelf();
            return code;
        }

        /// <summary>Apaga a copia temporaria deste programa depois que ele fechar.</summary>
        static void CleanSelf()
        {
            string d = Path.GetDirectoryName(App.Exe);
            if (Path.GetFileName(d).StartsWith("Pomar-") && d.StartsWith(Path.GetTempPath().TrimEnd('\\'), StringComparison.OrdinalIgnoreCase))
                Process.Start(new ProcessStartInfo("cmd.exe", "/c ping -n 3 127.0.0.1 >nul & del \"" + App.Exe + "\" & rd \"" + d + "\"") { CreateNoWindow = true, UseShellExecute = false, WorkingDirectory = Path.GetTempPath() });
        }

        static int Show(string title, string sub, string go, Border options, string note, Action work, string doneT, string doneS, string open, Action after, string credit, string photo)
        {
            int code = 2;
            Application app = new Application(); Window w = new Window(); w.Title = title; w.Width = 460; w.SizeToContent = SizeToContent.Height;
            object v = Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize", "AppsUseLightTheme", 1);
            Ui.Theme(w, photo != null && photo.Contains("claro") || !(photo != null && photo.Contains("escuro")) && (!(v is int) || (int)v == 1));   // nas fotos de teste, o nome do arquivo escolhe o tema
            Grid g = new Grid(); StackPanel s = new StackPanel(); s.Margin = new Thickness(26, 34, 26, 24);
            FrameworkElement logo = new Ui.Pic(84); logo.HorizontalAlignment = HorizontalAlignment.Center; s.Children.Add(logo);
            TextBlock t = Ui.Text(title, 20, "Ink", true); t.TextAlignment = TextAlignment.Center; t.Margin = new Thickness(0, 12, 0, 4); s.Children.Add(t);
            TextBlock u = Ui.Text(sub, 13, "Sub", false); u.TextAlignment = TextAlignment.Center; u.Margin = new Thickness(0, 0, 0, 20); s.Children.Add(u);
            s.Children.Add(options);
            TextBlock n = Ui.Text(note, 11.5, "Sub", false); n.Margin = new Thickness(2, 0, 2, 16); if (note.Length > 0) s.Children.Add(n);
            Button b = null; bool done = false;
            Action finish = delegate { done = true; code = 0; t.Text = doneT; u.Text = doneS; options.Visibility = Visibility.Collapsed; n.Visibility = Visibility.Collapsed; ((TextBlock)b.Content).Text = open; };
            b = Ui.Button(go, true, delegate
            {
                if (done) { try { after(); } catch (Exception e) { App.Log("abrir: " + e.Message); } w.Close(); return; }
                b.IsEnabled = false; ((TextBlock)b.Content).Text = "Aguarde…"; options.IsEnabled = false;
                Thread th = new Thread(delegate()
                {
                    string err = null; try { work(); } catch (Exception e) { err = e.Message; App.Log("instalador: " + e); }
                    w.Dispatcher.BeginInvoke(new Action(delegate
                    {
                        b.IsEnabled = true;
                        if (err != null) { u.Text = err; ((TextBlock)b.Content).Text = "Tentar de novo"; options.IsEnabled = true; return; }
                        finish();
                    }));
                });
                th.SetApartmentState(ApartmentState.STA); th.IsBackground = true; th.Start();
            });
            b.Padding = new Thickness(14, 9, 14, 9); b.IsDefault = true; s.Children.Add(b);
            if (credit != null)
            {
                Border l = new Border { Height = 1, Margin = new Thickness(0, 18, 0, 12) }; l.SetResourceReference(Border.BackgroundProperty, "Line"); s.Children.Add(l);
                TextBlock c = Ui.Text(credit, 11.5, "Sub", false); c.TextAlignment = TextAlignment.Center; s.Children.Add(c);
            }
            Button x = Ui.Close(w); x.Margin = new Thickness(16, 16, 0, 0); g.Children.Add(s); g.Children.Add(x);
            Ui.Frame(w, g);
            if (photo != null && photo.Contains("pronto")) finish();
            if (photo != null) w.ContentRendered += delegate { Hub.Save((FrameworkElement)w.Content, photo, false); w.Close(); };
            app.Run(w);
            return code;
        }
    }
}
