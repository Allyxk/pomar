using System;
using System.Collections.Generic;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Markup;
using System.Windows.Media;

namespace Pomar
{
    /// <summary>Aparencia comum da tela de ajustes e do instalador.</summary>
    public static class Ui
    {
        const string Xaml = @"
<ResourceDictionary xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml'>
 <Style TargetType='TextBlock'><Setter Property='Foreground' Value='{DynamicResource Ink}'/><Setter Property='FontSize' Value='13'/></Style>
 <Style x:Key='Switch' TargetType='CheckBox'><Setter Property='Cursor' Value='Hand'/><Setter Property='VerticalAlignment' Value='Center'/><Setter Property='Template'><Setter.Value><ControlTemplate TargetType='CheckBox'>
  <Border x:Name='b' Width='40' Height='24' CornerRadius='12' Background='{DynamicResource Off}'><Ellipse x:Name='e' Width='20' Height='20' Fill='White' HorizontalAlignment='Left' Margin='2,0'/></Border>
  <ControlTemplate.Triggers><Trigger Property='IsChecked' Value='True'><Setter TargetName='b' Property='Background' Value='#34C759'/><Setter TargetName='e' Property='HorizontalAlignment' Value='Right'/></Trigger>
   <Trigger Property='IsKeyboardFocused' Value='True'><Setter TargetName='b' Property='BorderBrush' Value='#0A84FF'/><Setter TargetName='b' Property='BorderThickness' Value='2'/><Setter TargetName='e' Property='Margin' Value='0'/></Trigger></ControlTemplate.Triggers>
 </ControlTemplate></Setter.Value></Setter></Style>
 <Style TargetType='Slider'><Setter Property='IsMoveToPointEnabled' Value='True'/><Setter Property='VerticalAlignment' Value='Center'/><Setter Property='Template'><Setter.Value><ControlTemplate TargetType='Slider'>
  <Grid Height='24' Background='Transparent'><Border Height='4' CornerRadius='2' Background='{DynamicResource Off}'/>
   <Track x:Name='PART_Track'>
    <Track.DecreaseRepeatButton><RepeatButton Command='Slider.DecreaseLarge' Focusable='False'><RepeatButton.Template><ControlTemplate TargetType='RepeatButton'><Grid Background='Transparent'><Border Height='4' CornerRadius='2' Background='#0A84FF'/></Grid></ControlTemplate></RepeatButton.Template></RepeatButton></Track.DecreaseRepeatButton>
    <Track.IncreaseRepeatButton><RepeatButton Command='Slider.IncreaseLarge' Focusable='False'><RepeatButton.Template><ControlTemplate TargetType='RepeatButton'><Grid Background='Transparent'/></ControlTemplate></RepeatButton.Template></RepeatButton></Track.IncreaseRepeatButton>
    <Track.Thumb><Thumb><Thumb.Template><ControlTemplate TargetType='Thumb'><Ellipse x:Name='d' Width='18' Height='18' Fill='White' Stroke='#30000000' StrokeThickness='1'/><ControlTemplate.Triggers><DataTrigger Binding='{Binding IsKeyboardFocused, RelativeSource={RelativeSource AncestorType=Slider}}' Value='True'><Setter TargetName='d' Property='Stroke' Value='#0A84FF'/><Setter TargetName='d' Property='StrokeThickness' Value='3'/></DataTrigger></ControlTemplate.Triggers></ControlTemplate></Thumb.Template></Thumb></Track.Thumb>
   </Track></Grid></ControlTemplate></Setter.Value></Setter></Style>
 <Style x:Key='Seg' TargetType='RadioButton'><Setter Property='Cursor' Value='Hand'/><Setter Property='Template'><Setter.Value><ControlTemplate TargetType='RadioButton'>
  <Border x:Name='b' CornerRadius='6' Padding='9,2' BorderThickness='2' BorderBrush='Transparent' Background='Transparent'><ContentPresenter/></Border>
  <ControlTemplate.Triggers><Trigger Property='IsChecked' Value='True'><Setter TargetName='b' Property='Background' Value='{DynamicResource SegOn}'/></Trigger><Trigger Property='IsKeyboardFocused' Value='True'><Setter TargetName='b' Property='BorderBrush' Value='#0A84FF'/></Trigger></ControlTemplate.Triggers></ControlTemplate></Setter.Value></Setter></Style>
 <Style x:Key='Nav' TargetType='RadioButton'><Setter Property='Cursor' Value='Hand'/><Setter Property='Margin' Value='0,0,0,2'/><Setter Property='Template'><Setter.Value><ControlTemplate TargetType='RadioButton'>
  <Border x:Name='b' CornerRadius='7' Padding='6,4' BorderThickness='2' BorderBrush='Transparent' Background='Transparent'><ContentPresenter/></Border>
  <ControlTemplate.Triggers><Trigger Property='IsMouseOver' Value='True'><Setter TargetName='b' Property='Background' Value='{DynamicResource Line}'/></Trigger><Trigger Property='IsChecked' Value='True'><Setter TargetName='b' Property='Background' Value='#0A6CFF'/></Trigger><Trigger Property='IsKeyboardFocused' Value='True'><Setter TargetName='b' Property='BorderBrush' Value='#7FB8FF'/></Trigger></ControlTemplate.Triggers></ControlTemplate></Setter.Value></Setter></Style>
 <Style TargetType='Button'><Setter Property='Cursor' Value='Hand'/><Setter Property='Background' Value='{DynamicResource Btn}'/><Setter Property='Padding' Value='14,6'/><Setter Property='Template'><Setter.Value><ControlTemplate TargetType='Button'>
  <Grid><Border x:Name='b' CornerRadius='7' Padding='{TemplateBinding Padding}' Background='{TemplateBinding Background}'><ContentPresenter HorizontalAlignment='Center' VerticalAlignment='Center'/></Border><Border x:Name='f' CornerRadius='7' BorderThickness='2' BorderBrush='#7FB8FF' Visibility='Collapsed'/></Grid>
  <ControlTemplate.Triggers><Trigger Property='IsMouseOver' Value='True'><Setter TargetName='b' Property='Opacity' Value='0.82'/></Trigger><Trigger Property='IsEnabled' Value='False'><Setter TargetName='b' Property='Opacity' Value='0.35'/></Trigger><Trigger Property='IsKeyboardFocused' Value='True'><Setter TargetName='f' Property='Visibility' Value='Visible'/></Trigger></ControlTemplate.Triggers></ControlTemplate></Setter.Value></Setter></Style>
 <Style TargetType='ScrollBar'><Setter Property='Width' Value='8'/><Setter Property='Template'><Setter.Value><ControlTemplate TargetType='ScrollBar'><Track x:Name='PART_Track' IsDirectionReversed='True'><Track.Thumb><Thumb><Thumb.Template><ControlTemplate TargetType='Thumb'><Border CornerRadius='3' Margin='1' Background='{DynamicResource Off}'/></ControlTemplate></Thumb.Template></Thumb></Track.Thumb></Track></ControlTemplate></Setter.Value></Setter></Style>
</ResourceDictionary>";

        static Brush C(string s) { Brush b = (Brush)new BrushConverter().ConvertFromString(s); b.Freeze(); return b; }

        public static void Theme(FrameworkElement w, bool light)
        {
            if (w.Resources.MergedDictionaries.Count == 0) w.Resources.MergedDictionaries.Add((ResourceDictionary)XamlReader.Parse(Xaml));
            ResourceDictionary r = w.Resources;
            r["Bg"] = C(light ? "#F5F5F7" : "#1E1E21"); r["Side"] = C(light ? "#E9E9ED" : "#28282C"); r["Card"] = C(light ? "#FFFFFF" : "#2A2A2E");
            r["Line"] = C(light ? "#16000000" : "#16FFFFFF"); r["Edge"] = C(light ? "#30000000" : "#38FFFFFF");
            r["Ink"] = C(light ? "#1D1D1F" : "#F5F5F7"); r["Sub"] = C(light ? "#6E6E73" : "#A1A1A8");
            r["Off"] = C(light ? "#D1D1D6" : "#55555B"); r["Btn"] = C(light ? "#E3E3E8" : "#424248"); r["SegOn"] = C(light ? "#FFFFFF" : "#66666D");
        }

        public static TextBlock Text(string s, double size, string brush, bool bold)
        {
            TextBlock t = new TextBlock(); t.Text = s; t.FontSize = size; t.TextWrapping = TextWrapping.Wrap;
            if (bold) t.FontWeight = FontWeights.SemiBold;
            if (brush.StartsWith("#")) t.Foreground = C(brush); else t.SetResourceReference(TextBlock.ForegroundProperty, brush);
            return t;
        }

        public static Button Button(string s, bool primary, Action a)
        {
            Button b = new Button(); b.Content = Text(s, 13, primary ? "#FFFFFF" : "Ink", primary);
            if (primary) b.Background = C("#0A6CFF");
            b.Click += delegate { a(); };
            System.Windows.Automation.AutomationProperties.SetName(b, s);
            return b;
        }

        public static CheckBox Switch(bool on, Action<bool> set)
        {
            CheckBox c = new CheckBox(); c.IsChecked = on; c.SetResourceReference(FrameworkElement.StyleProperty, "Switch");
            c.Checked += delegate { set(true); }; c.Unchecked += delegate { set(false); };   // e nao Click: leitores de tela mudam a chave sem clicar
            return c;
        }

        /// <summary>Linha: titulo e explicacao a esquerda, controle a direita.</summary>
        public static FrameworkElement Row(string title, string sub, FrameworkElement right)
        {
            DockPanel p = new DockPanel(); p.Margin = new Thickness(14, 10, 14, 10); p.LastChildFill = true;
            DockPanel.SetDock(right, System.Windows.Controls.Dock.Right); right.Margin = new Thickness(16, 0, 0, 0); right.VerticalAlignment = VerticalAlignment.Center; p.Children.Add(right);
            System.Windows.Automation.AutomationProperties.SetName(right, title);
            StackPanel s = new StackPanel(); s.VerticalAlignment = VerticalAlignment.Center;
            s.Children.Add(Text(title, 13, "Ink", false));
            if (sub != null) { TextBlock t = Text(sub, 11.5, "Sub", false); t.Margin = new Thickness(0, 2, 0, 0); s.Children.Add(t); }
            p.Children.Add(s);
            return p;
        }

        public static Border Card(params FrameworkElement[] rows)
        {
            StackPanel s = new StackPanel();
            for (int i = 0; i < rows.Length; i++)
            {
                if (i > 0) { Border l = new Border(); l.Height = 1; l.Margin = new Thickness(14, 0, 0, 0); l.SetResourceReference(Border.BackgroundProperty, "Line"); s.Children.Add(l); }
                s.Children.Add(rows[i]);
            }
            Border b = new Border(); b.CornerRadius = new CornerRadius(10); b.Child = s; b.Margin = new Thickness(0, 0, 0, 14);
            b.SetResourceReference(Border.BackgroundProperty, "Card");
            return b;
        }

        public static Border Frame(Window w, UIElement content)
        {
            w.WindowStyle = WindowStyle.None; w.AllowsTransparency = true; w.Background = Brushes.Transparent; w.ResizeMode = ResizeMode.NoResize;
            w.WindowStartupLocation = WindowStartupLocation.CenterScreen; w.UseLayoutRounding = true; w.FontFamily = new FontFamily("Segoe UI Variable Text, Segoe UI");
            TextOptions.SetTextFormattingMode(w, TextFormattingMode.Display);
            Border b = new Border(); b.CornerRadius = new CornerRadius(13); b.BorderThickness = new Thickness(1); b.Child = content;
            b.SetResourceReference(Border.BackgroundProperty, "Bg"); b.SetResourceReference(Border.BorderBrushProperty, "Edge");
            w.Content = b;
            if (TopBar.Away) { w.WindowStartupLocation = WindowStartupLocation.Manual; w.Left = -9000; w.ShowActivated = false; }   // testes: fora da tela
            b.MouseLeftButtonDown += delegate(object o, MouseButtonEventArgs e) { if (e.GetPosition(b).Y < 48) try { w.DragMove(); } catch (InvalidOperationException) { } };
            w.PreviewKeyDown += delegate(object o, KeyEventArgs e) { if (e.Key == Key.Escape) w.Close(); };
            try { w.Icon = System.Windows.Interop.Imaging.CreateBitmapSourceFromHIcon(Native.OwnIcon(), Int32Rect.Empty, System.Windows.Media.Imaging.BitmapSizeOptions.FromEmptyOptions()); } catch { }
            return b;
        }

        /// <summary>Botao vermelho de fechar, no canto esquerdo.</summary>
        public static Button Close(Window w)
        {
            Button b = new Button(); b.Padding = new Thickness(0); b.Width = b.Height = 14; b.Background = C("#FF5F57"); b.Content = Text("×", 11, "#99000000", true);
            b.ToolTip = "Fechar"; b.HorizontalAlignment = HorizontalAlignment.Left; b.VerticalAlignment = VerticalAlignment.Top;
            b.Click += delegate { w.Close(); };
            System.Windows.Automation.AutomationProperties.SetName(b, "Fechar");
            return b;
        }

        public class Pic : FrameworkElement
        {
            readonly Visual v; public Pic(double s) { Width = Height = s; v = Logo.Draw(s); AddVisualChild(v); }
            protected override int VisualChildrenCount { get { return 1; } }
            protected override Visual GetVisualChild(int i) { return v; }
        }
    }

    public class Settings : Window
    {
        readonly StackPanel body = new StackPanel(); readonly StackPanel nav = new StackPanel(); readonly TextBlock head;
        int tab; Config cfg { get { return Hub.I.Cfg; } }
        static readonly string[] Names = { "Aparência", "Barra superior", "Comportamento", "Aplicativos", "Sobre" };
        static readonly string[] Glyphs = { "\uE790", "\uE90E", "\uE713", "\uE71D", "\uE946" };
        static readonly string[] Tones = { "#0A84FF", "#BF5AF2", "#8E8E93", "#FF9F0A", "#30B158" };

        public Settings()
        {
            Title = "Ajustes do " + App.Title; Width = 740; Height = 560;
            Ui.Theme(this, Hub.I.Light);
            Grid g = new Grid(); g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(196) }); g.ColumnDefinitions.Add(new ColumnDefinition());
            Border side = new Border(); side.CornerRadius = new CornerRadius(12, 0, 0, 12); side.SetResourceReference(Border.BackgroundProperty, "Side");
            Grid sg = new Grid(); Button x = Ui.Close(this); x.Margin = new Thickness(16, 16, 0, 0); nav.Margin = new Thickness(10, 48, 10, 10);
            sg.Children.Add(nav); sg.Children.Add(x); side.Child = sg; g.Children.Add(side);
            for (int i = 0; i < Names.Length; i++)
            {
                int n = i; RadioButton r = new RadioButton(); r.GroupName = "nav"; r.SetResourceReference(StyleProperty, "Nav");
                StackPanel p = new StackPanel(); p.Orientation = Orientation.Horizontal;
                Border ic = new Border(); ic.Width = ic.Height = 22; ic.CornerRadius = new CornerRadius(6); ic.Background = (Brush)new BrushConverter().ConvertFromString(Tones[i]);
                TextBlock gl = Ui.Text(Glyphs[i], 12, "#FFFFFF", false); gl.FontFamily = new FontFamily("Segoe Fluent Icons, Segoe MDL2 Assets"); gl.HorizontalAlignment = HorizontalAlignment.Center; gl.VerticalAlignment = VerticalAlignment.Center; ic.Child = gl;
                TextBlock t = Ui.Text(Names[i], 13, "Ink", false); t.Margin = new Thickness(9, 0, 0, 0); t.VerticalAlignment = VerticalAlignment.Center;
                p.Children.Add(ic); p.Children.Add(t); r.Content = p; System.Windows.Automation.AutomationProperties.SetName(r, Names[i]);
                r.Checked += delegate { t.Foreground = Brushes.White; tab = n; picking = false; Refresh(); };
                r.Unchecked += delegate { t.SetResourceReference(TextBlock.ForegroundProperty, "Ink"); };
                r.Click += delegate { if (picking) { picking = false; Refresh(); } };
                nav.Children.Add(r);
            }
            DockPanel right = new DockPanel(); Grid.SetColumn(right, 1);
            head = Ui.Text("", 16, "Ink", true); head.Margin = new Thickness(22, 14, 20, 12); DockPanel.SetDock(head, System.Windows.Controls.Dock.Top); right.Children.Add(head);
            ScrollViewer sv = new ScrollViewer(); sv.VerticalScrollBarVisibility = ScrollBarVisibility.Auto; body.Margin = new Thickness(20, 0, 14, 8); sv.Content = body; right.Children.Add(sv);
            g.Children.Add(right);
            // Antes da moldura: na lista de aplicativos, Esc volta uma tela em vez de fechar.
            PreviewKeyDown += delegate(object o, KeyEventArgs e) { if (e.Key == Key.Escape && picking) { e.Handled = true; Back(); } };
            Ui.Frame(this, g);
            ((RadioButton)nav.Children[0]).IsChecked = true;
        }

        public void Refresh()
        {
            Ui.Theme(this, Hub.I.Light); head.Text = picking ? "Adicionar aplicativo" : Names[tab]; body.Children.Clear();
            if (tab == 0) Look(); else if (tab == 1) TopItems(); else if (tab == 2) Behavior(); else if (tab == 3 && picking) Picker(); else if (tab == 3) Apps(); else About();
        }

        void Add(FrameworkElement e) { body.Children.Add(e); }
        public void ShowUpdates() { if (tab == 4) Refresh(); }
        void Set(Action a) { a(); Hub.I.Changed(); }
        FrameworkElement Toggle(string t, string s, bool v, Action<bool> set) { return Ui.Row(t, s, Ui.Switch(v, delegate(bool b) { Set(delegate { set(b); }); })); }

        /// <summary>Apaga uma linha que no momento nao tem efeito.</summary>
        static FrameworkElement Dim(FrameworkElement e, bool on) { e.IsEnabled = on; e.Opacity = on ? 1 : 0.4; return e; }

        FrameworkElement Slide(string title, string sub, double min, double max, double val, Func<double, string> show, Action<double> set)
        {
            StackPanel p = new StackPanel(); p.Orientation = Orientation.Horizontal;
            Slider s = new Slider(); s.Width = 190; s.Minimum = min; s.Maximum = max; s.Value = val; s.SmallChange = (max - min) / 40; s.LargeChange = (max - min) / 10;
            System.Windows.Automation.AutomationProperties.SetName(s, title);
            TextBlock t = Ui.Text(show(val), 12, "Sub", false); t.Width = 44; t.TextAlignment = TextAlignment.Right; t.VerticalAlignment = VerticalAlignment.Center;
            s.ValueChanged += delegate { t.Text = show(s.Value); Set(delegate { set(s.Value); }); };
            p.Children.Add(s); p.Children.Add(t);
            return Ui.Row(title, sub, p);
        }

        FrameworkElement Choice(string title, string sub, string[] ids, string[] names, string val, Action<string> set)
        {
            StackPanel p = new StackPanel(); p.Orientation = Orientation.Horizontal;
            for (int i = 0; i < ids.Length; i++)
            {
                string id = ids[i]; RadioButton r = new RadioButton(); r.GroupName = title; r.SetResourceReference(StyleProperty, "Seg"); r.Content = Ui.Text(names[i], 12.5, "Ink", false);
                System.Windows.Automation.AutomationProperties.SetName(r, names[i]);
                r.IsChecked = id == val; r.Click += delegate { Set(delegate { set(id); }); Ui.Theme(this, Hub.I.Light); }; p.Children.Add(r);
            }
            Border b = new Border(); b.CornerRadius = new CornerRadius(8); b.Padding = new Thickness(2); b.VerticalAlignment = VerticalAlignment.Center; b.SetResourceReference(Border.BackgroundProperty, "Btn"); b.Child = p;
            return Ui.Row(title, sub, b);
        }

        void Look()
        {
            FrameworkElement zoom = Dim(Slide("Intensidade da ampliação", null, 1.15, 2.3, cfg.Zoom, delegate(double v) { return Math.Round(v * 100) + "%"; }, delegate(double v) { cfg.Zoom = Math.Round(v, 2); }), cfg.Magnify);
            Add(Ui.Card(
                Slide("Tamanho", "Num monitor estreito, os ícones encolhem até caber.", 30, 80, cfg.Icon, delegate(double v) { return Math.Round(v) + " px"; }, delegate(double v) { cfg.Icon = Math.Round(v); }),
                Toggle("Ampliar ao passar o mouse", null, cfg.Magnify, delegate(bool b) { cfg.Magnify = b; Dim(zoom, b); }),
                zoom));
            Add(Ui.Card(
                Choice("Tema", null, new[] { "auto", "claro", "escuro" }, new[] { "Automático", "Claro", "Escuro" }, cfg.Theme, delegate(string v) { cfg.Theme = v; }),
                Slide("Opacidade do vidro", "Mais baixo deixa o papel de parede aparecer mais.", 0.05, 0.95, cfg.Tint, delegate(double v) { return Math.Round(v * 100) + "%"; }, delegate(double v) { cfg.Tint = Math.Round(v, 2); }),
                Toggle("Mostrar o nome dos aplicativos", null, cfg.Labels, delegate(bool b) { cfg.Labels = b; })));
        }

        void TopItems()
        {
            FrameworkElement items = null;
            Add(Ui.Card(Toggle("Mostrar a barra superior", "Fica no topo de cada monitor que tem a dock. As janelas maximizadas começam abaixo dela.", cfg.TopBar, delegate(bool b) { cfg.TopBar = b; Dim(items, b); })));
            Add(items = Dim(Ui.Card(
                Toggle("Nome do aplicativo em uso", null, cfg.TopApp, delegate(bool b) { cfg.TopApp = b; }),
                Toggle("Ícones dos programas", "Os que ficam perto do relógio do Windows, como Discord e Steam. A seta na barra recolhe todos.", cfg.TopTray, delegate(bool b) { cfg.TopTray = b; }),
                Toggle("Música e vídeo", "O que está tocando no Spotify, no navegador ou em outro programa, com os botões de voltar, pausar e avançar.", cfg.TopSong, delegate(bool b) { cfg.TopSong = b; }),
                Toggle("Som", "Role o mouse sobre o ícone para mudar o volume.", cfg.TopVolume, delegate(bool b) { cfg.TopVolume = b; }),
                Toggle("Rede", null, cfg.TopNet, delegate(bool b) { cfg.TopNet = b; }),
                Toggle("Bluetooth", null, cfg.TopBlue, delegate(bool b) { cfg.TopBlue = b; }),
                Toggle("Bateria dos aparelhos", "Fone, mouse, teclado e controle sem fio, quando o aparelho informa a bateria. Cada um aparece na barra com a sua porcentagem.", cfg.TopEar, delegate(bool b) { cfg.TopEar = b; }),
                Toggle("Controle de PS4 por Bluetooth", "Para ler a bateria, muda o modo do controle até ele ser desligado. Alguns jogos podem deixar de reconhecê-lo; nesse caso, desligue aqui e reconecte o controle.", cfg.Ps4, delegate(bool b) { cfg.Ps4 = b; }),
                Toggle("Bateria do computador", Hub.I.Sense.Now.Battery < 0 ? "Este computador não tem bateria, então nada aparece." : null, cfg.TopBattery, delegate(bool b) { cfg.TopBattery = b; }),
                Toggle("Data ao lado da hora", null, cfg.TopDate, delegate(bool b) { cfg.TopDate = b; })), cfg.TopBar));
        }

        void Behavior()
        {
            Add(Ui.Card(
                Toggle("Mostrar em todos os monitores", "Desligado, a dock e a barra superior ficam só no monitor principal.", cfg.AllMonitors, delegate(bool b) { cfg.AllMonitors = b; Hub.I.Post(Hub.I.SyncMonitors); }),
                Choice("Ocultar a dock", "“Com janelas” esconde só quando uma janela chega até ela. Para revelar, leve o mouse à borda de baixo.", new[] { "nunca", "auto", "sempre" }, new[] { "Nunca", "Com janelas", "Sempre" }, cfg.Hide, delegate(string v) { cfg.Hide = v; })));
            Add(Ui.Card(
                Toggle("Esconder a barra do Windows", "A barra volta ao fechar a dock.", cfg.HideBar, delegate(bool b) { cfg.HideBar = b; }),
                Ui.Row("Iniciar com o Windows", null, Ui.Switch(Setup.AutoStart, delegate(bool b) { Setup.AutoStart = b; }))));
        }

        void Apps()
        {
            List<FrameworkElement> rows = new List<FrameworkElement>();
            for (int i = 0; i < cfg.Pins.Count; i++)
            {
                int n = i; string path = cfg.Pins[i];
                DockPanel p = new DockPanel(); p.Margin = new Thickness(12, 6, 10, 6);
                string name = App.IsExplorerLink(path) ? "Explorador de Arquivos" : Path.GetFileNameWithoutExtension(path);
                StackPanel bs = new StackPanel(); bs.Orientation = Orientation.Horizontal; DockPanel.SetDock(bs, System.Windows.Controls.Dock.Right);
                bs.Children.Add(Small("\uE70E", "Subir " + name, n > 0, delegate { Move(n, -1); }));
                bs.Children.Add(Small("\uE70D", "Descer " + name, n < cfg.Pins.Count - 1, delegate { Move(n, 1); }));
                bs.Children.Add(Small("\uE711", "Remover " + name, true, delegate { Set(delegate { cfg.Pins.RemoveAt(n); }); Refresh(); }));
                p.Children.Add(bs);
                Image im = new Image(); im.Width = im.Height = 30; DockPanel.SetDock(im, System.Windows.Controls.Dock.Left); p.Children.Add(im);
                Hub.I.GetArt(path, new[] { (int)Math.Round(30 * VisualTreeHelper.GetDpi(this).DpiScaleX) }, false, delegate(System.Windows.Media.Imaging.BitmapSource[] a) { if (a != null) im.Source = a[0]; });
                TextBlock t = Line(name); p.Children.Add(t);
                if (path.StartsWith("shell:", StringComparison.OrdinalIgnoreCase)) Hub.I.Shell.Add(delegate { string s = Native.DisplayName(path); if (s != null) Hub.I.Post(delegate { t.Text = s; }); });
                else if (!File.Exists(path)) { t.Text = name + " (atalho não encontrado)"; t.SetResourceReference(TextBlock.ForegroundProperty, "Sub"); }
                rows.Add(p);
            }
            if (rows.Count == 0) rows.Add(Ui.Row("Nenhum aplicativo fixado", "Adicione um aqui, ou use o botão direito num app aberto na dock.", new Border()));
            Button add = Ui.Button("Adicionar aplicativo…", true, delegate { picking = true; query = ""; Refresh(); }); add.HorizontalAlignment = HorizontalAlignment.Left; add.Margin = new Thickness(0, 0, 0, 14); Add(add);
            Add(Ui.Card(rows.ToArray()));
            TextBlock tip = Ui.Text("Dá para arrastar os ícones na própria dock: para os lados muda a ordem, para cima remove.", 11.5, "Sub", false); tip.Margin = new Thickness(4, -6, 4, 14); Add(tip);
            Add(Ui.Card(
                Toggle("Pasta Downloads", null, cfg.Downloads, delegate(bool b) { cfg.Downloads = b; }),
                Toggle("Lixeira", null, cfg.Trash, delegate(bool b) { cfg.Trash = b; })));
        }

        Button Small(string glyph, string name, bool on, Action a)
        {
            Button b = Ui.Button(glyph, false, a); ((TextBlock)b.Content).FontFamily = new FontFamily("Segoe Fluent Icons, Segoe MDL2 Assets"); ((TextBlock)b.Content).FontSize = 10;
            b.Padding = new Thickness(8, 6, 8, 6); b.Margin = new Thickness(5, 0, 0, 0); b.IsEnabled = on; b.ToolTip = name; System.Windows.Automation.AutomationProperties.SetName(b, name);
            return b;
        }

        void Move(int n, int by) { Set(delegate { string p = cfg.Pins[n]; cfg.Pins.RemoveAt(n); cfg.Pins.Insert(n + by, p); }); Refresh(); }

        void AddApp()
        {
            Microsoft.Win32.OpenFileDialog d = new Microsoft.Win32.OpenFileDialog(); d.Title = "Escolha um aplicativo ou atalho"; d.Filter = "Aplicativos e atalhos|*.lnk;*.exe"; d.DereferenceLinks = false;
            d.InitialDirectory = Environment.GetFolderPath(Environment.SpecialFolder.CommonPrograms);
            if (d.ShowDialog(this) != true) return;
            Pin(d.FileName); Back();
        }

        void Pin(string launch) { string p = Config.Keep(launch); if (!Has(p)) Set(delegate { cfg.Pins.Add(p); }); }
        bool Has(string p) { return cfg.Pins.Exists(delegate(string q) { return string.Equals(q, p, StringComparison.OrdinalIgnoreCase); }); }
        // Um atalho fixado e uma copia: compara pelo nome do arquivo.
        bool Pinned(string launch) { return Has(launch) || (launch.EndsWith(".lnk", StringComparison.OrdinalIgnoreCase) && cfg.Pins.Exists(delegate(string q) { return string.Equals(Path.GetFileName(q), Path.GetFileName(launch), StringComparison.OrdinalIgnoreCase); })); }

        static TextBlock Line(string s)
        {
            TextBlock t = Ui.Text(s, 13, "Ink", false); t.Margin = new Thickness(10, 0, 0, 0); t.VerticalAlignment = VerticalAlignment.Center; t.TextTrimming = TextTrimming.CharacterEllipsis; t.TextWrapping = TextWrapping.NoWrap;
            return t;
        }

        // ---------- lista de aplicativos instalados ----------
        const int Most = 40;
        bool picking; string query = ""; List<KeyValuePair<string, string>> installed;   // nome e como abrir
        readonly Dictionary<string, ImageSource> icons = new Dictionary<string, ImageSource>();

        void Back() { picking = false; installed = null; Refresh(); }

        void Picker()
        {
            DockPanel top = new DockPanel(); top.Margin = new Thickness(0, 0, 0, 12);
            Button back = Ui.Button("Voltar", false, Back); DockPanel.SetDock(back, System.Windows.Controls.Dock.Left); back.Margin = new Thickness(0, 0, 8, 0); top.Children.Add(back);
            Button file = Ui.Button("Escolher arquivo…", false, AddApp); DockPanel.SetDock(file, System.Windows.Controls.Dock.Right); file.Margin = new Thickness(8, 0, 0, 0); top.Children.Add(file);
            TextBox box = new TextBox(); box.Text = query; box.FontSize = 13; box.BorderThickness = new Thickness(0); box.Background = Brushes.Transparent; box.VerticalContentAlignment = VerticalAlignment.Center; box.Padding = new Thickness(8, 5, 8, 5);
            box.SetResourceReference(ForegroundProperty, "Ink"); box.SetResourceReference(TextBox.CaretBrushProperty, "Ink"); System.Windows.Automation.AutomationProperties.SetName(box, "Buscar aplicativo");
            TextBlock hint = Ui.Text("Buscar aplicativo", 13, "Sub", false); hint.Margin = new Thickness(11, 0, 0, 0); hint.VerticalAlignment = VerticalAlignment.Center; hint.IsHitTestVisible = false; hint.Visibility = query.Length > 0 ? Visibility.Collapsed : Visibility.Visible;
            Grid bg = new Grid(); bg.Children.Add(hint); bg.Children.Add(box);
            Border b = new Border(); b.CornerRadius = new CornerRadius(7); b.BorderThickness = new Thickness(1); b.SetResourceReference(Border.BackgroundProperty, "Card"); b.SetResourceReference(Border.BorderBrushProperty, "Edge"); b.Child = bg; top.Children.Add(b); Add(top);
            StackPanel list = new StackPanel(); Add(list);
            box.TextChanged += delegate { query = box.Text; hint.Visibility = query.Length > 0 ? Visibility.Collapsed : Visibility.Visible; Fill(list); };
            if (installed != null) Fill(list);
            else
            {
                list.Children.Add(Ui.Card(Ui.Row("Procurando os aplicativos…", null, new Border())));
                Hub.I.Shell.Add(delegate { List<KeyValuePair<string, string>> l = Config.InstalledApps(); Hub.I.Post(delegate { installed = l; if (picking) Fill(list); }); });
            }
            Dispatcher.BeginInvoke(new Action(delegate { box.Focus(); box.CaretIndex = box.Text.Length; }), System.Windows.Threading.DispatcherPriority.Input);
        }

        void Fill(StackPanel list)
        {
            if (installed == null) return;
            list.Children.Clear(); List<FrameworkElement> rows = new List<FrameworkElement>(); int found = 0;
            System.Globalization.CompareInfo c = System.Globalization.CultureInfo.CurrentCulture.CompareInfo; string q = query.Trim();
            foreach (KeyValuePair<string, string> a in installed)
            {
                // Sem diferenciar acento nem maiuscula.
                if (q.Length > 0 && c.IndexOf(a.Key, q, System.Globalization.CompareOptions.IgnoreCase | System.Globalization.CompareOptions.IgnoreNonSpace) < 0) continue;
                if (++found > Most) continue;
                string name = a.Key, launch = a.Value; bool on = Pinned(launch);
                DockPanel p = new DockPanel(); p.Margin = new Thickness(12, 5, 10, 5);
                Button add = null; add = Ui.Button(on ? "Na dock" : "Adicionar", false, delegate { Pin(launch); ((TextBlock)add.Content).Text = "Na dock"; add.IsEnabled = false; });
                add.IsEnabled = !on; System.Windows.Automation.AutomationProperties.SetName(add, "Adicionar " + name); DockPanel.SetDock(add, System.Windows.Controls.Dock.Right); p.Children.Add(add);
                Image im = new Image(); im.Width = im.Height = 26; DockPanel.SetDock(im, System.Windows.Controls.Dock.Left); p.Children.Add(im);
                ImageSource s;
                if (icons.TryGetValue(launch, out s)) im.Source = s;
                else Hub.I.GetArt(launch, new[] { (int)Math.Round(26 * VisualTreeHelper.GetDpi(this).DpiScaleX) }, false, delegate(System.Windows.Media.Imaging.BitmapSource[] x) { if (x != null) im.Source = icons[launch] = x[0]; });
                p.Children.Add(Line(name)); rows.Add(p);
            }
            if (rows.Count == 0) rows.Add(Ui.Row("Nada encontrado", "Tente outro nome ou use “Escolher arquivo…”.", new Border()));
            list.Children.Add(Ui.Card(rows.ToArray()));
            if (found > Most) { TextBlock t = Ui.Text("Mostrando " + Most + " de " + found + ". Digite para encontrar os outros.", 11.5, "Sub", false); t.Margin = new Thickness(4, -6, 4, 14); list.Children.Add(t); }
        }

        void About()
        {
            StackPanel s = new StackPanel(); s.Margin = new Thickness(0, 16, 0, 20);
            FrameworkElement l = new Ui.Pic(92); l.HorizontalAlignment = HorizontalAlignment.Center; s.Children.Add(l);
            TextBlock a = Ui.Text(App.Title, 20, "Ink", true); a.TextAlignment = TextAlignment.Center; a.Margin = new Thickness(0, 10, 0, 2); s.Children.Add(a);
            TextBlock v = Ui.Text("Versão " + App.Version, 12, "Sub", false); v.TextAlignment = TextAlignment.Center; s.Children.Add(v);
            Add(s);
            if (Update.On)
            {
                bool found = Update.New != null;
                Add(Ui.Card(
                    Ui.Row(found ? "Versão " + Update.New + " disponível" : "Atualizações", Update.Say, found ? Ui.Button("Atualizar", true, Update.Install) : Ui.Button("Procurar agora", false, Update.Look)),
                    Toggle("Procurar sozinho", "Pergunta ao GitHub ao abrir e uma vez por dia. Nada é instalado sem o seu clique.", cfg.Updates, delegate(bool b) { cfg.Updates = b; })));
            }
            // Dois cliques, para nao perder os ajustes sem querer.
            bool sure = false; Button reset = null; System.Windows.Threading.DispatcherTimer calm = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromSeconds(4) };
            reset = Ui.Button("Restaurar", false, delegate
            {
                calm.Stop(); if (sure) { Hub.I.ResetSettings(); return; }
                sure = true; ((TextBlock)reset.Content).Text = "Confirmar"; calm.Start();
            });
            calm.Tick += delegate { calm.Stop(); sure = false; ((TextBlock)reset.Content).Text = "Restaurar"; };
            Add(Ui.Card(
                Ui.Row("Conhecer o Pomar", "O tour com o que dá para fazer.", Ui.Button("Ver o tour", false, Hub.I.OpenTour)),
                Ui.Row("Restaurar o padrão", "Volta aparência, barra superior e comportamento. Os aplicativos fixados continuam.", reset),
                Ui.Row("Pasta dos ajustes", "Ajustes, atalhos fixados e registro de erros.", Ui.Button("Abrir", false, delegate { System.Diagnostics.Process.Start("explorer.exe", "\"" + App.Data.TrimEnd('\\') + "\""); })),
                Ui.Row("Fechar o Pomar", "A barra do Windows volta ao lugar.", Ui.Button("Fechar", false, delegate { Hub.I.Quit(); }))));
            TextBlock c = Ui.Text(App.Credit + "\n" + App.Notice, 11.5, "Sub", false); c.TextAlignment = TextAlignment.Center; c.Margin = new Thickness(4, 0, 4, 14); Add(c);
        }

        /// <summary>Teste: aciona um controle pelo nome, como "Som", "Tamanho:60", "aba:3" ou "busca:texto".</summary>
        public void Test(string v)
        {
            string[] a = v.Split(':');
            if (a[0] == "aba") { ((RadioButton)nav.Children[int.Parse(a[1])]).IsChecked = true; return; }
            if (a[0] == "foto") { Hub.Save((FrameworkElement)Content, v.Substring(5), false); return; }
            FrameworkElement e = Seek(this, a[0] == "busca" ? "Buscar aplicativo" : a[0]);
            string r = e == null ? "nao achei" : !e.IsEnabled ? "apagado" : "ok";
            if (r == "ok")
            {
                if (e is TextBox) ((TextBox)e).Text = a[1]; else if (e is Slider) ((Slider)e).Value = double.Parse(a[1], System.Globalization.CultureInfo.InvariantCulture);
                else { ToggleButton t = e as ToggleButton; if (t != null) t.IsChecked = t is RadioButton || t.IsChecked != true; e.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent)); }
            }
            App.Log("ajuste " + v + ": " + r + (installed == null ? "" : ", lista " + installed.Count));
        }

        static FrameworkElement Seek(DependencyObject o, string name)
        {
            for (int i = 0; i < VisualTreeHelper.GetChildrenCount(o); i++)
            {
                DependencyObject c = VisualTreeHelper.GetChild(o, i); FrameworkElement f = c as Control;
                if (f != null && System.Windows.Automation.AutomationProperties.GetName(f) == name) return f;
                f = Seek(c, name); if (f != null) return f;
            }
            return null;
        }

        public void Snap(string dir)
        {
            for (int i = 0; i < Names.Length; i++)
            {
                ((RadioButton)nav.Children[i]).IsChecked = true;
                System.Windows.Threading.DispatcherFrame f = new System.Windows.Threading.DispatcherFrame();
                System.Windows.Threading.DispatcherTimer t = new System.Windows.Threading.DispatcherTimer(); t.Interval = TimeSpan.FromMilliseconds(500);
                t.Tick += delegate { t.Stop(); f.Continue = false; }; t.Start(); System.Windows.Threading.Dispatcher.PushFrame(f);
                Hub.Save((FrameworkElement)Content, dir + "\\ajustes" + i + ".png", false);
            }
        }
    }
}
