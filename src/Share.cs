using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace CatLink
{
    sealed class ShareState
    {
        public Stage Stage;
        public bool Ready, Playing, Away, Keyboard, Mouse, Controller, Relayed, OldFriend, Good, Bad, Mute, Stuck, Up, Broken;
        public string Problem, Friend = "", Id = "", Password = "", Seen = "", Version = "";
        public int Ping, Fps, Kbps, Lines;
        public Target Target;
    }

    sealed class Shelf : Form
    {
        const int HotkeyId = 1;
        readonly Action pressed;

        public Shelf(Action pressed)
        {
            this.pressed = pressed;
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.Manual;
            AutoScaleMode = AutoScaleMode.None;
            Bounds = new Rectangle(-20000, -20000, 320, 180);
        }

        protected override bool ShowWithoutActivation { get { return true; } }

        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams p = base.CreateParams;
                p.ExStyle |= 0x08000080;
                return p;
            }
        }

        public void Listen(bool on)
        {
            if (on) Native.RegisterHotKey(Handle, HotkeyId, 0x4006, 0x78);
            else Native.UnregisterHotKey(Handle, HotkeyId);
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == 0x0312 && m.WParam.ToInt64() == HotkeyId) { pressed(); return; }
            base.WndProc(ref m);
        }
    }

    sealed class Share : IDisposable
    {
        const int PatienceMs = 15000, FirstLook = 2000, AnswerMs = 6000, Behind = 80;

        readonly Action<ShareState> tell;
        readonly Action<string> asked;
        readonly Pilot pilot = new Pilot();
        readonly System.Windows.Forms.Timer timer = new System.Windows.Forms.Timer();
        readonly Native.WinEventProc onFocus;
        readonly Shelf shelf;
        readonly Engine engine;
        readonly Session session;
        IntPtr hook;
        Sound sound;
        Capture capture;
        Target target;
        int ticks, round, returning, changes, reports, odd, bad, late, lines;
        long lookAt, askedAt, togetherAt;
        bool wasAway, dark, good, wrong, over, free;
        Facts before;
        Dictionary<string, string> here, there;
        string described, verdict, trouble, mute, sized;
        double fluent;
        readonly Recorder box = new Recorder();
        Stopwatch started;
        Stage said = Stage.Idle;
        Task<Invite> invite = Task.Factory.StartNew<Invite>(Invite.Create);

        public static Func<ISource> Source = delegate { return new WindowSource(); };

        public Share(Action<ShareState> tell, Action<string> asked, bool keyboard, bool mouse, bool controller)
        {
            this.tell = tell;
            this.asked = asked;
            shelf = new Shelf(Pass);
            shelf.Show();
            engine = new Engine(shelf.Handle, Engine.Sending);
            session = new Session(delegate (string text) { engine.Tell(text); }, pilot);
            session.SetInputs(keyboard, mouse, controller);
            engine.Opened += Publish;
            engine.Said += Heard;
            engine.Broke += delegate (string why)
            {
                trouble = why;
                session.Fail(why);
                Publish();
            };
            session.Changed += Follow;
            session.Reported += Reported;
            session.Asked += delegate (string name)
            {
                if (capture != null) capture.Screen(0, 0);
                this.asked(name);
            };
            onFocus = delegate { Look(); };
            hook = Native.SetWinEventHook(3, 3, IntPtr.Zero, onFocus, 0, 0, 0);
            timer.Interval = 40;
            timer.Tick += delegate { Tick(); };
            timer.Start();
            engine.Open();
        }

        void Publish()
        {
            if (over) return;
            ShareState s = new ShareState();
            s.Stage = session.Stage;
            s.Ready = engine.Ready;
            s.Problem = trouble ?? session.Problem;
            s.Broken = trouble != null;
            s.Friend = session.FriendName;
            s.Version = session.FriendVersion;
            if (session.Invite != null)
            {
                s.Id = session.Invite.Id;
                s.Password = session.Invite.Spaced;
            }
            s.Playing = session.Playing;
            s.Away = session.Away;
            s.Keyboard = session.Keyboard;
            s.Mouse = session.Mouse;
            s.Controller = session.Controller;
            s.Relayed = session.Relayed;
            s.OldFriend = session.OldFriend;
            s.Up = session.LineUp;
            s.Ping = session.Ping;
            s.Fps = session.Fps;
            s.Kbps = session.SentKbps;
            s.Lines = lines;
            s.Target = target;
            s.Good = good;
            s.Mute = sound != null && sound.Problem != null;
            s.Stuck = s.Mute && sound.Stuck;
            s.Bad = dark || wrong;
            s.Seen = dark ? "Your friend only sees a black picture" : wrong ? "Something\u2019s wrong with the picture. The log has the details" : good ? (sound != null && sound.Problem != null ? (sound.Stuck ? "No sound from this program. Restart it to get the sound back" : "Your friend sees the picture, but there\u2019s no sound") : "Your friend sees the picture") : "Checking what your friend sees";
            tell(s);
        }

        public void Start(Target what, int lines, int fps, Dictionary<string, string> pad)
        {
            Stop();
            target = what;
            pilot.Whole = target.Whole;
            dark = false;
            mute = null;
            described = trouble = null;
            pilot.Aim(target.Window, target.Process);
            pilot.PadMap = pad;
            Native.Rect f = target.Whole ? Native.ScreenOf(target.Window) : Native.Frame(target.Window);
            if (!target.Whole && Native.IsIconic(target.Window))
            {
                f.Right = f.Left + lines * 16 / 9;
                f.Bottom = f.Top + lines;
            }
            int width, height, now = ++round;
            Graphics3D.Fit(Math.Max(1, f.Width), Math.Max(1, f.Height), lines, new Native.Point(), out width, out height);
            Log.Say("share: " + target.File + ", " + lines + " lines, " + (fps == 0 ? "unlimited" : fps.ToString()) + " fps");
            WindowSource.EveryFrame = free = fps == 0;
            Describe();
            started = Stopwatch.StartNew();
            Invite fresh = invite.Result;
            invite = Task.Factory.StartNew<Invite>(Invite.Create);
            int kbps = lines == 720 ? 60000 : lines == 1080 ? 80000 : lines == 1440 ? 120000 : 160000;
            session.Start(fresh, target.Whole, fps == 30 || fps == 60 ? kbps : kbps * 5 / 4, width, height, fps == 0 ? 120 : fps);
            IntPtr memory;
            try
            {
                memory = engine.Room(Capture.Room(lines));
                engine.ShareRoom();
            }
            catch (Refused r)
            {
                Log.Say("share: " + r.Message);
                session.Fail("Update Microsoft Edge, then try again (" + r.Message + ")");
                return;
            }
            capture = new Capture(target.Window, target.Whole, lines, fps, memory,
                delegate (string text) { From(now, delegate { engine.Tell(text); }); },
                delegate (string text) { From(now, delegate { Report(text); }); }, Source);
            shelf.Listen(true);
        }

        void From(int when, Action act) { Works.Do(delegate { if (when == round && capture != null) act(); }); }

        void Report(string text)
        {
            if (text.StartsWith("fail\t", StringComparison.Ordinal)) { session.Fail("The picture stopped. " + text.Substring(5) + "."); return; }
            dark = text != "light";
            Publish();
        }

        void Describe()
        {
            string now = target.Whole ? "whole PC, in front " + Native.Class(Native.GetForegroundWindow()) : Front.Describe(target.Window);
            pilot.Fills(!target.Whole && Front.Fills(target.Window));
            if (now == described) return;
            described = now;
            Log.Say("program: " + Log.Plain(now, 300));
        }

        void Heard(string text)
        {
            string[] a = text.Split('\t');
            if (a[0] == "note") { Log.Say("video: " + Log.Plain(text.Substring(5), 400)); if (a.Length > 1 && !a[1].StartsWith("frames", StringComparison.Ordinal)) box.Odd(); return; }
            if (a[0] == "pace" && a.Length == 2)
            {
                int most;
                if (capture != null && int.TryParse(a[1], out most)) capture.Limit(most);
                return;
            }
            if (a[0] == "stats")
            {
                here = Stats.Read(a);
                session.Fps = (int)Stats.Number(here, "fps");
                session.SentKbps = (int)Stats.Number(here, "kbps");
                session.Relayed = Stats.Text(here, "way") == "relay";
                string[] size = Stats.Text(here, "size").Split('x');
                if (size.Length != 2 || !int.TryParse(size[1], out lines)) lines = 0;
                Record();
                Publish();
                return;
            }
            session.FromPage(text);
        }

        static long Clock { get { return Stopwatch.GetTimestamp() * 1000 / Stopwatch.Frequency; } }

        void Forget()
        {
            good = wrong = false;
            changes = reports = odd = bad = late = lines = 0;
            lookAt = askedAt = togetherAt = 0;
            before = null;
            here = there = null;
            verdict = null;
        }

        void Wonder()
        {
            long now = Clock;
            if (togetherAt == 0) { togetherAt = now; lookAt = now + FirstLook; }
            bool back = wasAway && !session.Away;
            wasAway = session.Away;
            if (capture.Changes != changes || back)
            {
                changes = capture.Changes;
                lookAt = now + FirstLook;
                askedAt = 0;
            }
            if (askedAt != 0 && now - askedAt > AnswerMs) Finish(null, null);
            if (askedAt != 0 || lookAt == 0 || now < lookAt || !session.LineUp) return;
            before = capture.Facts;
            if (before != null && !before.Telling && now - lookAt < 6000) return;
            askedAt = now;
            session.Ask("look");
        }

        void Reported(string[] a)
        {
            if (a[0] == "far" && a.Length == 2)
            {
                there = Stats.Read(Pieces(a[1]));
                double plays = Stats.Number(there, "fps"), busy = Stats.Number(there, "cost") * plays;
                late = plays > 20 && Stats.Number(there, "inside") > Behind && (busy > 800 || (free && plays > 60)) ? late + 1 : 0;
                if (late < 2) return;
                late = 0;
                Log.Say("share: your friend's PC can't keep up with " + plays + " fps, sending " + (int)(plays * .7));
                capture.Slow(plays * .7);
                return;
            }
            if ((a[0] == "about" || a[0] == "note") && a.Length == 2)
            {
                string words = Log.Plain(Codec.Words(a[1], 300), 300);
                Log.Say("friend: " + words);
                if (a[0] == "about") Suit(words);
                return;
            }
            if (a[0] != "seen" || a.Length < 5 || askedAt == 0) return;
            Sketch decoded = Sketch.Read(a[1], a[2], a[3]), real = a.Length == 7 ? Sketch.Read(a[4], a[5], a[6]) : null;
            if (decoded != null) Finish(decoded, real);
        }

        public static long Epoch() { return (DateTime.UtcNow.Ticks - 621355968000000000) / 10000; }

        void Suit(string about)
        {
            Match m = Regex.Match(about, " screen ([0-9]{3,5})x([0-9]{3,5}) at ([0-9]{2,4}) Hz");
            Match c = Regex.Match(about, " clock ([0-9]{13})");
            if (c.Success) Log.Say("clock: your friend's log runs " + ((Epoch() - long.Parse(c.Groups[1].Value) - session.Ping / 2) / 1000.0).ToString("0.00") + " s behind this one");
            if (!m.Success || capture == null) return;
            int width = int.Parse(m.Groups[1].Value), height = int.Parse(m.Groups[2].Value), rate = int.Parse(m.Groups[3].Value);
            if (width >= 320 && height >= 240) capture.Screen(width, height);
            if (!free || rate < 50 || rate > 1000) return;
            Log.Say("share: unlimited means " + rate + " fps, that's what your friend's screen shows");
            capture.Match(rate);
        }

        static string[] Pieces(string encoded)
        {
            try { return Encoding.UTF8.GetString(Codec.From64(encoded)).Split('\t'); }
            catch (FormatException) { return new string[0]; }
        }

        void Finish(Sketch decoded, Sketch real)
        {
            long now = Clock, took = now - askedAt;
            askedAt = 0;
            string was = verdict;
            verdict = Judge(decoded, real);
            if (odd == 1) lookAt = now + 1500;
            else if (wrong) lookAt = now + (++bad < 6 ? 4000 : 30000);
            else lookAt = now + (reports == 0 ? 20000 : 60000);
            if (verdict != was || wrong) Write(decoded, real, took);
            else reports++;
            if (verdict != was) Publish();
        }

        string Judge(Sketch decoded, Sketch real)
        {
            Facts f = before, later = capture.Facts;
            int sent = f == null ? 0 : Math.Max(0, (f.After - 16) * 255 / 219);
            string dim = decoded == null || f == null || !f.Telling || later == null || !later.Telling ? null
                : decoded.Average * 3 < sent - 6 || decoded.Range == 0 ? "step 6, your friend's PC gets the video but turns it into the wrong picture"
                : real != null && decoded.Range >= 3 && real.Range == 0 ? "step 7, your friend's PC has the right picture but doesn't show it on the screen" : null;
            odd = dim == null ? 0 : odd + 1;
            if (odd == 1) return "maybe " + dim + ". Looking again to be sure";
            good = false;
            wrong = true;
            if (f == null) return "step 1, Cat Link has no picture from Windows";
            if (f.Black) return "step 1, Windows gives Cat Link a black picture (or the game is black right now)";
            if (f.Spoiled) return "step 2, the picture gets spoiled when Cat Link prepares it";
            if (here != null && Stats.Number(here, "given") > 3 && Stats.Number(here, "fps") == 0) return "step 3, the video encoder on this PC makes nothing";
            if (there != null && Stats.Number(there, "kbps") == 0 && Stats.Number(here, "kbps") > 0) return "step 4, the video leaves this PC but doesn't reach your friend's PC";
            if (there != null && Stats.Number(there, "fps") == 0 && Stats.Number(here, "fps") > 0) return "step 5, the video reaches your friend's PC but it can't play it";
            if (dim != null) return dim;
            wrong = false;
            bad = 0;
            if (decoded == null) return "your friend's PC didn't answer";
            good = true;
            if (!f.Telling || later == null || !later.Telling) return "fine as far as I can tell, the game is too dark right now to compare";
            return real != null ? "fine, the picture is on your friend's screen" : "fine, your friend's PC has the picture (something covers its window)";
        }

        void Write(Sketch decoded, Sketch real, long took)
        {
            Facts f = before;
            StringBuilder s = new StringBuilder("--- report " + ++reports + (session.Away ? ", you're outside the program" : "") + "\n");
            if (f != null)
            {
                s.Append("1 grabbed   " + f.How + ", " + f.SourceWidth + "x" + f.SourceHeight + ", " + f.New + " new a second, light " + f.Most + ", average " + f.Average + ", see-through " + f.Clear + "%" + f.Masked + "\n");
                s.Append("2 prepared  " + f.Way + ", " + f.Width + "x" + f.Height + ", average " + f.After + ", " + f.Given + " sent on a second, " + f.Skipped + " skipped\n");
            }
            Dictionary<string, string> a = here, b = there;
            if (a != null)
            {
                s.Append("3 encoded   " + Stats.Text(a, "codec") + " " + Stats.Text(a, "size") + ", " + Stats.Text(a, "fps") + " a second of " + Stats.Text(a, "given") + ", " + Stats.Text(a, "kbps") + " kb/s, " + Stats.Text(a, "cost") + " ms each, quality " + Stats.Text(a, "quality") + ", held back by " + Stats.Text(a, "held") + ", whole pictures " + Stats.Text(a, "whole") + "\n");
                s.Append("4 trip      " + Stats.Text(a, "way") + " (" + Stats.Text(a, "here") + " to " + Stats.Text(a, "there") + "; friend offered " + Stats.Text(a, "offers") + "), ping " + session.Ping + ", line " + Stats.Text(a, "trip") + " ms, " + Limit(a) + ", lost " + Stats.Text(a, "lost") + "%, sent again " + Stats.Text(a, "again") + "\n");
            }
            s.Append(b == null ? "5 arrived   not known\n" : "5 arrived   " + Stats.Text(b, "arrived") + " a second, played " + Stats.Text(b, "fps") + ", dropped " + Stats.Text(b, "dropped") + ", " + Stats.Text(b, "kbps") + " kb/s, " + Stats.Text(b, "cost") + " ms each, waits " + Stats.Text(b, "waits") + " ms, " + Stats.Text(b, "inside") + " ms inside, sound waits " + Stats.Text(b, "voice") + " ms, asked again " + Stats.Text(b, "again") + ", new picture asked " + Stats.Text(b, "asked") + ", freezes " + Stats.Text(b, "freezes") + "\n");
            s.Append(decoded == null ? "6 decoded   no answer\n" : "6 decoded   light " + decoded.Most + ", average " + decoded.Average + " (sent " + (f == null ? 0 : Math.Max(0, (f.After - 16) * 255 / 219)) + "), took " + took + " ms\n");
            if (decoded != null) s.Append(real == null ? "7 on screen covered by something else\n" : "7 on screen light " + real.Most + ", average " + real.Average + "\n");
            if (f != null)
            {
                s.Append("grabbed           sent" + (decoded != null ? "              decoded" : "") + (real != null ? "           on screen" : "") + "\n");
                for (int y = 0; y < Sketch.Down; y++)
                    s.Append(Row(f.Grabbed, y) + "  " + Row(f.Sent, y) + (decoded != null ? "  " + decoded.Row(y) : "") + (real != null ? "  " + real.Row(y) : "") + "\n");
            }
            s.Append("VERDICT: " + verdict);
            Log.Say(s.ToString());
        }

        static string Limit(Dictionary<string, string> a)
        {
            int wall = (int)Stats.Number(a, "wall");
            return wall == 0 ? "line never full" : "line full at " + wall + " kb/s";
        }

        static string Row(string cells, int row)
        {
            Sketch s = new Sketch();
            s.Cells = cells;
            return s.Row(row);
        }

        void Record()
        {
            if (session.Stage != Stage.Together || capture == null) return;
            Dictionary<string, string> a = here, b = there;
            Facts f = capture.Facts;
            double fps = Stats.Number(a, "fps"), given = Stats.Number(a, "given"), rate = Stats.Number(a, "kbps") / 1000, allowed = Stats.Number(a, "allowed") / 1000, queue = Stats.Number(a, "queue");
            string size = Stats.Text(a, "size");
            bool odd = size != sized || queue > 80 || Stats.Number(a, "lost") > 2 || (given > 20 && (fps < given * 0.5 || fps < fluent * 0.6));
            sized = size;
            fluent = fps;
            box.Count("fps", fps);
            box.Count("Mb/s", rate);
            box.Count("allowed", allowed);
            box.Count("quality", Stats.Number(a, "quality"));
            box.Count("ms to encode", Stats.Number(a, "cost"));
            box.Count("queue", queue);
            box.Count("ping", session.Ping);
            box.Second(size + ", " + fps + " of " + given + " fps, " + (f == null ? "" : f.New + " grabbed, ") + rate.ToString("0.0") + " of " + allowed.ToString("0.0") + " Mb/s, quality " + Stats.Text(a, "quality") + ", " + Stats.Text(a, "cost") + " ms each, queue " + queue + ", ping " + session.Ping
                + ", lost " + Stats.Text(a, "lost") + "%, whole " + Stats.Text(a, "whole") + (b == null ? "" : ", friend " + Stats.Text(b, "fps") + " fps, " + Stats.Text(b, "inside") + " ms inside, freezes " + Stats.Text(b, "freezes")), odd);
        }

        void Tally()
        {
            string sum = box.Minute();
            if (sum.Length == 0) return;
            Log.Say("minute: " + sum + ", " + Stats.Text(here, "size") + ", " + Stats.Text(here, "codec") + ", " + Stats.Text(here, "way") + ", " + Limit(here) + ", held back by " + Stats.Text(here, "held") + (there == null ? "" : ", friend plays " + Stats.Text(there, "fps") + ", " + Stats.Text(there, "inside") + " ms inside, sound waits " + Stats.Text(there, "voice") + " ms, freezes " + Stats.Text(there, "freezes")) + ", " + pilot.Tale);
        }

        public void UsePad(Dictionary<string, string> pad)
        {
            pilot.ReleaseAll();
            pilot.PadMap = pad;
        }

        public void SetInputs(bool keyboard, bool mouse, bool controller) { session.SetInputs(keyboard, mouse, controller); }

        public void Admit(bool play) { if (session.Stage == Stage.Asking) session.Admit(play); }

        public void Decline() { session.Decline(); }

        public void Pass()
        {
            if (session.Stage == Stage.Asking)
            {
                Admit(true);
                GoToProgram();
            }
            else if (session.Stage == Stage.Together) session.SetPlaying(!session.Playing);
        }

        public void GoToProgram()
        {
            if (target == null || target.Whole) return;
            returning = 30;
            Raise();
        }

        void Raise()
        {
            if (target == null) return;
            if (Native.IsIconic(target.Window)) Native.ShowWindowAsync(target.Window, 9);
            Native.SetForegroundWindow(target.Window);
        }

        public void Stop()
        {
            session.Stop();
            pilot.Aim(IntPtr.Zero, 0);
        }

        void Quiet()
        {
            round++;
            shelf.Listen(false);
            if (sound != null) { sound.Stop(); sound = null; }
            if (capture != null) { capture.Stop(); capture = null; }
            engine.CloseRoom();
        }

        void Follow()
        {
            if (session.Stage != said)
            {
                if (said == Stage.Together) Tally();
                if (said == Stage.Together) Log.Say("share: together for " + (togetherAt == 0 ? 0 : (Clock - togetherAt) / 1000) + " s, last verdict: " + (verdict ?? "none"));
                said = session.Stage;
                Log.Say("share: " + said + (said == Stage.Together ? " with Cat Link " + Log.Plain(session.FriendVersion, 20) : ""));
            }
            bool together = session.Stage == Stage.Together;
            if (!together) Forget();
            if (!together && capture != null) capture.Limit(0);
            if (session.Stage == Stage.Idle) Quiet();
            else
            {
                if (capture != null) capture.Send(together);
                if (together && sound == null) sound = new Sound(target.Process, target.Whole, delegate (string packet) { Works.Do(delegate { if (sound != null) engine.Tell("sound\t" + packet); }); });
                else if (!together && sound != null) { sound.Stop(); sound = null; }
            }
            Publish();
        }

        void Look()
        {
            if (session.Stage != Stage.Idle) session.SetAway(!pilot.Ready);
        }

        void Tick()
        {
            if (session.Stage == Stage.Idle) return;
            ticks++;
            if (!Native.IsWindow(target.Window))
            {
                session.Fail("The program closed, so sharing ended.");
                return;
            }
            if (session.Stage == Stage.Starting && started.ElapsedMilliseconds > PatienceMs)
            {
                session.Fail("VDO.Ninja didn\u2019t answer. Check your internet and try again.");
                return;
            }
            Look();
            if (ticks % 6 == 0) Describe();
            if (pilot.Ready) returning = 0;
            else if (returning > 0 && --returning % 10 == 0) Raise();
            session.Tick();
            if (session.Stage != Stage.Together) return;
            session.Look();
            if (capture != null)
            {
                session.SetSize(capture.Width, capture.Height);
                Wonder();
                if (ticks % 1500 == 0) Tally();
            }
            if (ticks % 25 == 0) engine.Tell("stats");
            string silence = sound == null ? null : sound.Problem;
            if (silence == mute) return;
            mute = silence;
            Publish();
        }

        public void Dispose()
        {
            if (over) return;
            timer.Dispose();
            if (hook != IntPtr.Zero) Native.UnhookWinEvent(hook);
            hook = IntPtr.Zero;
            bool live = session.Stage != Stage.Idle;
            Stop();
            Quiet();
            over = true;
            if (live) Works.Linger(250);
            engine.Close();
            shelf.Dispose();
        }
    }
}
