using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace CatLink
{
    static class Ui
    {
        public static readonly ResourceDictionary Theme = Load();
        static readonly string me = Assembly.GetExecutingAssembly().GetName().Name;
        public static readonly FontFamily Display = new FontFamily(new Uri("pack://application:,,,/" + me + ";component/"), "./#Barlow, Segoe UI"), Plain = new FontFamily("Segoe UI");

        static ResourceDictionary Load()
        {
            using (StreamReader s = new StreamReader(Assembly.GetExecutingAssembly().GetManifestResourceStream("theme.xaml"))) return (ResourceDictionary)XamlReader.Parse(s.ReadToEnd());
        }

        public static byte[] HeadingFont()
        {
            using (Stream s = new System.Resources.ResourceManager(me + ".g", Assembly.GetExecutingAssembly()).GetStream("barlow-bold.ttf"))
            using (MemoryStream m = new MemoryStream())
            {
                s.CopyTo(m);
                return m.ToArray();
            }
        }

        public static Brush Paint(string name) { return (Brush)Theme[name]; }

        public static Style Dress(string name) { return (Style)Theme[name]; }

        public static string Tidy(string s)
        {
            int cut = s.LastIndexOf(' ');
            return cut > 0 && s.Length - cut < 12 && s.IndexOf(' ') < cut ? s.Substring(0, cut) + "\u00A0" + s.Substring(cut + 1) : s;
        }

        static TextBlock Block(string s, double size, double line, FontFamily family, string paint)
        {
            TextBlock t = new TextBlock();
            t.Text = Tidy(s);
            t.FontFamily = family;
            t.FontSize = size;
            t.LineHeight = size * line;
            t.LineStackingStrategy = LineStackingStrategy.BlockLineHeight;
            t.TextWrapping = TextWrapping.Wrap;
            t.Foreground = Paint(paint);
            return t;
        }

        static TextBlock Heading(string s, double size, double line)
        {
            TextBlock t = Block(s, size, line, Display, "Ink");
            t.FontWeight = FontWeights.Bold;
            Edges(t, "SmoothText");
            return t;
        }

        public static TextBlock Title(string s) { return Heading(s, 36, 1.1); }

        public static TextBlock Head(string s) { return Heading(s, 24, 1.3); }

        public static TextBlock Text(string s) { return Block(s, 16, 1.6, Plain, "Soft"); }

        public static TextBlock Small(string s) { return Block(s, 13.33, 1.5, Plain, "Soft"); }

        public static T At<T>(T e, double left, double top, double right, double bottom) where T : FrameworkElement
        {
            e.Margin = new Thickness(left, top, right, bottom);
            return e;
        }

        public static StackPanel Stack(params UIElement[] parts)
        {
            StackPanel s = new StackPanel();
            foreach (UIElement p in parts) s.Children.Add(p);
            return s;
        }

        public static StackPanel Line(params UIElement[] parts)
        {
            StackPanel s = Stack(parts);
            s.Orientation = Orientation.Horizontal;
            return s;
        }

        public static Grid Columns(double gap, params FrameworkElement[] parts)
        {
            Grid g = new Grid();
            for (int i = 0; i < parts.Length; i++)
            {
                if (i > 0) Column(g, new GridLength(gap));
                Column(g, new GridLength(1, GridUnitType.Star));
                Grid.SetColumn(parts[i], i * 2);
                g.Children.Add(parts[i]);
            }
            return g;
        }

        public static void Column(Grid g, GridLength wide)
        {
            ColumnDefinition c = new ColumnDefinition();
            c.Width = wide;
            g.ColumnDefinitions.Add(c);
        }

        public static void Row(Grid g, GridLength high)
        {
            RowDefinition r = new RowDefinition();
            r.Height = high;
            g.RowDefinitions.Add(r);
        }

        public static Border Panel(UIElement inside, double pad)
        {
            Border b = new Border();
            b.Background = Paint("Panel");
            b.CornerRadius = new CornerRadius(pad + 8);
            b.Padding = new Thickness(pad);
            b.Child = inside;
            return b;
        }

        public static Button Push(string dress, string label, string icon, Action act)
        {
            Button b = new Button();
            b.Style = Dress(dress);
            b.Content = new Tag(label, icon);
            b.Click += delegate { act(); };
            AutoSay(b, label);
            return b;
        }

        public static void Label(Button b, string label, string icon)
        {
            ((Tag)b.Content).Set(label, icon);
            AutoSay(b, label);
        }

        public static void AutoSay(DependencyObject e, string name) { System.Windows.Automation.AutomationProperties.SetName(e, name); }

        public static void After(int ms, Action act)
        {
            System.Windows.Threading.DispatcherTimer t = new System.Windows.Threading.DispatcherTimer();
            t.Interval = TimeSpan.FromMilliseconds(ms);
            t.Tick += delegate { t.Stop(); act(); };
            t.Start();
        }

        public static void Settle(UIElement e, int ms)
        {
            e.IsHitTestVisible = false;
            After(ms, delegate { e.IsHitTestVisible = true; });
        }

        public static void Edges(DependencyObject e, string how) { e.SetValue(TextOptions.TextFormattingModeProperty, ((DependencyObject)Theme[how]).GetValue(TextOptions.TextFormattingModeProperty)); }

        public static void Crisp(DependencyObject e, double scale) { Edges(e, scale < 1.4 ? "SharpText" : "SmoothText"); }

        public static void Tip(FrameworkElement e, string text) { Tips.On(e, text, 8); }

        public static void Tip(FrameworkElement e, string text, double gap) { Tips.On(e, text, gap); }

        public static double Wide(string s, double size, FontFamily family, FontWeight weight)
        {
            return new FormattedText(s, System.Globalization.CultureInfo.InvariantCulture, FlowDirection.LeftToRight, new Typeface(family, FontStyles.Normal, weight, FontStretches.Normal), size, Brushes.Black, 1).WidthIncludingTrailingWhitespace;
        }
    }

    sealed class Glyph : FrameworkElement
    {
        readonly double size;
        Geometry shape;
        string name;
        Brush paint;

        public Glyph(string name, double size, string paint)
        {
            this.size = size;
            if (paint != null) this.paint = Ui.Paint(paint);
            Kind = name;
            VerticalAlignment = VerticalAlignment.Center;
        }

        public string Kind
        {
            get { return name; }
            set
            {
                if (name == value) return;
                name = value;
                shape = Geometry.Parse(Icons.Data(value));
                shape.Freeze();
                InvalidateVisual();
            }
        }

        public string Paint { set { paint = Ui.Paint(value); InvalidateVisual(); } }

        protected override Size MeasureOverride(Size room) { return new Size(size, size); }

        protected override void OnPropertyChanged(DependencyPropertyChangedEventArgs e)
        {
            base.OnPropertyChanged(e);
            if (e.Property == TextElement.ForegroundProperty) InvalidateVisual();
        }

        protected override void OnRender(DrawingContext d)
        {
            d.PushTransform(new ScaleTransform(size / 24, size / 24));
            d.DrawGeometry(paint ?? TextElement.GetForeground(this), null, shape);
            d.Pop();
        }
    }

    sealed class Letters : Decorator
    {
        readonly TextBlock words = new TextBlock();
        readonly TranslateTransform shift = new TranslateTransform();

        public Letters(string s)
        {
            words.Text = s;
            words.TextTrimming = TextTrimming.CharacterEllipsis;
            words.RenderTransform = shift;
            VerticalAlignment = VerticalAlignment.Center;
            System.Windows.Documents.Typography.SetNumeralAlignment(words, FontNumeralAlignment.Tabular);
            Child = words;
            Dress(16, Ui.Plain, FontWeights.Normal);
        }

        public Letters Dress(double size, FontFamily family, FontWeight weight)
        {
            words.FontSize = size;
            words.FontFamily = family;
            words.FontWeight = weight;
            if (family == Ui.Display) Ui.Edges(words, "SmoothText");
            Typeface t = new Typeface(family, FontStyles.Normal, weight, FontStretches.Normal);
            shift.Y = Math.Round((family.LineSpacing / 2 - family.Baseline + t.CapsHeight / 2) * size);
            return this;
        }

        public string Text { get { return words.Text; } set { words.Text = value; } }

        public string Paint { set { words.Foreground = Ui.Paint(value); } }

        public bool Wraps
        {
            set
            {
                words.TextWrapping = value ? TextWrapping.Wrap : TextWrapping.NoWrap;
                words.LineStackingStrategy = LineStackingStrategy.BlockLineHeight;
                words.LineHeight = value ? Math.Round(words.FontSize * 1.15) : double.NaN;
            }
        }

        public bool Bold { set { Dress(words.FontSize, Ui.Plain, value ? FontWeights.SemiBold : FontWeights.Normal); } }
    }

    sealed class Steady : Grid
    {
        readonly Letters firm, shown;

        public Steady(string s)
        {
            firm = new Letters(s);
            firm.Bold = true;
            firm.Visibility = Visibility.Hidden;
            shown = new Letters(s);
            shown.HorizontalAlignment = HorizontalAlignment.Center;
            Children.Add(firm);
            Children.Add(shown);
        }

        public bool Bold { set { shown.Bold = value; } }
    }

    sealed class Tag : StackPanel
    {
        readonly Letters words;
        Glyph mark;

        public Tag(string label, string icon)
        {
            Orientation = Orientation.Horizontal;
            words = new Letters(label);
            words.MaxWidth = 340;
            Children.Add(words);
            Set(label, icon);
        }

        public void Tint(string paint) { if (mark != null) mark.Paint = paint; }

        public void Set(string label, string icon)
        {
            if (IsVisible && words.Text != label) Motion.To(words, OpacityProperty, 0, 1, 200, 0);
            words.Text = label;
            words.Visibility = label.Length == 0 ? Visibility.Collapsed : Visibility.Visible;
            if (icon == null)
            {
                if (mark != null) Children.Remove(mark);
                mark = null;
                return;
            }
            bool fresh = mark == null;
            if (fresh)
            {
                mark = new Glyph(icon, 20, null);
                Children.Insert(0, mark);
            }
            if (icon == "check" && mark.Kind != icon || icon == "check" && fresh)
            {
                RectangleGeometry r = new RectangleGeometry(new Rect(0, 0, 20, 20));
                mark.Clip = r;
                RectAnimationUsingKeyFrames a = new RectAnimationUsingKeyFrames();
                a.KeyFrames.Add(new DiscreteRectKeyFrame(new Rect(0, 0, 0, 20), KeyTime.FromTimeSpan(TimeSpan.Zero)));
                a.KeyFrames.Add(new SplineRectKeyFrame(new Rect(0, 0, 20, 20), KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(320)), new KeySpline(.65, 0, .35, 1)));
                r.BeginAnimation(RectangleGeometry.RectProperty, a);
            }
            else if (icon != "check") mark.Clip = null;
            mark.Kind = icon;
            mark.Margin = new Thickness(0, 0, label.Length == 0 ? 0 : 8, 0);
        }
    }

    sealed class Middle : FrameworkElement
    {
        readonly double size;
        readonly Brush paint;
        string text = "";

        public Middle(string text, double size, string paint)
        {
            this.text = text;
            this.size = size;
            this.paint = Ui.Paint(paint);
        }

        FormattedText Shape(string s) { return new FormattedText(s, System.Globalization.CultureInfo.CurrentUICulture, FlowDirection.LeftToRight, new Typeface(Ui.Plain, FontStyles.Normal, FontWeights.Normal, FontStretches.Normal), size, paint, VisualTreeHelper.GetDpi(this).PixelsPerDip); }

        protected override Size MeasureOverride(Size room)
        {
            FormattedText t = Shape(text);
            return new Size(Math.Min(t.WidthIncludingTrailingWhitespace, room.Width), Math.Ceiling(size * 1.5));
        }

        protected override void OnRender(DrawingContext d)
        {
            FormattedText t = Shape(text);
            if (t.Width > RenderSize.Width)
            {
                int low = 1, high = text.Length;
                while (low < high)
                {
                    int half = (low + high + 1) / 2;
                    if (Shape(Cut(half)).Width <= RenderSize.Width) low = half;
                    else high = half - 1;
                }
                t = Shape(Cut(low));
            }
            d.DrawText(t, new Point(0, Math.Round((RenderSize.Height - t.Height) / 2)));
        }

        string Cut(int keep)
        {
            int tail = keep * 2 / 5, head = keep - tail;
            return text.Substring(0, head).TrimEnd() + "\u2026" + text.Substring(text.Length - tail).TrimStart();
        }
    }

    static class Motion
    {
        static readonly KeySpline arrive = Curve(.22, 1, .36, 1), across = Curve(.65, 0, .35, 1), leave = Curve(.4, 0, 1, 1);

        static KeySpline Curve(double a, double b, double c, double d)
        {
            KeySpline s = new KeySpline(a, b, c, d);
            s.Freeze();
            return s;
        }

        public static void Pace(int hertz)
        {
            Timeline.DesiredFrameRateProperty.OverrideMetadata(typeof(Timeline), new FrameworkPropertyMetadata((int?)Math.Max(60, Math.Min(360, hertz))));
        }

        static DoubleAnimationUsingKeyFrames Run(double? from, double to, int ms, int wait, KeySpline how)
        {
            DoubleAnimationUsingKeyFrames a = new DoubleAnimationUsingKeyFrames();
            if (from.HasValue) a.KeyFrames.Add(new DiscreteDoubleKeyFrame(from.Value, KeyTime.FromTimeSpan(TimeSpan.Zero)));
            if (from.HasValue && wait > 0) a.KeyFrames.Add(new DiscreteDoubleKeyFrame(from.Value, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(wait))));
            else a.BeginTime = TimeSpan.FromMilliseconds(wait);
            a.KeyFrames.Add(new SplineDoubleKeyFrame(to, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds((from.HasValue ? wait : 0) + ms)), how));
            return a;
        }

        public static void To(IAnimatable e, DependencyProperty what, double? from, double to, int ms, int wait) { e.BeginAnimation(what, Run(from, to, ms, wait, arrive)); }

        public static void Across(IAnimatable e, DependencyProperty what, double to, int ms, int wait) { e.BeginAnimation(what, Run(null, to, ms, wait, across)); }

        static ScaleTransform Scale(FrameworkElement e, Point from)
        {
            ScaleTransform s = new ScaleTransform(1, 1);
            e.RenderTransformOrigin = from;
            e.RenderTransform = s;
            return s;
        }

        public static void Enter(FrameworkElement e, int wait, Point from)
        {
            ScaleTransform s = Scale(e, from);
            e.Opacity = 0;
            DoubleAnimationUsingKeyFrames fade = Run(0, 1, 260, wait, arrive);
            To(s, ScaleTransform.ScaleXProperty, .97, 1, 260, wait);
            To(s, ScaleTransform.ScaleYProperty, .97, 1, 260, wait);
            fade.Completed += delegate
            {
                if (e.RenderTransform != s) return;
                e.BeginAnimation(UIElement.OpacityProperty, null);
                e.Opacity = 1;
                e.RenderTransform = Transform.Identity;
            };
            e.BeginAnimation(UIElement.OpacityProperty, fade);
        }

        public static void Slide(FrameworkElement e, int wait, double from)
        {
            TranslateTransform t = new TranslateTransform(from, 0);
            e.RenderTransform = t;
            e.Opacity = 0;
            DoubleAnimationUsingKeyFrames fade = Run(0, 1, 260, wait, arrive);
            To(t, TranslateTransform.XProperty, from, 0, 380, wait);
            fade.Completed += delegate
            {
                e.BeginAnimation(UIElement.OpacityProperty, null);
                e.Opacity = 1;
            };
            e.BeginAnimation(UIElement.OpacityProperty, fade);
        }

        public static void Enter(FrameworkElement e, int wait, int way)
        {
            if (way == 0) Enter(e, wait, new Point(.5, .5));
            else Slide(e, wait, way * 24);
        }

        public static void Enter(IList<FrameworkElement> groups, int wait, int way)
        {
            for (int i = 0; i < groups.Count; i++) Enter(groups[i], wait + Math.Min(i, 6) * 45, way);
        }

        public static void Away(FrameworkElement e, int way, Action then)
        {
            TranslateTransform t = new TranslateTransform();
            e.RenderTransform = t;
            To(t, TranslateTransform.XProperty, null, way * -24, 200, 0);
            DoubleAnimationUsingKeyFrames fade = Run(null, 0, 120, 0, arrive);
            fade.Completed += delegate { then(); };
            e.BeginAnimation(UIElement.OpacityProperty, fade);
        }

        public static void Leave(FrameworkElement e, Point from, Action then)
        {
            ScaleTransform s = Scale(e, from);
            DoubleAnimationUsingKeyFrames fade = Run(null, 0, 150, 0, arrive);
            s.BeginAnimation(ScaleTransform.ScaleXProperty, Run(null, .97, 150, 0, arrive));
            s.BeginAnimation(ScaleTransform.ScaleYProperty, Run(null, .97, 150, 0, arrive));
            fade.Completed += delegate { if (e.RenderTransform == s) then(); };
            e.BeginAnimation(UIElement.OpacityProperty, fade);
        }

        public static void Show(UIElement e, bool on, int wait)
        {
            e.IsHitTestVisible = on;
            if (on) e.Visibility = Visibility.Visible;
            DoubleAnimationUsingKeyFrames fade = Run(null, on ? 1 : 0, on ? 240 : 140, wait, arrive);
            if (!on) fade.Completed += delegate { if (!e.IsHitTestVisible && e.Opacity < .01) e.Visibility = Visibility.Hidden; };
            e.BeginAnimation(UIElement.OpacityProperty, fade);
        }

        public static void Shake(FrameworkElement e)
        {
            TranslateTransform t = new TranslateTransform();
            e.RenderTransform = t;
            DoubleAnimationUsingKeyFrames a = new DoubleAnimationUsingKeyFrames();
            double[] at = { 0, -10, 10, -6, 6, -3, 0 };
            for (int i = 0; i < at.Length; i++) a.KeyFrames.Add(new LinearDoubleKeyFrame(at[i], KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(i * 60))));
            a.Completed += delegate { if (e.RenderTransform == t) e.RenderTransform = Transform.Identity; };
            t.BeginAnimation(TranslateTransform.XProperty, a);
        }

        public static void Tint(Control e, string paint, int ms, int wait)
        {
            Color to = ((SolidColorBrush)Ui.Paint(paint)).Color;
            SolidColorBrush b = e.Foreground as SolidColorBrush;
            if (b == null || b.IsFrozen || b == Ui.Paint("Ink") || b == Ui.Paint("Soft") || b == Ui.Paint("Ground")) e.Foreground = b = new SolidColorBrush(b == null ? to : b.Color);
            if (ms == 0) { b.BeginAnimation(SolidColorBrush.ColorProperty, null); b.Color = to; return; }
            ColorAnimation c = new ColorAnimation(to, TimeSpan.FromMilliseconds(ms));
            c.BeginTime = TimeSpan.FromMilliseconds(wait);
            b.BeginAnimation(SolidColorBrush.ColorProperty, c);
        }

        public static readonly DependencyProperty OffsetProperty = DependencyProperty.RegisterAttached("Offset", typeof(double), typeof(Motion),
            new PropertyMetadata(0.0, delegate (DependencyObject o, DependencyPropertyChangedEventArgs e) { ((ScrollViewer)o).ScrollToVerticalOffset((double)e.NewValue); }));

        public static void Scroll(ScrollViewer v, double to) { v.BeginAnimation(OffsetProperty, Run(v.VerticalOffset, to, 200, 0, arrive)); }
    }

    sealed class Slab : FrameworkElement
    {
        static readonly DependencyProperty[] edges = { Edge("West"), Edge("North"), Edge("East"), Edge("South") };
        readonly double round;
        readonly Brush paint;

        static DependencyProperty Edge(string name) { return DependencyProperty.Register(name, typeof(double), typeof(Slab), new FrameworkPropertyMetadata(0.0, FrameworkPropertyMetadataOptions.AffectsRender)); }

        public Slab(string paint, double round)
        {
            this.paint = Ui.Paint(paint);
            this.round = round;
            IsHitTestVisible = false;
        }

        public Rect Now
        {
            get
            {
                double l = (double)GetValue(edges[0]), t = (double)GetValue(edges[1]);
                return new Rect(l, t, Math.Max(0, (double)GetValue(edges[2]) - l), Math.Max(0, (double)GetValue(edges[3]) - t));
            }
        }

        public void Put(Rect at)
        {
            double[] to = { at.Left, at.Top, at.Right, at.Bottom };
            for (int i = 0; i < 4; i++)
            {
                BeginAnimation(edges[i], null);
                SetValue(edges[i], to[i]);
            }
        }

        public void Move(Rect at, int ms)
        {
            double[] to = { at.Left, at.Top, at.Right, at.Bottom };
            for (int i = 0; i < 4; i++)
            {
                bool leads = i < 2 == to[i] < (double)GetValue(edges[i]);
                Motion.To(this, edges[i], null, to[i], leads ? ms * 3 / 4 : ms * 5 / 4, 0);
            }
        }

        protected override Size MeasureOverride(Size room) { return new Size(); }

        protected override void OnRender(DrawingContext d)
        {
            Rect r = Now;
            if (r.Width > 0 && r.Height > 0) d.DrawRoundedRectangle(paint, null, r, Math.Min(round, r.Width / 2), Math.Min(round, r.Height / 2));
        }
    }

    sealed class Roll : FrameworkElement
    {
        static readonly DependencyProperty TurnProperty = DependencyProperty.Register("Turn", typeof(double), typeof(Roll), new FrameworkPropertyMetadata(1.0, FrameworkPropertyMetadataOptions.AffectsRender | FrameworkPropertyMetadataOptions.AffectsMeasure));
        readonly double size, line;
        readonly Brush paint;
        string old = "", now = "";
        int way = 1;

        public Roll(double size, string paint)
        {
            this.size = size;
            this.paint = Ui.Paint(paint);
            line = Math.Round(size * 1.5);
            HorizontalAlignment = HorizontalAlignment.Left;
        }

        static double Value(string s)
        {
            double n = 0;
            foreach (char c in s) if (c >= '0' && c <= '9') n = n * 10 + c - '0';
            return n;
        }

        public string Text
        {
            get { return now; }
            set
            {
                if (value == now) return;
                old = now;
                now = value;
                way = Value(now) >= Value(old) ? 1 : -1;
                Ui.AutoSay(this, now);
                if (IsVisible) Motion.To(this, TurnProperty, 0, 1, 360, 0);
                else { BeginAnimation(TurnProperty, null); SetValue(TurnProperty, 1.0); }
                InvalidateMeasure();
            }
        }

        FormattedText Shape(char c) { return new FormattedText(c.ToString(), System.Globalization.CultureInfo.InvariantCulture, FlowDirection.LeftToRight, new Typeface(Ui.Plain, FontStyles.Normal, FontWeights.Normal, FontStretches.Normal), size, paint, null, TextOptions.GetTextFormattingMode(this), VisualTreeHelper.GetDpi(this).PixelsPerDip); }

        double Wide(string s)
        {
            double w = 0;
            foreach (char c in s) w += Shape(c).WidthIncludingTrailingWhitespace;
            return w;
        }

        protected override Size MeasureOverride(Size room) { return new Size(Math.Min(room.Width, Math.Max(Wide(now), (double)GetValue(TurnProperty) < 1 ? Wide(old) : 0)), line); }

        protected override void OnRender(DrawingContext d)
        {
            double t = (double)GetValue(TurnProperty), x = 0;
            for (int i = 0; i < Math.Max(now.Length, t < 1 ? old.Length : 0); i++)
            {
                FormattedText a = i < old.Length ? Shape(old[i]) : null, b = i < now.Length ? Shape(now[i]) : null;
                double from = a == null ? 0 : a.WidthIncludingTrailingWhitespace, to = b == null ? 0 : b.WidthIncludingTrailingWhitespace, wide = from + (to - from) * t, top = Math.Round((line - (b ?? a).Height) / 2);
                if (t >= 1 || (a != null && b != null && old[i] == now[i])) { if (b != null) d.DrawText(b, new Point(x, top)); }
                else
                {
                    d.PushClip(new RectangleGeometry(new Rect(x - 1, 0, Math.Max(from, to) + 2, line)));
                    if (a != null) { d.PushOpacity(1 - t); d.DrawText(a, new Point(x, top - way * t * line)); d.Pop(); }
                    if (b != null) { d.PushOpacity(t); d.DrawText(b, new Point(x, top + way * (1 - t) * line)); d.Pop(); }
                    d.Pop();
                }
                x += wide;
            }
        }
    }

    sealed class Headline : Grid
    {
        const double Under = .24;
        readonly double wide;
        string said;
        double size;

        public Headline(double wide)
        {
            this.wide = wide;
            Width = wide;
            HorizontalAlignment = HorizontalAlignment.Left;
            VerticalAlignment = VerticalAlignment.Bottom;
        }

        static List<string> Break(string text, double size, double wide)
        {
            List<string> lines = new List<string>();
            string line = "";
            foreach (string word in text.Split(' '))
            {
                string more = line.Length == 0 ? word : line + " " + word;
                if (line.Length > 0 && Ui.Wide(more, size, Ui.Display, FontWeights.Bold) > wide) { lines.Add(line); line = word; }
                else line = more;
            }
            lines.Add(line);
            return lines;
        }

        static List<string> Even(string text, double size, double wide)
        {
            List<string> best = Break(text, size, wide);
            for (double w = wide - 12; best.Count > 1 && w > 80; w -= 12)
            {
                List<string> next = Break(text, size, w);
                if (next.Count > best.Count) break;
                foreach (string l in next) if (Ui.Wide(l, size, Ui.Display, FontWeights.Bold) > wide) return best;
                best = next;
            }
            return best;
        }

        public double High { get; private set; }

        static double Line(double size) { return Math.Round(size * (size > 60 ? .95 : 1.08)); }

        public void Say(string text, double[] sizes, double room, int wait)
        {
            text = text.Trim();
            List<string> lines = null;
            double fit = 0;
            foreach (double s in sizes)
            {
                fit = s;
                lines = Even(text, s, wide);
                bool good = lines.Count <= 2 && lines.Count * Line(s) <= room;
                foreach (string l in lines) if (Ui.Wide(l, s, Ui.Display, FontWeights.Bold) > wide) good = false;
                if (good) break;
            }
            if (text == said && fit == size) return;
            said = text;
            size = fit;
            while (lines.Count > 2) { lines[1] += " " + lines[2]; lines.RemoveAt(2); }
            for (int i = 0; i < lines.Count; i++)
            {
                string cut = lines[i];
                while (cut.Length > 1 && Ui.Wide(cut, fit, Ui.Display, FontWeights.Bold) > wide) cut = cut.TrimEnd('\u2026').Substring(0, cut.TrimEnd('\u2026').Length - 1).TrimEnd() + "\u2026";
                lines[i] = cut;
            }
            Ui.AutoSay(this, text);
            foreach (UIElement e in new List<UIElement>(Rows())) Fall((FrameworkElement)e);
            double high = Line(fit), more = Math.Round(fit * Under);
            High = high * lines.Count;
            for (int i = 0; i < lines.Count; i++)
            {
                TextBlock t = new TextBlock();
                t.Text = lines[i];
                t.FontFamily = Ui.Display;
                t.FontWeight = FontWeights.Bold;
                t.FontSize = fit;
                t.Foreground = Ui.Paint("Ink");
                t.TextTrimming = TextTrimming.CharacterEllipsis;
                t.VerticalAlignment = VerticalAlignment.Bottom;
                t.LineStackingStrategy = LineStackingStrategy.BlockLineHeight;
                t.LineHeight = Math.Round(fit * 1.2);
                t.Margin = new Thickness(-Math.Round(fit * .045), 0, 0, 0);
                Ui.Edges(t, "SmoothText");
                Grid mask = new Grid();
                mask.ClipToBounds = true;
                mask.Height = high + more;
                mask.VerticalAlignment = VerticalAlignment.Bottom;
                mask.Margin = new Thickness(-4, 0, 0, (lines.Count - 1 - i) * high - more);
                mask.Children.Add(t);
                t.Margin = new Thickness(4 - Math.Round(fit * .045), 0, 0, 0);
                TranslateTransform rise = new TranslateTransform(0, high + more);
                t.RenderTransform = rise;
                Motion.To(rise, TranslateTransform.YProperty, high + more, 0, 620, wait + i * 70);
                Children.Add(mask);
            }
        }

        IEnumerable<UIElement> Rows() { foreach (FrameworkElement e in Children) if (e.Tag == null) yield return e; }

        void Fall(FrameworkElement mask)
        {
            mask.Tag = this;
            TextBlock t = (TextBlock)((Grid)mask).Children[0];
            TranslateTransform up = new TranslateTransform(0, ((TranslateTransform)t.RenderTransform).Y);
            t.RenderTransform = up;
            Motion.To(up, TranslateTransform.YProperty, null, -mask.Height * .5, 200, 0);
            Motion.Leave(mask, new Point(0, .5), delegate { Children.Remove(mask); });
        }
    }

    sealed class Switch : ToggleButton
    {
        readonly Slab knob = new Slab("Ground", 7), rest = new Slab("Soft", 7);
        readonly Border on = new Border();
        bool set;

        public Switch(string label)
        {
            Style = Ui.Dress("Part");
            Grid track = new Grid();
            track.Width = 36;
            track.Height = 20;
            Border off = new Border();
            off.Background = Ui.Paint("Off");
            off.CornerRadius = on.CornerRadius = new CornerRadius(10);
            on.Background = Ui.Paint("Ink");
            on.Opacity = 0;
            track.Children.Add(off);
            track.Children.Add(on);
            track.Children.Add(rest);
            track.Children.Add(knob);
            knob.Opacity = 0;
            StackPanel all = Ui.Line(track, Ui.At(new Letters(label), 10, 0, 0, 0));
            Content = all;
            HorizontalAlignment = HorizontalAlignment.Left;
            Height = 44;
            Ui.AutoSay(this, label);
            Place(false);
        }

        static Rect Seat(bool right) { return new Rect(right ? 19 : 3, 3, 14, 14); }

        void Place(bool move)
        {
            bool now = IsChecked == true;
            if (move)
            {
                knob.Move(Seat(now), 200);
                rest.Move(Seat(now), 200);
            }
            else
            {
                knob.Put(Seat(now));
                rest.Put(Seat(now));
            }
            int ms = move ? 160 : 1;
            Motion.To(on, OpacityProperty, null, now ? 1 : 0, ms, 0);
            Motion.To(knob, OpacityProperty, null, now ? 1 : 0, ms, 0);
            Motion.To(rest, OpacityProperty, null, now ? 0 : 1, ms, 0);
        }

        protected override void OnChecked(RoutedEventArgs e) { base.OnChecked(e); Turned(); }

        protected override void OnUnchecked(RoutedEventArgs e) { base.OnUnchecked(e); Turned(); }

        void Turned()
        {
            Place(set && IsVisible);
            set = true;
        }
    }

    sealed class Segments : Border
    {
        const double Pad = 4;
        readonly Grid cells = new Grid();
        readonly Slab thumb = new Slab("Menu", 8);
        readonly List<ToggleButton> parts = new List<ToggleButton>();
        int picked = -1;
        double placed;

        public event Action<int> Picked;

        public Segments(string ground, params string[] labels)
        {
            Background = Ui.Paint(ground);
            CornerRadius = new CornerRadius(12);
            Padding = new Thickness(Pad);
            Height = 48;
            Grid all = new Grid();
            all.Children.Add(thumb);
            all.Children.Add(cells);
            for (int i = 0; i < labels.Length; i++)
            {
                int me = i;
                ToggleButton b = new ToggleButton();
                b.Style = Ui.Dress("Part");
                b.Content = new Steady(labels[i]);
                b.Margin = new Thickness(0, -Pad, 0, -Pad);
                Ui.AutoSay(b, labels[i]);
                b.Click += delegate
                {
                    b.IsChecked = true;
                    if (me == picked) return;
                    Pick(me, Keyboard.IsKeyDown(Key.Space) || Keyboard.IsKeyDown(Key.Enter));
                    if (Picked != null) Picked(me);
                };
                Ui.Column(cells, new GridLength(1, GridUnitType.Star));
                Grid.SetColumn(b, i);
                cells.Children.Add(b);
                parts.Add(b);
            }
            Child = all;
            cells.LayoutUpdated += delegate { if (picked >= 0 && placed != parts[picked].ActualWidth) Place(true); };
        }

        public ToggleButton this[int i] { get { return parts[i]; } }

        public void Pick(int which, bool still)
        {
            if (picked == which) return;
            still |= picked < 0;
            picked = which;
            for (int i = 0; i < parts.Count; i++)
            {
                parts[i].IsChecked = i == which;
                ((Steady)parts[i].Content).Bold = i == which;
            }
            Place(still);
        }

        void Place(bool still)
        {
            if (picked < 0 || parts[picked].ActualWidth <= 0) return;
            placed = parts[picked].ActualWidth;
            Rect at = new Rect(parts[picked].TranslatePoint(new Point(), cells).X, 0, placed, cells.ActualHeight);
            if (still) thumb.Put(at);
            else thumb.Move(at, 240);
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            int step = e.Key == Key.Left ? -1 : e.Key == Key.Right ? 1 : 0, to = picked + step;
            if (step != 0 && to >= 0 && to < parts.Count && parts[to].IsEnabled)
            {
                Pick(to, true);
                parts[to].Focus();
                if (Picked != null) Picked(to);
                e.Handled = true;
            }
            base.OnKeyDown(e);
        }
    }

    static class Tips
    {
        const double Side = 12;
        static readonly Canvas board = new Canvas();
        static readonly Border tip = new Border();
        static readonly TextBlock words = Ui.Small(""), before = Ui.Small("");
        static readonly TranslateTransform at = new TranslateTransform();
        static readonly System.Windows.Threading.DispatcherTimer wait = new System.Windows.Threading.DispatcherTimer();
        static readonly Dictionary<FrameworkElement, object[]> all = new Dictionary<FrameworkElement, object[]>();
        static FrameworkElement about;
        static bool shown;

        public static Canvas Board(Window home)
        {
            board.IsHitTestVisible = false;
            tip.Background = Ui.Paint("MenuHover");
            tip.CornerRadius = new CornerRadius(8);
            tip.Padding = new Thickness(12, 7, 12, 7);
            tip.MaxWidth = 300;
            tip.Opacity = 0;
            tip.RenderTransform = at;
            words.Foreground = before.Foreground = Ui.Paint("Ink");
            Grid g = new Grid();
            before.Opacity = 0;
            g.Children.Add(before);
            g.Children.Add(words);
            tip.Child = g;
            board.Children.Add(tip);
            wait.Tick += delegate { wait.Stop(); if (about != null && about.IsMouseOver) Show(); };
            home.PreviewMouseDown += delegate { Hide(); };
            home.Deactivated += delegate { Hide(); };
            return board;
        }

        public static void On(FrameworkElement e, string text, double gap)
        {
            object[] was;
            bool known = all.TryGetValue(e, out was);
            all[e] = new object[] { text, gap };
            if (known) { if (shown && about == e && (string)was[0] != text) Show(); return; }
            e.MouseEnter += delegate
            {
                about = e;
                wait.Stop();
                if (shown) { Show(); return; }
                wait.Interval = TimeSpan.FromMilliseconds(500);
                wait.Start();
            };
            e.MouseLeave += delegate
            {
                if (about != e) return;
                about = null;
                wait.Stop();
                e.Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Background, new Action(delegate { if (about == null) Hide(); }));
            };
            e.Unloaded += delegate { if (about == e) { about = null; Hide(); } };
        }

        static void Hide()
        {
            wait.Stop();
            if (!shown) return;
            shown = false;
            Motion.To(tip, UIElement.OpacityProperty, null, 0, 120, 0);
        }

        static void Show()
        {
            object[] what = all[about];
            Point p = about.TranslatePoint(new Point(), board);
            before.Text = words.Text;
            words.Text = Ui.Tidy((string)what[0]);
            before.Visibility = Visibility.Collapsed;
            tip.Measure(new Size(300, 400));
            Size s = tip.DesiredSize;
            double gap = (double)what[1], x = Math.Round(Math.Max(Side, Math.Min(board.ActualWidth - Side - s.Width, p.X + (about.ActualWidth - s.Width) / 2))), y = p.Y - s.Height - gap;
            if (y < 4) y = p.Y + about.ActualHeight + gap;
            y = Math.Round(y);
            if (!shown)
            {
                at.BeginAnimation(TranslateTransform.XProperty, null);
                at.BeginAnimation(TranslateTransform.YProperty, null);
                at.X = x;
                at.Y = y;
                Motion.To(tip, UIElement.OpacityProperty, null, 1, 160, 0);
            }
            else
            {
                Motion.To(at, TranslateTransform.XProperty, null, x, 260, 0);
                Motion.To(at, TranslateTransform.YProperty, null, y, 260, 0);
                Motion.To(words, UIElement.OpacityProperty, 0, 1, 200, 0);
            }
            shown = true;
        }
    }

    sealed class Shelves : Border
    {
        readonly double step;
        readonly ScrollViewer view = new ScrollViewer();
        readonly StackPanel rows = new StackPanel();
        double target;

        public Shelves(double step)
        {
            this.step = step;
            view.Style = Ui.Dress("Glide");
            view.Padding = new Thickness(0, 0, -14, 0);
            view.Content = rows;
            view.PreviewMouseWheel += Roll;
            view.ScrollChanged += delegate { Fade(); };
            Child = view;
        }

        public UIElementCollection Rows { get { return rows.Children; } }

        void Roll(object sender, MouseWheelEventArgs e)
        {
            e.Handled = true;
            if (view.ScrollableHeight <= 0) return;
            if (Math.Abs(target - view.VerticalOffset) > step * 3) target = view.VerticalOffset;
            double to = Math.Round((target - e.Delta / 120.0 * step) / step) * step;
            target = Math.Max(0, Math.Min(view.ScrollableHeight, to));
            Motion.Scroll(view, target);
        }

        void Fade()
        {
            bool above = view.VerticalOffset > 1, below = view.VerticalOffset < view.ScrollableHeight - 1;
            if (!above && !below) { view.OpacityMask = null; return; }
            double edge = Math.Min(.4, 40 / Math.Max(1, view.ActualHeight));
            LinearGradientBrush g = new LinearGradientBrush();
            g.StartPoint = new Point(0, 0);
            g.EndPoint = new Point(0, 1);
            double[] at = { 0, .3, .6, 1 }, ink = { 0, .35, .8, 1 };
            for (int i = 0; i < 4; i++)
            {
                g.GradientStops.Add(new GradientStop(Color.FromScRgb(above ? (float)ink[i] : 1, 0, 0, 0), edge * at[i]));
                g.GradientStops.Add(new GradientStop(Color.FromScRgb(below ? (float)ink[i] : 1, 0, 0, 0), 1 - edge * at[i]));
            }
            g.Freeze();
            view.OpacityMask = g;
        }
    }

    sealed class Field : StackPanel
    {
        readonly TextBox box = new TextBox();
        readonly TextBlock trouble;
        readonly Func<string, string> check;
        bool failed;

        public event Action Changed;
        public event Action Entered;

        public Field(string label, int most, Func<string, string> check)
        {
            this.check = check;
            TextBlock name = Ui.Small(label);
            name.MouseLeftButtonDown += delegate { box.Focus(); };
            box.Style = Ui.Dress("Field");
            box.FontFamily = Ui.Plain;
            box.MaxLength = most;
            Ui.AutoSay(box, label);
            trouble = Ui.At(Ui.Small(""), 12, 0, 0, 0);
            trouble.Foreground = Ui.Paint("Wrong");
            Children.Add(Ui.At(Ui.Line(name, trouble), 0, 0, 0, 4));
            Children.Add(box);
            box.LostKeyboardFocus += delegate { if (box.Text.Length > 0) Check(); };
            box.TextChanged += delegate
            {
                if (failed) Check();
                if (Changed != null) Changed();
            };
            box.PreviewKeyDown += delegate (object sender, KeyEventArgs e)
            {
                if (e.Key != Key.Enter) return;
                e.Handled = true;
                if (Entered != null) Entered();
            };
        }

        public TextBox Box { get { return box; } }

        public string Text { get { return box.Text; } set { box.Text = value; } }

        public bool Check()
        {
            string why = check(box.Text);
            if (why != null && !failed) Motion.To(trouble, OpacityProperty, 0, 1, 200, 0);
            failed = why != null;
            trouble.Text = why ?? "";
            box.Tag = failed ? "Wrong" : null;
            return !failed;
        }

        public void Refuse()
        {
            if (!failed) return;
            Motion.Shake(box);
        }
    }
}
