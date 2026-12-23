using System;
using System.IO;
using System.Text;
using System.Threading;

namespace CatLink
{
    static class Log
    {
        const int Older = 60000, Most = 8000;
        const string Mark = "======== ";
        static readonly object gate = new object(), disk = new object();
        static readonly string file = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Cat Link log.txt");
        static readonly StringBuilder fresh = new StringBuilder();
        static readonly AutoResetEvent some = new AutoResetEvent(false);
        static int lines;

        public static void Begin(string title)
        {
            try
            {
                string old = File.Exists(file) ? File.ReadAllText(file, Encoding.UTF8).TrimEnd() : "";
                if (old.Length > Older)
                {
                    int cut = old.IndexOf("\n" + Mark, old.Length - Older, StringComparison.Ordinal);
                    old = cut < 0 ? "" : old.Substring(cut + 1);
                }
                File.WriteAllText(file, (old.Length == 0 ? "" : old + "\r\n\r\n") + Mark + title + ", " + DateTime.Now.ToString("yyyy-MM-dd HH:mm") + "\r\n", Encoding.UTF8);
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
            Thread t = new Thread(delegate ()
            {
                while (true)
                {
                    some.WaitOne();
                    Thread.Sleep(100);
                    Flush();
                }
            });
            t.IsBackground = true;
            t.Priority = ThreadPriority.BelowNormal;
            t.Name = "log";
            t.Start();
        }

        public static string Plain(string s, int most)
        {
            char[] c = (s.Length > most ? s.Substring(0, most) : s).ToCharArray();
            for (int i = 0; i < c.Length; i++) if (c[i] < ' ' || c[i] > '~') c[i] = ' ';
            return new string(c);
        }

        public static void Say(string what)
        {
            string line = DateTime.Now.ToString("HH:mm:ss.fff") + "  " + what.Replace("\n", "\r\n              ") + "\r\n";
            lock (gate)
            {
                if (++lines > Most) return;
                fresh.Append(line);
            }
            some.Set();
        }

        public static void Flush()
        {
            lock (disk)
            {
                string now;
                lock (gate)
                {
                    now = fresh.ToString();
                    fresh.Length = 0;
                }
                if (now.Length == 0) return;
                try { File.AppendAllText(file, now, Encoding.UTF8); }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
            }
        }
    }
}
