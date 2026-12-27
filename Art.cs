using System;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Pomar
{
    /// <summary>Icones em formato arredondado e o vidro da barra.</summary>
    public static class Art
    {
        // Fracao do quadro ocupada pelo bloco do icone; o resto e respiro e sombra.
        public const double TileFrac = 0.86;

        /// <summary>Curva continua (superelipse), sem a quina visivel de um retangulo arredondado.</summary>
        public static Geometry Squircle(Rect r)
        {
            StreamGeometry g = new StreamGeometry();
            using (StreamGeometryContext c = g.Open())
            {
                const int N = 160; const double P = 2.0 / 5.0;
                double a = r.Width / 2, b = r.Height / 2, cx = r.X + a, cy = r.Y + b;
                for (int i = 0; i < N; i++)
                {
                    double t = 2 * Math.PI * i / N, co = Math.Cos(t), si = Math.Sin(t);
                    Point p = new Point(cx + a * Math.Sign(co) * Math.Pow(Math.Abs(co), P), cy + b * Math.Sign(si) * Math.Pow(Math.Abs(si), P));
                    if (i == 0) c.BeginFigure(p, true, true); else c.LineTo(p, true, true);
                }
            }
            g.Freeze();
            return g;
        }

        static Brush Grad(byte r1, byte g1, byte b1, byte r2, byte g2, byte b2)
        {
            Brush b = new LinearGradientBrush(Color.FromRgb(r1, g1, b1), Color.FromRgb(r2, g2, b2), 90);
            b.Freeze();
            return b;
        }

        /// <summary>Monta o icone nos tamanhos pedidos (em pixels), do menor ao maior.</summary>
        public static BitmapSource[] Tile(string parsing, int[] sizes, bool bare)
        {
            int w, h;
            byte[] px = Native.IconPixels(parsing, 256, out w, out h);
            if (px == null || w == 0) return null;

            // Area realmente desenhada, cobertura e brilho medio.
            int x0 = w, y0 = h, x1 = -1, y1 = -1; double sumA = 0, sumL = 0, sumSat = 0;
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    int i = (y * w + x) * 4; int a = px[i + 3];
                    if (a < 110) continue;   // ignora sombras embutidas no icone
                    if (x < x0) x0 = x; if (x > x1) x1 = x; if (y < y0) y0 = y; if (y > y1) y1 = y;
                    sumA += a / 255.0;
                    sumL += (0.114 * px[i] + 0.587 * px[i + 1] + 0.299 * px[i + 2]) / 255.0;
                    sumSat += (Math.Max(px[i], Math.Max(px[i + 1], px[i + 2])) - Math.Min(px[i], Math.Min(px[i + 1], px[i + 2]))) / 255.0;
                }
            if (x1 < 0) return null;
            int bw = x1 - x0 + 1, bh = y1 - y0 + 1;
            double cover = sumA / ((double)bw * bh), lum = sumL / sumA, sat = sumSat / sumA;
            double aspect = (double)bw / bh;
            bool full = cover > 0.86 && aspect > 0.92 && aspect < 1.08;   // um circulo cobre 0,785

            if (full) { int f = Frame(px, w, x0, y0, bw, bh); x0 += f; y0 += f; bw -= 2 * f; bh -= 2 * f; }
            byte[] cut = new byte[bw * bh * 4];
            for (int y = 0; y < bh; y++) Buffer.BlockCopy(px, ((y0 + y) * w + x0) * 4, cut, y * bw * 4, bw * 4);
            BitmapSource[] r = new BitmapSource[sizes.Length];
            for (int k = 0; k < sizes.Length; k++) r[k] = Bake(cut, bw, bh, sizes[k], full, bare, lum, sat, aspect);
            return r;
        }

        // Moldura quadrada de uma cor so em volta do desenho: o corte arredondado comeria os cantos dela.
        static int Frame(byte[] p, int w, int x0, int y0, int bw, int bh)
        {
            int most = Math.Min(bw, bh) * 7 / 100, lo = int.MaxValue, hi = 0, first = -1;
            for (int side = 0; side < 4; side++)
                for (int s = 1; s <= 9; s++)
                {
                    int n = 0;
                    for (int k = 1; ; k++)
                    {
                        if (k > most) return 0;   // a cor continua para dentro: nao e moldura
                        int x = side < 2 ? x0 + bw * s / 10 : side == 2 ? x0 + k : x0 + bw - 1 - k, y = side > 1 ? y0 + bh * s / 10 : side == 0 ? y0 + k : y0 + bh - 1 - k, i = (y * w + x) * 4;
                        if (first < 0) first = i;
                        if (Math.Abs(p[i] - p[first]) + Math.Abs(p[i + 1] - p[first + 1]) + Math.Abs(p[i + 2] - p[first + 2]) > 40) break;
                        n = k;
                    }
                    if (n < 2) return 0;
                    lo = Math.Min(lo, n); hi = Math.Max(hi, n);
                }
            return hi - lo <= 2 ? hi + 3 : 0;
        }

        /// <summary>Muda o tamanho com filtro Lanczos, que preserva as bordas. Pixels BGRA premultiplicados.</summary>
        public static BitmapSource Resize(byte[] p, int w, int h, int nw, int nh)
        {
            float[] f = new float[w * h * 4]; for (int i = 0; i < f.Length; i++) f[i] = p[i];
            f = Pass(f, w, h, nw, true); f = Pass(f, nw, h, nh, false);
            byte[] o = new byte[nw * nh * 4];
            for (int i = 0; i < o.Length; i += 4)
            {
                float al = Math.Max(0, Math.Min(255, f[i + 3])); o[i + 3] = (byte)(al + 0.5f);
                for (int c = 0; c < 3; c++) o[i + c] = (byte)Math.Min(o[i + 3], Math.Max(0, f[i + c]) + 0.5f);
            }
            BitmapSource b = BitmapSource.Create(nw, nh, 96, 96, PixelFormats.Pbgra32, null, o, nw * 4); b.Freeze();
            return b;
        }

        public static BitmapSource Resize(BitmapSource s, int nw, int nh)
        {
            FormatConvertedBitmap c = new FormatConvertedBitmap(s, PixelFormats.Pbgra32, null, 0);
            byte[] p = new byte[c.PixelWidth * c.PixelHeight * 4]; c.CopyPixels(p, c.PixelWidth * 4, 0);
            return Resize(p, c.PixelWidth, c.PixelHeight, nw, nh);
        }

        static double Lanczos(double x) { x = Math.Abs(x); if (x < 1e-6) return 1; if (x >= 3) return 0; double q = Math.PI * x; return 3 * Math.Sin(q) * Math.Sin(q / 3) / (q * q); }

        static float[] Pass(float[] s, int w, int h, int n, bool horiz)
        {
            int len = horiz ? w : h, lines = horiz ? h : w, ow = horiz ? n : w, oh = horiz ? h : n;
            float[] o = new float[ow * oh * 4]; double scale = (double)len / n, wide = Math.Max(1, scale), reach = 3 * wide;
            for (int i = 0; i < n; i++)
            {
                double c = (i + 0.5) * scale - 0.5; int a = (int)Math.Ceiling(c - reach), b = (int)Math.Floor(c + reach);
                float[] k = new float[b - a + 1]; double sum = 0;
                for (int j = a; j <= b; j++) { double q = Lanczos((j - c) / wide); k[j - a] = (float)q; sum += q; }
                for (int j = 0; j < k.Length; j++) k[j] = (float)(k[j] / sum);
                for (int l = 0; l < lines; l++)
                {
                    float v0 = 0, v1 = 0, v2 = 0, v3 = 0;
                    for (int j = a; j <= b; j++)
                    {
                        if (j < 0 || j >= len) continue;   // fora da imagem e transparente
                        int q = (horiz ? l * w + j : j * w + l) * 4; float g = k[j - a];
                        v0 += s[q] * g; v1 += s[q + 1] * g; v2 += s[q + 2] * g; v3 += s[q + 3] * g;
                    }
                    int z = (horiz ? l * n + i : i * w + l) * 4; o[z] = v0; o[z + 1] = v1; o[z + 2] = v2; o[z + 3] = v3;
                }
            }
            return o;
        }

        // Tudo em pixels inteiros: a imagem sai pronta no tamanho exato em que vai para a tela.
        static BitmapSource Bake(byte[] cut, int cw, int ch, int size, bool full, bool bare, double lum, double sat, double aspect)
        {
            int ti = (int)Math.Round(size * TileFrac); if ((size - ti) % 2 != 0) ti++;
            double s = size, t = ti, m = (size - ti) / 2;
            Rect tile = new Rect(m, m, t, t);
            DrawingVisual v = new DrawingVisual();
            RenderOptions.SetBitmapScalingMode(v, BitmapScalingMode.NearestNeighbor);
            using (DrawingContext d = v.RenderOpen())
            {
                if (bare)
                {
                    int bw = Math.Max(1, (int)Math.Round(aspect >= 1 ? t : t * aspect)), bh = Math.Max(1, (int)Math.Round(aspect >= 1 ? t / aspect : t));
                    d.DrawImage(Resize(cut, cw, ch, bw, bh), new Rect((size - bw) / 2, s - m - bh, bw, bh));
                }
                else
                {
                    // Sombra curta em camadas, assada na imagem para nao custar nada ao animar.
                    for (int i = 5; i >= 1; i--)
                    {
                        Rect q = tile; q.Inflate(i * s * 0.007, i * s * 0.007); q.Offset(0, s * 0.014);
                        Brush b = new SolidColorBrush(Color.FromArgb(13, 0, 0, 0)); b.Freeze();
                        d.DrawGeometry(b, null, Squircle(q));
                    }
                    d.PushClip(Squircle(tile));
                    if (full)
                    {
                        // Um pixel maior de cada lado, para que cantos ja arredondados nao deixem vaos.
                        d.DrawImage(Resize(cut, cw, ch, ti + 2, ti + 2), new Rect(m - 1, m - 1, t + 2, t + 2));
                    }
                    else
                    {
                        bool light = lum > 0.80 && sat < 0.22;
                        d.DrawRectangle(light ? Grad(74, 74, 80, 28, 28, 32) : Grad(255, 255, 255, 226, 227, 233), null, tile);
                        double box = t * 0.74; int iw = Math.Max(1, (int)Math.Round(aspect >= 1 ? box : box * aspect)), ih = Math.Max(1, (int)Math.Round(aspect >= 1 ? box / aspect : box));
                        if ((size - iw) % 2 != 0) iw++; if ((size - ih) % 2 != 0) ih++;
                        d.DrawImage(Resize(cut, cw, ch, iw, ih), new Rect((size - iw) / 2, (size - ih) / 2, iw, ih));
                    }
                    d.Pop();
                    LinearGradientBrush edge = new LinearGradientBrush(Color.FromArgb(120, 255, 255, 255), Color.FromArgb(18, 255, 255, 255), 90);
                    double pw = Math.Max(0.8, s * 0.009);
                    Rect e = tile; e.Inflate(-pw / 2, -pw / 2);
                    d.DrawGeometry(null, new Pen(edge, pw), Squircle(e));
                }
            }
            RenderTargetBitmap rt = new RenderTargetBitmap(size, size, 96, 96, PixelFormats.Pbgra32);
            rt.Render(v);
            // Copia para memoria comum: solta os recursos do renderizador.
            byte[] o = new byte[size * size * 4];
            rt.CopyPixels(o, size * 4, 0);
            BitmapSource bs = BitmapSource.Create(size, size, 96, 96, PixelFormats.Pbgra32, null, o, size * 4);
            bs.Freeze();
            return bs;
        }

        /// <summary>Papel de parede reduzido, desfocado e mais saturado: o "vidro" da barra.</summary>
        public static BitmapSource Glass(string path, int sw, int sh)
        {
            if (path == null) return null;
            try
            {
                BitmapImage bi = new BitmapImage();
                bi.BeginInit(); bi.CacheOption = BitmapCacheOption.OnLoad; bi.CreateOptions = BitmapCreateOptions.IgnoreColorProfile;
                bi.UriSource = new Uri(path); bi.DecodePixelWidth = 640; bi.EndInit(); bi.Freeze();
                int w = 480, h = Math.Max(1, 480 * sh / sw);
                double k = Math.Max((double)w / bi.PixelWidth, (double)h / bi.PixelHeight);
                double iw = bi.PixelWidth * k, ih = bi.PixelHeight * k;
                DrawingVisual v = new DrawingVisual();
                using (DrawingContext d = v.RenderOpen())
                {
                    d.DrawRectangle(Brushes.Black, null, new Rect(0, 0, w, h));
                    d.DrawImage(bi, new Rect((w - iw) / 2, (h - ih) / 2, iw, ih));
                }
                RenderTargetBitmap rt = new RenderTargetBitmap(w, h, 96, 96, PixelFormats.Pbgra32);
                rt.Render(v);
                byte[] p = new byte[w * h * 4];
                rt.CopyPixels(p, w * 4, 0);
                for (int i = 0; i < 3; i++) { Box(p, w, h, 5, true); Box(p, w, h, 5, false); }
                for (int i = 0; i < p.Length; i += 4)
                {
                    double l = 0.114 * p[i] + 0.587 * p[i + 1] + 0.299 * p[i + 2];
                    for (int c = 0; c < 3; c++) p[i + c] = (byte)Math.Max(0, Math.Min(255, l + (p[i + c] - l) * 1.5));
                }
                BitmapSource bs = BitmapSource.Create(w, h, 96, 96, PixelFormats.Bgr32, null, p, w * 4);
                bs.Freeze();
                return bs;
            }
            catch { return null; }
        }

        static void Box(byte[] p, int w, int h, int r, bool horiz)
        {
            int n = horiz ? w : h, lines = horiz ? h : w, step = horiz ? 4 : w * 4, next = horiz ? w * 4 : 4;
            byte[] row = new byte[n];
            for (int l = 0; l < lines; l++)
                for (int c = 0; c < 3; c++)
                {
                    int o = l * next + c, sum = 0;
                    for (int i = 0; i < n; i++) row[i] = p[o + i * step];
                    for (int i = -r; i <= r; i++) sum += row[Math.Max(0, Math.Min(n - 1, i))];
                    for (int i = 0; i < n; i++)
                    {
                        p[o + i * step] = (byte)(sum / (2 * r + 1));
                        sum += row[Math.Min(n - 1, i + r + 1)] - row[Math.Max(0, i - r)];
                    }
                }
        }
    }
}
