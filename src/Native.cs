using System;
using System.Runtime.InteropServices;
using System.Text;

namespace CatLink
{
    static class Native
    {
        [StructLayout(LayoutKind.Sequential)] public struct Point { public int X, Y; }
        [StructLayout(LayoutKind.Sequential)]
        public struct Rect
        {
            public int Left, Top, Right, Bottom;
            public int Width { get { return Right - Left; } }
            public int Height { get { return Bottom - Top; } }
            public bool Has(int x, int y) { return x >= Left && x < Right && y >= Top && y < Bottom; }
        }

        [StructLayout(LayoutKind.Sequential)] public struct MouseInput { public int X, Y; public uint Data, Flags, Time; public IntPtr Extra; }
        [StructLayout(LayoutKind.Sequential)] public struct KeyInput { public ushort Key, Scan; public uint Flags, Time; public IntPtr Extra; }
        [StructLayout(LayoutKind.Explicit)]
        public struct InputUnion
        {
            [FieldOffset(0)] public MouseInput Mouse;
            [FieldOffset(0)] public KeyInput Key;
        }
        [StructLayout(LayoutKind.Sequential)] public struct Input { public uint Type; public InputUnion Data; }
        [StructLayout(LayoutKind.Sequential)] public struct MonitorInfo { public int Size; public Rect Whole, Work; public uint Flags; }
        [StructLayout(LayoutKind.Sequential)] public struct Throttle { public uint Version, Control, State; }
        [StructLayout(LayoutKind.Sequential)] struct IconInfo { public int Icon, X, Y; public IntPtr Mask, Color; }
        [StructLayout(LayoutKind.Sequential)] struct BitmapShape { public int Type, Width, Height, Row; public ushort Planes, Depth; public IntPtr Bits; }
        [StructLayout(LayoutKind.Sequential)] public struct CursorInfo { public int Size, Flags; public IntPtr Cursor; public Point At; }

        public delegate bool EnumProc(IntPtr window, IntPtr state);
        public delegate void WinEventProc(IntPtr hook, uint what, IntPtr window, int thing, int child, uint thread, uint time);

        [DllImport("user32.dll", SetLastError = true)] public static extern uint SendInput(uint count, Input[] inputs, int size);
        [DllImport("user32.dll")] public static extern uint MapVirtualKeyW(uint code, uint how);
        [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr window);
        [DllImport("user32.dll")] public static extern uint GetWindowThreadProcessId(IntPtr window, out uint process);
        [DllImport("user32.dll")] public static extern bool IsWindow(IntPtr window);
        [DllImport("user32.dll")] public static extern bool IsWindowVisible(IntPtr window);
        [DllImport("user32.dll")] public static extern bool IsIconic(IntPtr window);
        [DllImport("user32.dll")] public static extern bool ShowWindowAsync(IntPtr window, int how);
        [DllImport("user32.dll")] public static extern IntPtr MonitorFromWindow(IntPtr window, uint otherwise);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern bool GetMonitorInfoW(IntPtr monitor, ref MonitorInfo info);
        [DllImport("user32.dll")] public static extern int GetWindowRgnBox(IntPtr window, out Rect box);
        [DllImport("user32.dll")] public static extern bool GetWindowDisplayAffinity(IntPtr window, out uint how);
        [DllImport("user32.dll")] public static extern short GetAsyncKeyState(int key);
        [DllImport("user32.dll")] public static extern int GetSystemMetrics(int what);
        [DllImport("user32.dll")] public static extern IntPtr WindowFromPoint(Point p);
        [DllImport("user32.dll")] public static extern IntPtr GetAncestor(IntPtr window, uint how);
        [DllImport("user32.dll")] public static extern IntPtr GetWindow(IntPtr window, uint how);
        [DllImport("user32.dll")] public static extern bool GetCursorPos(out Point p);
        [DllImport("user32.dll")] public static extern bool GetCursorInfo(ref CursorInfo info);
        [DllImport("user32.dll")] public static extern bool GetClientRect(IntPtr window, out Rect r);
        [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr window, out Rect r);
        [DllImport("user32.dll")] public static extern bool ClientToScreen(IntPtr window, ref Point p);
        [DllImport("user32.dll")] public static extern bool EnumWindows(EnumProc proc, IntPtr state);
        [DllImport("user32.dll")] public static extern bool EnumChildWindows(IntPtr parent, EnumProc proc, IntPtr state);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern int GetWindowTextW(IntPtr window, StringBuilder text, int size);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern int GetClassNameW(IntPtr window, StringBuilder text, int size);
        [DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW")] static extern IntPtr GetLong64(IntPtr window, int which);
        [DllImport("user32.dll", EntryPoint = "GetWindowLongW")] static extern int GetLong32(IntPtr window, int which);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern IntPtr SendMessageTimeoutW(IntPtr window, uint message, IntPtr w, string l, uint flags, uint ms, out IntPtr result);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern IntPtr SendMessageTimeoutW(IntPtr window, uint message, IntPtr w, IntPtr l, uint flags, uint ms, out IntPtr result);
        [DllImport("user32.dll")] public static extern IntPtr SetWinEventHook(uint first, uint last, IntPtr module, WinEventProc proc, uint process, uint thread, uint flags);
        [DllImport("user32.dll")] public static extern bool UnhookWinEvent(IntPtr hook);
        [DllImport("user32.dll", SetLastError = true)] public static extern bool RegisterHotKey(IntPtr window, int id, uint modifiers, uint key);
        [DllImport("user32.dll")] public static extern bool UnregisterHotKey(IntPtr window, int id);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern uint RegisterWindowMessageW(string name);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern bool PostMessageW(IntPtr window, uint message, IntPtr w, IntPtr l);
        [DllImport("user32.dll")] public static extern bool DestroyIcon(IntPtr icon);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern int MessageBoxW(IntPtr owner, string text, string title, uint kind);
        [DllImport("user32.dll")] public static extern IntPtr SetCursor(IntPtr cursor);
        [DllImport("user32.dll")] public static extern bool SetCursorPos(int x, int y);
        [DllImport("user32.dll")] public static extern bool ClipCursor(ref Rect r);
        [DllImport("user32.dll", EntryPoint = "ClipCursor")] public static extern bool FreeCursor(IntPtr none);
        [DllImport("user32.dll")] public static extern bool GetClipCursor(out Rect r);
        [DllImport("user32.dll")] static extern bool GetIconInfo(IntPtr icon, out IconInfo info);
        [DllImport("gdi32.dll")] static extern bool DeleteObject(IntPtr thing);
        [DllImport("gdi32.dll")] static extern int GetObjectW(IntPtr thing, int size, out BitmapShape shape);
        [DllImport("gdi32.dll")] static extern int GetBitmapBits(IntPtr bitmap, int size, byte[] bits);
        [DllImport("kernel32.dll")] public static extern uint SetThreadExecutionState(uint state);
        [DllImport("winmm.dll")] public static extern uint timeBeginPeriod(uint ms);
        [DllImport("winmm.dll")] public static extern uint timeEndPeriod(uint ms);

        [DllImport("dwmapi.dll")] public static extern int DwmGetWindowAttribute(IntPtr window, int what, out Rect r, int size);
        [DllImport("dwmapi.dll")] public static extern int DwmGetWindowAttribute(IntPtr window, int what, out int value, int size);
        [DllImport("dwmapi.dll")] public static extern int DwmSetWindowAttribute(IntPtr window, int what, ref int value, int size);

        [DllImport("kernel32.dll", SetLastError = true)] public static extern IntPtr OpenProcess(uint access, bool inherit, uint id);
        [DllImport("kernel32.dll", SetLastError = true)] public static extern bool CloseHandle(IntPtr handle);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)] public static extern bool QueryFullProcessImageNameW(IntPtr process, uint flags, StringBuilder path, ref int size);
        [DllImport("kernel32.dll")] public static extern IntPtr GetCurrentProcess();
        [DllImport("gdi32.dll")] static extern int D3DKMTSetProcessSchedulingPriorityClass(IntPtr process, int how);
        [DllImport("kernel32.dll")] static extern bool SetProcessInformation(IntPtr process, int what, ref Throttle how, int size);
        [DllImport("advapi32.dll", SetLastError = true)] public static extern bool OpenProcessToken(IntPtr process, uint access, out IntPtr token);
        [DllImport("advapi32.dll", SetLastError = true)] public static extern bool GetTokenInformation(IntPtr token, int what, IntPtr buffer, int size, out int needed);
        [DllImport("advapi32.dll")] public static extern IntPtr GetSidSubAuthority(IntPtr sid, uint n);
        [DllImport("advapi32.dll")] public static extern IntPtr GetSidSubAuthorityCount(IntPtr sid);
        [DllImport("shell32.dll")] public static extern int SHQueryUserNotificationState(out int state);
        [DllImport("shlwapi.dll")] public static extern IntPtr SHCreateMemStream(byte[] data, uint size);

        [DllImport("kernel32.dll")] static extern bool SetProcessMitigationPolicy(int which, ref uint flags, IntPtr size);

        public static void PreferWindows()
        {
            const int ImageLoad = 10;
            uint flags = 1 | 2 | 4;
            try { SetProcessMitigationPolicy(ImageLoad, ref flags, new IntPtr(4)); }
            catch (EntryPointNotFoundException) { }
        }

        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern uint RegisterClipboardFormatW(string name);
        [DllImport("user32.dll")] static extern bool IsClipboardFormatAvailable(uint format);
        [DllImport("user32.dll")] public static extern uint GetClipboardSequenceNumber();
        static readonly uint[] secrets = { RegisterClipboardFormatW("ExcludeClipboardContentFromMonitorProcessing"), RegisterClipboardFormatW("CanIncludeInClipboardHistory"), RegisterClipboardFormatW("Clipboard Viewer Ignore") };

        public static bool CopiedSecret()
        {
            foreach (uint f in secrets) if (f != 0 && IsClipboardFormatAvailable(f)) return true;
            return false;
        }

        public static void StayFast()
        {
            using (System.Diagnostics.Process me = System.Diagnostics.Process.GetCurrentProcess()) me.PriorityClass = System.Diagnostics.ProcessPriorityClass.AboveNormal;
            try { D3DKMTSetProcessSchedulingPriorityClass(GetCurrentProcess(), 4); }
            catch (EntryPointNotFoundException) { }
            Throttle t = new Throttle();
            t.Version = 1;
            t.Control = 5;
            try
            {
                if (SetProcessInformation(GetCurrentProcess(), 4, ref t, 12)) return;
                t.Control = 1;
                SetProcessInformation(GetCurrentProcess(), 4, ref t, 12);
            }
            catch (EntryPointNotFoundException) { }
        }

        [DllImport("user32.dll", EntryPoint = "SetWindowLongPtrW")] static extern IntPtr SetLong64(IntPtr window, int which, IntPtr value);
        [DllImport("user32.dll", EntryPoint = "SetWindowLongW")] static extern int SetLong32(IntPtr window, int which, int value);
        [DllImport("user32.dll")] public static extern bool SetWindowPos(IntPtr window, IntPtr after, int x, int y, int width, int height, uint how);

        public static void SetStyle(IntPtr window, int which, long value)
        {
            if (IntPtr.Size == 8) SetLong64(window, which, new IntPtr(value));
            else SetLong32(window, which, (int)value);
        }

        public static long Style(IntPtr window, int which)
        {
            return IntPtr.Size == 8 ? GetLong64(window, which).ToInt64() : GetLong32(window, which);
        }

        [DllImport("user32.dll")] static extern uint GetDpiForWindow(IntPtr window);

        public static float ScaleOf(IntPtr window)
        {
            uint dpi = 0;
            try { dpi = GetDpiForWindow(window); } catch (EntryPointNotFoundException) { }
            return dpi == 0 ? 1 : dpi / 96f;
        }

        public static int Part(int of, int by, int over) { return (int)((of * (long)by + over / 2) / over); }

        public static string Title(IntPtr window)
        {
            StringBuilder s = new StringBuilder(512);
            GetWindowTextW(window, s, s.Capacity);
            return s.ToString();
        }

        public static string Class(IntPtr window)
        {
            StringBuilder s = new StringBuilder(256);
            GetClassNameW(window, s, s.Capacity);
            return s.ToString();
        }

        public static Rect Frame(IntPtr window)
        {
            Rect r;
            if (DwmGetWindowAttribute(window, 9, out r, 16) != 0 || r.Width <= 0) GetWindowRect(window, out r);
            return r;
        }

        public static Rect ScreenOf(IntPtr window)
        {
            MonitorInfo info = new MonitorInfo();
            info.Size = Marshal.SizeOf(typeof(MonitorInfo));
            return GetMonitorInfoW(MonitorFromWindow(window, 2), ref info) ? info.Whole : Frame(window);
        }

        public static Rect Client(IntPtr window)
        {
            Rect r;
            Point p = new Point();
            GetClientRect(window, out r);
            ClientToScreen(window, ref p);
            r.Left += p.X;
            r.Right += p.X;
            r.Top += p.Y;
            r.Bottom += p.Y;
            return r;
        }

        static byte[] Bits(IntPtr bitmap, out BitmapShape shape)
        {
            if (bitmap == IntPtr.Zero || GetObjectW(bitmap, Marshal.SizeOf(typeof(BitmapShape)), out shape) == 0) { shape = new BitmapShape(); return null; }
            byte[] bits = new byte[Math.Max(0, shape.Row * shape.Height)];
            return GetBitmapBits(bitmap, bits.Length, bits) > 0 ? bits : null;
        }

        static bool Every(byte[] bits, int from, int to, byte value)
        {
            for (int i = from; i < to; i++) if (bits[i] != value) return false;
            return true;
        }

        public static bool Empty(IntPtr cursor)
        {
            IconInfo info;
            if (!GetIconInfo(cursor, out info)) return false;
            try
            {
                BitmapShape a, b;
                byte[] mask = Bits(info.Mask, out a), color = Bits(info.Color, out b);
                if (mask == null) return false;
                if (color == null) return Every(mask, 0, mask.Length / 2, 255) && Every(mask, mask.Length / 2, mask.Length, 0);
                return Every(mask, 0, mask.Length, 255) && Every(color, 0, color.Length, 0);
            }
            finally
            {
                DeleteObject(info.Mask);
                if (info.Color != IntPtr.Zero) DeleteObject(info.Color);
            }
        }

        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern bool EnumDisplaySettingsW(string device, int which, byte[] mode);
        [DllImport("user32.dll", CharSet = CharSet.Unicode, EntryPoint = "GetMonitorInfoW")] static extern bool GetMonitorName(IntPtr monitor, byte[] info);

        public static int Rate(IntPtr monitor)
        {
            byte[] info = new byte[104], mode = new byte[220];
            info[0] = 104;
            mode[68] = 220;
            if (!GetMonitorName(monitor, info)) return 0;
            string device = Encoding.Unicode.GetString(info, 40, 64).Split('\0')[0];
            return EnumDisplaySettingsW(device, -1, mode) ? BitConverter.ToInt32(mode, 184) : 0;
        }

        public static string PathOf(uint process)
        {
            IntPtr h = OpenProcess(0x1000, false, process);
            if (h == IntPtr.Zero) return "";
            try
            {
                StringBuilder s = new StringBuilder(1024);
                int n = s.Capacity;
                return QueryFullProcessImageNameW(h, 0, s, ref n) ? s.ToString() : "";
            }
            finally { CloseHandle(h); }
        }

        public static int Integrity(IntPtr process)
        {
            IntPtr token;
            if (!OpenProcessToken(process, 8, out token)) return -1;
            IntPtr buffer = IntPtr.Zero;
            try
            {
                int n;
                GetTokenInformation(token, 25, IntPtr.Zero, 0, out n);
                if (n <= 0) return -1;
                buffer = Marshal.AllocHGlobal(n);
                if (!GetTokenInformation(token, 25, buffer, n, out n)) return -1;
                IntPtr sid = Marshal.ReadIntPtr(buffer);
                byte count = Marshal.ReadByte(GetSidSubAuthorityCount(sid));
                return Marshal.ReadInt32(GetSidSubAuthority(sid, (uint)(count - 1)));
            }
            finally
            {
                if (buffer != IntPtr.Zero) Marshal.FreeHGlobal(buffer);
                CloseHandle(token);
            }
        }

        public static bool OutOfReach(uint process)
        {
            IntPtr h = OpenProcess(0x1000, false, process);
            if (h == IntPtr.Zero) return true;
            try
            {
                int theirs = Integrity(h), mine = Integrity(GetCurrentProcess());
                return theirs < 0 || theirs > mine;
            }
            finally { CloseHandle(h); }
        }
    }

    static class Leash
    {
        [StructLayout(LayoutKind.Sequential)]
        struct Basic
        {
            public long ProcessTime, JobTime;
            public uint Flags;
            public UIntPtr MinSet, MaxSet;
            public uint Active;
            public UIntPtr Affinity;
            public uint Priority, Scheduling;
        }
        [StructLayout(LayoutKind.Sequential)] struct Io { public ulong A, B, C, D, E, F; }
        [StructLayout(LayoutKind.Sequential)]
        struct Extended
        {
            public Basic Basic;
            public Io Io;
            public UIntPtr ProcessMemory, JobMemory, PeakProcess, PeakJob;
        }

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)] static extern IntPtr CreateJobObjectW(IntPtr security, string name);
        [DllImport("kernel32.dll", SetLastError = true)] static extern bool SetInformationJobObject(IntPtr job, int what, ref Extended info, int size);
        [DllImport("kernel32.dll", SetLastError = true)] static extern bool AssignProcessToJobObject(IntPtr job, IntPtr process);
        [DllImport("kernel32.dll", SetLastError = true)] static extern bool TerminateJobObject(IntPtr job, uint code);

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        struct Startup
        {
            public int Size;
            public string Reserved, Desktop, Title;
            public int X, Y, Width, Height, Columns, Rows, Fill, Flags;
            public short Show, More;
            public IntPtr Extra, In, Out, Error;
        }
        [StructLayout(LayoutKind.Sequential)] struct Started { public IntPtr Process, Thread; public uint ProcessId, ThreadId; }
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        static extern bool CreateProcessW(string file, StringBuilder line, IntPtr process, IntPtr thread, bool inherit, uint flags, IntPtr environment, string folder, ref Startup startup, out Started started);

        static IntPtr job;

        public static bool Hold()
        {
            job = CreateJobObjectW(IntPtr.Zero, null);
            if (job == IntPtr.Zero) return false;
            Extended e = new Extended();
            e.Basic.Flags = 0x2000;
            if (!SetInformationJobObject(job, 9, ref e, Marshal.SizeOf(typeof(Extended))) || !AssignProcessToJobObject(job, Native.GetCurrentProcess()))
            {
                Native.CloseHandle(job);
                job = IntPtr.Zero;
                return false;
            }
            return true;
        }

        public static void StartFree(string file, string arguments)
        {
            Extended e = new Extended();
            e.Basic.Flags = 0x2800;
            if (job != IntPtr.Zero) SetInformationJobObject(job, 9, ref e, Marshal.SizeOf(typeof(Extended)));
            Startup s = new Startup();
            s.Size = Marshal.SizeOf(typeof(Startup));
            Started p;
            if (!CreateProcessW(file, new StringBuilder("\"" + file + "\" " + arguments), IntPtr.Zero, IntPtr.Zero, false, job == IntPtr.Zero ? 0 : 0x01000000u, IntPtr.Zero, System.IO.Path.GetDirectoryName(file), ref s, out p)) throw new System.ComponentModel.Win32Exception();
            Native.CloseHandle(p.Thread);
            Native.CloseHandle(p.Process);
        }

        public static void EndEverything()
        {
            Log.Flush();
            if (job != IntPtr.Zero) TerminateJobObject(job, 0);
        }
    }
}
