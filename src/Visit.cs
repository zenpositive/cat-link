using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace CatLink
{
    enum Way { Opening, Looking, Asking, In, Lost, Over, Done, Gone }

    sealed class Visit : IDisposable
    {
        const int LateMs = 12000, SilentMs = 6000, AgainMs = 10000, FirstMs = 3000, GiveUpMs = 90000, NoteMs = 2600;

        readonly string name, id, password;
        readonly Action<Way, string, string> tell;
        readonly Action<int> keepMode;
        readonly Reins reins = new Reins();
        readonly Timer timer = new Timer();
        readonly GameForm form;
        Hands hands;
        Engine engine;
        Invite invite;
        Greeting greeting;
        Link link;
        string peer, control = "", line = "", scene = "", shown = "", decoded, trouble;
        byte[] resumeKey;
        bool everything, away, free, focused, pictured, hidden, over, saidAbout;
        int mode, ping, proofs, wrong, tries, ticks;
        long since, heard, greeted, hideAt, proofAt, lostAt, movedAt, far;
        Dictionary<string, string> stats = new Dictionary<string, string>();
        readonly Recorder box = new Recorder();
        double fluent, frozen;
        int seconds;
        Way way;

        public Visit(string name, string id, string password, int mode, Rectangle near, Action<Way, string, string> tell, Action<int> keepMode)
        {
            this.name = name;
            this.id = id;
            this.password = password;
            this.mode = Math.Max(0, Math.Min(mode, Engine.Watching.Length - 1));
            this.tell = tell;
            this.keepMode = keepMode;
            form = new GameForm(near);
            form.Resize += delegate { if (engine != null) engine.Place(0, 0, form.Room.Width, form.Room.Height); };
            form.Move += delegate { if (engine != null) engine.Moved(); };
            form.Fronted += delegate (bool on) { focused = on; if (on) free = false; Update(); };
            form.Pointed += Pointed;
            form.Typed += Typed;
            form.Quit += Leave;
            timer.Interval = 50;
            timer.Tick += delegate { Tick(); };
        }

        static long Now { get { return Stopwatch.GetTimestamp() * 1000 / Stopwatch.Frequency; } }

        public void Open()
        {
            Log.Say("visit: joining");
            Go(Way.Opening, "Looking for your friend\u2019s PC", "This takes a few seconds.");
            timer.Start();
            Task.Factory.StartNew<Invite>(delegate { return Invite.From(id, password); }).ContinueWith(delegate (Task<Invite> t) { Works.Do(delegate { invite = t.Result; Launch(); }); });
        }

        void Go(Way to, string head, string detail)
        {
            if (way != to || since == 0) since = Now;
            way = to;
            tell(to, head, detail);
        }

        void Launch()
        {
            if (over) return;
            engine = new Engine(form.Glass, Engine.Watching[mode]);
            engine.Place(0, 0, form.Room.Width, form.Room.Height);
            engine.Opened += delegate { Seek(); };
            engine.Said += Said;
            engine.Broke += delegate (string why) { End("Something stopped working", why, Way.Over); };
            Log.Say("visit: picture mode " + mode);
            engine.Open();
        }

        void Seek()
        {
            engine.Tell("visit\t" + id + "\t" + invite.VdoPassword);
            if (way != Way.Lost) Go(Way.Looking, "Looking for your friend\u2019s PC", "This takes a few seconds.");
            tries = 0;
        }

        void Post(string payload) { if (peer != null && engine != null) engine.Tell("send\t" + peer + "\t" + payload); }

        void Say(string text) { if (link != null) Post(link.Seal(text)); }

        void Mention(string text)
        {
            Log.Say(text);
            if (way == Way.In) Say("note " + Codec.Text64(Log.Plain(text, 300)));
        }

        void Said(string message)
        {
            if (over) return;
            string[] a = message.Split('\t');
            switch (a[0])
            {
                case "peer":
                    if (a.Length != 3) return;
                    if (a[2] == "1")
                    {
                        if (peer != a[1]) { Unlink(); peer = a[1]; }
                        Greet();
                    }
                    else if (a[1] == peer) { peer = null; Lose("the introduction ended"); }
                    break;
                case "data":
                    if (a.Length == 3 && a[1] == peer) Hear(a[2]);
                    break;
                case "signal":
                    Say("sig " + message.Substring(7));
                    break;
                case "fast":
                    if (a.Length == 2) Quick(a[1]);
                    break;
                case "line":
                    if (a.Length != 2 || a[1] == "open") return;
                    line = a[1];
                    Mention("line: " + Log.Plain(line, 20));
                    Bar();
                    break;
                case "shown":
                    if (a.Length != 3) return;
                    Mention("picture: " + Log.Plain(a[1] + "x" + a[2], 20));
                    pictured = true;
                    far = 0;
                    proofs = wrong = 0;
                    proofAt = Now + 1500;
                    Update();
                    break;
                case "stats":
                    stats = Stats.Read(a);
                    Record();
                    if (Now - far >= 4500)
                    {
                        far = Now;
                        Say("far " + Codec.Text64(message.Substring(6)));
                    }
                    if (scene == "free" || scene == "aside" || scene == "away") Bar();
                    break;
                case "seen":
                    if (a.Length == 4) Prove(Sketch.Read(a[1], a[2], a[3]));
                    break;
                case "do":
                    if (a.Length == 2) Act(a[1]);
                    break;
                case "over":
                    form.OverButton = a.Length == 2 && a[1] == "1";
                    break;
                case "pad":
                    if (a.Length == 3 && hands != null && KeyMap.PadName(a[1]) != null && a[1].Length < 8) hands.Press(a[1], a[2] == "1");
                    break;
                case "note":
                    Mention("page: " + Log.Plain(message.Substring(5), 300));
                    break;
            }
        }

        void Record()
        {
            if (way != Way.In || !pictured) return;
            double fps = Stats.Number(stats, "fps"), arrived = Stats.Number(stats, "arrived"), inside = Stats.Number(stats, "inside"), voice = Stats.Number(stats, "voice"), froze = Stats.Number(stats, "freezes"), rate = Stats.Number(stats, "kbps") / 1000;
            bool odd = froze > frozen || voice > 150 || inside > 45 || (fluent > 20 && fps < fluent * 0.6);
            frozen = froze;
            fluent = fps;
            box.Count("fps", fps);
            box.Count("Mb/s", rate);
            box.Count("ms inside", inside);
            box.Count("ms to decode", Stats.Number(stats, "cost"));
            box.Count("sound waits", voice);
            box.Count("ping", ping);
            box.Second(Stats.Text(stats, "size") + ", " + fps + " fps of " + arrived + ", " + rate.ToString("0.0") + " Mb/s, " + Stats.Text(stats, "cost") + " ms to decode, " + inside + " ms inside, sound waits " + voice + ", freezes " + froze + ", lost " + Stats.Text(stats, "lost") + ", ping " + ping, odd);
            if (++seconds % 60 == 0) Log.Say("minute: " + box.Minute());
        }

        void Unlink()
        {
            if (link != null) link.Dispose();
            link = null;
            greeting = null;
            line = "";
        }

        void Greet()
        {
            if (link != null || peer == null) return;
            if (greeting == null) greeting = new Greeting(invite, name, resumeKey);
            greeted = Now;
            Post(greeting.Line);
        }

        void Hear(string payload)
        {
            if (payload.StartsWith("h2 ", StringComparison.Ordinal))
            {
                if (link != null || greeting == null) return;
                link = Link.Meet(invite, greeting, payload);
                if (link == null) return;
                link.Proven = true;
                resumeKey = link.ResumeKey;
                heard = Now;
                Say("ready");
                return;
            }
            string text = link == null ? null : link.Open(payload);
            if (text == "again" || (link != null && link.Torn)) { Lose("a message went missing"); return; }
            if (text == null) return;
            heard = Now;
            if (text.StartsWith("sig ", StringComparison.Ordinal)) { engine.Tell("signal\t" + text.Substring(4).Replace('\t', ' ')); return; }
            string[] a = text.Split(' ');
            int w, h;
            switch (a[0])
            {
                case "wait":
                    Go(Way.Asking, "Waiting for your friend to let you in", "They see your name and have to allow it.");
                    break;
                case "in":
                    Enter();
                    break;
                case "control":
                    control = a.Length > 1 && a[1] != "-" ? a[1] : "";
                    everything = a.Length > 2 && a[2] == "whole";
                    free = false;
                    Update();
                    break;
                case "away":
                    away = a.Length > 1 && a[1] == "1";
                    Update();
                    break;
                case "size":
                    if (a.Length == 3 && int.TryParse(a[1], out w) && int.TryParse(a[2], out h)) form.Shape(w, h);
                    break;
                case "look":
                    engine.Tell("look");
                    break;
                case "no":
                    End("Request denied", "Ask your friend, then join again.", Way.Done);
                    break;
                case "bye":
                    End("Your friend stopped sharing", "Paste the new invite when they share again.", Way.Gone);
                    break;
            }
        }

        void Enter()
        {
            bool first = hands == null;
            Go(Way.In, "You\u2019re in your friend\u2019s game", "Ctrl+Shift+F9 releases your mouse and keyboard.");
            if (first) hands = new Hands(reins, form, delegate (string text) { Works.Do(delegate { Quickly(text); }); }, delegate { Works.Do(delegate { free = !free; Update(); }); });
            if (!form.Visible) form.Show();
            form.Activate();
            focused = Form.ActiveForm == form;
            Native.SetThreadExecutionState(0x80000003);
            if (!saidAbout)
            {
                saidAbout = true;
                Task.Factory.StartNew<string>(About).ContinueWith(delegate (Task<string> t) { Works.Do(delegate { Say("about " + Codec.Text64(t.Result + ", clock " + Share.Epoch())); Log.Say("this PC: " + t.Result); }); });
            }
            if (hands.Trouble != null) Mention("hands: " + hands.Trouble);
            Update();
        }

        string About()
        {
            IntPtr monitor = Native.MonitorFromWindow(form.Glass, 2);
            Native.Rect s = Native.ScreenOf(form.Glass);
            return Log.Plain("Cat Link " + Program.Version + ", Windows " + Environment.OSVersion.Version + ", " + ScreenSource.Describe(monitor) + ", screen " + s.Width + "x" + s.Height + " at " + Native.Rate(monitor) + " Hz, picture mode " + mode, 240);
        }

        void Quickly(string text) { if (link != null && engine != null && line == "connected") engine.Tell("fast\t" + link.SealFast(text)); }

        void Quick(string payload)
        {
            string text = link == null ? null : link.OpenFast(payload);
            if (text == null) return;
            heard = Now;
            string[] a = text.Split(' ');
            int last, px, py;
            long then;
            if (a[0] == "o" && a.Length == 2 && long.TryParse(a[1], NumberStyles.None, CultureInfo.InvariantCulture, out then))
            {
                int took = (int)Math.Max(0, Math.Min(60000, Now - then));
                ping = ping == 0 ? took : (ping * 3 + took) / 4;
                return;
            }
            if (a[0] != "a" || a.Length != 5 || !int.TryParse(a[1], out last) || !int.TryParse(a[3], out px) || !int.TryParse(a[4], out py)) return;
            reins.Received(last);
            bool now = a[2] == "1";
            if (now == hidden) return;
            hidden = now;
            if (!now && Playing) form.PlacePointer(px, py);
            Steer();
        }

        bool Allowed { get { return way == Way.In && control.Length > 0 && !away && pictured; } }

        bool Playing { get { return Allowed && focused && !free; } }

        void Steer()
        {
            bool grab = Playing && hidden && control.IndexOf('m') >= 0;
            if (hands != null) hands.Relative = grab;
            form.Relative = grab;
        }

        void Update()
        {
            if (over) return;
            if (hands != null)
            {
                hands.Allow(control.IndexOf('k') >= 0, control.IndexOf('m') >= 0, control.IndexOf('c') >= 0, everything);
                hands.Holding = Playing;
            }
            Steer();
            Bar();
        }

        string Actions(bool keep) { return (keep ? "keep:Keep playing|" : "") + (form.Full ? "size:Show in a window" : "size:Fill the screen") + "|leave:Leave"; }

        void Bar()
        {
            if (engine == null || !form.Visible || (way != Way.In && way != Way.Lost)) return;
            string now = way == Way.Lost ? "lost" : !pictured ? "getting" : line == "disconnected" || line == "failed" ? "shaky" : away ? "away" : control.Length == 0 ? "watching" : free ? "free" : !focused ? "aside" : "playing";
            bool passing = now == "watching" || now == "playing", fresh = now != scene;
            scene = now;
            if (fresh) movedAt = 0;
            if (passing && !fresh && movedAt == 0) return;
            hideAt = passing ? Now + NoteMs : 0;
            switch (now)
            {
                case "lost": Show("Connection lost", "Reconnecting.", false, "leave:Leave"); break;
                case "getting": Show("Loading the picture", "This takes a moment.", false, ""); break;
                case "shaky": Show("Unstable connection", "Waiting for it to recover.", false, "leave:Leave"); break;
                case "away": Show("Paused", "Your friend is outside the game. The controls come back when they return.", true, Actions(false)); break;
                case "watching": Show("You\u2019re watching", "Your friend is playing right now.", movedAt != 0, movedAt != 0 ? Actions(false) : ""); break;
                case "free": Show("Mouse and keyboard released", "The game keeps running on your friend\u2019s PC.", true, Actions(true)); break;
                case "aside": Show("Click the picture to keep playing", "The game keeps running on your friend\u2019s PC.", true, Actions(true)); break;
                default: Show("You have the controls", "Ctrl+Shift+F9 releases your mouse and keyboard.", false, ""); break;
            }
        }

        void Show(string head, string detail, bool facts, string actions)
        {
            string size = Stats.Text(stats, "size");
            int cut = size.IndexOf('x');
            engine.Tell(string.Join("\t", new string[] { "show", head, detail, facts ? (ping > 0 ? ping + " ms" : "\u2013") : "", (cut > 0 ? size.Substring(cut + 1) + "p, " : "") + Math.Round(Stats.Number(stats, "fps")) + " fps", Stats.Text(stats, "way") == "relay" ? "Relayed" : "Direct", actions }));
        }

        void Pointed(int x, int y, bool click, bool down)
        {
            if (engine == null || Playing) return;
            float s = form.Scale96;
            string at = (x < 0 ? "-1" : ((int)(x / s)).ToString(CultureInfo.InvariantCulture)) + "\t" + (y < 0 ? "-1" : ((int)(y / s)).ToString(CultureInfo.InvariantCulture));
            if (click) { engine.Tell("press\t" + at + "\t" + (down ? "1" : "0")); return; }
            engine.Tell("hover\t" + at);
            if (x < 0 || scene != "watching") return;
            bool shownNow = movedAt != 0;
            movedAt = Now;
            if (shownNow) hideAt = Now + NoteMs;
            else Bar();
        }

        void Typed(Keys key)
        {
            if (Playing) return;
            if (key == Keys.Enter) Act("keep");
            else if (key == Keys.F11) Act("size");
        }

        void Act(string what)
        {
            if (what == "leave") Leave();
            else if (what == "size")
            {
                form.Turn();
                Bar();
            }
            else if (Allowed)
            {
                free = false;
                form.Activate();
                focused = true;
                Update();
            }
        }

        void Tick()
        {
            long now = Now;
            ticks++;
            if (over || engine == null) return;
            if (hideAt != 0 && now > hideAt)
            {
                hideAt = movedAt = 0;
                engine.Tell("hide");
            }
            if (link == null && peer != null && now - greeted > 1000) Greet();
            if (way == Way.Looking && now - since > LateMs && trouble == null)
            {
                trouble = "late";
                Log.Say("visit: nobody answers");
                tell(Way.Looking, "No answer yet", "Check that your friend is sharing and that this is their latest invite.");
            }
            if (link != null && now - heard > SilentMs) Lose("nothing heard");
            if (way == Way.Lost)
            {
                if (now - lostAt > GiveUpMs) { End("Couldn\u2019t reconnect", "Your friend\u2019s PC stopped answering.", Way.Over); return; }
                if (link == null && now - lostAt > FirstMs + AgainMs * tries)
                {
                    int n = tries + 1;
                    engine.Tell("stop");
                    Unlink();
                    peer = null;
                    Seek();
                    tries = n;
                }
            }
            if (ticks % 5 == 0) Quickly("t " + now.ToString(CultureInfo.InvariantCulture) + " " + ping.ToString(CultureInfo.InvariantCulture));
            if (ticks % 20 != 0) return;
            if (link != null && line != "connected") Say("hb");
            if (way != Way.In) return;
            engine.Tell("stats");
            if (pictured && proofAt != 0 && now > proofAt) engine.Tell("look");
        }

        void Prove(Sketch seen)
        {
            if (seen == null) return;
            decoded = seen.ToString();
            Native.Rect field;
            if (!form.Picture(out field)) return;
            Native.Point middle = new Native.Point();
            middle.X = (field.Left + field.Right) / 2;
            middle.Y = (field.Top + field.Bottom) / 2;
            bool open = form.Mine(middle);
            Task.Factory.StartNew<Sketch>(delegate { return open ? Sketch.OfScreen(field) : null; }).ContinueWith(delegate (Task<Sketch> t) { Works.Do(delegate { Compare(seen, t.IsFaulted ? null : t.Result); }); });
        }

        void Compare(Sketch seen, Sketch real)
        {
            shown = real == null ? "covered" : real.ToString();
            Say("seen " + decoded + " " + shown);
            if (proofAt == 0) return;
            if (real == null || seen.Range < 3) { proofAt = Now + 1000; return; }
            bool fine = real.Range >= 2 || seen.Apart(real) < 24;
            Log.Say("proof: decoded " + seen.Most + "/" + seen.Average + ", on the screen " + real.Most + "/" + real.Average + (fine ? ", fine" : ", WRONG"));
            if (fine) proofs++;
            else wrong++;
            if (proofs >= 3)
            {
                proofAt = 0;
                Mention("proof: the picture is really on this screen, mode " + mode);
                keepMode(mode);
            }
            else if (wrong >= 3) Heal();
            else proofAt = Now + 700;
        }

        void Heal()
        {
            proofAt = 0;
            if (mode + 1 >= Engine.Watching.Length) { Mention("proof: the picture stays wrong in every mode"); return; }
            mode++;
            Mention("proof: the picture isn't on this screen, trying mode " + mode);
            Way was = way;
            Engine old = engine;
            engine = null;
            form.Words = "Trying another way to show the picture";
            form.Update();
            pictured = false;
            Unlink();
            peer = null;
            scene = "";
            if (hands != null) hands.Holding = false;
            Steer();
            old.Close();
            way = was == Way.In ? Way.Lost : was;
            lostAt = Now;
            Launch();
        }

        void Lose(string why)
        {
            Unlink();
            if (way != Way.In && way != Way.Asking) return;
            Log.Say("visit: lost, " + why);
            lostAt = Now;
            tries = 0;
            pictured = false;
            Go(Way.Lost, "Connection lost", "Reconnecting.");
            Update();
            Greet();
        }

        public void Front()
        {
            if (!over && form.Visible) form.Activate();
        }

        public void Leave()
        {
            if (over) return;
            Log.Say("visit: leaving");
            if (link != null)
            {
                Say("bye");
                Post(link.Quit);
                Works.Linger(120);
            }
            End("", "", Way.Done);
        }

        void End(string head, string detail, Way how)
        {
            if (over) return;
            if (head.Length > 0) Log.Say("visit: over, " + Log.Plain(head, 100));
            Dispose();
            way = how;
            tell(how, head, detail);
        }

        public void Dispose()
        {
            if (over) return;
            over = true;
            timer.Dispose();
            if (hands != null) hands.Dispose();
            form.Relative = false;
            form.Hide();
            Native.SetThreadExecutionState(0x80000000);
            if (engine != null)
            {
                engine.Tell("stop");
                engine.Close();
            }
            engine = null;
            Unlink();
            form.Dispose();
        }
    }
}
