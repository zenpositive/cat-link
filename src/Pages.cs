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
    }

    sealed class ProgramRow : ToggleButton
    {
        readonly Letters name;
        readonly Grid lines = new Grid();
        readonly Glyph mark;
        Middle under;
        string detail;

        public Target Target;

        public ProgramRow(Target t)
        {
            Style = Ui.Dress("Row");
            Grid g = new Grid();
            Ui.Column(g, new GridLength(48));
            Ui.Column(g, new GridLength(1, GridUnitType.Star));
            Ui.Column(g, new GridLength(32));
            FrameworkElement picture;
            if (t.Icon == null) picture = new Glyph(t.Whole ? "screen" : "page", 32, "Soft");
            else
            {
                Image i = new Image();
                i.Source = t.Icon;
                i.Width = i.Height = 32;
                RenderOptions.SetBitmapScalingMode(i, BitmapScalingMode.HighQuality);
                picture = i;
            }
            picture.HorizontalAlignment = HorizontalAlignment.Left;
            if (t.Verdict == Verdict.Blocked) picture.Opacity = .45;
            name = new Letters(t.Program);
            Ui.Row(lines, GridLength.Auto);
            Ui.Row(lines, GridLength.Auto);
            lines.VerticalAlignment = VerticalAlignment.Center;
            name.Height = 22;
            lines.Children.Add(name);
            Grid.SetColumn(lines, 1);
            mark = new Glyph(t.Verdict == Verdict.Blocked ? "lock" : "check", 20, t.Verdict == Verdict.Blocked ? "Soft" : "Leaf");
            mark.HorizontalAlignment = HorizontalAlignment.Right;
            Grid.SetColumn(mark, 2);
            g.Children.Add(picture);
            g.Children.Add(lines);
            g.Children.Add(mark);
            Content = g;
            IsEnabled = t.Verdict != Verdict.Blocked;
            Set(t);
            Pick(false);
        }

        public void Set(Target t)
        {
            Target = t;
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
            mark.Visibility = on || Target.Verdict == Verdict.Blocked ? Visibility.Visible : Visibility.Hidden;
        }
    }

    sealed class PickPage : Page
    {
        const double Over = 28;

        readonly MainWindow home;
        readonly Settings settings;
        readonly Shelves shelves = new Shelves(64);
        readonly Border trouble;
        readonly TextBlock why, empty;
        readonly Button go;
        readonly DispatcherTimer timer = new DispatcherTimer();
        readonly Dictionary<IntPtr, int> ranks = new Dictionary<IntPtr, int>();
        readonly List<ProgramRow> rows = new List<ProgramRow>();
        int lowest;
        bool scanning, ready, broken;
        Target picked;

        public PickPage(MainWindow home, Settings settings)
        {
            this.home = home;
            this.settings = settings;
            Add(Ui.Title("Share a game"), 0);
            why = Ui.Text("");
            why.Foreground = Ui.Paint("Ink");
            trouble = Ui.Panel(why, 8);
            trouble.Padding = new Thickness(16, 12, 16, 12);
            trouble.Background = Ui.Paint("WrongBack");
            trouble.Visibility = Visibility.Collapsed;
            Add(trouble, 16);
            shelves.MinHeight = 208;
            Fill(shelves, 16);
            empty = Ui.At(Ui.Text("Start the game and it shows up here."), 16, 16, 16, 16);
            Segments size = new Segments("720p", "1080p", "1440p"), rate = new Segments("60 fps", "120 fps");
            size.Pick(settings.Lines == 720 ? 0 : settings.Lines == 1440 ? 2 : 1, true);
            rate.Pick(settings.Fps == 120 ? 1 : 0, true);
            size.Picked += delegate (int i) { settings.Lines = i == 0 ? 720 : i == 1 ? 1080 : 1440; settings.Save(); };
            rate.Picked += delegate (int i) { settings.Fps = i == 1 ? 120 : 60; settings.Save(); };
            Ui.Tip(size[0], "Lightest. For slower connections.", Over);
            Ui.Tip(size[1], "Sharp, and still very quick.", Over);
            Ui.Tip(size[2], "Sharpest. Needs up to 60 Mb/s of upload.", Over);
            Ui.Tip(rate[0], "Smooth on every screen.", Over);
            Ui.Tip(rate[1], "Smoothest. Your friend needs a screen above 60 Hz.", Over);
            Grid both = new Grid();
            Ui.Column(both, new GridLength(3, GridUnitType.Star));
            Ui.Column(both, new GridLength(16));
            Ui.Column(both, new GridLength(2, GridUnitType.Star));
            StackPanel left = Ui.Stack(Ui.At(Ui.Small("Picture"), 0, 0, 0, 4), size), right = Ui.Stack(Ui.At(Ui.Small("Frame rate"), 0, 0, 0, 4), rate);
            Grid.SetColumn(right, 2);
            both.Children.Add(left);
            both.Children.Add(right);
            Add(both, 24);
            go = Add(Ui.Push("MainPush", "Getting ready", null, Go), 24);
            go.IsEnabled = false;
            timer.Interval = TimeSpan.FromSeconds(2);
            timer.Tick += delegate { if (home.IsActive) Scan(); };
            timer.Start();
            home.Activated += Awake;
            Scan();
        }

        void Awake(object sender, EventArgs e) { Scan(); }

        public override void Close()
        {
            timer.Stop();
            home.Activated -= Awake;
        }

        public void Trouble(string text, bool calm)
        {
            trouble.Background = Ui.Paint(calm ? "Panel" : "WrongBack");
            why.Text = Ui.Tidy(text ?? "");
            trouble.Visibility = string.IsNullOrEmpty(text) ? Visibility.Collapsed : Visibility.Visible;
        }

        public override void Tell(ShareState s)
        {
            ready = s.Ready;
            broken = s.Broken;
            Trouble(s.Problem, s.Calm);
            Name();
        }

        new void Name()
        {
            go.IsEnabled = broken || (ready && picked != null);
            Ui.Label(go, broken ? "Try again" : !ready ? "Getting ready" : picked == null ? "Pick a program" : picked.Whole ? "Share this whole PC" : "Share " + picked.Program, null);
        }

        void Scan()
        {
            if (scanning) return;
            scanning = true;
            Task.Factory.StartNew<List<Target>>(Targets.Open).ContinueWith(delegate (Task<List<Target>> t)
            {
                Dispatcher.BeginInvoke(new Action(delegate
                {
                    scanning = false;
                    if (!t.IsFaulted) Fill(t.Result);
                    else Log.Say("programs: " + t.Exception.InnerException.Message);
                }));
            });
        }

        static int Group(Target t) { return t.Whole ? 2 : t.Verdict == Verdict.Fine ? 0 : t.Verdict == Verdict.Careful ? 1 : 3; }

        void Fill(List<Target> found)
        {
            int first = lowest;
            for (int i = found.Count - 1; i >= 0; i--) if (!ranks.ContainsKey(found[i].Window)) ranks[found[i].Window] = --first;
            lowest = first;
            found.Add(Target.Pc(new WindowInteropHelper(home).Handle));
            ranks[found[found.Count - 1].Window] = 0;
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
                rows.Clear();
                shelves.Rows.Clear();
                foreach (Target t in found)
                {
                    ProgramRow r = new ProgramRow(t);
                    r.Click += delegate { Pick(r.Target, true); };
                    r.MouseDoubleClick += delegate { if (go.IsEnabled) Go(); };
                    rows.Add(r);
                    shelves.Rows.Add(r);
                }
                if (found.Count == 1) shelves.Rows.Insert(0, empty);
            }
            Target now = null;
            foreach (Target t in found) if (picked != null && t.Window == picked.Window && t.Whole == picked.Whole) now = t;
            string path = picked == null ? settings.LastPath : picked.Path;
            if (now == null && path.Length > 0) foreach (Target t in found) if (now == null && t.Verdict != Verdict.Blocked && string.Equals(t.Path, path, StringComparison.OrdinalIgnoreCase)) now = t;
            Pick(now, false);
        }

        void Pick(Target t, bool keep)
        {
            picked = t;
            foreach (ProgramRow r in rows) r.Pick(t != null && r.Target.Window == t.Window && r.Target.Whole == t.Whole);
            if (keep && !t.Whole)
            {
                settings.LastPath = t.Path;
                settings.Save();
            }
            Name();
        }

        void Go()
        {
            if (broken) { home.OpenShare(); return; }
            if (picked == null || !ready) return;
            Target t = picked;
            if (t.Verdict == Verdict.Careful)
                home.Ask("Share " + t.Named + "?", (t.Whole ? "They can use everything on it: files, accounts and settings" : t.Note) + ". Only share it with someone you\u2019d leave alone at your PC.", "Share it", delegate { home.Share(t); });
            else home.Share(t);
        }
    }

    sealed class InvitePage : Page
    {
        readonly Letters id = new Letters(""), password = new Letters("");
        readonly TextBlock state = Ui.Text("");
        readonly Button copy;
        readonly DispatcherTimer back = new DispatcherTimer();

        public InvitePage(MainWindow home)
        {
            Add(Ui.Title("Invite your friend"), 0);
            Add(Ui.Text("They open Cat Link, choose Play and paste this."), 8);
            Border card = Ui.Panel(Ui.Stack(Ui.Small("Stream ID"), Ui.At(id, 0, 4, 0, 0), Ui.At(Ui.Small("Password"), 0, 20, 0, 0), Ui.At(password, 0, 4, 0, 0)), 8);
            card.Padding = new Thickness(24, 20, 24, 24);
            Add(card, 24);
            copy = Add(Ui.Push("MainPush", "Copy invite", "copy", delegate
            {
                bool done = home.CopyInvite(id.Text, password.Text);
                Ui.Label(copy, done ? "Copied" : "Try again", done ? "check" : "copy");
                back.Stop();
                back.Start();
            }), 16);
            Add(state, 24);
            Space();
            Add(Ui.Push("Danger", "Stop sharing", null, home.StopSharing), 32);
            back.Interval = TimeSpan.FromSeconds(2.5);
            back.Tick += delegate { back.Stop(); Ui.Label(copy, "Copy invite", "copy"); };
        }

        public override void Close() { back.Stop(); }

        public override void Tell(ShareState s)
        {
            id.Text = s.Id;
            password.Text = s.Password;
            state.Text = Ui.Tidy(s.OldFriend ? "Your friend tried the old web page. They need the Cat Link app now." : s.Stage == Stage.Starting ? "Getting the stream ready." : "Waiting for your friend to join.");
        }
    }

    sealed class AskPage : Page
    {
        readonly TextBlock title = Ui.Title(""), text = Ui.Text("");

        public AskPage(MainWindow home)
        {
            Add(new Even(title), 0);
            Add(text, 8);
            Add(Ui.Push("MainPush", "Let them play", "pad", delegate { home.Admit(true); }), 32);
            Add(Ui.Push("Quiet", "Only let them watch", "eye", delegate { home.Admit(false); }), 8);
            Add(Ui.Small("Ctrl+Shift+F9 lets them play from inside the game."), 16);
            Space();
            Add(Ui.Push("Danger", "Say no", null, home.Decline), 32);
        }

        public override void Tell(ShareState s)
        {
            title.Text = Ui.Tidy(s.Friend + " wants to join");
            text.Text = Ui.Tidy(s.Target.Whole ? "They\u2019ll see this screen and can use everything on it." : "They\u2019ll see and control " + s.Target.Program + ", nothing else on this PC.");
        }
    }

    sealed class Seats : Border
    {
        readonly Border light = new Border();
        readonly TranslateTransform slide = new TranslateTransform();
        readonly ToggleButton[] halves = new ToggleButton[2];
        readonly Letters[] names = new Letters[2], doing = new Letters[2];
        int now = -1;

        public event Action Passed;

        public Seats()
        {
            Background = Ui.Paint("Panel");
            CornerRadius = new CornerRadius(20);
            Padding = new Thickness(8);
            Height = 112;
            light.Background = Ui.Paint("Seat");
            light.BorderBrush = Ui.Paint("Edge");
            light.BorderThickness = new Thickness(1);
            light.CornerRadius = new CornerRadius(12);
            light.HorizontalAlignment = HorizontalAlignment.Left;
            light.RenderTransform = slide;
            Grid all = new Grid(), sides = new Grid();
            for (int i = 0; i < 2; i++)
            {
                int me = i;
                names[i] = new Letters(i == 0 ? "You" : "");
                names[i].Dress(24, Ui.Display, FontWeights.Bold);
                names[i].HorizontalAlignment = HorizontalAlignment.Center;
                names[i].MaxWidth = 176;
                doing[i] = new Letters("");
                doing[i].Dress(13.33, Ui.Plain, FontWeights.Normal);
                doing[i].HorizontalAlignment = HorizontalAlignment.Center;
                ToggleButton b = new ToggleButton();
                b.Style = Ui.Dress("Part");
                b.Content = Ui.Stack(names[i], Ui.At(doing[i], 0, 8, 0, 0));
                b.Click += delegate
                {
                    b.IsChecked = me == now;
                    if (me != now && Passed != null) Passed();
                };
                Ui.Column(sides, new GridLength(1, GridUnitType.Star));
                Grid.SetColumn(b, i);
                sides.Children.Add(b);
                halves[i] = b;
            }
            all.Children.Add(light);
            all.Children.Add(sides);
            Child = all;
            sides.LayoutUpdated += delegate { if (now >= 0 && light.Width != halves[now].ActualWidth) Place(true); };
        }

        public void Set(string friend, bool theirs)
        {
            names[1].Text = friend;
            int side = theirs ? 1 : 0;
            if (side == now) return;
            bool first = now < 0;
            now = side;
            for (int i = 0; i < 2; i++)
            {
                bool on = i == side;
                halves[i].IsChecked = on;
                halves[i].Foreground = Ui.Paint(on ? "OnSeat" : "Soft");
                doing[i].Text = on ? "Playing" : "Watching";
                Ui.AutoSay(halves[i], names[i].Text + (on ? ", playing" : ", watching. Hand over the controls"));
            }
            Place(first);
        }

        void Place(bool still)
        {
            if (now < 0 || halves[now].ActualWidth <= 0) return;
            light.Width = halves[now].ActualWidth;
            Motion.Slide(slide, halves[now].TranslatePoint(new Point(), (UIElement)halves[now].Parent).X, still);
        }
    }

    sealed class LivePage : Page
    {
        readonly MainWindow home;
        readonly TextBlock title = Ui.Title(""), text = Ui.Text(""), seen = Ui.Text("");
        readonly Seats seats = new Seats();
        readonly Letters[] facts = new Letters[3];
        readonly Glyph sign = new Glyph("eye", 20, "Soft");
        readonly ToggleButton[] inputs = new ToggleButton[3];
        readonly FrameworkElement way;
        readonly Button pads;

        public LivePage(MainWindow home)
        {
            this.home = home;
            title.TextWrapping = TextWrapping.NoWrap;
            title.TextTrimming = TextTrimming.CharacterEllipsis;
            Add(title, 0);
            Add(text, 8);
            seats.Passed += home.Pass;
            Add(seats, 24);
            Add(Ui.Small("Ctrl+Shift+F9 switches from inside the game."), 8);
            string[] labels = { "Ping", "Picture", "Connection" };
            FrameworkElement[] cells = new FrameworkElement[3];
            for (int i = 0; i < 3; i++)
            {
                facts[i] = new Letters("\u2013");
                cells[i] = Ui.Stack(Ui.Small(labels[i]), Ui.At(facts[i], 0, 4, 0, 0));
            }
            way = cells[2];
            Add(Ui.Columns(8, cells), 24);
            sign.VerticalAlignment = VerticalAlignment.Top;
            seen.MaxWidth = 400;
            Add(Ui.Line(Ui.At(sign, 0, 4, 8, 0), seen), 16);
            string[] names = { "Keyboard", "Mouse", "Controller" }, icons = { "keyboard", "mouse", "pad" };
            for (int i = 0; i < 3; i++)
            {
                ToggleButton b = new ToggleButton();
                b.Style = Ui.Dress("Chip");
                b.Content = new Tag(names[i], icons[i]);
                b.Click += delegate { home.SetInputs(inputs[0].IsChecked == true, inputs[1].IsChecked == true, inputs[2].IsChecked == true); Paint(); };
                Ui.AutoSay(b, names[i]);
                inputs[i] = b;
            }
            Add(Ui.Stack(Ui.At(Ui.Small("Your friend can use"), 0, 0, 0, 8), Ui.Columns(8, inputs)), 32);
            pads = Add(Ui.Push("Quiet", "Change controller buttons", null, home.EditPad), 16);
            Space();
            Add(Ui.Push("Danger", "Stop sharing", null, home.StopSharing), 32);
        }

        void Paint()
        {
            foreach (ToggleButton b in inputs) ((Tag)b.Content).Tint(b.IsChecked == true ? "Leaf" : "Soft");
            pads.IsEnabled = inputs[2].IsChecked == true;
        }

        public override void Tell(ShareState s)
        {
            title.Text = s.Playing ? s.Friend + " is playing" : "You\u2019re playing";
            text.Text = Ui.Tidy(s.Away ? "Paused until you\u2019re back in the game." : s.Playing ? "Your own keys still work too." : s.Friend + " is watching.");
            seats.Set(s.Friend, s.Playing);
            facts[0].Text = s.Up && s.Ping > 0 ? s.Ping + " ms" : "\u2013";
            facts[1].Text = s.Up && s.Fps > 0 ? s.Fps + " fps, " + Math.Max(1, (s.Kbps + 500) / 1000) + " Mb/s" : "\u2013";
            facts[2].Text = !s.Up ? "Opening" : s.Relayed ? "Relayed" : "Direct";
            Ui.Tip(way, !s.Up ? "Opening a line between your PCs." : s.Relayed ? "Your networks don\u2019t allow a direct line, so a VDO.Ninja server passes everything on. That adds delay. A VPN on either PC is the usual reason." : "Straight from this PC to theirs.");
            sign.Kind = s.Bad ? "x" : s.Good ? "check" : "eye";
            sign.Paint = s.Bad ? "Wrong" : s.Good ? "Leaf" : "Soft";
            seen.Text = Ui.Tidy(s.Seen + ".");
            seen.Foreground = Ui.Paint(s.Bad ? "Wrong" : "Soft");
            inputs[0].IsChecked = s.Keyboard;
            inputs[1].IsChecked = s.Mouse;
            inputs[2].IsChecked = s.Controller;
            Paint();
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
            Add(Ui.Text("What each one presses in " + program + ". Pick one, then press a key or click."), 8);
            Shelves list = new Shelves(48);
            list.MinHeight = 160;
            foreach (string c in KeyMap.PadControls)
            {
                string control = c;
                ToggleButton b = new ToggleButton();
                b.Style = Ui.Dress("Row");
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
            clear = Ui.Push("Quiet", "Clear this one", null, delegate { Set(""); });
            Button reset = Ui.Push("Quiet", "Reset all", null, delegate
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
        readonly Button go, paste;
        readonly DispatcherTimer back = new DispatcherTimer();
        readonly MainWindow home;

        public PlayPage(MainWindow home, string known, string lastId, string lastPassword, string why, string more, bool calm)
        {
            this.home = home;
            Add(Ui.Title("Join a friend"), 0);
            if (!string.IsNullOrEmpty(why))
            {
                TextBlock head = Ui.Text(why), detail = Ui.Small(more);
                head.Foreground = detail.Foreground = Ui.Paint("Ink");
                Border trouble = Ui.Panel(Ui.Stack(head, detail), 8);
                trouble.Padding = new Thickness(16, 12, 16, 12);
                trouble.Background = Ui.Paint(calm ? "Panel" : "WrongBack");
                Add(trouble, 16);
            }
            name = new Field("Your name", 24, delegate (string s) { return Codec.Clean(s, 24).Length == 0 ? "Your friend sees this name when you join." : null; });
            id = new Field("Stream ID", 200, delegate (string s) { return Invite.CleanId(s).Length == Invite.IdLength ? null : "It has " + Invite.IdLength + " letters and numbers."; });
            password = new Field("Password", 200, delegate (string s) { return Invite.CleanPassword(s).Length == Invite.PasswordLength ? null : "It has " + Invite.PasswordLength + " letters and numbers."; });
            name.Text = known;
            id.Text = lastId;
            password.Text = lastPassword;
            foreach (Field f in new Field[] { name, id, password }) f.Entered += Go;
            DataObject.AddPastingHandler(id.Box, Pasting);
            DataObject.AddPastingHandler(password.Box, Pasting);
            Add(name, 24);
            paste = Add(Ui.Push("Quiet", "Paste invite", "copy", Paste), 12);
            back.Interval = TimeSpan.FromSeconds(3);
            back.Tick += delegate { back.Stop(); Ui.Label(paste, "Paste invite", "copy"); };
            Add(id, 24);
            Add(password, 12);
            Space();
            go = Add(Ui.Push("MainPush", string.IsNullOrEmpty(why) || lastId.Length == 0 ? "Join" : "Join again", null, Go), 16);
            Loaded += delegate { if (name.Text.Length == 0) name.Box.Focus(); else if (id.Text.Length > 0) go.Focus(); };
        }

        public string Id { get { return id.Text; } }

        public string Password { get { return password.Text; } }

        bool Take(string text)
        {
            string i, p;
            if (!Invite.Read(text, out i, out p)) return false;
            id.Text = i;
            password.Text = Invite.Space(p);
            id.Check();
            password.Check();
            if (name.Text.Length == 0) name.Box.Focus();
            else go.Focus();
            return true;
        }

        void Pasting(object sender, DataObjectPastingEventArgs e)
        {
            string text = e.DataObject.GetData(DataFormats.UnicodeText) as string;
            if (text != null && Take(text)) e.CancelCommand();
        }

        void Paste()
        {
            string text = "";
            try { text = Clipboard.GetText(); }
            catch (System.Runtime.InteropServices.COMException) { }
            back.Stop();
            bool done = Take(text);
            Ui.Label(paste, done ? "Pasted" : "Copy your friend\u2019s message first", done ? "check" : "x");
            back.Start();
        }

        public override void Close() { back.Stop(); }

        void Go()
        {
            bool a = name.Check(), b = id.Check(), c = password.Check();
            if (!a) name.Box.Focus();
            else if (!b) id.Box.Focus();
            else if (!c) password.Box.Focus();
            else home.Join(Codec.Clean(name.Text, 24), Invite.CleanId(id.Text), Invite.CleanPassword(password.Text));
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
                    parts[i].Background = Ui.Paint(i < now ? "Leaf" : i == now && Motion.Calm ? "HalfLeaf" : "Front");
                }
                if (now >= 0) Run();
            }
        }

        void Run()
        {
            if (Motion.Calm || parts[now].ActualWidth <= 0) return;
            parts[now].Child = bit;
            DoubleAnimation a = new DoubleAnimation(-Bit, parts[now].ActualWidth, TimeSpan.FromSeconds(1.2));
            SineEase e = new SineEase();
            e.EasingMode = EasingMode.EaseInOut;
            a.EasingFunction = e;
            a.RepeatBehavior = RepeatBehavior.Forever;
            Timeline.SetDesiredFrameRate(a, 60);
            at.BeginAnimation(TranslateTransform.XProperty, a);
        }
    }

    sealed class JoinPage : Page
    {
        readonly TextBlock title = Ui.Title(""), text = Ui.Text("");
        readonly Steps steps = new Steps();
        readonly Button back, leave;

        public JoinPage(MainWindow home)
        {
            Add(new Even(title), 0);
            Add(text, 8);
            Add(steps, 24);
            back = Add(Ui.Push("MainPush", "Back to the game", "pad", home.BackToGame), 24);
            Space();
            leave = Add(Ui.Push("Quiet", "Cancel", null, home.LeaveGame), 32);
        }

        public void Say(Way way, string head, string detail)
        {
            title.Text = Ui.Tidy(head);
            text.Text = Ui.Tidy(detail);
            steps.Now = way == Way.In ? -1 : way == Way.Asking ? 2 : way == Way.Opening ? 0 : 1;
            back.Visibility = way == Way.In ? Visibility.Visible : Visibility.Hidden;
            Ui.Label(leave, way == Way.In || way == Way.Lost ? "Leave the game" : "Cancel", null);
        }
    }
}
