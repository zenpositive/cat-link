using System;
using System.Runtime.InteropServices;

namespace CatLink
{
    static class Front
    {
        const int Slack = 16;

        public static bool Fills(IntPtr window, out IntPtr monitor, out Native.Rect screen)
        {
            screen = new Native.Rect();
            monitor = Native.MonitorFromWindow(window, 0);
            Native.MonitorInfo info = new Native.MonitorInfo();
            info.Size = Marshal.SizeOf(typeof(Native.MonitorInfo));
            Native.Rect r;
            if (monitor == IntPtr.Zero || Native.IsIconic(window) || !Native.GetMonitorInfoW(monitor, ref info) || !Native.GetWindowRect(window, out r)) return false;
            screen = info.Whole;
            return Near(screen.Left - r.Left) && Near(screen.Top - r.Top) && Near(r.Right - screen.Right) && Near(r.Bottom - screen.Bottom);
        }

        static bool Near(int past) { return past >= 0 && past <= Slack; }

        public static bool Fills(IntPtr window)
        {
            IntPtr monitor;
            Native.Rect screen;
            return Fills(window, out monitor, out screen);
        }

        public static string Shared(IntPtr window, out IntPtr monitor)
        {
            Native.Rect screen, shape;
            uint guarded;
            int hidden;
            if (!Fills(window, out monitor, out screen)) return "not full screen";
            if (Native.GetForegroundWindow() != window) return "not in front";
            if (!Native.IsWindowVisible(window) || (Native.DwmGetWindowAttribute(window, 14, out hidden, 4) == 0 && hidden != 0)) return "hidden";
            if ((Native.Style(window, -20) & 0x280000) != 0 || Native.GetWindowRgnBox(window, out shape) == 3) return "see-through";
            return Native.GetWindowDisplayAffinity(window, out guarded) && guarded != 0 ? "protected" : null;
        }

        public static string Describe(IntPtr window)
        {
            IntPtr monitor;
            Native.Rect r;
            int state;
            uint guarded;
            Native.GetWindowRect(window, out r);
            string s = Native.Class(window) + " " + r.Width + "x" + r.Height + " at " + r.Left + "," + r.Top + ", style " + Native.Style(window, -16).ToString("X8") + "/" + Native.Style(window, -20).ToString("X8");
            s += Native.IsIconic(window) ? ", minimized" : Fills(window) ? ", fills the screen" : ", a window";
            s += Native.GetForegroundWindow() == window ? ", in front" : ", behind " + Native.Class(Native.GetForegroundWindow());
            if (Native.SHQueryUserNotificationState(out state) == 0 && state == 3) s += ", exclusive full screen";
            if (Native.GetWindowDisplayAffinity(window, out guarded) && guarded != 0) s += ", protected " + guarded;
            string why = Shared(window, out monitor);
            return s + (why == null ? ", owns the screen" : "");
        }
    }

    sealed class ScreenSource : IDisposable
    {
        [StructLayout(LayoutKind.Sequential)]
        struct News { public long Presented, Moved; public uint Frames; public int Merged, Masked, X, Y, Visible; public uint Meta, Shape; }

        [DllImport("dxgi.dll")] static extern int CreateDXGIFactory1(ref Guid id, out IntPtr factory);

        [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate int Pick(IntPtr self, uint index, out IntPtr result);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate int Read(IntPtr self, IntPtr into);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate int Copy(IntPtr self, IntPtr device, uint flags, uint count, ref int format, out IntPtr copier);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate int Version(IntPtr self, ref Guid id, out long version);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate void ReadQuietly(IntPtr self, IntPtr into);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate int Acquire(IntPtr self, uint ms, out News news, out IntPtr resource);

        static Guid factoryId = new Guid("770aae78-f26f-4dba-a829-253c83d1b387");
        static readonly Guid outputId = new Guid("00cddea8-939b-4b83-a340-a685226666cc");
        static readonly Guid newerId = new Guid("80a07424-ab52-42eb-833c-0c42fd282d98");
        static readonly Guid textureId = new Guid("6f15aaf2-d208-4e89-9ab4-489535d34f9c");
        static readonly Guid colorId = new Guid("068346e8-aaec-4b84-add7-137f513f77a1");
        static Guid deviceId = new Guid("54ec77fa-1377-44e6-8c32-88fd5f44c84c");
        public const int NoCopy = unchecked((int)0x887A0004);
        const int Late = unchecked((int)0x887A0027);

        IntPtr copier, texture;
        Acquire acquire;
        Com.Plain release;
        bool held;

        public bool Sure, Masked;
        public string About = "";

        static bool Find(IntPtr monitor, out IntPtr card, out IntPtr output, out int turned)
        {
            card = output = IntPtr.Zero;
            turned = 0;
            IntPtr factory, about = Marshal.AllocHGlobal(256);
            if (CreateDXGIFactory1(ref factoryId, out factory) < 0) { Marshal.FreeHGlobal(about); return false; }
            try
            {
                Pick cards = Com.Method<Pick>(factory, 12);
                for (uint i = 0; cards(factory, i, out card) >= 0; i++)
                {
                    Pick outputs = Com.Method<Pick>(card, 7);
                    for (uint j = 0; outputs(card, j, out output) >= 0; j++)
                    {
                        if (Com.Method<Read>(output, 7)(output, about) >= 0 && Marshal.ReadIntPtr(about, 88) == monitor)
                        {
                            turned = Marshal.ReadInt32(about, 84);
                            return true;
                        }
                        Com.Free(ref output);
                    }
                    Com.Free(ref card);
                }
                return false;
            }
            finally
            {
                Marshal.FreeHGlobal(about);
                Com.Free(ref factory);
            }
        }

        public static IntPtr Card(IntPtr monitor)
        {
            IntPtr card, output;
            int turned;
            Find(monitor, out card, out output, out turned);
            Com.Free(ref output);
            return card;
        }

        public static string Describe(IntPtr monitor)
        {
            IntPtr card, output, color = IntPtr.Zero, about = Marshal.AllocHGlobal(512);
            int turned;
            string s = "";
            Find(monitor, out card, out output, out turned);
            try
            {
                if (card != IntPtr.Zero && Com.Method<Read>(card, 8)(card, about) >= 0)
                {
                    long v;
                    s = Marshal.PtrToStringUni(about, 128).Split('\0')[0];
                    if (Com.Method<Version>(card, 9)(card, ref deviceId, out v) >= 0) s += " driver " + (v >> 48 & 0xFFFF) + "." + (v >> 32 & 0xFFFF) + "." + (v >> 16 & 0xFFFF) + "." + (v & 0xFFFF);
                }
                color = Com.TryAs(output, colorId);
                if (color != IntPtr.Zero && Com.Method<Read>(color, 27)(color, about) >= 0)
                    s += ", " + Marshal.ReadInt32(about, 96) + " bit, " + (Marshal.ReadInt32(about, 100) == 12 ? "HDR on" : "HDR off");
                if (turned > 1) s += ", turned " + turned;
            }
            finally
            {
                Marshal.FreeHGlobal(about);
                Com.Free(ref color);
                Com.Free(ref output);
                Com.Free(ref card);
            }
            return s;
        }

        void Ask()
        {
            IntPtr about = Marshal.AllocHGlobal(64);
            for (int i = 0; i < 64; i += 4) Marshal.WriteInt32(about, i, 0);
            Com.Method<ReadQuietly>(copier, 7)(copier, about);
            int below = Marshal.ReadInt32(about, 12);
            About = Marshal.ReadInt32(about, 0) + "x" + Marshal.ReadInt32(about, 4) + " at " + (below == 0 ? 0 : (uint)Marshal.ReadInt32(about, 8) / (uint)below) + " Hz, format " + Marshal.ReadInt32(about, 16);
            Marshal.FreeHGlobal(about);
        }

        public int Open(IntPtr monitor, IntPtr device)
        {
            IntPtr card, output, usable = IntPtr.Zero, newer = IntPtr.Zero;
            int turned, format = Graphics3D.Bgra, hr = NoCopy;
            if (!Find(monitor, out card, out output, out turned)) return hr;
            try
            {
                if (turned > 1) return hr;
                newer = Com.TryAs(output, newerId);
                if (newer != IntPtr.Zero) hr = Com.Method<Copy>(newer, 26)(newer, device, 0, 1, ref format, out copier);
                if (hr < 0)
                {
                    usable = Com.TryAs(output, outputId);
                    if (usable == IntPtr.Zero) return hr;
                    hr = Com.Method<Com.Turn>(usable, 22)(usable, device, out copier);
                }
                if (hr < 0) return hr;
                acquire = Com.Method<Acquire>(copier, 8);
                release = Com.Method<Com.Plain>(copier, 14);
                Ask();
                return 0;
            }
            finally
            {
                Com.Free(ref usable);
                Com.Free(ref newer);
                Com.Free(ref output);
                Com.Free(ref card);
            }
        }

        public int Next(int ms, out IntPtr picture)
        {
            picture = IntPtr.Zero;
            Done();
            News news;
            IntPtr resource;
            int hr = acquire(copier, (uint)ms, out news, out resource);
            if (hr == Late) return 0;
            if (hr < 0) return hr;
            held = true;
            Sure = news.Presented != 0;
            Masked = news.Masked != 0;
            texture = Com.TryAs(resource, textureId);
            Com.Free(ref resource);
            picture = texture;
            return 0;
        }

        public void Done()
        {
            Com.Free(ref texture);
            if (held) release(copier);
            held = false;
        }

        public void Dispose()
        {
            if (copier != IntPtr.Zero) Done();
            Com.Free(ref copier);
        }
    }
}
