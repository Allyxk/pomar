using System;
using System.IO;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;

namespace Pomar
{
    /// <summary>Boas-vindas: um print e poucas linhas por pagina. Abre sozinho so na primeira vez.</summary>
    public class Tour : Window
    {
        class Page { public string Pic, Title, Text; public string[] Tips; }   // Tips: icone e frase, em pares

        static readonly Page[] Pages =
        {
            new Page { Pic = "visao-geral", Title = "Boas-vindas ao Pomar", Text = "Seus aplicativos ficam na dock, embaixo. O que está acontecendo no computador fica na barra, em cima. Em um minuto você conhece os dois.", Tips = new string[0] },
            new Page { Pic = "dock", Title = "A dock", Tips = new[] {
                "\uE8B0", "Clique para abrir um aplicativo e clique de novo para minimizar. Com várias janelas, cada clique passa para a próxima. O ponto embaixo do ícone mostra o que está aberto.",
                "\uE7C2", "Arraste para os lados para mudar a ordem, ou para cima para tirar da dock.",
                "\uE718", "Para fixar um aplicativo aberto, clique nele com o botão direito e escolha “Manter na dock”." } },
            new Page { Pic = "barra-superior", Title = "A barra superior", Tips = new[] {
                "\uE787", "Clique na hora para ver o calendário. Som, rede e bateria também abrem um painel.",
                "\uE767", "Role o mouse sobre o ícone de som para mudar o volume.",
                "\uE76C", "Programas que ficam em segundo plano, como Discord e Steam, também aparecem aqui. A seta recolhe todos." } },
            new Page { Pic = "musica", Title = "Música e vídeo", Tips = new[] {
                "\uE8D6", "O que toca no Spotify, no navegador ou em outro programa aparece no meio da barra.",
                "\uE769", "Volte, pause e avance sem trocar de janela. Um botão apagado indica que o programa não permite aquela ação.",
                "\uE8B9", "Clique no nome para ver a capa e o artista." } },
            new Page { Pic = "conexoes", Title = "Bluetooth e baterias", Tips = new[] {
                "\uE702", "Clique no ícone de Bluetooth para ver os aparelhos conectados.",
                "\uE7F6", "A bateria aparece quando o aparelho a informa: por Bluetooth, ou pelo adaptador USB nos Logitech compatíveis e no headset Havit H2015 Pro.",
                "\uE962", "Na barra cabem o fone e o aparelho com menos carga. Clique na porcentagem para ver todos." } },
            new Page { Pic = "ajustes", Title = "Do seu jeito", Tips = new[] {
                "\uE713", "Clique na árvore, no canto da barra superior, ou com o botão direito num espaço vazio da dock, e escolha “Ajustes da dock…”.",
                "\uE790", "Mude o tamanho, a ampliação, o tema e os monitores. Cada item da barra superior pode ser desligado.",
                "\uE946", "Este tour fica guardado em Ajustes > Sobre." } },
            new Page { Pic = "menu", Title = "E a barra do Windows?", Tips = new[] {
                "\uED1A", "Ela fica escondida enquanto o Pomar está aberto e volta quando você fecha o Pomar.",
                "\uE74A", "Quando uma janela chega até a dock, a dock se esconde. Leve o mouse à borda de baixo da tela para ela voltar.",
                "\uE8BB", "Para mostrar a barra do Windows ou sair, use o menu do botão direito num espaço vazio da dock." } },
        };

        readonly Image pic = new Image { Width = 640, Height = 300, Stretch = Stretch.UniformToFill };
        readonly StackPanel body = new StackPanel { Margin = new Thickness(32, 18, 32, 0) }, dots = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
        readonly Button back, next, skip; int at;

        public Tour()
        {
            Title = "Conhecer o " + App.Title; Width = 642; Height = 560; Ui.Theme(this, Hub.I.Light);
            Grid g = new Grid(); g.RowDefinitions.Add(new RowDefinition { Height = new GridLength(300) }); g.RowDefinitions.Add(new RowDefinition()); g.RowDefinitions.Add(new RowDefinition { Height = new GridLength(62) });
            RenderOptions.SetBitmapScalingMode(pic, BitmapScalingMode.HighQuality);
            // Cantos de cima arredondados como a janela; os de baixo passam do corte.
            pic.Clip = new RectangleGeometry(new Rect(0, 0, 640, 320), 12, 12); g.Children.Add(pic);
            Button x = Ui.Close(this); x.Margin = new Thickness(16, 16, 0, 0); g.Children.Add(x);
            Grid.SetRow(body, 1); g.Children.Add(body);

            Grid foot = new Grid { Margin = new Thickness(24, 0, 24, 18) }; Grid.SetRow(foot, 2);
            skip = Ui.Button("Pular", false, Close); skip.HorizontalAlignment = HorizontalAlignment.Left; skip.VerticalAlignment = VerticalAlignment.Center;
            StackPanel r = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Center };
            back = Ui.Button("Voltar", false, delegate { Go(at - 1); }); back.Margin = new Thickness(0, 0, 8, 0);
            next = Ui.Button("Próximo", true, delegate { if (at == Pages.Length - 1) Close(); else Go(at + 1); }); next.MinWidth = 96; next.IsDefault = true;
            r.Children.Add(back); r.Children.Add(next); foot.Children.Add(skip); foot.Children.Add(dots); foot.Children.Add(r); g.Children.Add(foot);
            for (int i = 0; i < Pages.Length; i++) dots.Children.Add(new Ellipse { Width = 7, Height = 7, Margin = new Thickness(4, 0, 4, 0) });

            PreviewKeyDown += delegate(object o, KeyEventArgs e) { if (e.Key == Key.Right && at < Pages.Length - 1) Go(at + 1); else if (e.Key == Key.Left && at > 0) Go(at - 1); else return; e.Handled = true; };
            Ui.Frame(this, g); Go(0);
        }

        static BitmapSource Load(string name)
        {
            using (Stream s = Assembly.GetExecutingAssembly().GetManifestResourceStream(name + ".png"))
            {
                if (s == null) { App.Log("tour sem imagem: " + name); return null; }
                BitmapImage b = new BitmapImage(); b.BeginInit(); b.CacheOption = BitmapCacheOption.OnLoad; b.StreamSource = s; b.EndInit(); b.Freeze(); return b;
            }
        }

        void Go(int n)
        {
            at = n; Page p = Pages[n]; pic.Source = Load(p.Pic); System.Windows.Automation.AutomationProperties.SetName(pic, p.Title);
            body.Children.Clear();
            TextBlock t = Ui.Text(p.Title, 20, "Ink", true); t.Margin = new Thickness(0, 0, 0, 10); body.Children.Add(t);
            if (p.Text != null) { TextBlock u = Ui.Text(p.Text, 13.5, "Sub", false); u.LineHeight = 20; body.Children.Add(u); }
            for (int i = 0; i < p.Tips.Length; i += 2)
            {
                DockPanel d = new DockPanel { Margin = new Thickness(0, 0, 0, 9) };
                TextBlock g = Ui.Text(p.Tips[i], 15, "#0A84FF", false); g.FontFamily = new FontFamily("Segoe Fluent Icons, Segoe MDL2 Assets"); g.Width = 28; g.Margin = new Thickness(0, 1, 0, 0);
                d.Children.Add(g); d.Children.Add(Ui.Text(p.Tips[i + 1], 13, "Ink", false)); body.Children.Add(d);
            }
            for (int i = 0; i < dots.Children.Count; i++) ((Ellipse)dots.Children[i]).SetResourceReference(Shape.FillProperty, i == n ? "Ink" : "Off");
            bool last = n == Pages.Length - 1;
            back.Visibility = n > 0 ? Visibility.Visible : Visibility.Collapsed; skip.Visibility = last ? Visibility.Hidden : Visibility.Visible;
            ((TextBlock)next.Content).Text = last ? "Começar" : "Próximo"; System.Windows.Automation.AutomationProperties.SetName(next, last ? "Começar" : "Próximo");
        }

        /// <summary>Teste: uma imagem por pagina, com a sobra de altura no registro.</summary>
        public void Snap(string dir)
        {
            for (int i = 0; i < Pages.Length; i++)
            {
                Go(i); UpdateLayout(); double used = body.Margin.Top; foreach (FrameworkElement e in body.Children) used += e.ActualHeight + e.Margin.Top + e.Margin.Bottom;
                App.Log("tour " + i + " sobra " + (198 - used).ToString("0")); Hub.Save((FrameworkElement)Content, dir + "\\tour" + i + ".png", false);
            }
        }
    }
}
