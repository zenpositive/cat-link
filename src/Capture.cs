using System;
using System.Diagnostics;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Threading;

namespace CatLink
{
    interface ISource : IDisposable
    {
        void Open(IntPtr what, bool screen, IntPtr device, AutoResetEvent arrived);
        IntPtr Next(out int width, out int height);
        void Resize(int width, int height);
    }

    sealed class WindowSource : ISource
    {
        [StructLayout(LayoutKind.Sequential)] struct Size { public int Width, Height; }

        [DllImport("combase.dll", CharSet = CharSet.Unicode)] static extern int WindowsCreateString(string text, int length, out IntPtr made);
        [DllImport("combase.dll")] static extern int WindowsDeleteString(IntPtr text);
        [DllImport("combase.dll")] static extern int RoGetActivationFactory(IntPtr name, ref Guid id, out IntPtr factory);
        [DllImport("d3d11.dll")] static extern int CreateDirect3D11DeviceFromDXGIDevice(IntPtr dxgi, out IntPtr device);

        [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate int ForWindow(IntPtr self, IntPtr window, ref Guid id, out IntPtr item);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate int ReadSize(IntPtr self, out Size size);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate int MakePool(IntPtr self, IntPtr device, int format, int count, Size size, out IntPtr pool);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate int RemakePool(IntPtr self, IntPtr device, int format, int count, Size size);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate int Listen(IntPtr self, IntPtr handler, out long token);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate int SetPace(IntPtr self, long ticks);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate int Inner(IntPtr self, ref Guid id, out IntPtr result);

        static readonly Guid itemId = new Guid("79c3f95b-31f7-4ec2-a464-632ef5d30760");
        static readonly Guid itemInteropId = new Guid("3628e81b-3cac-4c60-b7f4-23ce0e0c3356");
        static readonly Guid poolMakerId = new Guid("589b103f-6bbc-5df5-a991-02e28b3b66d5");
        static readonly Guid dxgiDeviceId = new Guid("54ec77fa-1377-44e6-8c32-88fd5f44c84c");
        static readonly Guid winrtDeviceId = new Guid("a37624ab-8d5f-4650-9d3e-9eae3d9bc670");
        static readonly Guid cursorId = new Guid("2c39ae40-7d2e-5044-804e-8b6799d4cf9e");
        static readonly Guid borderId = new Guid("f2cdd966-22ae-5ea1-9596-3a289344c3be");
        static readonly Guid paceId = new Guid("67c0ea62-1f85-5061-925a-239be0ac09cb");
        static readonly Guid accessId = new Guid("a9b3d012-3df2-4ee3-b8d1-8695f457d3c1");
        static Guid textureId = new Guid("6f15aaf2-d208-4e89-9ab4-489535d34f9c");
        const int Bgra = 87, Buffers = 3;

        [ComVisible(true)]
        sealed class Bell : IFrameArrived, IAgileObject
        {
            readonly AutoResetEvent arrived;
            public Bell(AutoResetEvent arrived) { this.arrived = arrived; }
            public int Invoke(IntPtr sender, IntPtr args)
            {
                try { arrived.Set(); } catch (ObjectDisposedException) { }
                return 0;
            }
        }

        public static volatile bool EveryFrame;

        IntPtr item, device, pool, session, frame, surface, access, texture;
        Bell bell;
        Com.Give next;
        long token;

        [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate int Ask(IntPtr self, int what, out IntPtr operation);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate int ReadStatus(IntPtr self, out int status);
        static readonly Guid askId = new Guid("743ed370-06ec-5040-a58a-901f0f757095");
        static readonly Guid asyncId = new Guid("00000036-0000-0000-c000-000000000046");

        static string edging;

        static void NoFrame(IntPtr session)
        {
            int answer = AskForNoBorder(), hr = 0;
            IntPtr s = Com.TryAs(session, borderId);
            string now = "always drawn by this Windows version";
            if (s != IntPtr.Zero) hr = Com.Method<Com.Flag>(s, 7)(s, 0);
            if (s != IntPtr.Zero) now = hr < 0 ? "stays, 0x" + hr.ToString("X8") : answer == 4 ? "off" : "stays, the privacy settings of this PC say no (" + answer + ")";
            Com.Free(ref s);
            if (now != edging) Log.Say("capture: Windows' yellow frame: " + (edging = now));
        }

        static int AskForNoBorder()
        {
            IntPtr asker = IntPtr.Zero, operation = IntPtr.Zero, info = IntPtr.Zero;
            int answer = -1;
            try
            {
                asker = Factory("Windows.Graphics.Capture.GraphicsCaptureAccess", askId, "border");
                if (Com.Method<Ask>(asker, 6)(asker, 0, out operation) < 0) return answer;
                info = Com.TryAs(operation, asyncId);
                int status = 0;
                for (int i = 0; info != IntPtr.Zero && i < 60 && Com.Method<ReadStatus>(info, 7)(info, out status) >= 0 && status == 0; i++) Thread.Sleep(5);
                if (status == 1) Com.Method<ReadStatus>(operation, 8)(operation, out answer);
            }
            catch (Refused) { }
            finally
            {
                Com.Free(ref info);
                Com.Free(ref operation);
                Com.Free(ref asker);
            }
            return answer;
        }

        static IntPtr Factory(string name, Guid id, string step)
        {
            IntPtr text, factory;
            Com.Need(WindowsCreateString(name, name.Length, out text), step);
            try { Com.Need(RoGetActivationFactory(text, ref id, out factory), step); }
            finally { WindowsDeleteString(text); }
            return factory;
        }

        public void Open(IntPtr what, bool screen, IntPtr graphics, AutoResetEvent arrived)
        {
            IntPtr dxgi = IntPtr.Zero, plain = IntPtr.Zero, maker = IntPtr.Zero, handler = IntPtr.Zero;
            try
            {
                dxgi = Com.As(graphics, dxgiDeviceId, "graphics link");
                Com.Need(CreateDirect3D11DeviceFromDXGIDevice(dxgi, out plain), "graphics link");
                device = Com.As(plain, winrtDeviceId, "graphics link");
                maker = Factory("Windows.Graphics.Capture.GraphicsCaptureItem", itemInteropId, "window capture");
                Guid id = itemId;
                Com.Need(Com.Method<ForWindow>(maker, screen ? 4 : 3)(maker, what, ref id, out item), screen ? "this screen" : "this window");
                Com.Free(ref maker);
                Size size;
                Com.Need(Com.Method<ReadSize>(item, 7)(item, out size), "window size");
                size.Width = Math.Max(1, size.Width);
                size.Height = Math.Max(1, size.Height);
                maker = Factory("Windows.Graphics.Capture.Direct3D11CaptureFramePool", poolMakerId, "capture frames");
                Com.Need(Com.Method<MakePool>(maker, 6)(maker, device, Bgra, Buffers, size, out pool), "capture frames");
                bell = new Bell(arrived);
                handler = Marshal.GetComInterfaceForObject(bell, typeof(IFrameArrived));
                Com.Need(Com.Method<Listen>(pool, 8)(pool, handler, out token), "capture signal");
                next = Com.Method<Com.Give>(pool, 7);
                Com.Need(Com.Method<Com.Turn>(pool, 10)(pool, item, out session), "capture session");
                Turn(session, cursorId, 7);
                IntPtr pace = Com.TryAs(session, paceId);
                if (pace != IntPtr.Zero) Com.Method<SetPace>(pace, 7)(pace, EveryFrame ? 10000 : 40000);
                Com.Free(ref pace);
                NoFrame(session);
                Com.Need(Com.Method<Com.Plain>(session, 6)(session), "capture start");
            }
            finally
            {
                Com.Free(ref handler);
                Com.Free(ref maker);
                Com.Free(ref plain);
                Com.Free(ref dxgi);
            }
        }

        static void Turn(IntPtr session, Guid id, int slot)
        {
            IntPtr s = Com.TryAs(session, id);
            if (s != IntPtr.Zero) Com.Method<Com.Flag>(s, slot)(s, 0);
            Com.Free(ref s);
        }

        void LetGo()
        {
            Com.Free(ref texture);
            Com.Free(ref access);
            Com.Free(ref surface);
            Com.Close(ref frame);
        }

        public IntPtr Next(out int width, out int height)
        {
            width = height = 0;
            LetGo();
            IntPtr newer;
            while (next(pool, out newer) >= 0 && newer != IntPtr.Zero)
            {
                Com.Close(ref frame);
                frame = newer;
            }
            if (frame == IntPtr.Zero) return IntPtr.Zero;
            Size size;
            Com.Need(Com.Method<ReadSize>(frame, 8)(frame, out size), "frame size");
            width = size.Width;
            height = size.Height;
            surface = Com.Get(frame, 6, "frame");
            access = Com.As(surface, accessId, "frame");
            Com.Need(Com.Method<Inner>(access, 3)(access, ref textureId, out texture), "frame");
            return texture;
        }

        public void Resize(int width, int height)
        {
            LetGo();
            Size size;
            size.Width = width;
            size.Height = height;
            Com.Need(Com.Method<RemakePool>(pool, 6)(pool, device, Bgra, Buffers, size), "capture resize");
        }

        public void Dispose()
        {
            LetGo();
            Com.Close(ref session);
            Com.Close(ref pool);
            Com.Free(ref item);
            Com.Free(ref device);
        }
    }

    sealed class Facts
    {
        public string How = "", Masked = "", Way = "", Grabbed = "", Sent = "";
        public int SourceWidth, SourceHeight, Width, Height, New, Given, Skipped, Most, Average, After, Clear;

        public bool Black { get { return Most <= Capture.Faint; } }
        public bool Spoiled { get { return Math.Abs(Average - After) > Capture.Off; } }
        public bool Telling { get { return After >= 26 && Most >= 100; } }
    }

    sealed class Capture
    {
        public const int Slots = 3, Header = 4096, Faint = 32, Off = 12;
        const int Repeat = 200, Dark = 18, Settle = 600, Deaf = 1000;

        [DllImport("winmm.dll")] static extern uint timeBeginPeriod(uint ms);
        [DllImport("winmm.dll")] static extern uint timeEndPeriod(uint ms);

        readonly IntPtr window, memory;
        readonly bool whole;
        readonly int lines;
        readonly Action<string> announce;
        readonly Action<string> report;
        readonly Thread thread;
        readonly AutoResetEvent arrived = new AutoResetEvent(false);
        readonly Func<ISource> source;
        volatile bool stop, sending;
        int turn, sent, skipped, brightest, used, spoken, wrong, rateUsed, rateSent, rateSkipped;
        double due, shown, second, firstDark, alone, compared;
        double beat, slowest, thin;
        Native.Point screen;
        volatile bool reshape;
        bool have, fresh, redo, saidDark, seenLight, masked;
        string lastSaid, how = "";

        public volatile int Width, Height, Changes;
        public volatile Facts Facts;

        public static long SlotSize(int lines)
        {
            long wide = (long)Math.Round(lines * 16 / 9.0) + 16;
            return (wide * (lines + 16) * 3 / 2 + 4095) & ~4095L;
        }

        public static long Room(int lines) { return Header + Slots * SlotSize(lines); }

        public Capture(IntPtr window, bool whole, int lines, int fps, IntPtr memory, Action<string> announce, Action<string> report, Func<ISource> source)
        {
            this.window = window;
            this.whole = whole;
            this.lines = lines;
            this.memory = memory;
            this.announce = announce;
            this.report = report;
            this.source = source;
            beat = fps == 0 ? 0 : 1000.0 / fps;
            thread = new Thread(Run);
            thread.IsBackground = true;
            thread.Priority = ThreadPriority.Highest;
            thread.SetApartmentState(ApartmentState.MTA);
            thread.Start();
        }

        public void Slow(double fps) { slowest = Math.Max(slowest, 1000.0 / fps); }

        public void Match(double fps) { beat = 1000.0 / fps; }

        public void Limit(double fps) { thin = fps > 0 ? 1000.0 / fps : 0; }

        public void Screen(int width, int height)
        {
            if (width == screen.X && height == screen.Y) return;
            screen.Y = height;
            screen.X = width;
            reshape = true;
        }

        public void Send(bool on)
        {
            sending = on;
            arrived.Set();
        }

        public void Stop()
        {
            stop = true;
            arrived.Set();
            thread.Join(1500);
        }

        static double Now { get { return Stopwatch.GetTimestamp() * 1000.0 / Stopwatch.Frequency; } }

        void Run()
        {
            timeBeginPeriod(1);
            try
            {
                int tries = 0;
                while (!stop)
                {
                    try { if (!Work()) return; }
                    catch (Refused r)
                    {
                        Log.Say("capture: " + r.Message);
                        bool lost = r.Code == unchecked((int)0x887A0005) || r.Code == unchecked((int)0x887A0007) || r.Code == unchecked((int)0x887A0026);
                        if (stop) return;
                        if (lost && tries++ < 5) { Thread.Sleep(300); continue; }
                        report("fail\t" + r.Message);
                        return;
                    }
                }
            }
            catch (DllNotFoundException) { report("fail\tThis Windows version can\u2019t capture single windows"); }
            catch (EntryPointNotFoundException) { report("fail\tThis Windows version can\u2019t capture single windows"); }
            finally { timeEndPeriod(1); }
        }

        bool Work()
        {
            IntPtr home = Native.MonitorFromWindow(window, 2), card = ScreenSource.Card(home);
            Log.Say("capture: screen on " + ScreenSource.Describe(home));
            Graphics3D made;
            try { made = new Graphics3D(card); }
            finally { Com.Free(ref card); }
            have = fresh = redo = false;
            due = shown = 0;
            second = Now + 1000;
            using (Graphics3D g = made) return whole ? ShareScreen(g, home) : ShareWindow(g, home);
        }

        void Changed(string to)
        {
            how = to;
            compared = 0;
            Changes++;
        }

        void Inspect(Graphics3D g, IntPtr slot)
        {
            double now = Now;
            if (now < compared) return;
            Facts f = new Facts();
            g.Compare(slot, f);
            f.How = how;
            f.Masked = masked ? ", Windows hid protected parts" : "";
            f.Way = g.OnCard ? "graphics card" : "processor, " + g.WhyNot;
            f.SourceWidth = g.SourceWidth;
            f.SourceHeight = g.SourceHeight;
            f.Width = g.Width;
            f.Height = g.Height;
            f.New = rateUsed;
            f.Given = rateSent;
            f.Skipped = rateSkipped;
            Facts = f;
            wrong = f.Spoiled ? wrong + 1 : 0;
            compared = now + (wrong > 0 ? 50 : 500);
            if (wrong < 3 || !g.OnCard) return;
            wrong = 0;
            Log.Say("capture: the graphics card changed the picture, average " + f.Average + " became " + f.After + ", using the processor");
            g.UseProcessor("the graphics card changed the picture");
            redo = true;
        }

        int Pause()
        {
            double now = Now, wait = !have || !sending ? 50 : fresh ? due - now : Repeat - (now - shown);
            return wait > 0 ? (int)Math.Ceiling(Math.Min(wait, 50)) : 0;
        }

        void Flush(Graphics3D g)
        {
            double now = Now;
            if (!sending) shown = due = 0;
            if (!have || !sending) return;
            if (fresh ? now < due - 2 : now - shown < Repeat) return;
            if (fresh || redo || shown == 0) g.Prepare();
            fresh = redo = false;
            Ship(g);
            double pace = Math.Max(Math.Max(beat, slowest), thin);
            due = Math.Max(due + pace, now + pace / 4);
            shown = now;
        }

        void Turn(double now)
        {
            rateUsed = used;
            rateSent = sent;
            rateSkipped = skipped;
            sent = skipped = used = brightest = 0;
            second = now + 1000;
        }

        bool ShareScreen(Graphics3D g, IntPtr home)
        {
            ScreenSource quick = null;
            ISource steady = null;
            bool other = false, bright = false;
            double retry = 0, looked = 0, moved = 0, born = Now, patience = 1500, black = 0;
            try
            {
                while (!stop)
                {
                    int pause = Pause(), w, h, tw, th;
                    IntPtr texture;
                    if (other)
                    {
                        if (pause > 0) arrived.WaitOne(pause);
                        texture = steady.Next(out w, out h);
                        if (texture != IntPtr.Zero && w > 0 && h > 0)
                        {
                            Graphics3D.Size(texture, out tw, out th);
                            if (tw != w || th != h) { steady.Resize(w, h); continue; }
                            Use(g, texture, w, h);
                        }
                    }
                    else if (quick != null)
                    {
                        int hr = quick.Next(pause, out texture);
                        if (texture != IntPtr.Zero && Graphics3D.Size(texture, out w, out h) == Graphics3D.Bgra && (quick.Sure || (!have && g.Light(texture) > Faint))) Use(g, texture, w, h);
                        masked = quick.Masked;
                        quick.Done();
                        if (hr < 0)
                        {
                            Say("capture: the screen picture stopped 0x" + hr.ToString("X8"));
                            quick.Dispose();
                            quick = null;
                            retry = Now + 50;
                        }
                    }
                    else
                    {
                        arrived.WaitOne(20);
                        if (Now >= retry)
                        {
                            quick = Copier(home, g);
                            retry = Now + 250;
                        }
                    }
                    if (stop) return false;
                    double now = Now;
                    if (now >= moved)
                    {
                        moved = now + 250;
                        if (!Native.IsIconic(window) && Native.IsWindowVisible(window) && Native.MonitorFromWindow(window, 2) != home) return true;
                    }
                    if (!sending && !bright && have && now - looked > 400)
                    {
                        looked = now;
                        int light = g.Light(IntPtr.Zero);
                        if (light > Faint)
                        {
                            bright = true;
                            Say("capture: the screen is ready, brightest " + light);
                        }
                    }
                    if (now >= second)
                    {
                        if (sending)
                        {
                            bool dark = !have || (sent > 0 && brightest <= Dark), faint = !have || (sent > 0 && brightest <= Faint);
                            if (!faint) { bright = true; black = 0; }
                            else if (black == 0) black = now;
                            Judge(now, dark, true);
                        }
                        Turn(now);
                    }
                    if ((!bright || (black != 0 && now - black > 4000)) && now - born > patience)
                    {
                        if (quick != null) quick.Dispose();
                        if (steady != null) steady.Dispose();
                        quick = null;
                        steady = other ? null : Watcher(home, g);
                        other = steady != null;
                        bright = false;
                        black = retry = 0;
                        born = Now;
                        patience = Math.Min(patience * 2, 8000);
                    }
                    Flush(g);
                }
                return false;
            }
            finally
            {
                if (quick != null) quick.Dispose();
                if (steady != null) steady.Dispose();
            }
        }

        ScreenSource Copier(IntPtr monitor, Graphics3D g)
        {
            ScreenSource made = new ScreenSource();
            int hr = made.Open(monitor, g.Device);
            Say(hr < 0 ? "capture: Windows won't copy this screen 0x" + hr.ToString("X8") : "capture: copying the screen, " + made.About);
            if (hr >= 0)
            {
                Changed("screen copy, " + made.About);
                return made;
            }
            made.Dispose();
            return null;
        }

        ISource Watcher(IntPtr monitor, Graphics3D g)
        {
            ISource made = source();
            try
            {
                made.Open(monitor, true, g.Device, arrived);
                Say("capture: no light from the copy, watching the screen the other way");
                Changed("screen watch");
                return made;
            }
            catch (Refused r)
            {
                Say("capture: the other way failed, " + r.Message);
                made.Dispose();
                return null;
            }
        }

        bool ShareWindow(Graphics3D g, IntPtr home)
        {
            ScreenSource screen = null;
            using (ISource s = source())
                try
                {
                    s.Open(window, false, g.Device, arrived);
                    Changed("window");
                    double retry = 0, plain = Now, gloom = 0, looked = 0, avoid = 0, lost = 0, unlit = 0;
                    int bright = 0;
                    bool copying = false;
                    while (!stop)
                    {
                        int pause = Pause(), w, h, tw, th;
                        IntPtr texture, monitor = home;
                        if (screen == null)
                        {
                            if (pause > 0) arrived.WaitOne(pause);
                        }
                        else
                        {
                            int hr = screen.Next(pause, out texture);
                            if (texture != IntPtr.Zero && screen.Sure && Front.Shared(window, out monitor) == null && Graphics3D.Size(texture, out tw, out th) == Graphics3D.Bgra)
                            {
                                Use(g, texture, tw, th);
                                copying = true;
                            }
                            masked = screen.Masked;
                            screen.Done();
                            if (hr < 0)
                            {
                                Say("capture: the screen picture stopped 0x" + hr.ToString("X8"));
                                screen.Dispose();
                                screen = null;
                                retry = Now + 50;
                                if (copying) lost = Now;
                                copying = false;
                            }
                        }
                        if (stop) return false;
                        double now = Now;
                        texture = s.Next(out w, out h);
                        if (texture != IntPtr.Zero && w > 0 && h > 0)
                        {
                            Graphics3D.Size(texture, out tw, out th);
                            if (tw != w || th != h) { s.Resize(w, h); continue; }
                            if (copying && gloom != 0 && now - gloom > 2500 && now - looked > 500)
                            {
                                looked = now;
                                int light = g.Glance(texture, w, h);
                                bright = light > 2 * Faint ? bright + 1 : 0;
                                if (bright >= 4)
                                {
                                    bright = 0;
                                    Say("capture: the screen copy is black but the window isn't, light " + light);
                                    avoid = now + 20000;
                                }
                            }
                            if (!copying && now - lost > Deaf)
                            {
                                bool black = have && Front.Fills(window) && g.Glance(texture, w, h) <= Faint;
                                if (!black) unlit = 0;
                                else if (unlit == 0) unlit = now;
                                if (!black || now - unlit > 3000) Use(g, texture, w, h);
                            }
                        }
                        if (copying || !Front.Fills(window)) unlit = 0;
                        string apart = sending ? Front.Shared(window, out monitor) : "nobody is watching";
                        if (apart != null) alone = lost = 0;
                        else if (alone == 0) alone = now;
                        if (screen != null && (apart != null || now < avoid))
                        {
                            Say("capture: back to the window, " + (apart ?? "it has the better picture"));
                            screen.Dispose();
                            screen = null;
                            copying = masked = false;
                            lost = 0;
                            Changed("window");
                        }
                        else if (screen == null && apart == null && now - alone >= Settle && now >= retry && now >= avoid)
                        {
                            if (monitor != home) return true;
                            screen = Copier(monitor, g);
                            if (screen == null) retry = now + 1000;
                        }
                        if (have || Native.IsIconic(window) || Front.Fills(window)) plain = now;
                        if (now - plain > 4000) { report("fail\tWindows gave no picture for this window"); return false; }
                        if (now >= second)
                        {
                            if (sending)
                            {
                                bool dark = !have || (sent > 0 && brightest <= Dark), faint = !have || (sent > 0 && brightest <= Faint);
                                if (!faint) gloom = bright = 0;
                                else if (gloom == 0) gloom = now;
                                Judge(now, dark, apart == null || !Front.Fills(window));
                            }
                            Turn(now);
                        }
                        Flush(g);
                    }
                    return false;
                }
                finally { if (screen != null) screen.Dispose(); }
        }

        void Say(string what)
        {
            if (what == lastSaid || spoken++ > 200) return;
            lastSaid = what;
            Log.Say(what);
        }

        void Use(Graphics3D g, IntPtr texture, int w, int h)
        {
            if (w != g.SourceWidth || h != g.SourceHeight || reshape)
            {
                reshape = false;
                g.Shape(w, h, lines, screen);
                Width = w;
                Height = h;
                Say("capture: " + (whole ? "screen " : "picture ") + w + "x" + h + ", sending " + g.Width + "x" + g.Height + (g.OnCard ? ", on the graphics card" : ", on the processor (" + g.WhyNot + ")"));
            }
            g.Take(texture);
            used++;
            have = fresh = true;
        }

        void Judge(double now, bool black, bool fair)
        {
            if (seenLight) return;
            if (!black && sent > 0)
            {
                seenLight = true;
                if (saidDark) report("light");
            }
            else if (!fair) firstDark = 0;
            else if (firstDark == 0) firstDark = now;
            else if (!saidDark && now - firstDark > 3500)
            {
                saidDark = true;
                Log.Say("capture: Windows gives only black here");
                report("dark");
            }
        }

        void Ship(Graphics3D g)
        {
            for (int i = 0; i < Slots; i++)
            {
                int slot = (turn + i) % Slots;
                if (Marshal.ReadInt32(memory, slot * 4) != 0) continue;
                long at = Header + slot * SlotSize(lines);
                IntPtr place = new IntPtr(memory.ToInt64() + at);
                brightest = Math.Max(brightest, g.Write(place));
                Inspect(g, place);
                Thread.MemoryBarrier();
                Marshal.WriteInt32(memory, slot * 4, 1);
                turn = slot + 1;
                sent++;
                announce(string.Join(" ", new string[] { "f", slot.ToString(CultureInfo.InvariantCulture), at.ToString(CultureInfo.InvariantCulture),
                    g.Width.ToString(CultureInfo.InvariantCulture), g.Height.ToString(CultureInfo.InvariantCulture),
                    (Stopwatch.GetTimestamp() / (Stopwatch.Frequency / 1000000.0)).ToString("0", CultureInfo.InvariantCulture) }));
                return;
            }
            skipped++;
        }
    }
}
