using System;
using System.Diagnostics;
using System.Threading;
using System.Windows.Forms;

namespace CatLink
{
    static class Works
    {
        static Control door;
        static Thread thread;

        public static void Open(ThreadExceptionEventHandler crash)
        {
            using (ManualResetEvent ready = new ManualResetEvent(false))
            {
                thread = new Thread(delegate ()
                {
                    Application.ThreadException += crash;
                    door = new Control();
                    if (door.Handle != IntPtr.Zero) ready.Set();
                    Application.Run();
                    door.Dispose();
                });
                thread.SetApartmentState(ApartmentState.STA);
                thread.Priority = ThreadPriority.AboveNormal;
                thread.IsBackground = true;
                thread.Name = "works";
                thread.Start();
                ready.WaitOne();
            }
        }

        public static void Do(Action act)
        {
            try { door.BeginInvoke(act); }
            catch (InvalidOperationException) { }
        }

        public static void Linger(int ms)
        {
            Stopwatch w = Stopwatch.StartNew();
            while (w.ElapsedMilliseconds < ms)
            {
                Application.DoEvents();
                Thread.Sleep(5);
            }
        }

        public static void Close(Action last, int ms)
        {
            Do(delegate
            {
                try { last(); }
                finally { Application.ExitThread(); }
            });
            thread.Join(ms);
        }
    }
}
