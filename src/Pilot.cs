using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;

namespace CatLink
{
    sealed class Pilot : IPilot
    {
        const uint KeyUp = 2, KeyExtended = 1, KeyUnicode = 4, KeyScan = 8;

        IntPtr window;
        uint process;
        readonly Dictionary<string, HashSet<string>> held = new Dictionary<string, HashSet<string>>(StringComparer.Ordinal);
        readonly HashSet<int> buttons = new HashSet<int>();
        bool offClient;
        int lastX = -1, lastY = -1;

        IntPtr judged;
        long judgedAt;
        bool empty, open;

        public bool Whole;
        public Dictionary<string, string> PadMap = KeyMap.DefaultPad();

        public void Aim(IntPtr target, uint owner)
        {
            ReleaseAll();
            window = target;
            process = owner;
            lastX = lastY = -1;
        }

        public void Fills(bool whole) { open = whole; }

        int slides, points, turns, covered;
        bool wasHidden;

        public static volatile uint Invited;

        public string Tale
        {
            get
            {
                string s = "mouse " + slides + " slides, " + points + " places, pointer " + (wasHidden ? "hidden" : "shown") + ", changed " + turns + " times" + (covered == 0 ? "" : ", " + covered + " clicks stopped because another window was on top");
                slides = points = turns = covered = 0;
                return s;
            }
        }

        public bool Ready
        {
            get
            {
                if (window == IntPtr.Zero) return false;
                if (Whole) return true;
                if (Native.GetForegroundWindow() != window) return false;
                uint p;
                Native.GetWindowThreadProcessId(window, out p);
                return p == process && !Native.IsIconic(window);
            }
        }

        static bool Pressed(int key) { return (Native.GetAsyncKeyState(key) & 0x8000) != 0; }

        bool Holding(string left, string right) { return held.ContainsKey(left) || held.ContainsKey(right); }

        bool Alt { get { return Pressed(0x12) || Holding("AltLeft", "AltRight"); } }
        bool Ctrl { get { return Pressed(0x11) || Holding("ControlLeft", "ControlRight"); } }
        bool Shift { get { return Pressed(0x10) || Holding("ShiftLeft", "ShiftRight"); } }
        static bool Win { get { return Pressed(0x5B) || Pressed(0x5C); } }

        public void Key(string code, bool down) { Press(code, "keyboard", down); }

        public void Pad(string control, bool down)
        {
            string code;
            if (!PadMap.TryGetValue(control, out code) || string.IsNullOrEmpty(code)) return;
            if (code.StartsWith("Mouse", StringComparison.Ordinal)) Button(code[5] - '0', down);
            else Press(code, control, down);
        }

        void Press(string code, string source, bool down)
        {
            int scan;
            if (!KeyMap.Scan(code, Whole, out scan)) return;
            HashSet<string> sources;
            held.TryGetValue(code, out sources);
            if (down)
            {
                if (!Ready || (Whole ? Ctrl && Shift && code == "F9" : KeyMap.Reserved(code, Alt, Ctrl, Shift, Win))) return;
                if (!Whole && ((Ctrl && code == "KeyV") || (Shift && code == "Insert")) && Native.GetClipboardSequenceNumber() != Invited && Native.CopiedSecret()) return;
                if (sources == null) held[code] = sources = new HashSet<string>(StringComparer.Ordinal);
                bool first = sources.Count == 0;
                bool added = sources.Add(source);
                if (first || (!added && source == "keyboard")) SendKey(scan, true);
                return;
            }
            if (sources == null || !sources.Remove(source) || sources.Count > 0) return;
            held.Remove(code);
            SendKey(scan, false);
        }

        static void SendKey(int scan, bool down)
        {
            Native.Input i = new Native.Input();
            i.Type = 1;
            i.Data.Key.Scan = (ushort)(scan & 0xFF);
            i.Data.Key.Key = (ushort)Native.MapVirtualKeyW(scan > 0xFF ? (uint)(0xE000 | scan & 0xFF) : (uint)scan, 3);
            i.Data.Key.Flags = KeyScan | (scan > 0xFF ? KeyExtended : 0) | (down ? 0 : KeyUp);
            Send(i);
        }

        static void Send(params Native.Input[] inputs) { Native.SendInput((uint)inputs.Length, inputs, Marshal.SizeOf(typeof(Native.Input))); }

        Native.Rect Field { get { return Whole ? Native.ScreenOf(window) : Native.Frame(window); } }

        public bool Pointer(out int px, out int py)
        {
            Native.CursorInfo c = new Native.CursorInfo();
            c.Size = Marshal.SizeOf(typeof(Native.CursorInfo));
            px = py = -1;
            if (window == IntPtr.Zero || !Native.GetCursorInfo(ref c)) return false;
            Native.Rect f = Field;
            if (f.Width > 1 && f.Height > 1 && f.Has(c.At.X, c.At.Y))
            {
                px = Native.Part(c.At.X - f.Left, 65535, f.Width - 1);
                py = Native.Part(c.At.Y - f.Top, 65535, f.Height - 1);
            }
            bool now = Hidden(c);
            if (now != wasHidden) turns++;
            return wasHidden = now;
        }

        bool Hidden(Native.CursorInfo c)
        {
            if (c.Flags == 0 || c.Cursor == IntPtr.Zero) return true;
            Native.Rect clip;
            if (Native.GetClipCursor(out clip) && clip.Width <= 2 && clip.Height <= 2) return true;
            int now = Environment.TickCount;
            if (c.Cursor != judged || now - judgedAt > 1000)
            {
                judged = c.Cursor;
                judgedAt = now;
                empty = Native.Empty(c.Cursor);
            }
            return empty;
        }

        public void Steer(int dx, int dy, int px, int py)
        {
            if (!Ready) return;
            int x, y;
            if (px >= 0 && !Pointer(out x, out y))
            {
                if (px != lastX || py != lastY)
                {
                    points++;
                    PointAt(px, py);
                }
                lastX = px;
                lastY = py;
            }
            else
            {
                lastX = lastY = -1;
                if (dx == 0 && dy == 0) return;
                slides++;
                Slide(dx, dy);
            }
        }

        void PointAt(int x, int y)
        {
            Native.Rect f = Field, c = Whole ? f : Native.Client(window);
            if (c.Width <= 0 || c.Height <= 0) return;
            int px = f.Left + Native.Part(x, f.Width - 1, 65535), py = f.Top + Native.Part(y, f.Height - 1, 65535);
            offClient = !c.Has(px, py);
            px = Math.Max(c.Left, Math.Min(c.Right - 1, px));
            py = Math.Max(c.Top, Math.Min(c.Bottom - 1, py));
            int left = Native.GetSystemMetrics(76), top = Native.GetSystemMetrics(77), wide = Native.GetSystemMetrics(78), high = Native.GetSystemMetrics(79);
            Native.Input i = new Native.Input();
            i.Data.Mouse.X = (int)Math.Ceiling((px - left) * 65536.0 / wide);
            i.Data.Mouse.Y = (int)Math.Ceiling((py - top) * 65536.0 / high);
            i.Data.Mouse.Flags = 0x0001 | 0x8000 | 0x4000;
            Send(i);
        }

        void Slide(int dx, int dy)
        {
            offClient = false;
            Native.Input i = new Native.Input();
            i.Data.Mouse.X = dx;
            i.Data.Mouse.Y = dy;
            i.Data.Mouse.Flags = 0x0001;
            Send(i);
        }

        bool OverWindow()
        {
            Native.Point p;
            if (Whole) return true;
            if ((!open && offClient) || !Native.GetCursorPos(out p)) return false;
            IntPtr under = Native.GetAncestor(Native.WindowFromPoint(p), 2);
            if (under != window)
            {
                uint owner;
                if (open && under != IntPtr.Zero && ((Native.Style(under, -20) & 0x20) != 0 || (Native.GetWindowThreadProcessId(under, out owner) != 0 && owner == process))) return true;
                covered++;
                return false;
            }
            if (open) return true;
            IntPtr hit;
            IntPtr at = new IntPtr((p.Y << 16) | (p.X & 0xFFFF));
            return Native.SendMessageTimeoutW(window, 0x0084, IntPtr.Zero, at, 2, 60, out hit) != IntPtr.Zero && hit.ToInt64() == 1;
        }

        public void Button(int which, bool down)
        {
            if (down)
            {
                if (buttons.Contains(which) || !Ready || !OverWindow()) return;
                buttons.Add(which);
            }
            else if (!buttons.Remove(which)) return;
            SendButton(which, down);
        }

        static void SendButton(int which, bool down)
        {
            if (Native.GetSystemMetrics(23) != 0 && (which == 0 || which == 2)) which = 2 - which;
            Native.Input i = new Native.Input();
            if (which == 0) i.Data.Mouse.Flags = down ? 0x0002u : 0x0004u;
            else if (which == 2) i.Data.Mouse.Flags = down ? 0x0008u : 0x0010u;
            else if (which == 1) i.Data.Mouse.Flags = down ? 0x0020u : 0x0040u;
            else
            {
                i.Data.Mouse.Flags = down ? 0x0080u : 0x0100u;
                i.Data.Mouse.Data = (uint)(which - 2);
            }
            Send(i);
        }

        public void Wheel(int dx, int dy)
        {
            if (!Ready || !OverWindow()) return;
            if (dy != 0) Roll(0x0800, dy);
            if (dx != 0) Roll(0x1000, dx);
        }

        static void Roll(uint flag, int amount)
        {
            Native.Input i = new Native.Input();
            i.Data.Mouse.Flags = flag;
            i.Data.Mouse.Data = unchecked((uint)amount);
            Send(i);
        }

        public void ReleaseAll()
        {
            foreach (string code in held.Keys)
            {
                int scan;
                if (KeyMap.Scan(code, true, out scan)) SendKey(scan, false);
            }
            held.Clear();
            foreach (int b in buttons) SendButton(b, false);
            buttons.Clear();
        }
    }
}
