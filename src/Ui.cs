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
            string all;
            using (StreamReader s = new StreamReader(Assembly.GetExecutingAssembly().GetManifestResourceStream("theme.xaml"))) all = s.ReadToEnd();
            return (ResourceDictionary)XamlReader.Parse(Motion.Calm ? all.Replace("x:Key=\"PushShape\"", "x:Key=\"PushMoves\"").Replace("x:Key=\"PushStill\"", "x:Key=\"PushShape\"") : all);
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

        public static void Settle(UIElement e, int ms)
        {
            e.IsHitTestVisible = false;
            System.Windows.Threading.DispatcherTimer t = new System.Windows.Threading.DispatcherTimer();
            t.Interval = TimeSpan.FromMilliseconds(ms);
            t.Tick += delegate { t.Stop(); e.IsHitTestVisible = true; };
            t.Start();
        }

        public static void Edges(DependencyObject e, string how) { e.SetValue(TextOptions.TextFormattingModeProperty, ((DependencyObject)Theme[how]).GetValue(TextOptions.TextFormattingModeProperty)); }

        public static void Crisp(DependencyObject e, double scale) { Edges(e, scale < 1.4 ? "SharpText" : "SmoothText"); }

        public static void Tip(FrameworkElement e, string text) { Tip(e, text, 8); }

        public static void Tip(FrameworkElement e, string text, double gap)
        {
            ToolTip t = e.ToolTip as ToolTip;
            if (t != null) { t.Content = text; return; }
            t = new ToolTip();
            t.Content = text;
            t.Placement = PlacementMode.Custom;
            t.CustomPopupPlacementCallback = delegate (Size tip, Size about, Point offset)
            {
                FrameworkElement all = (FrameworkElement)Window.GetWindow(e).Content;
                double by = about.Width / Math.Max(1, e.ActualWidth), edge = 12 * by, left = e.TranslatePoint(new Point(), all).X * by;
                double x = Math.Round(Math.Max(edge - left, Math.Min(all.ActualWidth * by - edge - tip.Width - left, (about.Width - tip.Width) / 2)));
                return new CustomPopupPlacement[] { new CustomPopupPlacement(new Point(x, -tip.Height - gap), PopupPrimaryAxis.Horizontal), new CustomPopupPlacement(new Point(x, about.Height + gap), PopupPrimaryAxis.Horizontal) };
            };
            e.ToolTip = t;
            ToolTipService.SetInitialShowDelay(e, 500);
            ToolTipService.SetBetweenShowDelay(e, 1500);
            ToolTipService.SetShowDuration(e, 9000);
            ToolTipService.SetShowOnDisabled(e, true);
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
            words.Text = label;
            words.Visibility = label.Length == 0 ? Visibility.Collapsed : Visibility.Visible;
            if (icon == null)
            {
                if (mark != null) Children.Remove(mark);
                mark = null;
                return;
            }
            if (mark == null)
            {
                mark = new Glyph(icon, 20, null);
                Children.Insert(0, mark);
            }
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

    sealed class Even : Decorator
    {
        public Even(UIElement child) { Child = child; }

        protected override Size MeasureOverride(Size room)
        {
            Child.Measure(room);
            double high = Child.DesiredSize.Height, low = 40, wide = Math.Min(room.Width, 2000);
            if (double.IsInfinity(room.Width)) return Child.DesiredSize;
            double most = wide;
            for (int i = 0; i < 9 && wide - low > 4; i++)
            {
                double half = (low + wide) / 2;
                Child.Measure(new Size(half, room.Height));
                if (Child.DesiredSize.Height > high + .5) low = half;
                else wide = half;
            }
            Child.Measure(new Size(Math.Min(most, wide + 2), room.Height));
            return Child.DesiredSize;
        }

        protected override Size ArrangeOverride(Size room)
        {
            Child.Arrange(new Rect(0, 0, Child.DesiredSize.Width, room.Height));
            return room;
        }
    }

    static class Motion
    {
        static readonly IEasingFunction arrive = Ease(EasingMode.EaseOut), across = Ease(EasingMode.EaseInOut);

        static IEasingFunction Ease(EasingMode mode)
        {
            CubicEase e = new CubicEase();
            e.EasingMode = mode;
            e.Freeze();
            return e;
        }

        public static bool Calm { get { return !SystemParameters.ClientAreaAnimation; } }

        static DoubleAnimation Run(double? from, double to, int ms, int wait, IEasingFunction ease)
        {
            DoubleAnimation a = new DoubleAnimation();
            a.From = from;
            a.To = to;
            a.Duration = TimeSpan.FromMilliseconds(ms);
            a.BeginTime = TimeSpan.FromMilliseconds(wait);
            a.EasingFunction = ease;
            return a;
        }

        static ScaleTransform Scale(FrameworkElement e, Point from)
        {
            ScaleTransform s = new ScaleTransform(1, 1);
            e.RenderTransformOrigin = from;
            e.RenderTransform = s;
            return s;
        }

        public static void Enter(FrameworkElement e, int turn, Point from)
        {
            if (Calm) { e.BeginAnimation(UIElement.OpacityProperty, null); e.Opacity = 1; return; }
            ScaleTransform s = Scale(e, from);
            e.Opacity = 0;
            DoubleAnimation fade = Run(0, 1, 180, turn * 30, arrive);
            s.BeginAnimation(ScaleTransform.ScaleXProperty, Run(.97, 1, 180, turn * 30, arrive));
            s.BeginAnimation(ScaleTransform.ScaleYProperty, Run(.97, 1, 180, turn * 30, arrive));
            fade.Completed += delegate
            {
                e.BeginAnimation(UIElement.OpacityProperty, null);
                e.Opacity = 1;
                e.RenderTransform = Transform.Identity;
            };
            e.BeginAnimation(UIElement.OpacityProperty, fade);
        }

        public static void Enter(IList<FrameworkElement> groups)
        {
            for (int i = 0; i < groups.Count; i++) Enter(groups[i], Math.Min(i, 4), new Point(.5, .5));
        }

        public static void Leave(FrameworkElement e, Point from, Action then)
        {
            if (Calm) { then(); return; }
            ScaleTransform s = Scale(e, from);
            DoubleAnimation fade = Run(null, 0, 140, 0, arrive);
            s.BeginAnimation(ScaleTransform.ScaleXProperty, Run(null, .97, 140, 0, arrive));
            s.BeginAnimation(ScaleTransform.ScaleYProperty, Run(null, .97, 140, 0, arrive));
            fade.Completed += delegate { then(); };
            e.BeginAnimation(UIElement.OpacityProperty, fade);
        }

        public static void Slide(TranslateTransform t, double to, bool still)
        {
            if (still || Calm)
            {
                t.BeginAnimation(TranslateTransform.XProperty, null);
                t.X = to;
                return;
            }
            t.BeginAnimation(TranslateTransform.XProperty, Run(null, to, 220, 0, across));
        }

        public static readonly DependencyProperty OffsetProperty = DependencyProperty.RegisterAttached("Offset", typeof(double), typeof(Motion),
            new PropertyMetadata(0.0, delegate (DependencyObject o, DependencyPropertyChangedEventArgs e) { ((ScrollViewer)o).ScrollToVerticalOffset((double)e.NewValue); }));

        public static void Scroll(ScrollViewer v, double to)
        {
            if (Calm) { v.BeginAnimation(OffsetProperty, null); v.ScrollToVerticalOffset(to); return; }
            v.BeginAnimation(OffsetProperty, Run(v.VerticalOffset, to, 160, 0, arrive));
        }
    }

    sealed class Segments : Border
    {
        const double Pad = 4;
        readonly Grid cells = new Grid();
        readonly Border thumb = new Border();
        readonly TranslateTransform slide = new TranslateTransform();
        readonly List<ToggleButton> parts = new List<ToggleButton>();
        int picked = -1;

        public event Action<int> Picked;

        public Segments(params string[] labels)
        {
            Background = Ui.Paint("Panel");
            CornerRadius = new CornerRadius(12);
            Padding = new Thickness(Pad);
            Height = 48;
            thumb.Background = Ui.Paint("Menu");
            thumb.BorderBrush = Ui.Paint("Edge");
            thumb.BorderThickness = new Thickness(1);
            thumb.CornerRadius = new CornerRadius(8);
            thumb.HorizontalAlignment = HorizontalAlignment.Left;
            thumb.RenderTransform = slide;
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
            cells.LayoutUpdated += delegate { if (picked >= 0 && thumb.Width != parts[picked].ActualWidth) Place(true); };
        }

        public int Now { get { return picked; } }

        public ToggleButton this[int i] { get { return parts[i]; } }

        public void Pick(int which, bool still)
        {
            if (picked == which) return;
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
            thumb.Width = parts[picked].ActualWidth;
            Motion.Slide(slide, parts[picked].TranslatePoint(new Point(), cells).X, still);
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

    sealed class Shelves : Border
    {
        readonly double step;
        readonly ScrollViewer view = new ScrollViewer();
        readonly StackPanel rows = new StackPanel();
        double target;

        public Shelves(double step)
        {
            this.step = step;
            Background = Ui.Paint("Panel");
            CornerRadius = new CornerRadius(16);
            Padding = new Thickness(8, 0, 8, 0);
            rows.Margin = new Thickness(0, 8, 0, 8);
            view.Style = Ui.Dress("Glide");
            view.Padding = new Thickness(0, 0, -10, 0);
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
            TextBlock name = Ui.At(Ui.Small(label), 0, 0, 0, 4);
            name.MouseLeftButtonDown += delegate { box.Focus(); };
            box.Style = Ui.Dress("Field");
            box.FontFamily = Ui.Plain;
            box.MaxLength = most;
            Ui.AutoSay(box, label);
            trouble = Ui.At(Ui.Small(""), 0, 4, 0, 0);
            trouble.Foreground = Ui.Paint("Wrong");
            trouble.MinHeight = 20;
            Children.Add(name);
            Children.Add(box);
            Children.Add(trouble);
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
            failed = why != null;
            trouble.Text = Ui.Tidy(why ?? "");
            box.Tag = failed ? "Wrong" : null;
            return !failed;
        }
    }
}
