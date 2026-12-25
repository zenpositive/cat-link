using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;

namespace CatLink
{
    abstract class Page : Grid
    {
        public readonly List<FrameworkElement> Groups = new List<FrameworkElement>();

        protected T Add<T>(T e, double above) where T : FrameworkElement { return Put(e, above, GridLength.Auto); }

        protected T Fill<T>(T e, double above) where T : FrameworkElement { return Put(e, above, new GridLength(1, GridUnitType.Star)); }

        T Put<T>(T e, double above, GridLength high) where T : FrameworkElement
        {
            Ui.Row(this, high);
            Grid.SetRow(e, RowDefinitions.Count - 1);
            e.Margin = new Thickness(e.Margin.Left, above, e.Margin.Right, e.Margin.Bottom);
            Children.Add(e);
            Groups.Add(e);
            return e;
        }

        protected void Space() { Ui.Row(this, new GridLength(1, GridUnitType.Star)); }

        public virtual void Tell(ShareState s) { }

        public virtual void Close() { }

        public virtual void Enter(int wait, int way) { Motion.Enter(Groups, wait, way); }

        public virtual double Least { get { return 0; } }

        public virtual void Take() { MoveFocus(new TraversalRequest(FocusNavigationDirection.First)); }
    }

    sealed class ProgramRow : ToggleButton
    {
        readonly Letters name;
        readonly Grid lines = new Grid();
        readonly Glyph mark;
        readonly Border picture = new Border();
        readonly bool blocked;
        Middle under;
        string detail;
        ImageSource shot;

        public Target Target;

        public ProgramRow(Target t)
        {
            Style = Ui.Dress("Row");
            blocked = t.Verdict == Verdict.Blocked;
            Grid g = new Grid();
            Ui.Column(g, new GridLength(76));
            Ui.Column(g, new GridLength(1, GridUnitType.Star));
            Ui.Column(g, new GridLength(32));
            picture.Width = 64;
            picture.Height = 36;
            picture.CornerRadius = new CornerRadius(6);
            picture.HorizontalAlignment = HorizontalAlignment.Left;
            picture.Background = Ui.Paint("Front");
            FrameworkElement sign;
            if (t.Icon == null) sign = new Glyph(t.Whole ? "screen" : "page", 20, "Soft");
            else
            {
                Image i = new Image();
                i.Source = t.Icon;
                i.Width = i.Height = 24;
                RenderOptions.SetBitmapScalingMode(i, BitmapScalingMode.HighQuality);
                sign = i;
            }
            sign.HorizontalAlignment = HorizontalAlignment.Center;
            sign.VerticalAlignment = VerticalAlignment.Center;
            picture.Child = sign;
            Border edge = new Border();
            edge.Width = 64;
            edge.Height = 36;
            edge.HorizontalAlignment = HorizontalAlignment.Left;
            edge.CornerRadius = picture.CornerRadius;
            edge.BorderThickness = new Thickness(1);
            edge.BorderBrush = Ui.Paint("Edge");
            edge.IsHitTestVisible = false;
            if (blocked) picture.Opacity = .45;
            name = new Letters(t.Program);
            Ui.Row(lines, GridLength.Auto);
            Ui.Row(lines, GridLength.Auto);
            lines.VerticalAlignment = VerticalAlignment.Center;
            name.Height = 22;
            lines.Children.Add(name);
            Grid.SetColumn(lines, 1);
            mark = new Glyph("lock", 20, "Soft");
            mark.HorizontalAlignment = HorizontalAlignment.Right;
            mark.Visibility = blocked ? Visibility.Visible : Visibility.Hidden;
            Grid.SetColumn(mark, 2);
            g.Children.Add(picture);
            g.Children.Add(edge);
            g.Children.Add(lines);
            g.Children.Add(mark);
            Content = g;
            IsEnabled = !blocked;
            Set(t);
        }

        public Border Picture { get { return picture; } }

        public void Set(Target t)
        {
            Target = t;
            if (t.Shot != null && t.Shot != shot)
            {
                ImageBrush b = new ImageBrush(t.Shot);
                b.Stretch = Stretch.UniformToFill;
                b.AlignmentY = AlignmentY.Top;
                RenderOptions.SetBitmapScalingMode(b, BitmapScalingMode.HighQuality);
                Border over = new Border();
                over.CornerRadius = picture.CornerRadius;
                over.Background = b;
                if (shot == null && IsVisible) Motion.To(over, OpacityProperty, 0, 1, 240, 0);
                picture.Child = over;
                shot = t.Shot;
            }
            string now = t.Note ?? (t.Title == t.Program ? t.File : t.Title);
            if (now == detail) return;
            detail = now;
            if (under != null) lines.Children.Remove(under);
            under = new Middle(now, 13.33, "Soft");
            Grid.SetRow(under, 1);
            lines.Children.Add(under);
            Ui.AutoSay(this, t.Program + ", " + now);
        }

        public void Pick(bool on)
        {
            IsChecked = on;
            name.Bold = on;
        }
    }

    sealed class PickPage : Page
    {
        const double Over = 12;

        readonly MainWindow home;
        readonly Settings settings;
        readonly Shelves shelves = new Shelves(56);
        readonly Border trouble;
        readonly TextBlock why;
        readonly Button go;
        readonly DispatcherTimer timer = new DispatcherTimer();
        readonly Dictionary<IntPtr, int> ranks = new Dictionary<IntPtr, int>();
        readonly List<ProgramRow> rows = new List<ProgramRow>();
        int lowest;
        bool scanning, scanned, shown;
        Target picked;

        public PickPage(MainWindow home, Settings settings)
        {
            this.home = home;
            this.settings = settings;
            why = Ui.Text("");
            why.Foreground = Ui.Paint("Ink");
            trouble = Ui.Panel(why, 4);
            trouble.Padding = new Thickness(16, 12, 16, 12);
            trouble.Background = Ui.Paint("Front");
            trouble.Visibility = Visibility.Collapsed;
            Add(trouble, 0);
            shelves.MinHeight = 112;
            Fill(shelves, 0);
            int[] sizes = { 720, 1080, 1440, 2160 }, rates = { 30, 60, 120, 0 };
            Segments size = new Segments("Panel", "720p", "1080p", "1440p", "4K"), rate = new Segments("Panel", "30 fps", "60 fps", "120 fps", "Unlimited");
            size.Pick(Array.IndexOf(sizes, settings.Lines), true);
            rate.Pick(Array.IndexOf(rates, settings.Fps), true);
            size.Picked += delegate (int i) { settings.Lines = sizes[i]; settings.Save(); };
            rate.Picked += delegate (int i) { settings.Fps = rates[i]; settings.Save(); };
            Ui.Tip(size[0], "Lowest delay. Good for weak connections.", Over);
            Ui.Tip(size[1], "Sharp, with little delay.", Over);
            Ui.Tip(size[2], "Sharper. Your friend needs a screen above 1080p.", Over);
            Ui.Tip(size[3], "The sharpest. Needs a 4K screen, a fast connection and two strong PCs.", Over);
            Ui.Tip(rate[0], "For a busy PC or a weak connection.", Over + 56);
            Ui.Tip(rate[1], "Smooth on every screen.", Over + 56);
            Ui.Tip(rate[2], "Smoother. Your friend needs a screen above 60 Hz.", Over + 56);
            Ui.Tip(rate[3], "As many as your friend\u2019s screen can show. Needs a strong PC on both sides.", Over + 56);
            Add(size, 20);
            Add(rate, 8);
            go = Add(Ui.Push("MainPush", "Share", null, Go), 16);
            go.IsEnabled = false;
            timer.Interval = TimeSpan.FromSeconds(2);
            timer.Tick += delegate { if (home.IsActive) Scan(); };
            timer.Start();
            home.Activated += Awake;
            foreach (FrameworkElement e in Groups) e.Opacity = 0;
            Scan();
        }

        void Awake(object sender, EventArgs e) { Scan(); }

        public override void Close()
        {
            timer.Stop();
            home.Activated -= Awake;
        }

        public override void Enter(int wait, int way)
        {
            entered = wait;
            from = way;
            Appear();
        }

        public override double Least { get { return 332; } }

        int entered = -1, from;

        void Appear()
        {
            if (shown || entered < 0 || !scanned) return;
            shown = true;
            for (int i = 0; i < rows.Count && i < 8; i++) rows[i].Opacity = 0;
            home.Open(delegate
            {
                Motion.To(shelves, OpacityProperty, 0, 1, 260, entered);
                for (int i = 0; i < rows.Count && i < 8; i++) Motion.Enter(rows[i], entered + i * 30, from);
                int k = 0;
                foreach (FrameworkElement e in Groups) if (e != shelves) Motion.Enter(e, entered + 90 + k++ * 45, from);
            });
        }

        public void Trouble(string text)
        {
            why.Text = Ui.Tidy(text ?? "");
            trouble.Visibility = string.IsNullOrEmpty(text) ? Visibility.Collapsed : Visibility.Visible;
            shelves.Margin = new Thickness(0, trouble.Visibility == Visibility.Visible ? 12 : 0, 0, 0);
        }

        public override void Tell(ShareState s)
        {
            Trouble(s.Problem);
            Call(s.Broken);
        }

        bool broken;

        void Call(bool now)
        {
            broken = now;
            go.IsEnabled = broken || picked != null;
            Ui.Label(go, broken ? "Try again" : "Share", null);
        }

        void Scan()
        {
            if (scanning) return;
            scanning = true;
            IntPtr window = new WindowInteropHelper(home).Handle;
            Targets.Look(window).ContinueWith(delegate (Task<List<Target>> t)
            {
                Dispatcher.BeginInvoke(new Action(delegate
                {
                    scanning = false;
                    if (!t.IsFaulted)
                    {
                        foreach (Target one in t.Result) if (one.Whole) one.Window = window;
                        Fill(t.Result);
                    }
                    else Log.Say("programs: " + t.Exception.InnerException.Message);
                    scanned = true;
                    Appear();
                }));
            });
        }

        static int Group(Target t) { return t.Whole ? 2 : t.Verdict == Verdict.Fine ? 0 : t.Verdict == Verdict.Careful ? 1 : 3; }

        void Fill(List<Target> found)
        {
            int first = lowest;
            for (int i = found.Count - 1; i >= 0; i--) if (!ranks.ContainsKey(found[i].Window)) ranks[found[i].Window] = --first;
            if (!scanned) foreach (Target t in found) if (t.Path.Length > 0 && string.Equals(t.Path, settings.LastPath, StringComparison.OrdinalIgnoreCase)) ranks[t.Window] = --first;
            lowest = first;
            found.Sort(delegate (Target a, Target b)
            {
                int g = Group(a).CompareTo(Group(b));
                return g != 0 ? g : ranks[a.Window].CompareTo(ranks[b.Window]);
            });
            bool same = found.Count == rows.Count;
            for (int i = 0; same && i < rows.Count; i++) same = rows[i].Target.Window == found[i].Window && rows[i].Target.Verdict == found[i].Verdict && rows[i].Target.Program == found[i].Program;
            if (same) for (int i = 0; i < rows.Count; i++) rows[i].Set(found[i]);
            else
            {
                Dictionary<IntPtr, double> before = new Dictionary<IntPtr, double>();
                for (int i = 0; i < rows.Count; i++) before[rows[i].Target.Window] = i * 56;
                rows.Clear();
                shelves.Rows.Clear();
                foreach (Target t in found)
                {
                    ProgramRow r = new ProgramRow(t);
                    r.Click += delegate { Pick(r.Target, r); };
                    r.MouseDoubleClick += delegate { if (go.IsEnabled) Go(); };
                    double was;
                    if (shown && before.TryGetValue(t.Window, out was) && was != rows.Count * 56)
                    {
                        TranslateTransform m = new TranslateTransform();
                        r.RenderTransform = m;
                        Motion.Across(m, TranslateTransform.YProperty, 0, 1, 0);
                        Motion.To(m, TranslateTransform.YProperty, was - rows.Count * 56, 0, 320, 0);
                    }
                    else if (shown && !before.ContainsKey(t.Window)) Motion.Enter(r, 80, new Point(.5, .5));
                    rows.Add(r);
                    shelves.Rows.Add(r);
                }
            }
            Target now = null;
            foreach (Target t in found) if (picked != null && t.Window == picked.Window && t.Whole == picked.Whole) now = t;
            string path = picked == null ? settings.LastPath : picked.Path;
            if (now == null && path.Length > 0) foreach (Target t in found) if (now == null && t.Verdict != Verdict.Blocked && string.Equals(t.Path, path, StringComparison.OrdinalIgnoreCase)) now = t;
            if (now == null) foreach (Target t in found) if (now == null && t.Verdict == Verdict.Fine) now = t;
            Pick(now, null);
        }

        void Pick(Target t, ProgramRow clicked)
        {
            bool other = t != null && (picked == null || picked.Window != t.Window || picked.Whole != t.Whole);
            picked = t;
            foreach (ProgramRow r in rows) r.Pick(t != null && r.Target.Window == t.Window && r.Target.Whole == t.Whole);
            if (clicked != null && !t.Whole)
            {
                settings.LastPath = t.Path;
                settings.Save();
            }
            if (clicked != null && other && t.Shot != null) home.Scene.Grow(new Rect(clicked.Picture.TranslatePoint(new Point(), home.Scene), new Size(64, 36)), t.Shot);
            home.Scene.Set(t, t == null ? "Start your game" : t.Program, t == null ? "It shows up here as soon as it runs." : t.Whole ? "Your friend will see this screen and use everything on it." : t.Verdict == Verdict.Careful ? t.Note + "." : "This is what your friend will see.");
            Call(broken);
        }

        void Go()
        {
            if (broken) { home.OpenShare(); return; }
            if (picked == null) return;
            Target t = picked;
            if (t.Verdict == Verdict.Careful)
                home.Ask(go, "Share " + t.Named + "?", (t.Whole ? "They can use everything on it: files, accounts and settings" : t.Note) + ". Only share it with someone you\u2019d leave alone at your PC.", "Share anyway", delegate { home.Share(t); });
            else home.Share(t);
        }
    }

    sealed class Half : FrameworkElement
    {
        public static readonly DependencyProperty TornProperty = DependencyProperty.Register("Torn", typeof(double), typeof(Half), new FrameworkPropertyMetadata(0.0, FrameworkPropertyMetadataOptions.AffectsRender));
        readonly bool right;

        public Half(bool right)
        {
            this.right = right;
            IsHitTestVisible = false;
        }

        protected override void OnRender(DrawingContext d)
        {
            double torn = Math.Max(0, Math.Min(1, (double)GetValue(TornProperty))), w = ActualWidth - 4 * torn, h = ActualHeight, bite = 9 * Math.Max(0, 1 - 2 * torn), round = Math.Max(0, 2 * torn - 1) * 16, inner = Math.Max(bite, round);
            if (w <= 0 || h <= 0) return;
            StreamGeometry g = new StreamGeometry();
            using (StreamGeometryContext c = g.Open())
            {
                SweepDirection turn = bite > 0 ? SweepDirection.Counterclockwise : SweepDirection.Clockwise;
                c.BeginFigure(new Point(16, 0), true, true);
                c.LineTo(new Point(w - inner, 0), true, false);
                if (inner > 0) c.ArcTo(new Point(w, inner), new Size(inner, inner), 0, false, turn, true, false);
                c.LineTo(new Point(w, h - inner), true, false);
                if (inner > 0) c.ArcTo(new Point(w - inner, h), new Size(inner, inner), 0, false, turn, true, false);
                c.LineTo(new Point(16, h), true, false);
                c.ArcTo(new Point(0, h - 16), new Size(16, 16), 0, false, SweepDirection.Clockwise, true, false);
                c.LineTo(new Point(0, 16), true, false);
                c.ArcTo(new Point(16, 0), new Size(16, 16), 0, false, SweepDirection.Clockwise, true, false);
            }
            g.Freeze();
            if (right) d.PushTransform(new MatrixTransform(-1, 0, 0, 1, ActualWidth, 0));
            d.DrawGeometry(Ui.Paint("Panel"), null, g);
            if (torn < .5)
                for (double y = 18; y < h - 18; y += 9) d.DrawRectangle(Ui.Paint("Ground"), null, new Rect(w - 1, y, 1, 5));
            if (right) d.Pop();
        }
    }

    sealed class CouchPage : Page
    {
        const double High = 124, Seat = 220;
        enum View { None, Invite, Ask, Live }

        readonly MainWindow home;
        readonly Half[] halves = { new Half(false), new Half(true) };
        readonly ToggleButton[] seats = new ToggleButton[2];
        readonly Letters[] names = new Letters[2];
        readonly Words[] doing = new Words[2];
        readonly Grid[] tickets = new Grid[2], people = new Grid[2];
        readonly Letters id = new Letters(""), first = new Letters(""), second = new Letters("");
        readonly Slab light = new Slab("Leaf", 16);
        readonly Grid invite = new Grid(), ask = new Grid(), live = new Grid();
        readonly Words waiting = new Words(Ui.Text);
        readonly Button copy, let, stop;
        readonly Switch[] uses = { new Switch("Keyboard"), new Switch("Mouse"), new Switch("Controller") };
        readonly Words theirs = new Words(Ui.Small);
        readonly Roll[] facts = { new Roll(16, "Ink"), new Roll(16, "Ink"), new Roll(16, "Ink") };
        readonly FrameworkElement way;
        readonly DispatcherTimer back = new DispatcherTimer();
        View view = View.None;
        bool pressed;
        int side = -1;
        string password = "";

        public CouchPage(MainWindow home)
        {
            this.home = home;
            Grid couch = new Grid();
            couch.Height = High;
            couch.VerticalAlignment = VerticalAlignment.Top;
            for (int i = 0; i < 2; i++)
            {
                int me = i;
                halves[i].Width = 224;
                halves[i].HorizontalAlignment = i == 0 ? HorizontalAlignment.Left : HorizontalAlignment.Right;
                halves[i].RenderTransformOrigin = new Point(i == 0 ? 1 : 0, 0);
                couch.Children.Add(halves[i]);
            }
            couch.Children.Add(light);
            for (int i = 0; i < 2; i++)
            {
                int me = i;
                tickets[i] = new Grid();
                tickets[i].Children.Add(i == 0 ? Ui.Stack(Ui.Small("Stream ID"), Ui.At(id, 0, 8, 0, 0)) : Ui.Stack(Ui.Small("Password"), Ui.At(first, 0, 8, 0, 0), Ui.At(second, 0, 4, 0, 0)));
                people[i] = new Grid();
                names[i] = new Letters(i == 0 ? "You" : "");
                names[i].Dress(36, Ui.Display, FontWeights.Bold);
                names[i].MaxWidth = 180;
                names[i].HorizontalAlignment = HorizontalAlignment.Left;
                names[i].VerticalAlignment = VerticalAlignment.Bottom;
                doing[i] = new Words(delegate (string s) { TextBlock t = Ui.Small(s); if (s == "Playing") t.Foreground = Ui.Paint("Ground"); return t; });
                people[i].Children.Add(doing[i]);
                people[i].Children.Add(names[i]);
                people[i].Opacity = 0;
                Grid both = new Grid();
                both.Width = 180;
                both.Height = High - 36;
                both.Children.Add(tickets[i]);
                both.Children.Add(people[i]);
                ToggleButton b = seats[i] = new ToggleButton();
                b.Style = Ui.Dress("Seat");
                b.Width = Seat;
                b.HorizontalAlignment = i == 0 ? HorizontalAlignment.Left : HorizontalAlignment.Right;
                b.Content = both;
                b.IsHitTestVisible = b.Focusable = false;
                b.Click += delegate
                {
                    b.IsChecked = me == side;
                    if (me != side) home.Pass();
                };
                couch.Children.Add(b);
            }
            foreach (Letters l in new Letters[] { id, first, second })
            {
                l.Dress(18, Ui.Plain, FontWeights.Normal);
                l.HorizontalAlignment = HorizontalAlignment.Left;
            }
            Grid under = new Grid();
            under.Margin = new Thickness(0, High, 0, 0);

            copy = Ui.At(Ui.Push("MainPush", "Copy invite", null, Copy), 0, 16, 0, 0);
            Stack(invite, copy, Ui.At(waiting, 0, 16, 0, 0));
            back.Interval = TimeSpan.FromSeconds(2.5);
            back.Tick += delegate { back.Stop(); Ui.Label(copy, "Copy invite", null); };

            let = Ui.At(Ui.Push("MainPush", "Let them play", null, delegate { pressed = true; home.Admit(true); }), 0, 16, 0, 0);
            Stack(ask, let, Ui.At(Ui.Columns(8, Ui.Push("Quiet", "Watch only", null, delegate { home.Admit(false); }), Ui.Push("Quiet", "Deny", null, home.Decline)), 0, 8, 0, 0), Ui.At(Ui.Small("Ctrl+Shift+F9 lets them play without leaving the game."), 0, 16, 0, 0));

            string[] labels = { "Delay", "Picture", "Connection" };
            FrameworkElement[] cells = new FrameworkElement[3];
            for (int i = 0; i < 3; i++) cells[i] = Ui.Stack(Ui.Small(labels[i]), facts[i]);
            way = cells[2];
            for (int i = 0; i < 3; i++) uses[i].Click += delegate { home.SetInputs(uses[0].IsChecked == true, uses[1].IsChecked == true, uses[2].IsChecked == true); };
            Stack(live, Ui.At(Ui.Small("Ctrl+Shift+F9 switches who plays without leaving the game."), 0, 12, 0, 0), Ui.At(Ui.Columns(8, cells), 0, 28, 0, 0), Ui.At(theirs, 0, 28, 0, 0), Ui.Columns(8, uses));

            foreach (Grid g in new Grid[] { invite, ask, live })
            {
                g.Opacity = 0;
                g.Visibility = Visibility.Hidden;
                under.Children.Add(g);
            }
            Grid all = new Grid();
            all.Children.Add(couch);
            all.Children.Add(under);
            Fill(all, 0);
            stop = Add(Ui.Push("Quiet", "Stop sharing", null, home.StopSharing), 16);
        }

        static void Stack(Grid g, params UIElement[] parts) { g.Children.Add(Ui.Stack(parts)); }

        void Copy()
        {
            bool done = home.CopyInvite(id.Text, password);
            Ui.Label(copy, done ? "Copied" : "Try again", done ? "check" : null);
            back.Stop();
            back.Start();
        }

        public override void Close() { back.Stop(); }

        static Rect Place(int side) { return new Rect(side == 0 ? 0 : 228, 0, Seat, High); }

        void Turn(View to)
        {
            View was = view;
            view = to;
            bool moves = was != View.None, together = to != View.Invite, tears = moves && together == (was == View.Invite);
            for (int i = 0; i < 2; i++)
            {
                if (tears) Motion.To(halves[i], Half.TornProperty, null, together ? 1 : 0, 520, 0);
                else if (!moves) halves[i].SetValue(Half.TornProperty, together ? 1.0 : 0.0);
                if (tears && together) Rip(halves[i], i == 0 ? -1 : 1);
                Motion.Show(tickets[i], !together, together ? 0 : 120);
                Motion.Show(people[i], together, together ? 180 : 0);
                seats[i].IsHitTestVisible = seats[i].Focusable = to == View.Live;
            }
            Grid[] sets = { invite, ask, live };
            for (int i = 0; i < 3; i++)
            {
                bool on = i == (int)to - 1;
                if (!on) { if (sets[i].IsHitTestVisible) Motion.Show(sets[i], false, 0); continue; }
                sets[i].BeginAnimation(OpacityProperty, null);
                sets[i].Visibility = Visibility.Visible;
                sets[i].Opacity = 1;
                sets[i].IsHitTestVisible = true;
                if (!moves) continue;
                int k = 0;
                foreach (FrameworkElement e in ((StackPanel)sets[i].Children[0]).Children) Motion.Enter(e, 120 + k++ * 45, new Point(.5, .5));
            }
            if (moves) Ui.Settle(this, 300);
            Motion.Show(stop, to != View.Ask, to == View.Ask ? 0 : 160);
            if (to != View.Live)
            {
                side = -1;
                Motion.To(light, OpacityProperty, null, 0, 160, 0);
                for (int i = 0; i < 2; i++) { Motion.Tint(seats[i], "Ink", 160, 0); seats[i].IsChecked = false; doing[i].Text = ""; }
            }
        }

        static void Rip(Half h, int way)
        {
            RotateTransform r = new RotateTransform();
            TranslateTransform t = new TranslateTransform();
            TransformGroup g = new TransformGroup();
            g.Children.Add(r);
            g.Children.Add(t);
            h.RenderTransform = g;
            double[] when = { 0, .28, .62, 1 }, turn = { 0, 2.2, -.5, 0 }, off = { 0, 9, -2, 0 }, fall = { 0, 7, -1, 0 };
            DoubleAnimationUsingKeyFrames a = new DoubleAnimationUsingKeyFrames(), x = new DoubleAnimationUsingKeyFrames(), y = new DoubleAnimationUsingKeyFrames();
            KeySpline soft = new KeySpline(.3, 0, .2, 1);
            for (int i = 0; i < 4; i++)
            {
                KeyTime at = KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(when[i] * 620));
                a.KeyFrames.Add(new SplineDoubleKeyFrame(turn[i] * way, at, soft));
                x.KeyFrames.Add(new SplineDoubleKeyFrame(off[i] * way, at, soft));
                y.KeyFrames.Add(new SplineDoubleKeyFrame(fall[i], at, soft));
            }
            r.BeginAnimation(RotateTransform.AngleProperty, a);
            t.BeginAnimation(TranslateTransform.XProperty, x);
            t.BeginAnimation(TranslateTransform.YProperty, y);
        }

        void Give(bool theirs)
        {
            int to = theirs ? 1 : 0;
            if (to == side) return;
            bool fresh = side < 0, handed = fresh && pressed && theirs;
            side = to;
            pressed = false;
            Rect at = Place(to);
            if (fresh)
            {
                light.BeginAnimation(OpacityProperty, null);
                light.Opacity = 1;
                if (handed)
                {
                    light.Put(new Rect(0, High + 16, 448, 56));
                    light.Move(at, 620);
                }
                else
                {
                    Rect small = at;
                    small.Inflate(-10, -6);
                    light.Put(small);
                    light.Move(at, 320);
                    Motion.To(light, OpacityProperty, 0, 1, 220, 0);
                }
            }
            else light.Move(at, 460);
            for (int i = 0; i < 2; i++)
            {
                bool on = i == to;
                seats[i].IsChecked = on;
                Motion.Tint(seats[i], on ? "Ground" : "Ink", 180, on ? (handed ? 260 : fresh ? 0 : 140) : 40);
                doing[i].Text = on ? "Playing" : "Watching";
                Ui.AutoSay(seats[i], names[i].Text + (on ? ", playing" : ", watching. Hand over the controls"));
            }
        }

        public override void Tell(ShareState s)
        {
            View now = s.Stage == Stage.Asking ? View.Ask : s.Stage == Stage.Together ? View.Live : View.Invite;
            if (s.Friend.Length > 0 && names[1].Text != s.Friend)
            {
                names[1].Text = s.Friend;
                bool wide = Ui.Wide(s.Friend, 36, Ui.Display, FontWeights.Bold) > 178;
                names[1].Dress(wide ? 24 : 36, Ui.Display, FontWeights.Bold);
                names[1].Wraps = wide;
            }
            if (now != view) Turn(now);
            string game = s.Target == null ? "" : s.Target.Whole ? "this whole PC" : s.Target.Program, title = s.Target == null ? "" : s.Target.Program;
            if (now == View.Invite)
            {
                if (s.Id.Length > 0) id.Text = s.Id;
                password = s.Password;
                string[] p = s.Password.Split('-');
                if (p.Length == 6)
                {
                    first.Text = string.Join("-", p, 0, 3);
                    second.Text = string.Join("-", p, 3, 3);
                }
                copy.IsEnabled = s.Id.Length > 0;
                home.Scene.Set(s.Target, title, "Send your friend this invite.");
                waiting.Text = s.OldFriend ? "Your friend tried the old web page. They need the Cat Link app now." : s.Stage == Stage.Waiting ? "Waiting for your friend. They open Cat Link, choose Play and paste it." : "Preparing the stream.";
            }
            else if (now == View.Ask) home.Scene.Set(s.Target, s.Friend + " wants to join", s.Target.Whole ? "They\u2019ll see this screen and can use everything on it." : "They\u2019ll see and control " + game + ", nothing else.");
            else
            {
                Give(s.Playing);
                home.Scene.Set(s.Target, title, s.Away ? "Paused until you\u2019re back in the game." : s.Bad || !s.Good || s.Mute ? s.Seen + "." : s.Friend + " sees the picture." + (s.Playing ? " Your own keys still work too." : ""));
                facts[0].Text = s.Up && s.Ping > 0 ? s.Ping + " ms" : "\u2013";
                facts[1].Text = s.Up && s.Fps > 0 ? (s.Lines > 0 ? s.Lines + "p, " : "") + s.Fps + " fps" : "\u2013";
                facts[2].Text = !s.Up ? "Opening" : s.Relayed ? "Relayed" : "Direct";
                Ui.Tip(way, !s.Up ? "Connecting your PCs." : s.Relayed ? "Your networks don\u2019t allow a direct connection, so everything goes through a VDO.Ninja server. That adds delay. A VPN on one of the PCs is the usual reason." : "Directly from this PC to theirs.");
                Ui.Tip((FrameworkElement)facts[1].Parent, "What " + s.Friend + " sees right now. On a weak connection it gets softer to stay smooth.");
                theirs.Text = s.Friend + " can use";
                uses[0].IsChecked = s.Keyboard;
                uses[1].IsChecked = s.Mouse;
                uses[2].IsChecked = s.Controller;
            }
        }
    }

    sealed class PadPage : Page
    {
        readonly Dictionary<string, string> map;
        readonly Dictionary<string, Letters> keys = new Dictionary<string, Letters>();
        readonly Dictionary<string, ToggleButton> rows = new Dictionary<string, ToggleButton>();
        readonly Action changed;
        readonly Button clear;
        string waiting;

        public PadPage(string program, Dictionary<string, string> map, Action changed, Action done)
        {
            this.map = map;
            this.changed = changed;
            Add(Ui.Title("Controller buttons"), 0);
            Add(Ui.Text("Pick a button, then press the key or mouse button it should use in " + program + "."), 8);
            Shelves list = new Shelves(48);
            list.MinHeight = 160;
            foreach (string c in KeyMap.PadControls)
            {
                string control = c;
                ToggleButton b = new ToggleButton();
                b.Style = Ui.Dress("RowUp");
                b.Height = 48;
                Letters key = new Letters("");
                key.HorizontalAlignment = HorizontalAlignment.Right;
                Grid g = new Grid();
                g.Children.Add(new Letters(KeyMap.PadName(c)));
                g.Children.Add(key);
                b.Content = g;
                b.Click += delegate { Wait(control); };
                keys[c] = key;
                rows[c] = b;
                list.Rows.Add(b);
            }
            Fill(list, 24);
            clear = Ui.Push("QuietUp", "Clear", null, delegate { Set(""); });
            Button reset = Ui.Push("QuietUp", "Reset all", null, delegate
            {
                map.Clear();
                foreach (KeyValuePair<string, string> p in KeyMap.DefaultPad()) map[p.Key] = p.Value;
                changed();
                Wait(null);
            });
            Add(Ui.Columns(8, clear, reset), 16);
            Add(Ui.Push("MainPush", "Done", null, done), 24);
            ComponentDispatcher.ThreadFilterMessage += Typed;
            PreviewMouseDown += Clicked;
            Wait(null);
        }

        public override void Close() { ComponentDispatcher.ThreadFilterMessage -= Typed; }

        void Wait(string control)
        {
            waiting = control;
            clear.IsEnabled = control != null;
            foreach (string c in KeyMap.PadControls)
            {
                string code;
                map.TryGetValue(c, out code);
                bool now = c == control;
                rows[c].IsChecked = now;
                keys[c].Text = now ? "Press a key" : KeyMap.Name(code);
                keys[c].Paint = now ? "Leaf" : string.IsNullOrEmpty(code) ? "Soft" : "Ink";
                Ui.AutoSay(rows[c], KeyMap.PadName(c) + ", " + keys[c].Text);
            }
        }

        void Set(string code)
        {
            if (waiting == null) return;
            map[waiting] = code;
            changed();
            Wait(null);
        }

        void Clicked(object sender, MouseButtonEventArgs e)
        {
            if (waiting == null || !rows[waiting].IsMouseOver) return;
            e.Handled = true;
            Set(e.ChangedButton == MouseButton.Left ? "Mouse0" : e.ChangedButton == MouseButton.Right ? "Mouse2" : "Mouse1");
        }

        void Typed(ref MSG m, ref bool handled)
        {
            if (waiting == null || (m.message != 0x0100 && m.message != 0x0104)) return;
            long l = m.lParam.ToInt64();
            string code = KeyMap.FromScan((int)((l >> 16) & 0xFF) | ((l & 0x1000000) != 0 ? 0x100 : 0), false);
            handled = true;
            if (code != null) Set(code);
        }
    }

    sealed class PlayPage : Page
    {
        readonly Field name, id, password;
        readonly Button go;
        readonly DispatcherTimer back = new DispatcherTimer();
        readonly MainWindow home;
        readonly string why, more;
        static string used = "";
        bool filled;
        int cameBy = -1000;

        public PlayPage(MainWindow home, string known, string lastId, string lastPassword, string why, string more)
        {
            this.home = home;
            this.why = why;
            this.more = more;
            name = new Field("Your name", 24, delegate (string s) { return Codec.Clean(s, 24).Length == 0 ? "Your friend sees this name when you join." : null; });
            id = new Field("Stream ID", 200, delegate (string s) { return Invite.CleanId(s).Length == Invite.IdLength ? null : "It has " + Invite.IdLength + " letters and numbers."; });
            password = new Field("Password", 200, delegate (string s) { return Invite.CleanPassword(s).Length == Invite.PasswordLength ? null : "It has " + Invite.PasswordLength + " letters and numbers."; });
            name.Text = known;
            id.Text = lastId;
            password.Text = lastPassword;
            name.Box.Width = id.Box.Width = 220;
            name.Box.HorizontalAlignment = id.Box.HorizontalAlignment = HorizontalAlignment.Left;
            foreach (Field f in new Field[] { name, id, password })
            {
                f.Entered += Go;
                f.Changed += delegate { back.Stop(); Call(); };
            }
            DataObject.AddPastingHandler(id.Box, Pasting);
            DataObject.AddPastingHandler(password.Box, Pasting);
            Add(id, 0);
            Add(password, 20);
            Add(name, 20);
            Space();
            go = Add(Ui.Push("MainPush", "Join", null, Go), 16);
            back.Interval = TimeSpan.FromSeconds(3);
            back.Tick += delegate { back.Stop(); Call(); };
            home.Activated += Awake;
            Loaded += delegate { if (!Look()) Call(); };
            Say();
            Call();
        }

        void Say()
        {
            if (filled) home.Scene.Set(null, "Join a friend", "Invite filled in. Press Join, then your friend has to allow it.");
            else if (!string.IsNullOrEmpty(why)) home.Scene.Set(null, why, more ?? "");
            else if (Ready) home.Scene.Set(null, "Join a friend", "Press Join to get back in, or copy a new invite.");
            else home.Scene.Set(null, "Join a friend", "Copy the invite they sent you and it fills in here.");
        }

        bool Ready { get { return Invite.CleanId(id.Text).Length > 0 || Invite.CleanPassword(password.Text).Length > 0; } }

        void Call() { if (!back.IsEnabled) Ui.Label(go, Ready ? "Join" : "Paste invite", null); }

        void Awake(object sender, EventArgs e) { Look(); }

        static string Copied()
        {
            try { return Clipboard.ContainsText() ? Clipboard.GetText() : ""; }
            catch (System.Runtime.InteropServices.COMException) { return ""; }
        }

        bool Look()
        {
            string text = Copied(), i, p;
            if (text.Length == 0 || text.Length > 4000 || !Invite.Read(text, out i, out p) || i == used || i == Invite.CleanId(id.Text)) return false;
            cameBy = Environment.TickCount;
            return Take(text);
        }

        bool Take(string text)
        {
            string i, p;
            if (!Invite.Read(text, out i, out p)) return false;
            filled = true;
            id.Text = i;
            password.Text = Invite.Space(p);
            id.Check();
            password.Check();
            foreach (Field f in new Field[] { id, password }) Motion.To(f.Box, OpacityProperty, 0, 1, 420, 0);
            Say();
            Call();
            if (name.Text.Length == 0) name.Box.Focus();
            else go.Focus();
            return true;
        }

        void Pasting(object sender, DataObjectPastingEventArgs e)
        {
            string text = e.DataObject.GetData(DataFormats.UnicodeText) as string;
            if (text != null && Take(text)) e.CancelCommand();
        }

        public override void Close()
        {
            back.Stop();
            home.Activated -= Awake;
        }

        void Go()
        {
            if (Environment.TickCount - cameBy < 400) return;
            if (!Ready)
            {
                if (Take(Copied())) return;
                back.Stop();
                back.Start();
                Ui.Label(go, "Copy the invite first", null);
                Motion.Shake(go);
                return;
            }
            bool a = id.Check(), b = password.Check(), c = name.Check();
            foreach (Field f in new Field[] { id, password, name }) f.Refuse();
            if (!a) id.Box.Focus();
            else if (!b) password.Box.Focus();
            else if (!c) name.Box.Focus();
            else
            {
                used = Invite.CleanId(id.Text);
                home.Join(Codec.Clean(name.Text, 24), used, Invite.CleanPassword(password.Text));
            }
        }
    }

    sealed class Steps : Grid
    {
        const double Bit = 48;
        readonly Border[] parts = new Border[3];
        readonly Border bit = new Border();
        readonly TranslateTransform at = new TranslateTransform();
        int now = -1;

        public Steps()
        {
            for (int i = 0; i < parts.Length; i++)
            {
                if (i > 0) Ui.Column(this, new GridLength(8));
                Ui.Column(this, new GridLength(1, GridUnitType.Star));
                Border b = parts[i] = new Border();
                b.Height = 4;
                b.CornerRadius = new CornerRadius(2);
                b.ClipToBounds = true;
                Grid.SetColumn(b, i * 2);
                Children.Add(b);
            }
            bit.Background = Ui.Paint("Leaf");
            bit.CornerRadius = new CornerRadius(2);
            bit.HorizontalAlignment = HorizontalAlignment.Left;
            bit.RenderTransform = at;
            bit.Width = Bit;
            parts[0].SizeChanged += delegate { if (now >= 0) Run(); };
        }

        public int Now
        {
            set
            {
                if (now == value) return;
                now = value;
                Visibility = now < 0 ? Visibility.Hidden : Visibility.Visible;
                at.BeginAnimation(TranslateTransform.XProperty, null);
                for (int i = 0; i < parts.Length; i++)
                {
                    parts[i].Child = null;
                    parts[i].Background = Ui.Paint(i < now ? "Leaf" : "Front");
                }
                if (now >= 0) Run();
            }
        }

        void Run()
        {
            if (parts[now].ActualWidth <= 0) return;
            parts[now].Child = bit;
            DoubleAnimation a = new DoubleAnimation(-Bit, parts[now].ActualWidth, TimeSpan.FromSeconds(1.2));
            SineEase e = new SineEase();
            e.EasingMode = EasingMode.EaseInOut;
            a.EasingFunction = e;
            a.RepeatBehavior = RepeatBehavior.Forever;
            at.BeginAnimation(TranslateTransform.XProperty, a);
        }
    }

    sealed class JoinPage : Page
    {
        readonly MainWindow home;
        readonly Steps steps = new Steps();
        readonly Button back, leave;

        public JoinPage(MainWindow home)
        {
            this.home = home;
            Add(steps, 12);
            back = Add(Ui.Push("MainPush", "Back to the game", null, home.BackToGame), 24);
            Space();
            leave = Add(Ui.Push("Quiet", "Cancel", null, home.LeaveGame), 32);
        }

        public void Say(Way way, string head, string detail)
        {
            home.Scene.Set(null, head, detail);
            steps.Now = way == Way.In ? -1 : way == Way.Asking ? 2 : way == Way.Opening ? 0 : 1;
            back.Visibility = way == Way.In ? Visibility.Visible : Visibility.Hidden;
            Ui.Label(leave, way == Way.In || way == Way.Lost ? "Leave the game" : "Cancel", null);
        }
    }
}
