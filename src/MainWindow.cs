using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace CatLink
{
    sealed class MainWindow : Window
    {
        const double Room = 8;

        readonly Settings settings = Settings.Load();
        readonly Segments sides = new Segments("Share", "Play");
        readonly Border place = new Border();
        readonly ScrollViewer view = new ScrollViewer();
        readonly Grid all = new Grid(), front = new Grid();
        readonly Button update, more;
        readonly DropMenu menu;
        Page page;
        Share share;
        Visit visit;
        ShareState state = new ShareState();
        Toast toast;
        Newer newer;
        Border sheet;
        string lastId = "", lastPassword = "", crash;
        int joined;
        bool visiting, stale, opened, updating, closing;
        IntPtr me;

        public MainWindow()
        {
            Title = "Cat Link";
            Application.Current.Resources.MergedDictionaries.Add(Ui.Theme);
            Background = Ui.Paint("Ground");
            Foreground = Ui.Paint("Ink");
            FontFamily = Ui.Plain;
            FontSize = 16;
            UseLayoutRounding = true;
            ResizeMode = ResizeMode.CanMinimize;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            Width = 496;
            Height = Math.Min(792, SystemParameters.WorkArea.Height - 16);
            using (Stream s = System.Reflection.Assembly.GetExecutingAssembly().GetManifestResourceStream("CatLink.ico")) Icon = BitmapFrame.Create(s, BitmapCreateOptions.None, BitmapCacheOption.OnLoad);

            sides.Width = 208;
            sides.HorizontalAlignment = HorizontalAlignment.Left;
            sides.Pick(settings.Plays ? 1 : 0, true);
            sides.Picked += delegate (int i)
            {
                settings.Plays = i == 1;
                settings.Save();
                Home(null, null, true);
            };
            update = Ui.Push("Quiet", "Update", "down", BeginUpdate);
            update.Padding = new Thickness(16, 0, 16, 0);
            update.Visibility = Visibility.Hidden;
            ((Tag)update.Content).Tint("Leaf");
            more = Ui.Push("Bare", "", "more", delegate { menu.Turn(); });
            more.Width = 48;
            more.MinHeight = 48;
            more.Margin = new Thickness(8, 0, -12, 0);
            Ui.AutoSay(more, "Menu");
            Ui.Tip(more, "Menu");
            menu = new DropMenu(more);
            menu.Line("Check for updates", "reload", delegate { Look(true); });
            menu.Line("Show the log", "page", ShowLog);
            menu.Note("Cat Link " + Program.Version);
            DockPanel head = new DockPanel();
            head.LastChildFill = false;
            DockPanel.SetDock(sides, Dock.Left);
            DockPanel.SetDock(more, Dock.Right);
            DockPanel.SetDock(update, Dock.Right);
            head.Children.Add(sides);
            head.Children.Add(more);
            head.Children.Add(update);
            view.Style = Ui.Dress("Glide");
            view.Content = place;
            view.SizeChanged += delegate { place.MinHeight = Math.Max(0, view.ActualHeight - Room * 2); Fit(); };
            Ui.Row(all, GridLength.Auto);
            Ui.Row(all, new GridLength(1, GridUnitType.Star));
            all.Margin = new Thickness(24, 8, 24, 24);
            view.Margin = new Thickness(-Room, 32 - Room, -Room, -Room);
            place.Margin = new Thickness(Room);
            Grid.SetRow(view, 1);
            all.Children.Add(head);
            all.Children.Add(view);
            front.Children.Add(all);
            Content = front;
            if (Program.CrashedBefore()) crash = "Cat Link closed itself last time. The reason is in \u201CCat Link last error.txt\u201D, next to the app.";
            Activated += delegate { if (stale) Refresh(); };
        }

        protected override void OnSourceInitialized(EventArgs e)
        {
            base.OnSourceInitialized(e);
            HwndSource source = (HwndSource)PresentationSource.FromVisual(this);
            me = source.Handle;
            source.AddHook(Heard);
            Caption.Black(me);
            Ui.Crisp(this, source.CompositionTarget.TransformToDevice.M11);
            Ui.Crisp(menu.Board, source.CompositionTarget.TransformToDevice.M11);
        }

        protected override void OnContentRendered(EventArgs e)
        {
            base.OnContentRendered(e);
            if (opened) return;
            opened = true;
            Home(null, null, true);
            DispatcherTimer t = new DispatcherTimer();
            t.Interval = TimeSpan.FromSeconds(3);
            t.Tick += delegate { t.Stop(); Look(false); };
            t.Start();
        }

        IntPtr Heard(IntPtr window, int what, IntPtr w, IntPtr l, ref bool handled)
        {
            if (what != Program.ShowMessage || Program.ShowMessage == 0) return IntPtr.Zero;
            handled = true;
            if (WindowState == WindowState.Minimized) WindowState = WindowState.Normal;
            Native.SetForegroundWindow(me);
            return IntPtr.Zero;
        }

        void Show(Page next)
        {
            Page old = page;
            page = next;
            if (old != null) old.Close();
            menu.Shut();
            CloseSheet();
            view.ScrollToTop();
            place.Child = next;
            Fit();
            if (old != null) Ui.Settle(next, 400);
            Motion.Enter(next.Groups);
        }

        void Fit()
        {
            PickPage pick = place.Child as PickPage;
            PadPage pad = place.Child as PadPage;
            Page p = (Page)pick ?? pad;
            if (p == null || view.ActualHeight <= 0) return;
            p.MaxHeight = Math.Max(view.ActualHeight - Room * 2, 520);
        }

        void Busy()
        {
            bool live = state.Stage != Stage.Idle, busy = live || visiting;
            sides[0].IsEnabled = !visiting;
            sides[1].IsEnabled = !live;
            update.IsEnabled = !busy && !updating;
        }

        void Home(string why, string more, bool calm)
        {
            Busy();
            if (settings.Plays)
            {
                CloseShare();
                Show(new PlayPage(this, settings.Name, lastId, lastPassword, why, more, calm));
                return;
            }
            Show(new PickPage(this, settings));
            if (share == null) OpenShare();
            else Refresh();
        }

        void CloseShare()
        {
            Share old = share;
            share = null;
            state = new ShareState();
            if (old != null) Works.Do(old.Dispose);
        }

        public void OpenShare()
        {
            bool keyboard = settings.Keyboard, mouse = settings.Mouse, controller = settings.Controller;
            CloseShare();
            state.Problem = crash;
            crash = null;
            Refresh();
            Works.Do(delegate
            {
                Share made = null;
                made = new Share(delegate (ShareState s) { Dispatcher.BeginInvoke(new Action(delegate { if (made == null || made == share) Follow(s); })); }, delegate (string name) { Dispatcher.BeginInvoke(new Action(delegate { Asked(name); })); }, keyboard, mouse, controller);
                Dispatcher.BeginInvoke(new Action(delegate
                {
                    if (settings.Plays || closing) Works.Do(made.Dispose);
                    else share = made;
                }));
            });
        }

        void On(Action<Share> act)
        {
            Share now = share;
            if (now != null) Works.Do(delegate { act(now); });
        }

        bool Seen()
        {
            if (WindowState == WindowState.Minimized) return false;
            if (IsActive) return true;
            Native.Rect r = Native.Frame(me);
            Native.Point middle = new Native.Point();
            middle.X = (r.Left + r.Right) / 2;
            middle.Y = (r.Top + r.Bottom) / 2;
            return Native.GetAncestor(Native.WindowFromPoint(middle), 2) == me;
        }

        void Follow(ShareState s)
        {
            if (closing) return;
            ShareState was = state;
            if (s.Problem == null && s.Stage == Stage.Idle) s.Problem = was.Problem;
            state = s;
            Busy();
            if (was.Stage == Stage.Asking && s.Stage != Stage.Asking && toast != null) { toast.Go(); toast = null; }
            if (!IsActive && s.Target != null)
            {
                if (was.Stage == Stage.Together && s.Stage == Stage.Waiting) Toast.Note(was.Friend + " left", "away", s.Target.Window);
                else if (was.Playing && s.Stage == Stage.Together && !s.Playing) Toast.Note("You\u2019re playing", "pad", s.Target.Window);
            }
            if (settings.Plays) return;
            Type want = s.Stage == Stage.Idle ? typeof(PickPage) : s.Stage == Stage.Asking ? typeof(AskPage) : s.Stage == Stage.Together ? typeof(LivePage) : typeof(InvitePage);
            bool same = page != null && (page.GetType() == want || (want == typeof(LivePage) && page is PadPage));
            if (same && was.Stage == s.Stage && was.Playing == s.Playing && s.Stage == Stage.Together && !Seen()) { stale = true; return; }
            if (!same) Show(want == typeof(PickPage) ? new PickPage(this, settings) : want == typeof(AskPage) ? new AskPage(this) : want == typeof(LivePage) ? (Page)new LivePage(this) : new InvitePage(this));
            Refresh();
        }

        void Refresh()
        {
            stale = false;
            if (!settings.Plays && page != null) page.Tell(state);
        }

        void Asked(string name)
        {
            if (closing || IsActive || state.Target == null) return;
            if (toast != null) toast.Go();
            toast = Toast.Ask(name, state.Target, delegate { Admit(true); }, delegate { Admit(false); }, Decline);
            System.Media.SystemSounds.Asterisk.Play();
        }

        public void Share(Target t)
        {
            CloseSheet();
            if (share == null) return;
            state.Problem = null;
            int lines = settings.Lines, fps = settings.Fps;
            Dictionary<string, string> pad = new Dictionary<string, string>(settings.PadFor(t.File), StringComparer.Ordinal);
            On(delegate (Share s) { s.Start(t, lines, fps, pad); });
        }

        public void StopSharing() { On(delegate (Share s) { s.Stop(); }); }

        public void Admit(bool play) { On(delegate (Share s) { s.Admit(play); }); }

        public void Decline() { On(delegate (Share s) { s.Decline(); }); }

        public void Pass() { On(delegate (Share s) { s.PassAndReturn(); }); }

        public void SetInputs(bool keyboard, bool mouse, bool controller)
        {
            settings.Keyboard = keyboard;
            settings.Mouse = mouse;
            settings.Controller = controller;
            settings.Save();
            On(delegate (Share s) { s.SetInputs(keyboard, mouse, controller); });
        }

        public void EditPad()
        {
            Target t = state.Target;
            if (t == null) return;
            Dictionary<string, string> map = settings.PadFor(t.File);
            Show(new PadPage(t.Whole ? "programs" : t.Program, map, delegate
            {
                settings.Save();
                Dictionary<string, string> now = new Dictionary<string, string>(map, StringComparer.Ordinal);
                On(delegate (Share s) { s.UsePad(now); });
            }, delegate
            {
                if (!(page is PadPage)) return;
                Show(new LivePage(this));
                Refresh();
            }));
        }

        public bool CopyInvite(string id, string password)
        {
            Target t = state.Target;
            StringBuilder s = new StringBuilder();
            s.AppendLine((t == null || t.Whole ? "Join me on my PC" : "Play " + t.Program + " with me") + " in Cat Link. Choose Play, then Paste invite.");
            s.AppendLine("Stream ID: " + id);
            s.AppendLine("Password: " + password);
            s.Append("Cat Link is at " + CatLink.Update.Page);
            DataObject d = new DataObject();
            d.SetData(DataFormats.UnicodeText, s.ToString());
            d.SetData("CanIncludeInClipboardHistory", new MemoryStream(new byte[4]), false);
            d.SetData("CanUploadToCloudClipboard", new MemoryStream(new byte[4]), false);
            for (int i = 0; i < 4; i++)
            {
                try { Clipboard.SetDataObject(d, true); return true; }
                catch (ExternalException) { System.Threading.Thread.Sleep(40); }
            }
            return false;
        }

        public void Join(string name, string id, string password)
        {
            settings.Name = name;
            settings.Save();
            lastId = id;
            lastPassword = Invite.Space(password);
            visiting = true;
            int now = ++joined, mode = settings.Picture;
            Native.Rect r = Native.Frame(me);
            System.Drawing.Rectangle near = new System.Drawing.Rectangle(r.Left, r.Top, r.Width, r.Height);
            JoinPage p = new JoinPage(this);
            Show(p);
            p.Say(Way.Opening, "Looking for your friend\u2019s PC", "This takes a few seconds.");
            Busy();
            Works.Do(delegate
            {
                Visit made = new Visit(name, id, password, mode, near, delegate (Way way, string head, string detail) { Dispatcher.BeginInvoke(new Action(delegate { if (now == joined) Arrived(way, head, detail); })); },
                    delegate (int kept) { Dispatcher.BeginInvoke(new Action(delegate { settings.Picture = kept; settings.Save(); })); });
                Dispatcher.BeginInvoke(new Action(delegate { visit = made; }));
                made.Open();
            });
        }

        void Arrived(Way way, string head, string detail)
        {
            if (closing) return;
            if (way >= Way.Over)
            {
                visiting = false;
                visit = null;
                if (way == Way.Gone) lastId = lastPassword = "";
                Home(head.Length == 0 ? null : head, detail, way != Way.Over);
                if (head.Length > 0) Activate();
                return;
            }
            JoinPage p = page as JoinPage;
            if (p != null) p.Say(way, head, detail);
        }

        public void BackToGame()
        {
            Visit now = visit;
            if (now != null) Works.Do(now.Front);
        }

        public void LeaveGame()
        {
            Visit now = visit;
            if (now != null) Works.Do(now.Leave);
        }

        public void Ask(string head, string text, string yes, Action then)
        {
            CloseSheet();
            Button no = Ui.Push("MainPush", "Don\u2019t share", null, CloseSheet), go = Ui.Push("QuietUp", yes, null, then);
            go.MinHeight = 56;
            Border card = Ui.Panel(Ui.Stack(Ui.Head(head), Ui.At(Ui.Text(text), 0, 8, 0, 24), Ui.Columns(8, no, go)), 16);
            card.Background = Ui.Paint("Front");
            card.VerticalAlignment = VerticalAlignment.Bottom;
            card.Margin = new Thickness(8);
            sheet = new Border();
            sheet.Background = Ui.Paint("Veil");
            sheet.Child = card;
            sheet.MouseLeftButtonDown += delegate (object sender, MouseButtonEventArgs e) { if (e.OriginalSource == sheet) CloseSheet(); };
            KeyboardNavigation.SetTabNavigation(sheet, KeyboardNavigationMode.Cycle);
            KeyboardNavigation.SetTabNavigation(all, KeyboardNavigationMode.None);
            all.IsHitTestVisible = false;
            front.Children.Add(sheet);
            sheet.BeginAnimation(OpacityProperty, Motion.Calm ? null : new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(160)));
            Motion.Enter(card, 0, new Point(.5, 1));
            no.Focus();
        }

        void CloseSheet()
        {
            Border old = sheet;
            sheet = null;
            if (old == null) return;
            all.IsHitTestVisible = true;
            old.IsHitTestVisible = false;
            KeyboardNavigation.SetTabNavigation(all, KeyboardNavigationMode.Continue);
            old.BeginAnimation(OpacityProperty, Motion.Calm ? null : new DoubleAnimation(0, TimeSpan.FromMilliseconds(130)));
            Motion.Leave((FrameworkElement)old.Child, new Point(.5, 1), delegate { front.Children.Remove(old); });
        }

        protected override void OnPreviewKeyDown(KeyEventArgs e)
        {
            if (e.Key == Key.Escape)
            {
                if (sheet == null) return;
                CloseSheet();
                e.Handled = true;
            }
            base.OnPreviewKeyDown(e);
        }

        void Look(bool asked)
        {
            if (updating) return;
            Button line = menu.First;
            if (asked)
            {
                Ui.Label(line, "Checking", "reload");
                line.IsEnabled = false;
            }
            Task.Factory.StartNew<Newer>(CatLink.Update.Look).ContinueWith(delegate (Task<Newer> t)
            {
                Dispatcher.BeginInvoke(new Action(delegate
                {
                    line.IsEnabled = true;
                    Exception e = t.IsFaulted ? t.Exception.InnerException : null;
                    if (e != null) Log.Say("update: " + e.Message);
                    newer = e == null ? t.Result : null;
                    if (newer != null)
                    {
                        update.Visibility = Visibility.Visible;
                        Ui.Label(update, "Update to " + newer.Version.ToString(2), "down");
                        Ui.Tip(update, "Gets the new version and opens it.");
                        menu.Shut();
                        Busy();
                    }
                    if (asked) Ui.Label(line, e != null ? "Couldn\u2019t reach GitHub. Try again" : newer == null ? "You have the newest version" : "Check for updates", e != null ? "reload" : newer == null ? "check" : "reload");
                }));
            });
        }

        void BeginUpdate()
        {
            if (newer == null || updating) return;
            Newer n = newer;
            updating = true;
            Busy();
            Ui.Label(update, "Updating", "down");
            Task.Factory.StartNew(delegate { CatLink.Update.Fetch(n, delegate (int p) { Dispatcher.BeginInvoke(new Action(delegate { Ui.Label(update, "Updating " + p + "%", "down"); })); }); }).ContinueWith(delegate (Task t)
            {
                Dispatcher.BeginInvoke(new Action(delegate
                {
                    updating = false;
                    Exception e = t.IsFaulted ? t.Exception.InnerException : null;
                    if (e == null)
                    {
                        try
                        {
                            CatLink.Update.Restart();
                            Close();
                        }
                        catch (System.ComponentModel.Win32Exception x)
                        {
                            Log.Say("update: " + x.Message);
                            updating = true;
                            Ui.Label(update, "Updated", "check");
                            Ui.Tip(update, "Close Cat Link and open it again to use the new version.");
                        }
                        return;
                    }
                    Log.Say("update: " + e);
                    Ui.Label(update, "Try again", "down");
                    Ui.Tip(update, e is UnauthorizedAccessException ? "Windows doesn\u2019t let Cat Link change its own folder. Move the app somewhere else, like your Documents." : "The update didn\u2019t finish. " + e.Message);
                    Busy();
                }));
            });
        }

        void ShowLog()
        {
            menu.Shut();
            string log = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Cat Link log.txt");
            try { if (File.Exists(log)) Process.Start("explorer.exe", "/select,\"" + log + "\""); }
            catch (System.ComponentModel.Win32Exception) { }
        }

        protected override void OnClosing(System.ComponentModel.CancelEventArgs e)
        {
            base.OnClosing(e);
            if (closing) return;
            closing = true;
            Program.EndSoon();
            Hide();
            if (page != null) page.Close();
            Share a = share;
            Visit b = visit;
            Works.Close(delegate
            {
                if (b != null) b.Leave();
                if (a != null) a.Dispose();
            }, 3500);
        }
    }

    static class Caption
    {
        [StructLayout(LayoutKind.Sequential)] struct Look { public uint Flags, Mask; }
        [DllImport("uxtheme.dll")] static extern int SetWindowThemeAttribute(IntPtr window, int which, ref Look look, uint size);

        public static void Black(IntPtr window)
        {
            int dark = 1, black = 0, edge = 0x00262D27;
            Native.DwmSetWindowAttribute(window, 20, ref dark, 4);
            Native.DwmSetWindowAttribute(window, 35, ref black, 4);
            Native.DwmSetWindowAttribute(window, 34, ref edge, 4);
            Look look = new Look();
            look.Flags = look.Mask = 3;
            SetWindowThemeAttribute(window, 1, ref look, 8);
        }
    }

    sealed class DropMenu
    {
        readonly Popup popup = new Popup();
        readonly StackPanel rows = new StackPanel();
        readonly Border board = new Border();
        DateTime shut;
        bool leaving;

        public Button First;

        public Border Board { get { return board; } }

        public DropMenu(FrameworkElement from)
        {
            board.Background = Ui.Paint("Menu");
            board.BorderBrush = Ui.Paint("EdgeFront");
            board.BorderThickness = new Thickness(1);
            board.CornerRadius = new CornerRadius(20);
            board.Padding = new Thickness(7);
            board.Child = rows;
            rows.Width = 296;
            KeyboardNavigation.SetDirectionalNavigation(rows, KeyboardNavigationMode.Cycle);
            board.PreviewKeyDown += delegate (object sender, KeyEventArgs e)
            {
                if (e.Key != Key.Escape) return;
                e.Handled = true;
                Shut();
                from.Focus();
            };
            popup.Child = board;
            popup.AllowsTransparency = true;
            popup.StaysOpen = false;
            popup.PlacementTarget = from;
            popup.Placement = PlacementMode.Custom;
            popup.CustomPopupPlacementCallback = delegate (Size drop, Size button, Point offset) { return new CustomPopupPlacement[] { new CustomPopupPlacement(new Point(button.Width - drop.Width, button.Height + 8), PopupPrimaryAxis.None) }; };
            popup.Closed += delegate { shut = DateTime.UtcNow; };
        }

        public Button Line(string label, string icon, Action act)
        {
            Button b = Ui.Push("Item", label, icon, act);
            b.Height = 48;
            b.HorizontalContentAlignment = HorizontalAlignment.Left;
            rows.Children.Add(b);
            if (First == null) First = b;
            return b;
        }

        public void Note(string text) { rows.Children.Add(Ui.At(Ui.Small(text), 12, 12, 12, 8)); }

        public void Turn()
        {
            if (popup.IsOpen) { Shut(); return; }
            if ((DateTime.UtcNow - shut).TotalMilliseconds < 200) return;
            leaving = false;
            Ui.Label(First, "Check for updates", "reload");
            popup.IsOpen = true;
            Motion.Enter(board, 0, new Point(1, 0));
            First.Focus();
        }

        public void Shut()
        {
            if (!popup.IsOpen || leaving) return;
            leaving = true;
            Motion.Leave(board, new Point(1, 0), delegate { popup.IsOpen = false; leaving = false; });
        }
    }

    sealed class Toast : Window
    {
        static Toast last;
        readonly Border board = new Border();
        readonly IntPtr over;
        bool going;

        Toast(UIElement inside, IntPtr over)
        {
            this.over = over;
            WindowStyle = WindowStyle.None;
            ResizeMode = ResizeMode.NoResize;
            AllowsTransparency = true;
            Background = Brushes.Transparent;
            Foreground = Ui.Paint("Ink");
            FontFamily = Ui.Plain;
            ShowInTaskbar = false;
            ShowActivated = false;
            Topmost = true;
            UseLayoutRounding = true;
            SizeToContent = SizeToContent.WidthAndHeight;
            WindowStartupLocation = WindowStartupLocation.Manual;
            Left = Top = -20000;
            board.Background = Ui.Paint("Front");
            board.BorderBrush = Ui.Paint("EdgeFront");
            board.BorderThickness = new Thickness(1);
            board.CornerRadius = new CornerRadius(20);
            board.Opacity = 0;
            board.Child = inside;
            Content = board;
        }

        public static Toast Ask(string name, Target target, Action play, Action watch, Action decline)
        {
            Toast t = null;
            Button a = Ui.Push("MainPush", "Let them play", "pad", delegate { t.Go(); play(); }), b = Ui.Push("QuietUp", "Only watch", "eye", delegate { t.Go(); watch(); }), c = Ui.Push("DangerUp", "No", null, delegate { t.Go(); decline(); });
            a.MinHeight = 48;
            StackPanel all = Ui.Stack(Ui.Head(name + (target.Whole ? " wants to use this PC" : " wants to join")), Ui.At(Ui.Text("Ctrl+Shift+F9 lets them play without leaving the game."), 0, 4, 0, 20), Ui.Line(a, Ui.At(b, 8, 0, 8, 0), c));
            all.Margin = new Thickness(23, 19, 23, 23);
            all.MaxWidth = 460;
            t = new Toast(all, target.Window);
            Ui.Settle(all, 700);
            t.Show();
            return t;
        }

        public static void Note(string text, string icon, IntPtr over)
        {
            if (last != null) last.Go();
            Letters words = new Letters(text);
            StackPanel line = Ui.Line(Ui.At(new Glyph(icon, 20, "Leaf"), 0, 0, 12, 0), words);
            line.Height = 48;
            line.Margin = new Thickness(20, 0, 24, 0);
            Toast t = new Toast(line, over);
            last = t;
            t.IsHitTestVisible = false;
            t.Show();
            DispatcherTimer end = new DispatcherTimer();
            end.Interval = TimeSpan.FromSeconds(1.6);
            end.Tick += delegate { end.Stop(); t.Go(); };
            end.Start();
        }

        protected override void OnSourceInitialized(EventArgs e)
        {
            base.OnSourceInitialized(e);
            IntPtr me = new WindowInteropHelper(this).Handle;
            Ui.Crisp(this, Native.ScaleOf(over));
            Native.SetStyle(me, -20, Native.Style(me, -20) | 0x08000080L | (IsHitTestVisible ? 0L : 0x20L));
        }

        protected override void OnContentRendered(EventArgs e)
        {
            base.OnContentRendered(e);
            IntPtr me = new WindowInteropHelper(this).Handle;
            Native.Rect s = Native.ScreenOf(over);
            Native.SetWindowPos(me, new IntPtr(-1), s.Left + 1, s.Top + 1, 0, 0, 0x0011);
            Dispatcher.BeginInvoke(DispatcherPriority.Loaded, new Action(delegate
            {
                Native.Rect r;
                if (going || !Native.GetWindowRect(me, out r)) return;
                Native.SetWindowPos(me, new IntPtr(-1), s.Left + (s.Width - r.Width) / 2, s.Top + (int)(24 * Native.ScaleOf(me)), 0, 0, 0x0011);
                Motion.Enter(board, 0, new Point(.5, 0));
            }));
        }

        public void Go()
        {
            if (going) return;
            going = true;
            if (last == this) last = null;
            Motion.Leave(board, new Point(.5, 0), Close);
        }
    }
}
