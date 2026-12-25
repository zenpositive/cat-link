using System;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows;

[assembly: AssemblyTitle("Cat Link")]
[assembly: AssemblyProduct("Cat Link")]
[assembly: AssemblyVersion("2.3.0.0")]
[assembly: AssemblyFileVersion("2.3.0.0")]
[assembly: AssemblyInformationalVersion("2.3.0")]
[assembly: DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
[assembly: TargetFramework(".NETFramework,Version=v4.8", FrameworkDisplayName = ".NET Framework 4.8")]

namespace CatLink
{
    static class Program
    {
        public const string Version = "2.3.0";
        public static int ShowMessage;
        static int crashed;

        public static void EndSoon()
        {
            Thread t = new Thread(delegate () { Thread.Sleep(4000); Leash.EndEverything(); Environment.Exit(0); });
            t.IsBackground = true;
            t.Start();
        }

        [STAThread]
        static int Main(string[] args)
        {
            bool first;
            Native.PreferWindows();
            if (args.Length > 0 && args[0] == "--crashed")
            {
                Native.MessageBoxW(IntPtr.Zero, "Cat Link ran into a problem and closed. The reason is in \u201CCat Link error.txt\u201D, next to the app.", "Cat Link", 0x10040);
                return 1;
            }
            if (Renamed(args)) return 0;
            using (Mutex one = new Mutex(true, "Cat Link single window", out first))
            {
                ShowMessage = (int)Native.RegisterWindowMessageW("Cat Link show");
                if (!first && args.Length > 0 && args[0] == "--updated")
                    try { first = one.WaitOne(12000); } catch (AbandonedMutexException) { first = true; }
                if (!first)
                {
                    Native.PostMessageW(new IntPtr(0xFFFF), (uint)ShowMessage, IntPtr.Zero, IntPtr.Zero);
                    return 0;
                }
                System.Windows.Forms.Application.SetUnhandledExceptionMode(System.Windows.Forms.UnhandledExceptionMode.CatchException);
                AppDomain.CurrentDomain.UnhandledException += delegate (object sender, UnhandledExceptionEventArgs e) { Crash(e.ExceptionObject as Exception); };
                if (!Leash.Hold())
                {
                    Native.MessageBoxW(IntPtr.Zero, "Windows wouldn\u2019t let Cat Link guarantee a clean shutdown, so it didn\u2019t start. Restart the PC and try again.", "Cat Link", 0x10040);
                    return 1;
                }
                Log.Begin("Cat Link " + Version + ", Windows " + Environment.OSVersion.Version);
                Native.StayFast();
                Engine.ForgetOld();
                if (!Settings.Load().Plays) Targets.Begin();
                ThreadPool.QueueUserWorkItem(delegate { Update.Tidy(); });
                Works.Open(delegate (object sender, ThreadExceptionEventArgs e) { Crash(e.Exception); });
                Motion.Pace(Native.Rate(Native.MonitorFromWindow(IntPtr.Zero, 1)));
                Application app = new Application();
                app.DispatcherUnhandledException += delegate (object sender, System.Windows.Threading.DispatcherUnhandledExceptionEventArgs e) { Crash(e.Exception); };
                app.Run(new MainWindow());
                GC.KeepAlive(one);
            }
            Leash.EndEverything();
            return 0;
        }

        static bool Renamed(string[] args)
        {
            string me = Assembly.GetExecutingAssembly().Location, right = Note("Cat Link.exe");
            if (!Regex.IsMatch(Path.GetFileName(me), @"^Cat[-.]Link( ?\(\d+\))?\.exe$", RegexOptions.IgnoreCase) || File.Exists(right)) return false;
            try { File.Move(me, right); }
            catch (IOException) { return false; }
            catch (UnauthorizedAccessException) { return false; }
            try
            {
                Leash.StartFree(right, string.Join(" ", args));
                return true;
            }
            catch (System.ComponentModel.Win32Exception)
            {
                File.Move(right, me);
                return false;
            }
        }

        static string Note(string name) { return Path.Combine(AppDomain.CurrentDomain.BaseDirectory, name); }

        public static bool CrashedBefore()
        {
            string fresh = Note("Cat Link error.txt"), seen = Note("Cat Link last error.txt");
            try
            {
                if (!File.Exists(fresh)) return false;
                File.Delete(seen);
                File.Move(fresh, seen);
                return true;
            }
            catch (IOException) { return false; }
            catch (UnauthorizedAccessException) { return false; }
        }

        static void Crash(Exception e)
        {
            if (Interlocked.Exchange(ref crashed, 1) != 0) return;
            Log.Say("crash: " + e);
            try { File.WriteAllText(Note("Cat Link error.txt"), DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + "\r\n" + e); }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
            try { Leash.StartFree(Assembly.GetExecutingAssembly().Location, "--crashed"); }
            catch (System.ComponentModel.Win32Exception) { }
            Leash.EndEverything();
            Environment.FailFast("Cat Link stopped", e);
        }
    }
}
