using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

namespace CatLink
{
    [ComVisible(true)]
    sealed class WvOptions : ICoreWebView2EnvironmentOptions
    {
        const int NotForYou = unchecked((int)0x80070005);
        readonly string switches;
        public WvOptions(string switches) { this.switches = switches; }
        public int AdditionalBrowserArguments(out IntPtr v) { v = Marshal.StringToCoTaskMemUni(switches); return 0; }
        public int SetAdditionalBrowserArguments(string v) { return NotForYou; }
        public int Language(out IntPtr v) { v = IntPtr.Zero; return 0; }
        public int SetLanguage(string v) { return NotForYou; }
        public int TargetCompatibleBrowserVersion(out IntPtr v) { v = Marshal.StringToCoTaskMemUni("115.0.1901.177"); return 0; }
        public int SetTargetCompatibleBrowserVersion(string v) { return NotForYou; }
        public int AllowSingleSignOnUsingOSPrimaryAccount(out int v) { v = 0; return 0; }
        public int SetAllowSingleSignOnUsingOSPrimaryAccount(int v) { return NotForYou; }
    }

    [ComVisible(true)]
    sealed class WvEnvironmentDone : ICoreWebView2CreateCoreWebView2EnvironmentCompletedHandler
    {
        readonly Action<int, ICoreWebView2Environment> then;
        public WvEnvironmentDone(Action<int, ICoreWebView2Environment> then) { this.then = then; }
        public int Invoke(int hr, ICoreWebView2Environment e) { then(hr, e); return 0; }
    }

    [ComVisible(true)]
    sealed class WvControllerDone : ICoreWebView2CreateCoreWebView2ControllerCompletedHandler
    {
        readonly Action<int, ICoreWebView2Controller2> then;
        public WvControllerDone(Action<int, ICoreWebView2Controller2> then) { this.then = then; }
        public int Invoke(int hr, ICoreWebView2Controller2 c) { then(hr, c); return 0; }
    }

    [ComVisible(true)]
    sealed class WvScriptAdded : ICoreWebView2AddScriptToExecuteOnDocumentCreatedCompletedHandler
    {
        readonly Action<int> then;
        public WvScriptAdded(Action<int> then) { this.then = then; }
        public int Invoke(int hr, string id) { then(hr); return 0; }
    }

    [ComVisible(true)]
    sealed class WvNavigation : ICoreWebView2NavigationStartingEventHandler
    {
        readonly Func<string, bool> allow;
        public WvNavigation(Func<string, bool> allow) { this.allow = allow; }
        public int Invoke(IntPtr sender, ICoreWebView2NavigationStartingEventArgs a)
        {
            IntPtr p;
            if (a.Uri(out p) < 0 || !allow(Engine.Text(p))) a.SetCancel(1);
            return 0;
        }
    }

    [ComVisible(true)]
    sealed class WvNoWindows : ICoreWebView2NewWindowRequestedEventHandler
    {
        public int Invoke(IntPtr sender, ICoreWebView2NewWindowRequestedEventArgs a) { a.SetHandled(1); return 0; }
    }

    [ComVisible(true)]
    sealed class WvNoPermissions : ICoreWebView2PermissionRequestedEventHandler
    {
        const int Autoplay = 9;
        public int Invoke(IntPtr sender, ICoreWebView2PermissionRequestedEventArgs a)
        {
            int kind;
            a.SetState(a.PermissionKind(out kind) >= 0 && kind == Autoplay ? 1 : 2);
            return 0;
        }
    }

    [ComVisible(true)]
    sealed class WvNoDownloads : ICoreWebView2DownloadStartingEventHandler
    {
        public int Invoke(IntPtr sender, ICoreWebView2DownloadStartingEventArgs a) { a.SetCancel(1); return 0; }
    }

    [ComVisible(true)]
    sealed class WvFailed : ICoreWebView2ProcessFailedEventHandler
    {
        readonly Action<int> then;
        public WvFailed(Action<int> then) { this.then = then; }
        public int Invoke(IntPtr sender, ICoreWebView2ProcessFailedEventArgs a) { int k; a.ProcessFailedKind(out k); then(k); return 0; }
    }

    [ComVisible(true)]
    sealed class WvMessage : ICoreWebView2WebMessageReceivedEventHandler
    {
        readonly Action<string, string> then;
        public WvMessage(Action<string, string> then) { this.then = then; }
        public int Invoke(IntPtr sender, ICoreWebView2WebMessageReceivedEventArgs a)
        {
            IntPtr s, m;
            if (a.Source(out s) >= 0)
            {
                string source = Engine.Text(s);
                if (a.TryGetWebMessageAsString(out m) >= 0) then(source, Engine.Text(m));
            }
            return 0;
        }
    }

    [ComVisible(true)]
    sealed class WvResource : ICoreWebView2WebResourceRequestedEventHandler
    {
        readonly Action<ICoreWebView2WebResourceRequestedEventArgs> then;
        public WvResource(Action<ICoreWebView2WebResourceRequestedEventArgs> then) { this.then = then; }
        public int Invoke(IntPtr sender, ICoreWebView2WebResourceRequestedEventArgs a) { then(a); return 0; }
    }

    sealed class Engine
    {
        public const string Host = "https://catlink.invalid/";
        const string Common = "--autoplay-policy=no-user-gesture-required --disable-backgrounding-occluded-windows --disable-renderer-backgrounding --disable-background-timer-throttling --disable-features=WebRtcHideLocalIpsWithMdns,CalculateNativeWinOcclusion ";
        public const string Sending = Common + "--force-fieldtrials=WebRTC-ForceSendPlayoutDelay/min_ms:0,max_ms:0/WebRTC-VideoRateControl/alr_probing:true,pacing_factor:2.5/WebRTC-Bwe-ProbingConfiguration/alr_interval:2s,skip_if_est_larger_than_fraction_of_max:2.0/WebRTC-AlrDetectorParameters/bw_usage:1.5/WebRTC-Bwe-TrendlineEstimatorSettings/sort:true,cap:true/";
        const string Seen = Common + "--disable_direct_composition_video_overlays --disable-accelerated-video-decode";
        public static readonly string[] Watching = { Seen, Seen + " --disable-direct-composition", Seen + " --disable-gpu" };
        const string Vdo = "https://vdo.ninja/";

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)] static extern IntPtr LoadLibraryW(string path);
        [DllImport("kernel32.dll", CharSet = CharSet.Ansi, SetLastError = true, ExactSpelling = true)] static extern IntPtr GetProcAddress(IntPtr module, string name);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)] static extern bool SetEnvironmentVariableW(string name, string value);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        delegate int CreateEnvironment(int checkRunning, int runtime, [MarshalAs(UnmanagedType.LPWStr)] string folder, IntPtr options, [MarshalAs(UnmanagedType.Interface)] ICoreWebView2CreateCoreWebView2EnvironmentCompletedHandler done);

        readonly IntPtr parent;
        readonly string switches;
        readonly List<object> hold = new List<object>();
        ICoreWebView2Environment environment;
        ICoreWebView2Controller2 controller;
        ICoreWebView2_4 view;
        uint browser;
        bool closed;
        int width = 320, height = 180, left, top;
        IntPtr room;
        CreateEnvironment create;
        System.Diagnostics.Stopwatch asked;

        public readonly string Folder = Path.Combine(Path.GetTempPath(), "CatLink-" + Guid.NewGuid().ToString("N").Substring(0, 12));
        public bool Ready;
        public event Action<string> Said;
        public event Action Opened;
        public event Action<string> Broke;

        public Engine(IntPtr parent, string switches)
        {
            this.parent = parent;
            this.switches = switches;
        }

        public static string Text(IntPtr p)
        {
            if (p == IntPtr.Zero) return "";
            string s = Marshal.PtrToStringUni(p) ?? "";
            Marshal.FreeCoTaskMem(p);
            return s;
        }

        static string FindRuntime()
        {
            string kind = IntPtr.Size == 8 ? "x64" : "x86";
            if (string.Equals(Environment.GetEnvironmentVariable("PROCESSOR_ARCHITECTURE"), "ARM64", StringComparison.OrdinalIgnoreCase)) kind = "arm64";
            foreach (RegistryHive hive in new RegistryHive[] { RegistryHive.LocalMachine, RegistryHive.CurrentUser })
                using (RegistryKey root = RegistryKey.OpenBaseKey(hive, RegistryView.Registry32))
                using (RegistryKey k = root.OpenSubKey(@"Software\Microsoft\EdgeUpdate\ClientState\{F3017226-FE2A-4295-8BDF-00C3A9A7E4C5}"))
                {
                    string folder = k == null ? null : k.GetValue("EBWebView") as string;
                    if (string.IsNullOrEmpty(folder)) continue;
                    string dll = Path.Combine(folder, "EBWebView", kind, "EmbeddedBrowserWebView.dll");
                    if (File.Exists(dll)) return dll;
                }
            return null;
        }

        public void Open()
        {
            asked = System.Diagnostics.Stopwatch.StartNew();
            string dll = FindRuntime();
            if (dll == null) { Fail("Microsoft Edge\u2019s WebView2 isn\u2019t on this PC. Install or repair Edge, then try again."); return; }
            foreach (string name in new string[] { "PIPE_FOR_SCRIPT_DEBUGGER", "BROWSER_EXECUTABLE_FOLDER", "USER_DATA_FOLDER", "ADDITIONAL_BROWSER_ARGUMENTS" }) SetEnvironmentVariableW("WEBVIEW2_" + name, "");
            SetEnvironmentVariableW("WEBVIEW2_RELEASE_CHANNEL_PREFERENCE", "0");
            IntPtr module = LoadLibraryW(dll);
            IntPtr entry = module == IntPtr.Zero ? IntPtr.Zero : GetProcAddress(module, "CreateWebViewEnvironmentWithOptionsInternal");
            if (entry == IntPtr.Zero) { Fail("This version of WebView2 can\u2019t be used. Update Microsoft Edge."); return; }
            create = (CreateEnvironment)Marshal.GetDelegateForFunctionPointer(entry, typeof(CreateEnvironment));
            Directory.CreateDirectory(Folder);
            WvEnvironmentDone done = new WvEnvironmentDone(OnEnvironment);
            WvOptions options = new WvOptions(switches);
            hold.Add(done);
            hold.Add(options);
            IntPtr wishes = Marshal.GetComInterfaceForObject(options, typeof(ICoreWebView2EnvironmentOptions));
            int hr = create(1, 0, Folder, wishes, done);
            Marshal.Release(wishes);
            if (hr < 0) Fail("The browser part refused to start (0x" + hr.ToString("X8") + ").");
        }

        void Fail(string why) { Log.Say("browser: " + why); if (!closed && Broke != null) Broke(why); }

        void OnEnvironment(int hr, ICoreWebView2Environment e)
        {
            if (closed) return;
            if (hr < 0 || e == null) { Fail("The browser part could not start (0x" + hr.ToString("X8") + ")."); return; }
            environment = e;
            IntPtr version;
            if (e.BrowserVersionString(out version) >= 0) Log.Say("browser: " + Text(version));
            WvControllerDone done = new WvControllerDone(OnController);
            hold.Add(done);
            hr = e.CreateCoreWebView2Controller(parent, done);
            if (hr < 0) Fail("The browser part could not open (0x" + hr.ToString("X8") + ").");
        }

        void OnController(int hr, ICoreWebView2Controller2 c)
        {
            if (hr < 0 || c == null || c.CoreWebView2(out view) < 0) { Fail("The browser part could not open (0x" + hr.ToString("X8") + ")."); return; }
            controller = c;
            if (closed) { controller.Close(); return; }
            view.BrowserProcessId(out browser);
            WvColor black = new WvColor();
            black.A = 255;
            controller.SetDefaultBackgroundColor(black);
            Layout();
            controller.SetIsVisible(1);

            ICoreWebView2Settings s;
            if (view.Settings(out s) >= 0)
            {
                s.SetAreHostObjectsAllowed(0);
                s.SetIsWebMessageEnabled(1);
                s.SetAreDefaultScriptDialogsEnabled(0);
                s.SetAreDevToolsEnabled(0);
                s.SetIsStatusBarEnabled(0);
                s.SetAreDefaultContextMenusEnabled(0);
                s.SetIsZoomControlEnabled(0);
            }
            long token;
            WvNavigation top = new WvNavigation(delegate (string u) { return u == Host; });
            WvNavigation inner = new WvNavigation(delegate (string u) { return u.StartsWith(Vdo, StringComparison.Ordinal) || u.StartsWith("about:", StringComparison.Ordinal); });
            WvNoWindows windows = new WvNoWindows();
            WvNoPermissions permissions = new WvNoPermissions();
            WvNoDownloads downloads = new WvNoDownloads();
            WvFailed failed = new WvFailed(delegate (int kind) { if (kind == 0 || kind == 1 || kind == 3) Fail("The browser part stopped working."); });
            WvMessage message = new WvMessage(delegate (string source, string text) { if (!closed && source == Host && Said != null) Heard(text); });
            WvResource resource = new WvResource(Serve);
            WvScriptAdded added = new WvScriptAdded(delegate (int r)
            {
                if (closed) return;
                if (r < 0) Fail("The browser part could not be prepared (0x" + r.ToString("X8") + ").");
                else view.Navigate(Host);
            });
            hold.AddRange(new object[] { top, inner, windows, permissions, downloads, failed, message, resource, added });
            view.add_NavigationStarting(top, out token);
            view.add_FrameNavigationStarting(inner, out token);
            view.add_NewWindowRequested(windows, out token);
            view.add_PermissionRequested(permissions, out token);
            view.add_DownloadStarting(downloads, out token);
            view.add_ProcessFailed(failed, out token);
            Hook(message, typeof(ICoreWebView2WebMessageReceivedEventHandler), delegate (IntPtr p) { return view.add_WebMessageReceived(p, out token); });
            Hook(resource, typeof(ICoreWebView2WebResourceRequestedEventHandler), delegate (IntPtr p) { return view.add_WebResourceRequested(p, out token); });
            view.AddWebResourceRequestedFilter(Host + "*", 0);
            view.AddScriptToExecuteOnDocumentCreated(Resource("intro.js"), added);
        }

        void Hook(object handler, Type type, Func<IntPtr, int> add)
        {
            IntPtr p = Marshal.GetComInterfaceForObject(handler, type);
            try { if (add(p) < 0) Fail("The browser part could not be connected."); }
            finally { Marshal.Release(p); }
        }

        public static string Resource(string name)
        {
            using (Stream s = Assembly.GetExecutingAssembly().GetManifestResourceStream(name))
            using (StreamReader r = new StreamReader(s, Encoding.UTF8))
                return r.ReadToEnd();
        }

        void Serve(ICoreWebView2WebResourceRequestedEventArgs a)
        {
            IntPtr request, address;
            if (a.Request(out request) < 0) return;
            string path;
            try
            {
                if (Com.Method<Com.Give>(request, 3)(request, out address) < 0) return;
                path = Text(address);
            }
            finally { Marshal.Release(request); }
            string kind = path == Host ? "text/html; charset=utf-8" : path == Host + "page.js" ? "text/javascript; charset=utf-8" : path == Host + "barlow.ttf" ? "font/ttf" : null;
            if (kind == null) return;
            byte[] page = kind == "font/ttf" ? Ui.HeadingFont() : Encoding.UTF8.GetBytes(Resource(path == Host ? "page.html" : "page.js"));
            IntPtr stream = Native.SHCreateMemStream(page, (uint)page.Length), response;
            try
            {
                string headers = "Content-Type: " + kind + "\r\nCache-Control: no-store\r\nContent-Security-Policy: default-src 'none'; script-src 'self'; style-src 'unsafe-inline'; font-src 'self'; frame-src https://vdo.ninja; base-uri 'none'; form-action 'none'";
                if (environment.CreateWebResourceResponse(stream, 200, "OK", headers, out response) < 0) return;
                a.SetResponse(response);
                Marshal.Release(response);
            }
            finally { Marshal.Release(stream); }
        }

        void Heard(string text)
        {
            if (text == "ready")
            {
                Log.Say("browser: ready after " + asked.ElapsedMilliseconds + " ms");
                Ready = true;
                if (Opened != null) Opened();
                return;
            }
            Said(text);
        }

        static readonly Guid environment12 = new Guid("f503db9b-739f-48dd-b151-fdfcf253f54e");
        static readonly Guid view17 = new Guid("702e75d4-fd44-434d-9d70-1a68a6b1192a");
        [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate int MakeRoom(IntPtr self, ulong size, out IntPtr made);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate int PostRoom(IntPtr self, IntPtr shared, int access, [MarshalAs(UnmanagedType.LPWStr)] string note);

        public IntPtr Room(long size)
        {
            CloseRoom();
            IntPtr plain = Marshal.GetIUnknownForObject(environment), e = IntPtr.Zero;
            try
            {
                e = Com.As(plain, environment12, "shared memory");
                Com.Need(Com.Method<MakeRoom>(e, 24)(e, (ulong)size, out room), "shared memory");
                return Com.Get(room, 4, "shared memory");
            }
            finally
            {
                Com.Free(ref e);
                Marshal.Release(plain);
            }
        }

        public void ShareRoom()
        {
            if (room == IntPtr.Zero || view == null) throw new Refused("shared memory", unchecked((int)0x80004005));
            IntPtr plain = Marshal.GetIUnknownForObject(view), v = IntPtr.Zero;
            try
            {
                v = Com.As(plain, view17, "shared memory");
                Com.Need(Com.Method<PostRoom>(v, 116)(v, room, 1, null), "shared memory");
            }
            finally
            {
                Com.Free(ref v);
                Marshal.Release(plain);
            }
        }

        public void CloseRoom()
        {
            if (room != IntPtr.Zero) Com.Method<Com.Plain>(room, 7)(room);
            Com.Free(ref room);
        }

        public void Tell(string text) { if (Ready && !closed) view.PostWebMessageAsString(text); }

        public void Place(int x, int y, int w, int h)
        {
            left = x;
            top = y;
            width = Math.Max(2, w);
            height = Math.Max(2, h);
            Layout();
        }

        void Layout()
        {
            if (controller == null || closed) return;
            WvRect r = new WvRect();
            r.Left = left;
            r.Top = top;
            r.Right = left + width;
            r.Bottom = top + height;
            controller.SetBounds(r);
        }

        public void Moved() { if (controller != null && !closed) controller.NotifyParentWindowPositionChanged(); }

        public void Close()
        {
            if (closed) return;
            closed = true;
            Ready = false;
            IntPtr process = browser == 0 ? IntPtr.Zero : Native.OpenProcess(0x00100001, false, browser);
            CloseRoom();
            if (controller != null) controller.Close();
            controller = null;
            view = null;
            environment = null;
            if (process != IntPtr.Zero)
            {
                Stopwatch w = Stopwatch.StartNew();
                bool slow = WaitForSingleObject(process, 1000) != 0;
                if (slow && TerminateProcess(process, 0)) WaitForSingleObject(process, 500);
                Log.Say("browser: closed after " + w.ElapsedMilliseconds + " ms" + (slow ? ", by force" : ""));
                Native.CloseHandle(process);
            }
            Forget(Folder);
        }

        [DllImport("kernel32.dll")] static extern uint WaitForSingleObject(IntPtr handle, uint ms);
        [DllImport("kernel32.dll")] static extern bool TerminateProcess(IntPtr process, uint code);

        static void Forget(string folder)
        {
            for (int i = 0; i < 10 && Directory.Exists(folder); i++)
            {
                try { Directory.Delete(folder, true); return; }
                catch (IOException) { Thread.Sleep(80); }
                catch (UnauthorizedAccessException) { Thread.Sleep(80); }
            }
        }

        public static void ForgetOld()
        {
            string[] old;
            try { old = Directory.GetDirectories(Path.GetTempPath(), "CatLink-*"); }
            catch (IOException) { return; }
            catch (UnauthorizedAccessException) { return; }
            foreach (string f in old)
                if (Path.GetFileName(f).Length == 20)
                    try { Directory.Delete(f, true); } catch (IOException) { } catch (UnauthorizedAccessException) { }
        }
    }
}
