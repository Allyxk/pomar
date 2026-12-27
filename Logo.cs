using System.Windows;
using System.Windows.Media;

namespace Pomar
{
    /// <summary>O icone do aplicativo, desenhado em codigo: uma arvore preta sobre fundo branco.</summary>
    public static class Logo
    {
        /// <summary>A arvore num quadrado de lado 1.</summary>
        public static Geometry Tree()
        {
            Geometry crown = Geometry.Empty;
            double[] c = { 0.50, 0.27, 0.185,  0.31, 0.37, 0.165,  0.69, 0.37, 0.165,  0.25, 0.51, 0.135,  0.75, 0.51, 0.135,  0.42, 0.50, 0.145,  0.58, 0.50, 0.145 };
            for (int i = 0; i < c.Length; i += 3) crown = Geometry.Combine(crown, new EllipseGeometry(new Point(c[i], c[i + 1]), c[i + 2], c[i + 2]), GeometryCombineMode.Union, null, 0.0005, ToleranceType.Absolute);
            Geometry trunk = Geometry.Parse("M0.462,0.60 L0.538,0.60 C0.540,0.78 0.556,0.87 0.640,0.925 L0.360,0.925 C0.444,0.87 0.460,0.78 0.462,0.60 Z");
            Geometry t = Geometry.Combine(crown, trunk, GeometryCombineMode.Union, null, 0.0005, ToleranceType.Absolute);
            t.Freeze(); return t;
        }

        /// <summary>So a arvore, na cor pedida: e a marca da barra superior.</summary>
        public static void Mark(DrawingContext d, Rect r, Brush ink)
        {
            d.PushTransform(new MatrixTransform(r.Width, 0, 0, r.Height, r.X, r.Y)); d.DrawGeometry(ink, null, Shape); d.Pop();
        }
        static readonly Geometry Shape = Tree();

        public static DrawingVisual Draw(double s)
        {
            DrawingVisual v = new DrawingVisual();
            using (DrawingContext d = v.RenderOpen())
            {
                Rect t = new Rect(s * 0.05, s * 0.05, s * 0.9, s * 0.9);
                d.DrawGeometry(Brushes.White, null, Art.Squircle(t));
                // Fio cinza por dentro: sem ele o branco some em fundo claro.
                double w = System.Math.Max(0.6, s * 0.006); Rect e = t; e.Inflate(-w / 2, -w / 2);
                d.DrawGeometry(null, new Pen(new SolidColorBrush(Color.FromArgb(38, 0, 0, 0)), w), Art.Squircle(e));
                double k = s < 40 ? 0.74 : 0.64;
                d.PushTransform(new MatrixTransform(s * k, 0, 0, s * k, s * (0.5 - k / 2), s * (0.495 - k * 0.505)));
                d.DrawGeometry(new SolidColorBrush(Color.FromRgb(12, 12, 14)), null, Shape);
                d.Pop();
            }
            return v;
        }
    }
}
