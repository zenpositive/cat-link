using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Threading;

namespace CatLink
{
    interface IStage
    {
        bool Picture(out Native.Rect field);
        bool Mine(Native.Point at);
    }

    sealed class Hands : IDisposable
    {
        [StructLayout(LayoutKind.Sequential)] struct Device { public ushort Page, Usage; public uint Flags; public IntPtr Window; }
        [StructLayout(LayoutKind.Sequential)] struct Message { public IntPtr Window; public uint What; public IntPtr W, L; public uint Time; public Native.Point At; }
        [StructLayout(LayoutKind.Sequential)] struct KeyStroke { public uint Key, Scan, Flags, Time; public IntPtr Extra; }
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        struct Class
        {
            public uint Style;
            public IntPtr Proc;
            public int Extra, WindowExtra;
            public IntPtr Instance, Icon, Cursor, Back;
            public string Menu, Name;
        }
        [StructLayout(LayoutKind.Sequential)] struct Pad { public uint Packet; public ushort Buttons; public byte Left, Right; public short LX, LY, RX, RY; }

        [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate IntPtr WindowProc(IntPtr window, uint what, IntPtr w, IntPtr l);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate IntPtr HookProc(int code, IntPtr w, IntPtr l);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate uint ReadPad(uint which, out Pad state);

        [DllImport("user32.dll", SetLastError = true)] static extern bool RegisterRawInputDevices(Device[] devices, uint count, uint size);
        [DllImport("user32.dll")] static extern uint GetRawInputData(IntPtr input, uint what, IntPtr buffer, ref uint size, uint header);
        [DllImport("user32.dll", SetLastError = true)] static extern IntPtr SetWindowsHookExW(int kind, HookProc proc, IntPtr module, uint thread);
        [DllImport("user32.dll")] static extern bool UnhookWindowsHookEx(IntPtr hook);
        [DllImport("user32.dll")] static extern IntPtr CallNextHookEx(IntPtr hook, int code, IntPtr w, IntPtr l);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern ushort RegisterClassW(ref Class c);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern bool UnregisterClassW(string name, IntPtr instance);
        [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        static extern IntPtr CreateWindowExW(uint ex, string kind, string title, uint style, int x, int y, int w, int h, IntPtr parent, IntPtr menu, IntPtr instance, IntPtr data);
        [DllImport("user32.dll")] static extern bool DestroyWindow(IntPtr window);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr DefWindowProcW(IntPtr window, uint what, IntPtr w, IntPtr l);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern bool PeekMessageW(out Message m, IntPtr window, uint first, uint last, uint how);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr DispatchMessageW(ref Message m);
        [DllImport("user32.dll")] static extern uint MsgWaitForMultipleObjectsEx(uint count, IntPtr[] handles, uint ms, uint wake, uint flags);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern IntPtr GetModuleHandleW(string name);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern IntPtr LoadLibraryW(string name);
        [DllImport("kernel32.dll", CharSet = CharSet.Ansi, ExactSpelling = true)] static extern IntPtr GetProcAddress(IntPtr module, string name);

        const double Gap = 2, MotionGap = 4, Settling = 8;
        static readonly string[] Bits = { "Up", "Down", "Left", "Right", "Start", "Back", "LS", "RS", "LB", "RB", null, null, "A", "B", "X", "Y" };

        readonly Reins reins;
        readonly IStage stage;
        readonly Action<string> send;
        readonly Action letGo;
        readonly AutoResetEvent nudge = new AutoResetEvent(false);
        readonly Thread thread;
        readonly HashSet<string> keys = new HashSet<string>(StringComparer.Ordinal);
        readonly HashSet<int> buttons = new HashSet<int>();
        readonly HashSet<string>[] pads = { new HashSet<string>(StringComparer.Ordinal), new HashSet<string>(StringComparer.Ordinal), new HashSet<string>(StringComparer.Ordinal), new HashSet<string>(StringComparer.Ordinal) };
        readonly bool[] plugged = new bool[4];
        readonly int header = IntPtr.Size == 8 ? 24 : 16;
        IntPtr hook, window, raw;
        ReadPad readPad;
        double sentAt, againAt, again = 8, padsAt, searchAt, movedAt = -1000;
        volatile bool over, holding, whole, useKeys, useMouse, usePads, relative;
        bool wasHolding;
        int lastX, lastY;

        public string Trouble;

        public Hands(Reins reins, IStage stage, Action<string> send, Action letGo)
        {
            this.reins = reins;
            this.stage = stage;
            this.send = send;
            this.letGo = letGo;
            thread = new Thread(Run);
            thread.IsBackground = true;
            thread.Priority = ThreadPriority.Highest;
            thread.Name = "hands";
            thread.Start();
        }

        public void Allow(bool keyboard, bool mouse, bool controller, bool everything)
        {
            useKeys = keyboard;
            useMouse = mouse;
            usePads = controller;
            whole = everything;
        }

        public bool Holding
        {
            get { return holding; }
            set { if (holding != value) { holding = value; nudge.Set(); } }
        }

        public bool Relative
        {
            get { return relative; }
            set { relative = value; if (value) reins.Point(-1, -1); }
        }

        static double Now { get { return Stopwatch.GetTimestamp() * 1000.0 / Stopwatch.Frequency; } }

        void Run()
        {
            Native.timeBeginPeriod(1);
            IntPtr module = GetModuleHandleW(null);
            WindowProc proc = Heard;
            HookProc stroke = Stroke;
            Class c = new Class();
            c.Proc = Marshal.GetFunctionPointerForDelegate(proc);
            c.Instance = module;
            c.Name = "Cat Link hands";
            RegisterClassW(ref c);
            window = CreateWindowExW(0, c.Name, "", 0, 0, 0, 0, 0, new IntPtr(-3), IntPtr.Zero, module, IntPtr.Zero);
            raw = Marshal.AllocHGlobal(256);
            Device mouse = new Device();
            mouse.Page = 1;
            mouse.Usage = 2;
            mouse.Flags = 0x100;
            mouse.Window = window;
            if (window == IntPtr.Zero || !RegisterRawInputDevices(new Device[] { mouse }, 1, (uint)Marshal.SizeOf(typeof(Device)))) Trouble = "Windows wouldn't give Cat Link the mouse (" + Marshal.GetLastWin32Error() + ")";
            hook = SetWindowsHookExW(13, stroke, module, 0);
            if (hook == IntPtr.Zero) Trouble = "Windows wouldn't give Cat Link the keyboard (" + Marshal.GetLastWin32Error() + ")";
            FindPads();
            IntPtr[] wake = { nudge.SafeWaitHandle.DangerousGetHandle() };
            uint wait = 100;
            while (!over)
            {
                MsgWaitForMultipleObjectsEx(1, wake, wait, 0x04FF, 4);
                Message m;
                while (PeekMessageW(out m, IntPtr.Zero, 0, 0, 1)) DispatchMessageW(ref m);
                bool now = holding;
                if (now != wasHolding)
                {
                    wasHolding = now;
                    keys.Clear();
                    buttons.Clear();
                    foreach (HashSet<string> p in pads) p.Clear();
                    if (!now) reins.Forget();
                    else if (!relative) Look();
                }
                if (now && usePads) Poll();
                bool settling = now && !relative && Now - movedAt < Settling;
                if (settling) Look();
                wait = Flush();
                if (settling) wait = Math.Min(wait, 1);
            }
            if (hook != IntPtr.Zero) UnhookWindowsHookEx(hook);
            mouse.Flags = 1;
            mouse.Window = IntPtr.Zero;
            RegisterRawInputDevices(new Device[] { mouse }, 1, (uint)Marshal.SizeOf(typeof(Device)));
            if (window != IntPtr.Zero) DestroyWindow(window);
            UnregisterClassW(c.Name, module);
            Marshal.FreeHGlobal(raw);
            Native.timeEndPeriod(1);
            GC.KeepAlive(proc);
            GC.KeepAlive(stroke);
        }

        uint Flush()
        {
            double now = Now;
            if (reins.Dirty)
            {
                double left = sentAt + (reins.Urgent ? Gap : MotionGap) - now;
                if (left > 0) return (uint)Math.Ceiling(left);
                sentAt = now;
                again = 8;
                againAt = now + again;
                send(reins.Compose());
            }
            else if (reins.Waiting > 0 && now >= againAt)
            {
                sentAt = now;
                again = Math.Min(again * 1.5, 40);
                againAt = now + again;
                send(reins.Compose());
            }
            double next = holding && usePads && (plugged[0] || plugged[1] || plugged[2] || plugged[3]) ? 4 : 100;
            if (reins.Waiting > 0) next = Math.Min(next, Math.Max(1, againAt - now));
            return (uint)Math.Ceiling(next);
        }

        public void Press(string control, bool down)
        {
            if (holding && usePads) reins.Add((down ? "p:" : "q:") + control);
            nudge.Set();
        }

        IntPtr Stroke(int code, IntPtr w, IntPtr l)
        {
            if (code != 0 || !holding || !useKeys) return CallNextHookEx(hook, code, w, l);
            KeyStroke s = (KeyStroke)Marshal.PtrToStructure(l, typeof(KeyStroke));
            bool up = (s.Flags & 0x80) != 0, all = whole;
            if (s.Scan == 0x21D || s.Key == 0xE7) return all ? new IntPtr(1) : CallNextHookEx(hook, code, w, l);
            int scan = (int)(s.Scan & 0xFF) | ((s.Flags & 1) != 0 && s.Key != 0x90 && s.Key != 0xA1 ? 0x100 : 0);
            string name = s.Key == 0x13 || s.Key == 0x90 ? null : KeyMap.FromScan(scan, all);
            bool ctrl = keys.Contains("ControlLeft") || keys.Contains("ControlRight"), shift = keys.Contains("ShiftLeft") || keys.Contains("ShiftRight"), alt = keys.Contains("AltLeft") || keys.Contains("AltRight");
            if (name == "F9" && ctrl && shift)
            {
                if (!up) letGo();
                return new IntPtr(1);
            }
            if (!all && alt && (name == "Tab" || name == "Escape")) return CallNextHookEx(hook, code, w, l);
            if (name != null)
            {
                if (up) { if (keys.Remove(name)) reins.Add("u:" + name); }
                else reins.Add((keys.Add(name) ? "d:" : "r:") + name);
            }
            bool system = s.Key == 0x5B || s.Key == 0x5C || s.Key == 0x5D || (alt && name == "Space") || (ctrl && name == "Escape");
            return all && name != null || system ? new IntPtr(1) : CallNextHookEx(hook, code, w, l);
        }

        IntPtr Heard(IntPtr w, uint what, IntPtr a, IntPtr b)
        {
            if (what == 0x00FF && holding && useMouse) Mouse(b);
            return DefWindowProcW(w, what, a, b);
        }

        void Mouse(IntPtr input)
        {
            uint size = 256;
            if (GetRawInputData(input, 0x10000003, raw, ref size, (uint)header) == uint.MaxValue || Marshal.ReadInt32(raw) != 0) return;
            int flags = Marshal.ReadInt16(raw, header) & 0xFFFF, clicks = Marshal.ReadInt16(raw, header + 4) & 0xFFFF, extra = Marshal.ReadInt16(raw, header + 6);
            int dx = Marshal.ReadInt32(raw, header + 12), dy = Marshal.ReadInt32(raw, header + 16);
            if ((flags & 1) != 0)
            {
                bool desk = (flags & 2) != 0;
                int x = (int)(dx * (long)Native.GetSystemMetrics(desk ? 78 : 0) / 65535), y = (int)(dy * (long)Native.GetSystemMetrics(desk ? 79 : 1) / 65535);
                dx = lastX == 0 && lastY == 0 ? 0 : x - lastX;
                dy = lastX == 0 && lastY == 0 ? 0 : y - lastY;
                lastX = x;
                lastY = y;
            }
            if (dx != 0 || dy != 0)
            {
                reins.Slide(dx, dy);
                movedAt = Now;
            }
            if (clicks == 0) return;
            if (movedAt > Now - 1 && !relative) Arrive();
            Click(clicks, 0x01, 0x02, 0);
            Click(clicks, 0x04, 0x08, 2);
            Click(clicks, 0x10, 0x20, 1);
            Click(clicks, 0x40, 0x80, extra == 2 ? 4 : 3);
            if ((clicks & 0x400) != 0 && (relative || Inside())) reins.Add("w:0:" + extra);
            if ((clicks & 0x800) != 0 && (relative || Inside())) reins.Add("w:" + extra + ":0");
        }

        void Click(int clicks, int down, int up, int which)
        {
            if ((clicks & (down | up)) == 0) return;
            if (which != 1 && which < 3 && Native.GetSystemMetrics(23) != 0) which = 2 - which;
            if ((clicks & down) != 0)
            {
                int x = -1, y = -1;
                if (!relative && !Aim(out x, out y)) return;
                if (!relative) reins.Point(x, y);
                if (buttons.Add(which)) reins.Add("b:" + which + ":" + x + ":" + y);
            }
            if ((clicks & up) != 0 && buttons.Remove(which)) reins.Add("n:" + which);
        }

        static void Arrive()
        {
            Native.Point was, now;
            Native.GetCursorPos(out was);
            for (int i = 0; i < 60; i++)
            {
                Thread.SpinWait(60);
                if (!Native.GetCursorPos(out now) || now.X != was.X || now.Y != was.Y) return;
            }
        }

        bool Inside()
        {
            int x, y;
            return Aim(out x, out y);
        }

        bool Aim(out int x, out int y)
        {
            Native.Point p;
            Native.Rect f;
            x = y = -1;
            if (!Native.GetCursorPos(out p) || !stage.Picture(out f) || !f.Has(p.X, p.Y) || !stage.Mine(p)) return false;
            x = Native.Part(p.X - f.Left, 65535, Math.Max(1, f.Width - 1));
            y = Native.Part(p.Y - f.Top, 65535, Math.Max(1, f.Height - 1));
            return true;
        }

        void Look()
        {
            int x, y;
            if (Aim(out x, out y)) reins.Point(x, y);
        }

        void FindPads()
        {
            foreach (string name in new string[] { "xinput1_4.dll", "xinput9_1_0.dll" })
            {
                IntPtr module = LoadLibraryW(name), entry = module == IntPtr.Zero ? IntPtr.Zero : GetProcAddress(module, "XInputGetState");
                if (entry == IntPtr.Zero) continue;
                readPad = (ReadPad)Marshal.GetDelegateForFunctionPointer(entry, typeof(ReadPad));
                return;
            }
        }

        void Poll()
        {
            double now = Now;
            if (readPad == null || now - padsAt < 3.5) return;
            padsAt = now;
            bool search = now - searchAt > 2500;
            if (search) searchAt = now;
            for (uint i = 0; i < 4; i++)
            {
                if (!plugged[i] && !search) continue;
                Pad p;
                plugged[i] = readPad(i, out p) == 0;
                HashSet<string> was = pads[i], held = new HashSet<string>(StringComparer.Ordinal);
                if (plugged[i])
                {
                    for (int b = 0; b < 16; b++) if ((p.Buttons >> b & 1) != 0 && Bits[b] != null) held.Add(Bits[b]);
                    Push(held, was, "LT", p.Left / 255f);
                    Push(held, was, "RT", p.Right / 255f);
                    Push(held, was, "LSRight", p.LX / 32767f);
                    Push(held, was, "LSLeft", -p.LX / 32767f);
                    Push(held, was, "LSUp", p.LY / 32767f);
                    Push(held, was, "LSDown", -p.LY / 32767f);
                    Push(held, was, "RSRight", p.RX / 32767f);
                    Push(held, was, "RSLeft", -p.RX / 32767f);
                    Push(held, was, "RSUp", p.RY / 32767f);
                    Push(held, was, "RSDown", -p.RY / 32767f);
                }
                foreach (string b in was) if (!held.Contains(b)) reins.Add("q:" + b);
                foreach (string b in held) if (!was.Contains(b)) reins.Add("p:" + b);
                pads[i] = held;
            }
        }

        static void Push(HashSet<string> held, HashSet<string> was, string name, float amount) { if (amount > (was.Contains(name) ? .4f : .5f)) held.Add(name); }

        public void Dispose()
        {
            over = true;
            nudge.Set();
            thread.Join(1000);
        }
    }
}
