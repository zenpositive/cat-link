using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using System.Windows.Threading;

namespace CatLink
{
    sealed class Camera : IDisposable
    {
        [StructLayout(LayoutKind.Sequential)]
        struct Header
        {
            public int Size, Width, Height;
            public short Planes, Bits;
            public int Compression, Bytes, X, Y, Used, Important;
        }

        sealed class Film : IDisposable
        {
            public readonly IntPtr Dc = CreateCompatibleDC(IntPtr.Zero);
            public IntPtr Bits;
            IntPtr map, was;
            int width, height;

            public bool Fit(int w, int h)
            {
                if (w == width && h == height && map != IntPtr.Zero) return true;
                Drop();
                Header head = new Header();
                head.Size = 40;
                head.Width = w;
                head.Height = -h;
                head.Planes = 1;
                head.Bits = 32;
                map = CreateDIBSection(Dc, ref head, 0, out Bits, IntPtr.Zero, 0);
                if (map == IntPtr.Zero) return false;
                was = SelectObject(Dc, map);
                width = w;
                height = h;
                return true;
            }

            void Drop()
            {
                if (map == IntPtr.Zero) return;
                SelectObject(Dc, was);
                DeleteObject(map);
                map = IntPtr.Zero;
            }

            public void Dispose()
            {
                Drop();
                DeleteDC(Dc);
            }
        }

        [DllImport("user32.dll")] static extern bool PrintWindow(IntPtr window, IntPtr dc, uint flags);
        [DllImport("user32.dll")] static extern bool IsHungAppWindow(IntPtr window);
        [DllImport("user32.dll")] static extern IntPtr GetDC(IntPtr window);
        [DllImport("user32.dll")] static extern int ReleaseDC(IntPtr window, IntPtr dc);
        [DllImport("gdi32.dll")] static extern IntPtr CreateCompatibleDC(IntPtr dc);
        [DllImport("gdi32.dll")] static extern bool DeleteDC(IntPtr dc);
        [DllImport("gdi32.dll")] static extern IntPtr CreateDIBSection(IntPtr dc, ref Header head, uint usage, out IntPtr bits, IntPtr section, uint offset);
        [DllImport("gdi32.dll")] static extern IntPtr SelectObject(IntPtr dc, IntPtr what);
        [DllImport("gdi32.dll")] static extern bool DeleteObject(IntPtr what);
        [DllImport("gdi32.dll")] static extern int SetStretchBltMode(IntPtr dc, int mode);
        [DllImport("gdi32.dll")] static extern bool SetBrushOrgEx(IntPtr dc, int x, int y, IntPtr was);
        [DllImport("gdi32.dll")] static extern bool BitBlt(IntPtr to, int x, int y, int w, int h, IntPtr from, int fx, int fy, uint how);
        [DllImport("gdi32.dll")] static extern bool StretchBlt(IntPtr to, int x, int y, int w, int h, IntPtr from, int fx, int fy, int fw, int fh, uint how);
        [DllImport("gdi32.dll")] static extern bool GdiFlush();

        const uint Copy = 0x00CC0020;
        readonly Film big = new Film(), small = new Film();

        public bool Take(IntPtr window, bool whole, int w, int h, ref byte[] made, out bool black)
        {
            black = true;
            Native.Rect r, f;
            if (whole) r = f = Native.ScreenOf(window);
            else
            {
                if (!Native.IsWindow(window) || Native.IsIconic(window) || !Native.IsWindowVisible(window) || IsHungAppWindow(window) || !Native.GetWindowRect(window, out r)) return false;
                f = Native.Client(window);
                if (f.Width < 32 || f.Height < 32) f = Native.Frame(window);
            }
            if (f.Width < 32 || f.Height < 32 || r.Width > 16000 || r.Height > 16000 || !big.Fit(r.Width, r.Height) || !small.Fit(w, h)) return false;
            if (whole)
            {
                IntPtr screen = GetDC(IntPtr.Zero);
                BitBlt(big.Dc, 0, 0, r.Width, r.Height, screen, r.Left, r.Top, Copy);
                ReleaseDC(IntPtr.Zero, screen);
            }
            else if (!PrintWindow(window, big.Dc, 2)) return false;
            int left = f.Left - r.Left, top = f.Top - r.Top, fw = f.Width, fh = f.Height;
            if ((long)fw * h > (long)fh * w)
            {
                int n = (int)((long)fh * w / h);
                left += (fw - n) / 2;
                fw = n;
            }
            else fh = (int)((long)fw * h / w);
            SetStretchBltMode(small.Dc, 4);
            SetBrushOrgEx(small.Dc, 0, 0, IntPtr.Zero);
            StretchBlt(small.Dc, 0, 0, w, h, big.Dc, left, top, fw, fh, Copy);
            GdiFlush();
            if (made == null || made.Length != w * h * 4) made = new byte[w * h * 4];
            Marshal.Copy(small.Bits, made, 0, made.Length);
            for (int i = 0; black && i < made.Length; i += 388) black = made[i & ~3] < 16 && made[(i & ~3) + 1] < 16 && made[(i & ~3) + 2] < 16;
            return true;
        }

        public void Dispose()
        {
            big.Dispose();
            small.Dispose();
        }
    }

    sealed class Peek
    {
        readonly Action<Target, byte[], int, int> tell;
        readonly AutoResetEvent bell = new AutoResetEvent(false), shown = new AutoResetEvent(true);
        readonly object gate = new object();
        Target target;
        int wide, high;
        volatile int least = 66;
        volatile bool stop;

        public Peek(Action<Target, byte[], int, int> tell)
        {
            this.tell = tell;
            Thread t = new Thread(Run);
            t.IsBackground = true;
            t.Priority = ThreadPriority.BelowNormal;
            t.Start();
        }

        public void Look(Target t, int w, int h)
        {
            lock (gate)
            {
                target = t;
                wide = w;
                high = h;
            }
            bell.Set();
        }

        public int Least
        {
            set
            {
                if (least == value) return;
                least = value;
                if (value > 0) bell.Set();
            }
        }

        public void Shown() { shown.Set(); }

        public void Stop()
        {
            stop = true;
            bell.Set();
            shown.Set();
        }

        void Run()
        {
            Target last = null;
            byte[] film = null;
            bool seen = false;
            using (Camera camera = new Camera())
                while (!stop)
                {
                    Target t;
                    int w, h;
                    lock (gate) { t = target; w = wide; h = high; }
                    if (t == null || (least == 0 && t == last)) { bell.WaitOne(400); continue; }
                    if (t != last) seen = false;
                    last = t;
                    shown.WaitOne();
                    Stopwatch clock = Stopwatch.StartNew();
                    bool black, good = camera.Take(t.Window, t.Whole, w, h, ref film, out black) && (seen || !black);
                    seen |= good;
                    tell(t, good ? film : null, w, h);
                    bell.WaitOne((int)Math.Max(good ? least : 600, Math.Min(1500, clock.ElapsedMilliseconds * 6)));
                }
        }
    }

    sealed class Words : Grid
    {
        readonly Func<string, TextBlock> make;
        string said;

        public Words(Func<string, TextBlock> make) { this.make = make; }

        public string Text
        {
            get { return said; }
            set
            {
                if (value == said) return;
                bool first = said == null;
                said = value;
                foreach (UIElement e in new List<UIElement>(All()))
                {
                    FrameworkElement old = (FrameworkElement)e;
                    old.Tag = this;
                    Motion.Leave(old, new Point(0, .5), delegate { Children.Remove(old); });
                }
                TextBlock t = make(value);
                Children.Add(t);
                Motion.Enter(t, first ? 240 : 100, new Point(0, .5));
            }
        }

        IEnumerable<UIElement> All() { foreach (FrameworkElement e in Children) if (e.Tag == null) yield return e; }
    }

    sealed class Scene : Grid
    {
        public const double Wide = 496, Foot = 33;
        static readonly double[] over = { 54, 36, 24 }, alone = { 81, 54, 36, 24 };

        readonly Grid pictures = new Grid();
        readonly Headline head = new Headline(448);
        readonly Words line = new Words(delegate (string s) { TextBlock t = Ui.Text(s); t.TextTrimming = TextTrimming.CharacterEllipsis; t.MaxHeight = 52; t.VerticalAlignment = VerticalAlignment.Bottom; return t; });
        readonly Rectangle deep;
        readonly Peek peek;
        readonly DispatcherTimer late = new DispatcherTimer();
        WriteableBitmap map;
        Target of;
        readonly TranslateTransform shift = new TranslateTransform();
        readonly List<Action> kept = new List<Action>();
        bool pictured, waiting, spoken, tall, held = true;
        string saidHead = "", saidLine = "";
        Border flying;

        public Scene()
        {
            pictures.Margin = new Thickness(0, 0, 0, Foot);
            pictures.IsHitTestVisible = false;
            pictures.ClipToBounds = true;
            Children.Add(pictures);
            Children.Add(Fade(.3, .42, .52, .62, .72, .82, .91, 1));
            deep = Fade(.02, .14, .24, .34, .44, .56, .7, .9);
            deep.Opacity = 0;
            Children.Add(deep);
            head.Margin = new Thickness(24, 0, 0, Foot + 9);
            head.RenderTransform = shift;
            Children.Add(head);
            line.Margin = new Thickness(24, 0, 24, 6);
            line.VerticalAlignment = VerticalAlignment.Bottom;
            Children.Add(line);
            late.Interval = TimeSpan.FromMilliseconds(500);
            late.Tick += delegate { if (waiting && !held) Settle(false); };
            peek = new Peek(delegate (Target t, byte[] pixels, int w, int h) { Dispatcher.BeginInvoke(DispatcherPriority.Render, new Action(delegate { Do(delegate { Got(t, pixels, w, h); peek.Shown(); }); })); });
        }

        static Rectangle Fade(params double[] at)
        {
            Rectangle r = new Rectangle();
            r.Margin = new Thickness(-1, 0, -1, Foot - 2);
            r.IsHitTestVisible = false;
            LinearGradientBrush g = new LinearGradientBrush();
            g.StartPoint = new Point(0, 0);
            g.EndPoint = new Point(0, 1);
            double[] ink = { 0, .07, .2, .41, .64, .84, .96, 1 };
            for (int i = 0; i < at.Length; i++) g.GradientStops.Add(new GradientStop(Color.FromScRgb((float)ink[i], 0, 0, 0), at[i]));
            g.Freeze();
            r.Fill = g;
            return r;
        }

        void Do(Action act)
        {
            if (held) kept.Add(act);
            else act();
        }

        public void Go()
        {
            held = false;
            foreach (Action act in kept.ToArray()) act();
            kept.Clear();
        }

        public int Least { set { peek.Least = value; } }

        public void Stop()
        {
            late.Stop();
            peek.Stop();
        }

        public void Set(Target t, string head, string line)
        {
            saidHead = head;
            saidLine = line;
            if (t == of || (t != null && of != null && t.Window == of.Window && t.Whole == of.Whole))
            {
                if (!waiting) Do(Speak);
                return;
            }
            of = t;
            map = null;
            waiting = t != null;
            late.Stop();
            if (t == null)
            {
                peek.Look(null, 0, 0);
                Do(delegate { if (of == null) Settle(false); });
                return;
            }
            PresentationSource s = PresentationSource.FromVisual(this);
            double scale = s == null ? 1 : s.CompositionTarget.TransformToDevice.M11;
            peek.Look(t, (int)Math.Round(Wide * scale), (int)Math.Round((Height - Foot) * scale));
            late.Start();
        }

        void Speak()
        {
            line.Text = saidLine;
            bool two = Ui.Wide(saidLine, 16, Ui.Plain, FontWeights.Normal) > Wide - 50;
            if (two != tall)
            {
                tall = two;
                head.Margin = new Thickness(24, 0, 0, Foot + 9 + (two ? 26 : 0));
                Motion.To(shift, TranslateTransform.YProperty, two ? 26 : -26, 0, spoken ? 320 : 1, 0);
            }
            head.Say(saidHead, pictured ? over : alone, Height - 60 - head.Margin.Bottom, spoken ? 60 : 480);
            Motion.To(deep, OpacityProperty, null, pictured && head.High + (two ? 26 : 0) > 80 ? 1 : 0, 400, 0);
            spoken = true;
        }

        void Settle(bool picture)
        {
            late.Stop();
            waiting = false;
            pictured = picture;
            if (!picture) Clear();
            Speak();
        }

        void Clear()
        {
            map = null;
            pictured = false;
            foreach (UIElement e in new List<UIElement>(Shown()))
            {
                FrameworkElement old = (FrameworkElement)e;
                old.Tag = this;
                Motion.To(old, OpacityProperty, null, 0, 260, 0);
                Ui.After(300, delegate { pictures.Children.Remove(old); });
            }
            flying = null;
        }

        IEnumerable<UIElement> Shown() { foreach (FrameworkElement e in pictures.Children) if (e.Tag == null) yield return e; }

        void Got(Target t, byte[] pixels, int w, int h)
        {
            if (t != of) return;
            if (pixels == null) { if (waiting) Settle(false); return; }
            if (map == null || map.PixelWidth != w || map.PixelHeight != h)
            {
                List<UIElement> before = new List<UIElement>(Shown());
                map = new WriteableBitmap(w, h, 96, 96, PixelFormats.Bgr32, null);
                map.WritePixels(new Int32Rect(0, 0, w, h), pixels, w * 4, 0);
                Image i = new Image();
                i.Source = map;
                i.Stretch = Stretch.UniformToFill;
                i.HorizontalAlignment = HorizontalAlignment.Center;
                i.VerticalAlignment = VerticalAlignment.Top;
                RenderOptions.SetBitmapScalingMode(i, BitmapScalingMode.Linear);
                bool flown = flying != null;
                pictures.Children.Add(i);
                if (!flown)
                {
                    ScaleTransform s = new ScaleTransform(1.06, 1.06);
                    i.RenderTransform = s;
                    i.RenderTransformOrigin = new Point(.5, .4);
                    Motion.To(s, ScaleTransform.ScaleXProperty, 1.06, 1, 1200, 0);
                    Motion.To(s, ScaleTransform.ScaleYProperty, 1.06, 1, 1200, 0);
                }
                Motion.To(i, OpacityProperty, 0, 1, flown ? 240 : 420, flown ? 300 : 0);
                Ui.After(flown ? 620 : 460, delegate
                {
                    foreach (UIElement e in before) pictures.Children.Remove(e);
                    if (flown && flying != null) { pictures.Children.Remove(flying); flying = null; }
                });
            }
            else map.WritePixels(new Int32Rect(0, 0, w, h), pixels, w * 4, 0);
            if (waiting || !pictured) Settle(true);
        }

        public void Grow(Rect from, ImageSource picture)
        {
            if (flying != null) pictures.Children.Remove(flying);
            double high = pictures.ActualHeight;
            Border b = flying = new Border();
            ImageBrush paint = new ImageBrush(picture);
            paint.Stretch = Stretch.UniformToFill;
            paint.AlignmentY = AlignmentY.Top;
            b.Background = paint;
            ScaleTransform s = new ScaleTransform();
            TranslateTransform m = new TranslateTransform();
            TransformGroup g = new TransformGroup();
            g.Children.Add(s);
            g.Children.Add(m);
            b.RenderTransform = g;
            pictures.Children.Add(b);
            Motion.To(s, ScaleTransform.ScaleXProperty, from.Width / Wide, 1, 560, 0);
            Motion.To(s, ScaleTransform.ScaleYProperty, from.Height / high, 1, 560, 0);
            Motion.To(m, TranslateTransform.XProperty, from.X, 0, 760, 0);
            Motion.To(m, TranslateTransform.YProperty, from.Y, 0, 480, 0);
        }
    }
}
