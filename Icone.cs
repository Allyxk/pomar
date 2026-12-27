using System;
using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Pomar
{
    /// <summary>Ferramenta de compilacao: desenha o icone do aplicativo e grava o .ico.</summary>
    static class Icone
    {
        [STAThread]
        static void Main(string[] a)
        {
            int[] sizes = { 16, 24, 32, 48, 64, 128, 256 };
            byte[][] png = new byte[sizes.Length][];
            for (int i = 0; i < sizes.Length; i++)
            {
                RenderTargetBitmap r = new RenderTargetBitmap(sizes[i], sizes[i], 96, 96, PixelFormats.Pbgra32);
                r.Render(Logo.Draw(sizes[i]));
                PngBitmapEncoder e = new PngBitmapEncoder(); e.Frames.Add(BitmapFrame.Create(r));
                using (MemoryStream m = new MemoryStream()) { e.Save(m); png[i] = m.ToArray(); }
            }
            using (BinaryWriter w = new BinaryWriter(File.Create(a[0])))
            {
                w.Write((short)0); w.Write((short)1); w.Write((short)sizes.Length);
                int off = 6 + 16 * sizes.Length;
                for (int i = 0; i < sizes.Length; i++)
                {
                    byte s = (byte)(sizes[i] == 256 ? 0 : sizes[i]);
                    w.Write(s); w.Write(s); w.Write((short)0); w.Write((short)1); w.Write((short)32); w.Write(png[i].Length); w.Write(off);
                    off += png[i].Length;
                }
                foreach (byte[] p in png) w.Write(p);
            }
        }
    }
}
