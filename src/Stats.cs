using System.Collections.Generic;
using System.Globalization;

namespace CatLink
{
    static class Stats
    {
        public static Dictionary<string, string> Read(string[] parts)
        {
            Dictionary<string, string> d = new Dictionary<string, string>();
            foreach (string p in parts)
            {
                int cut = p.IndexOf('=');
                if (cut > 0) d[Log.Plain(p.Substring(0, cut), 20)] = Log.Plain(p.Substring(cut + 1), 80);
            }
            return d;
        }

        public static string Text(Dictionary<string, string> d, string key)
        {
            string s;
            return d != null && d.TryGetValue(key, out s) && s.Length > 0 ? s : "?";
        }

        public static double Number(Dictionary<string, string> d, string key)
        {
            string s;
            double n;
            return d != null && d.TryGetValue(key, out s) && double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out n) ? n : 0;
        }
    }
}
