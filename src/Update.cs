using System;
using System.IO;
using System.Net;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Threading;

namespace CatLink
{
    sealed class Newer
    {
        public Version Version;
        public string Hash = "";
        public long Size;
    }

    static class Update
    {
        const string Home = "https://github.com/zenpositive/cat-link/releases/", Name = "Cat-Link.exe";
        public const string Page = Home + "latest";

        static readonly string me = Assembly.GetExecutingAssembly().Location;

        static HttpWebResponse Get(string address)
        {
            ServicePointManager.SecurityProtocol = (SecurityProtocolType)3072;
            HttpWebRequest r = (HttpWebRequest)WebRequest.Create(address);
            r.UserAgent = "Cat Link " + Program.Version;
            r.Timeout = r.ReadWriteTimeout = 15000;
            r.CachePolicy = new System.Net.Cache.RequestCachePolicy(System.Net.Cache.RequestCacheLevel.NoCacheNoStore);
            return (HttpWebResponse)r.GetResponse();
        }

        public static Newer Look()
        {
            string text;
            using (HttpWebResponse r = Get(Home + "latest/download/update.txt"))
            using (StreamReader s = new StreamReader(r.GetResponseStream(), Encoding.UTF8))
            {
                char[] most = new char[2000];
                text = new string(most, 0, s.ReadBlock(most, 0, most.Length));
            }
            Newer n = new Newer();
            foreach (string line in text.Split('\n'))
            {
                string[] p = line.Trim().Split(new char[] { '=' }, 2);
                if (p.Length != 2) continue;
                if (p[0] == "version") Version.TryParse(p[1], out n.Version);
                else if (p[0] == "sha256") n.Hash = p[1].ToLowerInvariant();
                else if (p[0] == "size") long.TryParse(p[1], out n.Size);
            }
            return n.Version != null && n.Hash.Length == 64 && n.Size > 0 && n.Size < 50000000 && n.Version > new Version(Program.Version) ? n : null;
        }

        static void Download(Newer n, string fresh, Action<int> percent)
        {
            using (HttpWebResponse r = Get(Home + "download/v" + n.Version + "/" + Name))
            using (Stream from = r.GetResponseStream())
            using (FileStream to = File.Create(fresh))
            using (SHA256 sum = SHA256.Create())
            {
                byte[] part = new byte[65536];
                long got = 0;
                for (int k; (k = from.Read(part, 0, part.Length)) > 0;)
                {
                    got += k;
                    if (got > n.Size) break;
                    to.Write(part, 0, k);
                    sum.TransformBlock(part, 0, k, null, 0);
                    percent((int)(got * 100 / n.Size));
                }
                sum.TransformFinalBlock(part, 0, 0);
                if (got != n.Size || BitConverter.ToString(sum.Hash).Replace("-", "").ToLowerInvariant() != n.Hash) throw new InvalidDataException("The download was damaged.");
            }
        }

        public static void Fetch(Newer n, Action<int> percent)
        {
            string fresh = me + ".new";
            try { Download(n, fresh, percent); }
            catch (Exception)
            {
                File.Delete(fresh);
                throw;
            }
            File.Delete(me + ".old");
            File.Move(me, me + ".old");
            try { File.Move(fresh, me); }
            catch (IOException)
            {
                File.Move(me + ".old", me);
                throw;
            }
        }

        public static void Restart() { Leash.StartFree(me, "--updated"); }

        public static void Tidy()
        {
            for (int i = 0; i < 20; i++)
            {
                try
                {
                    foreach (string f in Directory.GetFiles(Path.GetDirectoryName(me), "Cat?Link*.exe.*"))
                        if (f.EndsWith(".exe.old", StringComparison.OrdinalIgnoreCase) || f.EndsWith(".exe.new", StringComparison.OrdinalIgnoreCase)) File.Delete(f);
                    return;
                }
                catch (IOException) { Thread.Sleep(250); }
                catch (UnauthorizedAccessException) { Thread.Sleep(250); }
            }
        }
    }
}
