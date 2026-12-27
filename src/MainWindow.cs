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
        const double Wide = 496, High = 753, Tall = 312, Low = 190;

        public readonly Scene Scene = new Scene();
        readonly Settings settings = Settings.Load();
        readonly Segments sides = new Segments("Ground", "Share", "Play");
        readonly ScrollViewer view = new ScrollViewer();
        readonly Grid front = new Grid(), all = new Grid(), place = new Grid();
        readonly Button update, more;
        readonly DropMenu menu;
        readonly Button pads;
        Page page;
        Share share;
        Visit visit;
        ShareState state = new ShareState();
        Target queued;
        Toast toast;
        Newer newer;
        Sheet sheet;
        string lastId = "", lastPassword = "", crash;
        int joined;
        bool visiting, stale, opened, updating, closing, ready;
        System.Threading.Timer lift;
        IntPtr me;

        public MainWindow()
        {
            Title = "Cat Link";
            FocusVisualStyle = null;
            Application.Current.Resources.MergedDictionaries.Add(Ui.Theme);
            Background = Ui.Paint("Ground");
            Foreground = Ui.Paint("Ink");
            FontFamily = Ui.Plain;
            FontSize = 16;
            UseLayoutRounding = true;
            ResizeMode = ResizeMode.CanMinimize;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            SizeToContent = SizeToContent.WidthAndHeight;
            using (Stream s = System.Reflection.Assembly.GetExecutingAssembly().GetManifestResourceStream("CatLink.ico")) Icon = BitmapFrame.Create(s, BitmapCreateOptions.None, BitmapCacheOption.OnLoad);

            sides.Width = 184;
            sides.Height = 44;
            sides.Pick(settings.Plays ? 1 : 0, true);
            sides.Picked += delegate (int i)
            {
                settings.Plays = i == 1;
                settings.Save();
                Home(null, null, i == 1 ? 1 : -1);
            };
            update = Ui.Push("Solid", "Update", null, BeginUpdate);
            update.Padding = new Thickness(16, 0, 16, 0);
            update.Margin = new Thickness(0, 0, 8, 0);
            update.Visibility = Visibility.Hidden;
            more = Ui.Push("Solid", "", "more", delegate { menu.Turn(); });
            Ui.AutoSay(more, "Menu");
            Ui.Tip(more, "Menu");
            menu = new DropMenu(more);
            pads = menu.Line("Controller buttons", EditPad);
            pads.Visibility = Visibility.Collapsed;
            Button look = menu.Line("Check for updates", null);
            look.Click += delegate { Look(true); };
            menu.First = look;
            menu.Line("Show the log", ShowLog);
            menu.Note("Cat Link " + Program.Version);
            DockPanel head = new DockPanel();
            head.LastChildFill = false;
            head.VerticalAlignment = VerticalAlignment.Top;
            head.Margin = new Thickness(24, 12, 24, 0);
            DockPanel.SetDock(sides, Dock.Left);
            DockPanel.SetDock(more, Dock.Right);
            DockPanel.SetDock(update, Dock.Right);
            head.Children.Add(sides);
            head.Children.Add(more);
            head.Children.Add(update);

            front.Width = Wide;
            front.Height = Math.Min(High, SystemParameters.WorkArea.Height - SystemParameters.WindowCaptionHeight - 32);
            Scene.Height = Math.Max(Low, Math.Min(Tall, Tall - High + front.Height));
            Scene.VerticalAlignment = VerticalAlignment.Top;
            Ui.Row(all, GridLength.Auto);
            Ui.Row(all, new GridLength(1, GridUnitType.Star));
            Grid.SetRow(place, 1);
            place.Margin = new Thickness(24, 12, 24, 24);
            all.Children.Add(Scene);
            all.Children.Add(place);
            all.Children.Add(head);
            all.MinHeight = front.Height;
            view.Style = Ui.Dress("Glide");
            view.Padding = new Thickness(0, 0, 4, 0);
            view.Content = all;
            front.Children.Add(view);
            front.Children.Add(Tips.Board(this));
            Content = front;
            if (Program.CrashedBefore()) crash = "Cat Link crashed last time. The details are in \u201CCat Link last error.txt\u201D, next to the app.";
            Activated += delegate { Watch(); if (stale) Refresh(); };
            Deactivated += delegate { Watch(); };
            StateChanged += delegate { Watch(); };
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
            Veil(true);
            lift = new System.Threading.Timer(delegate { Veil(false); }, null, 1500, System.Threading.Timeout.Infinite);
            Home(null, null, 0);
        }

        void Veil(bool on)
        {
            int hidden = on ? 1 : 0;
            Native.DwmSetWindowAttribute(me, 13, ref hidden, 4);
        }

        public void Open(Action play)
        {
            if (opened) { play(); return; }
            opened = true;
            UpdateLayout();
            Dispatcher.BeginInvoke(DispatcherPriority.ContextIdle, new Action(delegate
            {
                lift.Dispose();
                Veil(false);
                Scene.Go();
                play();
            }));
        }

        protected override void OnContentRendered(EventArgs e)
        {
            base.OnContentRendered(e);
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

        void Watch() { Scene.Least = WindowState == WindowState.Minimized ? 0 : state.Stage == Stage.Together ? (IsActive ? 1000 : 0) : IsActive ? 66 : 1000; }

        void Show(Page next, int way)
        {
            Page old = page;
            page = next;
            menu.Shut();
            CloseSheet(false);
            view.ScrollToTop();
            bool keys = old != null && old.IsKeyboardFocusWithin && InputManager.Current.MostRecentInputDevice is KeyboardDevice;
            if (old != null)
            {
                old.Close();
                Keyboard.Focus(this);
                old.IsHitTestVisible = false;
                KeyboardNavigation.SetTabNavigation(old, KeyboardNavigationMode.None);
                Motion.Away(old, way, delegate { place.Children.Remove(old); });
                Ui.Settle(next, 260);
            }
            next.MaxHeight = Math.Max(front.Height - Scene.Height - 36, next.Least);
            place.Children.Add(next);
            if (old == null && !(next is PickPage))
            {
                foreach (FrameworkElement g in next.Groups) g.Opacity = 0;
                Open(delegate { next.Enter(160, way); });
            }
            else next.Enter(old == null ? 160 : 60, way);
            if (keys) Ui.After(300, delegate { if (page == next) next.Take(); });
        }

        void Busy()
        {
            bool live = state.Stage != Stage.Idle, busy = live || visiting;
            sides[0].IsEnabled = !visiting;
            sides[1].IsEnabled = !live;
            update.IsEnabled = !busy && !updating;
            pads.Visibility = live && queued == null ? Visibility.Visible : Visibility.Collapsed;
            Watch();
        }

        void Home(string why, string more, int way)
        {
            Busy();
            if (settings.Plays)
            {
                CloseShare();
                Busy();
                Show(new PlayPage(this, settings.Name, lastId, lastPassword, why, more), way);
                return;
            }
            Show(new PickPage(this, settings), way);
            if (share == null) OpenShare();
            else Refresh();
        }

        void CloseShare()
        {
            Share old = share;
            share = null;
            queued = null;
            ready = false;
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
            ready = s.Ready;
            if (queued != null)
            {
                if (!s.Broken) { Begin(); return; }
                queued = null;
            }
            ShareState was = state;
            if (s.Problem == null && s.Stage == Stage.Idle) s.Problem = was.Problem;
            state = s;
            Busy();
            if (was.Stage == Stage.Asking && s.Stage != Stage.Asking && toast != null) { toast.Go(); toast = null; }
            if (!IsActive && s.Target != null)
            {
                if (was.Stage == Stage.Together && s.Stage == Stage.Waiting) Toast.Note(was.Friend + " left", s.Target.Window);
                else if (was.Playing && s.Stage == Stage.Together && !s.Playing) Toast.Note("You\u2019re playing", s.Target.Window);
                else if (s.Stuck && !was.Stuck) Toast.Note("No sound from " + s.Target.Program + ". Restart it to get the sound back", s.Target.Window, 6);
            }
            if (settings.Plays) return;
            if (s.Stage != Stage.Together && sheet != null && sheet.Full) CloseSheet(true);
            bool idle = s.Stage == Stage.Idle, same = idle ? page is PickPage : page is CouchPage;
            if (same && was.Stage == s.Stage && was.Playing == s.Playing && s.Stage == Stage.Together && !Seen()) { stale = true; return; }
            if (!same) Show(idle ? (Page)new PickPage(this, settings) : new CouchPage(this), idle ? -1 : 1);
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
            queued = t;
            state = new ShareState();
            state.Stage = Stage.Starting;
            state.Target = t;
            Busy();
            Show(new CouchPage(this), 1);
            Refresh();
            Begin();
        }

        void Begin()
        {
            Target t = queued;
            if (t == null || share == null || !ready) return;
            queued = null;
            Busy();
            int lines = settings.Lines, fps = settings.Fps;
            Dictionary<string, string> pad = new Dictionary<string, string>(settings.PadFor(t.File), StringComparer.Ordinal);
            On(delegate (Share s) { s.Start(t, lines, fps, pad); });
        }

        public void StopSharing()
        {
            if (queued == null) { On(delegate (Share s) { s.Stop(); }); return; }
            queued = null;
            state = new ShareState();
            Home(null, null, -1);
        }

        public void Admit(bool play)
        {
            On(delegate (Share s) { s.Admit(play); });
            Return();
        }

        public void Decline() { On(delegate (Share s) { s.Decline(); }); }

        public void Pass()
        {
            On(delegate (Share s) { s.Pass(); });
            Return();
        }

        void Return()
        {
            if (IsActive) Ui.After(460, delegate { if (IsActive && state.Stage == Stage.Together) On(delegate (Share s) { s.GoToProgram(); }); });
            else On(delegate (Share s) { s.GoToProgram(); });
        }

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
            menu.Shut();
            if (t == null) return;
            Dictionary<string, string> map = settings.PadFor(t.File);
            PadPage pad = new PadPage(t.Whole ? "programs" : t.Program, map, delegate
            {
                settings.Save();
                Dictionary<string, string> now = new Dictionary<string, string>(map, StringComparer.Ordinal);
                On(delegate (Share s) { s.UsePad(now); });
            }, delegate { CloseSheet(true); });
            Lay(new Sheet(front, more, pad));
        }

        public bool CopyInvite(string id, string password)
        {
            DataObject d = new DataObject();
            d.SetData(DataFormats.UnicodeText, "Stream ID: " + id + "\r\nPassword: " + password);
            d.SetData("CanIncludeInClipboardHistory", new MemoryStream(new byte[4]), false);
            d.SetData("CanUploadToCloudClipboard", new MemoryStream(new byte[4]), false);
            for (int i = 0; i < 4; i++)
            {
                try
                {
                    Clipboard.SetDataObject(d, true);
                    Pilot.Invited = Native.GetClipboardSequenceNumber();
                    return true;
                }
                catch (ExternalException e)
                {
                    Log.Say("clipboard: " + e.Message);
                    System.Threading.Thread.Sleep(40);
                }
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
            Show(p, 1);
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
                Home(head.Length == 0 ? null : head, detail, -1);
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

        public void Ask(FrameworkElement from, string head, string text, string yes, Action then)
        {
            Button no = Ui.Push("MainPush", "Don\u2019t share", null, delegate { CloseSheet(true); }), go = Ui.Push("QuietUp", yes, null, then);
            go.MinHeight = 56;
            Lay(new Sheet(front, from, Ui.Stack(Ui.Head(head), Ui.At(Ui.Text(text), 0, 8, 0, 24), Ui.Columns(8, no, go))));
        }

        void Lay(Sheet next)
        {
            CloseSheet(false);
            sheet = next;
            sheet.Closed += delegate { CloseSheet(true); };
            KeyboardNavigation.SetTabNavigation(all, KeyboardNavigationMode.None);
            front.Children.Insert(1, sheet);
            sheet.Open();
        }

        void CloseSheet(bool back)
        {
            Sheet old = sheet;
            sheet = null;
            if (old == null) return;
            KeyboardNavigation.SetTabNavigation(all, KeyboardNavigationMode.Continue);
            Keyboard.Focus(this);
            old.Shut(back, delegate { front.Children.Remove(old); });
        }

        protected override void OnPreviewKeyDown(KeyEventArgs e)
        {
            if (e.Key == Key.Escape)
            {
                if (sheet == null) return;
                CloseSheet(true);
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
                Ui.Label(line, "Checking", null);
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
                        if (update.Visibility != Visibility.Visible) Motion.Enter(update, 0, new Point(1, .5));
                        update.Visibility = Visibility.Visible;
                        Ui.Label(update, "Update to " + newer.Version.ToString(2), null);
                        Ui.Tip(update, "Downloads the new version and restarts Cat Link.");
                        menu.Shut();
                        Busy();
                    }
                    if (asked) Ui.Label(line, e != null ? "Couldn\u2019t reach GitHub. Try again" : newer == null ? "You have the latest version" : "Check for updates", e == null && newer == null ? "check" : null);
                }));
            });
        }

        void BeginUpdate()
        {
            if (newer == null || updating) return;
            Newer n = newer;
            updating = true;
            Busy();
            Ui.Label(update, "Updating", null);
            Task.Factory.StartNew(delegate { CatLink.Update.Fetch(n, delegate (int p) { Dispatcher.BeginInvoke(new Action(delegate { Ui.Label(update, "Updating " + p + "%", null); })); }); }).ContinueWith(delegate (Task t)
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
                    Ui.Label(update, "Try again", null);
                    Ui.Tip(update, e is UnauthorizedAccessException ? "Windows doesn\u2019t let Cat Link change its own folder. Move the app somewhere else, like your Documents." : "The update didn\u2019t finish. " + e.Message);
                    Busy();
                }));
            });
        }

        void ShowLog()
        {
            menu.Shut();
            Log.Flush();
            string log = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Cat Link log.txt");
            try { if (File.Exists(log)) Process.Start(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "explorer.exe"), "/select,\"" + log + "\""); }
            catch (System.ComponentModel.Win32Exception) { }
        }

        protected override void OnClosing(System.ComponentModel.CancelEventArgs e)
        {
            base.OnClosing(e);
            if (closing) return;
            closing = true;
            Program.EndSoon();
            Hide();
            Scene.Stop();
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
            int dark = 1, black = 0, edge = 0x002C2C2C;
            Native.DwmSetWindowAttribute(window, 20, ref dark, 4);
            Native.DwmSetWindowAttribute(window, 35, ref black, 4);
            Native.DwmSetWindowAttribute(window, 34, ref edge, 4);
            Look look = new Look();
            look.Flags = look.Mask = 3;
            SetWindowThemeAttribute(window, 1, ref look, 8);
        }
    }

    sealed class Sheet : Grid
    {
        const double Side = 24, Pad = 24;
        readonly Border veil = new Border();
        readonly Slab card;
        readonly FrameworkElement inside, from;
        readonly Grid home;
        Rect start;

        public event Action Closed;

        public bool Full { get { return inside is Page; } }

        public Sheet(Grid home, FrameworkElement from, FrameworkElement inside)
        {
            this.home = home;
            this.from = from;
            this.inside = inside;
            card = new Slab("Front", 16);
            veil.Background = Ui.Paint("Veil");
            veil.Opacity = 0;
            veil.MouseLeftButtonDown += delegate { if (Closed != null) Closed(); };
            Children.Add(veil);
            Children.Add(card);
            inside.Margin = Full ? new Thickness(Side + Pad, Side + Pad, Side + Pad, Side + Pad) : new Thickness(Side + Pad, 0, Side + Pad, Side + Pad);
            inside.VerticalAlignment = Full ? VerticalAlignment.Stretch : VerticalAlignment.Bottom;
            inside.Opacity = 0;
            Children.Add(inside);
            KeyboardNavigation.SetTabNavigation(this, KeyboardNavigationMode.Cycle);
            Focusable = true;
            FocusVisualStyle = null;
        }

        public void Open()
        {
            start = new Rect(from.TranslatePoint(new Point(), home), new Size(from.ActualWidth, from.ActualHeight));
            card.Put(start);
            UpdateLayout();
            Motion.To(veil, OpacityProperty, 0, 1, 200, 0);
            Motion.To(card, OpacityProperty, 0, 1, 70, 0);
            double top = Full ? Side : inside.TranslatePoint(new Point(), this).Y - Pad;
            card.Move(new Rect(Side, top, ActualWidth - Side * 2, ActualHeight - Side - top), 300);
            Motion.To(inside, OpacityProperty, 0, 1, 220, 110);
            Motion.To(from, OpacityProperty, null, 0, 40, 60);
            Focus();
            Ui.After(180, delegate { if (IsHitTestVisible && !Full) inside.MoveFocus(new TraversalRequest(FocusNavigationDirection.First)); });
        }

        public void Shut(bool back, Action then)
        {
            IsHitTestVisible = false;
            Page p = inside as Page;
            if (p != null) p.Close();
            Motion.To(inside, OpacityProperty, null, 0, 90, 0);
            Motion.To(veil, OpacityProperty, null, 0, 200, 0);
            if (back) card.Move(start, 220);
            Motion.To(card, OpacityProperty, null, 0, 90, back ? 150 : 0);
            Motion.To(from, OpacityProperty, null, 1, 90, back ? 110 : 0);
            Ui.After(260, then);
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
            board.CornerRadius = new CornerRadius(16);
            board.Padding = new Thickness(5);
            board.Child = rows;
            rows.Width = 260;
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

        public Button Line(string label, Action act)
        {
            Button b = Ui.Push("Item", label, null, delegate { if (act != null) act(); });
            b.Height = 44;
            b.HorizontalContentAlignment = HorizontalAlignment.Left;
            rows.Children.Add(b);
            return b;
        }

        public void Note(string text) { rows.Children.Add(Ui.At(Ui.Small(text), 12, 8, 12, 8)); }

        public void Turn()
        {
            if (popup.IsOpen) { Shut(); return; }
            if ((DateTime.UtcNow - shut).TotalMilliseconds < 200) return;
            leaving = false;
            Ui.Label(First, "Check for updates", null);
            popup.IsOpen = true;
            ScaleTransform s = new ScaleTransform(.9, .9);
            board.RenderTransformOrigin = new Point(1, 0);
            board.RenderTransform = s;
            Motion.To(s, ScaleTransform.ScaleXProperty, .9, 1, 220, 0);
            Motion.To(s, ScaleTransform.ScaleYProperty, .9, 1, 220, 0);
            Motion.To(board, UIElement.OpacityProperty, 0, 1, 140, 0);
            foreach (UIElement e in rows.Children) if (e.Visibility == Visibility.Visible) { e.Focus(); break; }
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
            board.CornerRadius = new CornerRadius(16);
            board.Opacity = 0;
            board.Child = inside;
            Content = board;
        }

        public static Toast Ask(string name, Target target, Action play, Action watch, Action decline)
        {
            Toast t = null;
            Button a = Ui.Push("MainPush", "Let them play", null, delegate { t.Go(); play(); }), b = Ui.Push("QuietUp", "Watch only", null, delegate { t.Go(); watch(); }), c = Ui.Push("QuietUp", "Deny", null, delegate { t.Go(); decline(); });
            a.MinHeight = 48;
            StackPanel all = Ui.Stack(Ui.Head(name + (target.Whole ? " wants to use this PC" : " wants to join")), Ui.At(Ui.Text("Ctrl+Shift+F9 lets them play without leaving the game."), 0, 4, 0, 20), Ui.Line(a, Ui.At(b, 8, 0, 8, 0), c));
            all.Margin = new Thickness(23, 19, 23, 23);
            all.MaxWidth = 460;
            t = new Toast(all, target.Window);
            Ui.Settle(all, 700);
            t.Show();
            return t;
        }

        public static void Note(string text, IntPtr over) { Note(text, over, 1.6); }

        public static void Note(string text, IntPtr over, double seconds)
        {
            if (last != null) last.Go();
            StackPanel line = Ui.Line(new Letters(text));
            line.Height = 48;
            line.Margin = new Thickness(20, 0, 20, 0);
            Toast t = new Toast(line, over);
            last = t;
            t.IsHitTestVisible = false;
            t.Show();
            DispatcherTimer end = new DispatcherTimer();
            end.Interval = TimeSpan.FromSeconds(seconds);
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
