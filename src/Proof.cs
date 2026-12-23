using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Text;

namespace CatLink
{
    sealed class Sketch
    {
        public const int Across = 16, Down = 9;
        public int Most, Average;
        public string Cells = "";

        public static Sketch Read(string most, string average, string cells)
        {
            Sketch s = new Sketch();
            if (!int.TryParse(most, out s.Most) || !int.TryParse(average, out s.Average) || cells.Length != Across * Down) return null;
            foreach (char c in cells) if ("0123456789abcdef".IndexOf(c) < 0) return null;
            s.Cells = cells;
            return s;
        }

        public int Range
        {
            get
            {
                int low = 15, high = 0;
                foreach (char c in Cells)
                {
                    int v = Convert.ToInt32(c.ToString(), 16);
                    low = Math.Min(low, v);
                    high = Math.Max(high, v);
                }
                return high - low;
            }
        }

        public int Apart(Sketch other)
        {
            int d = 0;
            for (int i = 0; i < Cells.Length && i < other.Cells.Length; i++) d += Math.Abs(Convert.ToInt32(Cells[i].ToString(), 16) - Convert.ToInt32(other.Cells[i].ToString(), 16));
            return d * 16 / Math.Max(1, Cells.Length);
        }

        [DllImport("user32.dll")] static extern IntPtr GetDC(IntPtr window);
        [DllImport("user32.dll")] static extern int ReleaseDC(IntPtr window, IntPtr dc);
        [DllImport("gdi32.dll")] static extern int SetStretchBltMode(IntPtr dc, int mode);
        [DllImport("gdi32.dll")] static extern bool StretchBlt(IntPtr to, int x, int y, int w, int h, IntPtr from, int sx, int sy, int sw, int sh, int how);

        public static Sketch OfScreen(Native.Rect field)
        {
            const int wide = Across * 4, high = Down * 4;
            byte[] data = new byte[wide * high * 4];
            using (Bitmap b = new Bitmap(wide, high, PixelFormat.Format32bppRgb))
            {
                using (Graphics g = Graphics.FromImage(b))
                {
                    IntPtr to = g.GetHdc(), from = GetDC(IntPtr.Zero);
                    SetStretchBltMode(to, 4);
                    bool fine = StretchBlt(to, 0, 0, wide, high, from, field.Left, field.Top, field.Width, field.Height, 0x00CC0020);
                    ReleaseDC(IntPtr.Zero, from);
                    g.ReleaseHdc(to);
                    if (!fine) return null;
                }
                BitmapData d = b.LockBits(new Rectangle(0, 0, wide, high), ImageLockMode.ReadOnly, PixelFormat.Format32bppRgb);
                Marshal.Copy(d.Scan0, data, 0, data.Length);
                b.UnlockBits(d);
            }
            double[] cells = new double[Across * Down];
            double most = 0, all = 0;
            for (int y = 0; y < high; y++)
                for (int x = 0; x < wide; x++)
                {
                    int i = (y * wide + x) * 4;
                    double light = data[i + 2] * .2126 + data[i + 1] * .7152 + data[i] * .0722;
                    most = Math.Max(most, light);
                    all += light;
                    cells[y / 4 * Across + x / 4] += light / 16;
                }
            StringBuilder s = new StringBuilder();
            foreach (double c in cells) s.Append("0123456789abcdef"[Math.Min(15, (int)c / 16)]);
            Sketch k = new Sketch();
            k.Most = (int)Math.Round(most);
            k.Average = (int)Math.Round(all / (wide * high));
            k.Cells = s.ToString();
            return k;
        }

        public string Row(int row)
        {
            char[] c = new char[Across];
            for (int x = 0; x < c.Length; x++) c[x] = " .,:;-=+ox*XO#%@"["0123456789abcdef".IndexOf(Cells[row * c.Length + x])];
            return new string(c);
        }

        public override string ToString() { return Most + " " + Average + " " + Cells; }
    }
}
