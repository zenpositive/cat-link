using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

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

    sealed class Recorder
    {
        const int Before = 8, After = 6, Full = 300, PerMinute = 15;

        readonly Queue<KeyValuePair<DateTime, string>> past = new Queue<KeyValuePair<DateTime, string>>();
        readonly List<string> names = new List<string>();
        readonly Dictionary<string, double[]> seen = new Dictionary<string, double[]>();
        int after, spare = Full;

        public void Odd() { after = After; }

        public void Count(string name, double value)
        {
            double[] v;
            if (!seen.TryGetValue(name, out v))
            {
                names.Add(name);
                seen[name] = v = new double[] { 0, 0, value, value };
            }
            v[0]++;
            v[1] += value;
            v[2] = Math.Min(v[2], value);
            v[3] = Math.Max(v[3], value);
        }

        public void Second(string line, bool odd)
        {
            past.Enqueue(new KeyValuePair<DateTime, string>(DateTime.Now, line));
            if (odd) after = After;
            else if (after > 0) after--;
            if (after > 0)
                while (past.Count > 0 && spare > 0 && Log.Roomy)
                {
                    KeyValuePair<DateTime, string> p = past.Dequeue();
                    spare--;
                    Log.Say(p.Key, "second: " + p.Value);
                }
            while (past.Count > Before) past.Dequeue();
        }

        public string Minute()
        {
            StringBuilder s = new StringBuilder();
            foreach (string name in names)
            {
                double[] v = seen[name];
                s.Append(s.Length == 0 ? "" : ", ").Append(name).Append(' ').Append(Short(v[1] / v[0]));
                if (v[3] - v[2] > 0.05) s.Append(" (").Append(Short(v[2])).Append(" to ").Append(Short(v[3])).Append(')');
            }
            names.Clear();
            seen.Clear();
            spare = Math.Min(Full, spare + PerMinute);
            return s.ToString();
        }

        static string Short(double n) { return n.ToString(Math.Abs(n) < 20 ? "0.#" : "0", CultureInfo.InvariantCulture); }
    }
}
