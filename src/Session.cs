using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;

namespace CatLink
{
    enum Stage { Idle, Starting, Waiting, Asking, Together }

    interface IPilot
    {
        void Key(string code, bool down);
        void Button(int which, bool down);
        void Wheel(int dx, int dy);
        void Pad(string control, bool down);
        void Steer(int dx, int dy, int px, int py);
        bool Pointer(out int px, out int py);
        void ReleaseAll();
    }

    sealed class Session
    {
        const int ResumeMs = 90000, QuietMs = 1500, StaleMs = 2500, GoneMs = 15000, MaxPerSecond = 4000, DropMs = 2500, LineMs = 12000;

        readonly Action<string> toPage;
        readonly IPilot pilot;
        readonly Dictionary<string, Link> links = new Dictionary<string, Link>();
        readonly Grip grip = new Grip();
        string friend, line = "";
        byte[] resumeKey;
        bool resumePlay, holding, room, live, hidden;
        long resumeUntil, lastHeard, second, lineAt;
        int inSecond, lineId;

        public Stage Stage = Stage.Idle;
        public Invite Invite;
        public bool Playing, Away, Keyboard = true, Mouse = true, Controller = true, Whole, OldFriend, Relayed;
        public int Width, Height, Kbps = 20000, Ping, Fps, SentKbps;
        public string Problem;
        public event Action Changed;
        public event Action<string> Asked;
        public event Action<string[]> Reported;

        public Session(Action<string> toPage, IPilot pilot)
        {
            this.toPage = toPage;
            this.pilot = pilot;
        }

        static long Now { get { return Stopwatch.GetTimestamp() * 1000 / Stopwatch.Frequency; } }

        static string Text(int n) { return n.ToString(CultureInfo.InvariantCulture); }

        void Notify() { if (Changed != null) Changed(); }

        Link Friend { get { Link l; return friend != null && links.TryGetValue(friend, out l) ? l : null; } }

        public string FriendName { get { Link l = Friend; return l == null ? "" : l.Name; } }

        public string FriendVersion { get { Link l = Friend; return l == null ? "" : l.Version; } }

        public bool LineUp { get { return line == "connected"; } }

        public void Start(Invite invite, bool whole, int kbps, int width, int height, int fps)
        {
            Clear();
            Invite = invite;
            Whole = whole;
            Problem = null;
            Kbps = kbps;
            Width = width;
            Height = height;
            room = live = OldFriend = false;
            Stage = Stage.Starting;
            toPage(string.Join("\t", new string[] { "share", invite.Id, invite.VdoPassword, Text(kbps), Text(width), Text(height), Text(fps) }));
            Notify();
        }

        public void Stop()
        {
            if (Stage == Stage.Idle) return;
            foreach (KeyValuePair<string, Link> l in links) if (l.Value.Proven) Send(l.Key, l.Value, "bye");
            toPage("stop");
            Clear();
            Notify();
        }

        void Clear()
        {
            Drop();
            foreach (Link l in links.Values) l.Dispose();
            links.Clear();
            Invite = null;
            resumeKey = null;
            Stage = Stage.Idle;
        }

        void Drop()
        {
            Let();
            if (friend != null) toPage("hangup");
            friend = null;
            line = "";
            Playing = false;
            Ping = Fps = SentKbps = 0;
            Relayed = false;
            grip.Reset();
        }

        void Send(string uuid, Link l, string text) { toPage("send\t" + uuid + "\t" + l.Seal(text)); }

        void Tell(string text)
        {
            Link l = Friend;
            if (l != null) Send(friend, l, text);
        }

        public void FromPage(string message)
        {
            string[] a = message.Split('\t');
            switch (a[0])
            {
                case "room":
                case "live":
                    if (a[0] == "room") room = true;
                    else live = true;
                    if (Stage != Stage.Starting || !room || !live) return;
                    Stage = Stage.Waiting;
                    Notify();
                    break;
                case "peer":
                    if (a.Length == 3 && a[2] == "0") Gone(a[1]);
                    break;
                case "data":
                    if (a.Length == 3) Hear(a[1], a[2]);
                    break;
                case "fast":
                    if (a.Length == 2) Fast(a[1]);
                    break;
                case "signal":
                    if (Stage == Stage.Together) Tell("sig " + message.Substring(7));
                    break;
                case "line":
                    if (Stage != Stage.Together || a.Length != 2 || a[1] == "open") return;
                    line = a[1];
                    lineAt = Now;
                    Log.Say("line: " + Log.Plain(line, 20));
                    if (line == "failed") Reach();
                    Notify();
                    break;
            }
        }

        public void Fail(string reason)
        {
            if (Stage == Stage.Idle) return;
            Stop();
            Problem = reason;
            Notify();
        }

        void Reach()
        {
            line = "reaching";
            lineAt = Now;
            grip.Reset();
            Version theirs;
            toPage("line\t" + Text(++lineId) + (System.Version.TryParse(FriendVersion, out theirs) && theirs >= new Version(2, 3) ? "\t0" : "\t1"));
        }

        void Gone(string uuid)
        {
            Link l;
            if (!links.TryGetValue(uuid, out l)) return;
            links.Remove(uuid);
            if (uuid == friend)
            {
                if (Stage == Stage.Together) Remember(l);
                Drop();
                Stage = Stage.Waiting;
                Notify();
            }
            l.Dispose();
        }

        void Remember(Link l)
        {
            resumeKey = l.ResumeKey;
            resumePlay = Playing;
            resumeUntil = Now + ResumeMs;
        }

        void Hear(string uuid, string payload)
        {
            if (Stage != Stage.Waiting && Stage != Stage.Asking && Stage != Stage.Together) return;
            Link l;
            links.TryGetValue(uuid, out l);
            if (payload.StartsWith("h2 ", StringComparison.Ordinal))
            {
                if (friend != null && uuid != friend)
                {
                    if (Now - lastHeard < StaleMs || !Link.Vouched(Invite, payload)) return;
                    string old = friend;
                    Gone(old);
                    toPage("kick\t" + old);
                }
                byte[] key = resumeKey != null && Now < resumeUntil ? resumeKey : uuid == friend && Stage == Stage.Together && l != null ? l.ResumeKey : null;
                Link fresh = Link.Greet(Invite, payload, l, key);
                if (fresh == null) return;
                if (fresh != l)
                {
                    if (uuid == friend)
                    {
                        if (l != null && Stage == Stage.Together) Remember(l);
                        Drop();
                        Stage = Stage.Waiting;
                    }
                    if (l != null) l.Dispose();
                    links[uuid] = fresh;
                }
                toPage("send\t" + uuid + "\t" + fresh.Reply);
                return;
            }
            if (l == null)
            {
                if (!OldFriend && payload.StartsWith("h ", StringComparison.Ordinal) && Link.OldPage(Invite, payload))
                {
                    OldFriend = true;
                    Log.Say("friend: came with the old web page");
                    Notify();
                }
                return;
            }
            if (l.Quits(payload)) { if (uuid == friend) Leave(); return; }
            string text = l.Open(payload);
            if (text == null)
            {
                if (l.Torn && uuid == friend) Send(uuid, l, "again");
                return;
            }
            if (!l.Proven)
            {
                if (text != "ready" || friend != null) return;
                l.Proven = true;
                friend = uuid;
                lastHeard = Now;
                OldFriend = false;
                if (l.Resumed)
                {
                    Log.Say("share: your friend is back");
                    resumeKey = null;
                    Admit(resumePlay);
                    return;
                }
                Send(uuid, l, "wait");
                Stage = Stage.Asking;
                Notify();
                if (Asked != null) Asked(l.Name);
                return;
            }
            if (uuid != friend) return;
            lastHeard = Now;
            Obey(text);
        }

        public void Admit(bool play)
        {
            if (friend == null || (Stage != Stage.Asking && Stage != Stage.Waiting)) return;
            Stage = Stage.Together;
            Playing = play;
            Tell("in");
            TellSize();
            Tell("away " + (Away ? "1" : "0"));
            TellControl();
            Reach();
            Notify();
        }

        public void Decline()
        {
            if (friend == null) return;
            string gone = friend;
            Tell("no");
            toPage("kick\t" + gone);
            Drop();
            Link l;
            if (links.TryGetValue(gone, out l)) { links.Remove(gone); l.Dispose(); }
            resumeKey = null;
            Stage = Stage.Waiting;
            Notify();
        }

        void Leave()
        {
            string gone = friend;
            Link l;
            if (links.TryGetValue(gone, out l)) { links.Remove(gone); l.Dispose(); }
            toPage("kick\t" + gone);
            Drop();
            resumeKey = null;
            Stage = Stage.Waiting;
            Notify();
        }

        public void SetPlaying(bool on)
        {
            if (Stage != Stage.Together || Playing == on) return;
            Playing = on;
            if (!on) Let();
            TellControl();
            Notify();
        }

        public void SetInputs(bool keyboard, bool mouse, bool controller)
        {
            Keyboard = keyboard;
            Mouse = mouse;
            Controller = controller;
            Let();
            if (Stage == Stage.Together) TellControl();
            Notify();
        }

        public void SetAway(bool away)
        {
            if (Away == away) return;
            Away = away;
            if (away) Let();
            if (Stage == Stage.Together) Tell("away " + (away ? "1" : "0"));
            Notify();
        }

        public void SetSize(int width, int height)
        {
            if (width <= 0 || height <= 0 || (width == Width && height == Height)) return;
            Width = width;
            Height = height;
            if (Stage == Stage.Together) TellSize();
        }

        public void Ask(string what) { if (Stage == Stage.Together) Tell(what); }

        void TellSize() { Tell("size " + Text(Width) + " " + Text(Height)); }

        void TellControl()
        {
            string s = Playing ? (Controller ? "c" : "") + (Keyboard ? "k" : "") + (Mouse ? "m" : "") : "";
            Tell("control " + (s.Length == 0 ? "-" : s) + (Whole ? " whole" : " program"));
        }

        void Let()
        {
            pilot.ReleaseAll();
            holding = false;
        }

        public void Tick()
        {
            if (friend == null) return;
            long now = Now, quiet = now - lastHeard;
            if (holding && quiet > QuietMs) Let();
            if (Stage == Stage.Together && ((line == "disconnected" && now - lineAt > DropMs) || (line != "connected" && line != "disconnected" && now - lineAt > LineMs))) Reach();
            if (quiet < GoneMs) return;
            string old = friend;
            Gone(old);
            toPage("kick\t" + old);
        }

        public void Look() { if (Stage == Stage.Together && LineUp) Acknowledge(); }

        void Acknowledge()
        {
            Link l = Friend;
            if (l == null) return;
            int px, py;
            hidden = pilot.Pointer(out px, out py);
            toPage("fast\t" + l.SealFast("a " + Text(grip.Last) + (hidden ? " 1 " : " 0 ") + Text(px) + " " + Text(py)));
        }

        bool TooFast()
        {
            long now = Now / 1000;
            if (now != second) { second = now; inSecond = 0; }
            return ++inSecond > MaxPerSecond;
        }

        static bool Number(string s, int low, int high, out int n)
        {
            return int.TryParse(s, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out n) && n >= low && n <= high;
        }

        void Fast(string payload)
        {
            Link l = Friend;
            if (l == null || Stage != Stage.Together || TooFast()) return;
            string text = l.OpenFast(payload);
            if (text == null) return;
            lastHeard = Now;
            string[] a = text.Split(' ');
            if (a[0] == "t" && a.Length == 3 && a[1].Length < 20)
            {
                int ms;
                if (Number(a[2], 0, 60000, out ms)) Ping = ms;
                toPage("fast\t" + l.SealFast("o " + a[1]));
                Acknowledge();
                return;
            }
            if (a[0] != "i") return;
            int before = grip.Last, atX, atY;
            bool live = Playing && !Away;
            grip.Take(a, delegate (int dx, int dy, int px, int py) { if (live && Mouse) pilot.Steer(dx, dy, px, py); }, delegate (string[] e) { Act(e, live); });
            if (grip.Last != before || pilot.Pointer(out atX, out atY) != hidden) Acknowledge();
        }

        void Act(string[] e, bool live)
        {
            int x, y;
            if (e[0] == "0") { Let(); return; }
            if (!live) return;
            switch (e[0])
            {
                case "d":
                case "r":
                case "u":
                    if (!Keyboard || e.Length != 2 || e[1].Length > 20) return;
                    holding = true;
                    pilot.Key(e[1], e[0] != "u");
                    break;
                case "p":
                case "q":
                    if (!Controller || e.Length != 2 || e[1].Length > 10) return;
                    holding = true;
                    pilot.Pad(e[1], e[0] == "p");
                    break;
                case "b":
                    if (!Mouse || e.Length != 4 || !Number(e[1], 0, 4, out x)) return;
                    int px, py;
                    if (Number(e[2], 0, 65535, out px) && Number(e[3], 0, 65535, out py)) pilot.Steer(0, 0, px, py);
                    holding = true;
                    pilot.Button(x, true);
                    break;
                case "n":
                    if (Mouse && e.Length == 2 && Number(e[1], 0, 4, out x)) pilot.Button(x, false);
                    break;
                case "w":
                    if (Mouse && e.Length == 3 && Number(e[1], -2400, 2400, out x) && Number(e[2], -2400, 2400, out y)) pilot.Wheel(x, y);
                    break;
            }
        }

        void Obey(string text)
        {
            if (text.StartsWith("sig ", StringComparison.Ordinal))
            {
                if (Stage == Stage.Together) toPage("signal\t" + text.Substring(4).Replace('\t', ' '));
                return;
            }
            string[] a = text.Split(' ');
            if (a[0] == "hb") { Tell("hb"); return; }
            if (a[0] == "bye") { Leave(); return; }
            if (a[0] == "far" || a[0] == "seen" || a[0] == "about" || a[0] == "note")
                if (Stage == Stage.Together && Reported != null) Reported(a);
        }
    }
}
