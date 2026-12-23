using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace CatLink
{
    sealed class Reins
    {
        const int Most = 40;

        readonly object gate = new object();
        readonly List<string> waiting = new List<string>();
        int first = 1, x, y, atX = -1, atY = -1;
        bool dirty, urgent;

        public bool Dirty { get { lock (gate) return dirty; } }
        public bool Urgent { get { lock (gate) return urgent; } }
        public int Waiting { get { lock (gate) return waiting.Count; } }

        public void Slide(int dx, int dy)
        {
            lock (gate)
            {
                x = unchecked(x + dx);
                y = unchecked(y + dy);
                dirty = true;
            }
        }

        public void Point(int px, int py)
        {
            lock (gate)
            {
                if (px == atX && py == atY) return;
                atX = px;
                atY = py;
                dirty = true;
            }
        }

        public void Add(string what)
        {
            lock (gate)
            {
                waiting.Add(what);
                dirty = urgent = true;
            }
        }

        public void Received(int last)
        {
            lock (gate)
            {
                int n = Math.Min(waiting.Count, last - first + 1);
                if (n <= 0) return;
                waiting.RemoveRange(0, n);
                first += n;
            }
        }

        public void Forget()
        {
            lock (gate)
            {
                first += waiting.Count;
                waiting.Clear();
                waiting.Add("0");
                atX = atY = -1;
                dirty = urgent = true;
            }
        }

        public string Compose()
        {
            CultureInfo c = CultureInfo.InvariantCulture;
            lock (gate)
            {
                dirty = urgent = false;
                StringBuilder s = new StringBuilder("i ");
                s.Append(x.ToString(c)).Append(' ').Append(y.ToString(c)).Append(' ').Append(atX.ToString(c)).Append(' ').Append(atY.ToString(c)).Append(' ').Append(first.ToString(c));
                for (int i = 0; i < waiting.Count && i < Most; i++) s.Append(' ').Append(waiting[i]);
                return s.ToString();
            }
        }
    }

    sealed class Grip
    {
        public delegate void Motion(int dx, int dy, int px, int py);

        int x, y, last;
        bool known;

        public int Last { get { return last; } }

        public void Reset()
        {
            known = false;
            last = 0;
        }

        static bool Number(string s, out int n) { return int.TryParse(s, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out n); }

        public bool Take(string[] a, Motion move, Action<string[]> act)
        {
            int nx, ny, px, py, first;
            if (a.Length < 6 || a.Length > 60 || !Number(a[1], out nx) || !Number(a[2], out ny) || !Number(a[3], out px) || !Number(a[4], out py) || !Number(a[5], out first)) return false;
            if (px < -1 || py < -1 || px > 65535 || py > 65535 || first < 1) return false;
            int dx = known ? unchecked(nx - x) : 0, dy = known ? unchecked(ny - y) : 0;
            x = nx;
            y = ny;
            known = true;
            move(Math.Max(-8000, Math.Min(8000, dx)), Math.Max(-8000, Math.Min(8000, dy)), px, py);
            bool acted = false;
            for (int i = 6; i < a.Length; i++)
            {
                int id = first + i - 6;
                if (id <= last) continue;
                last = id;
                acted = true;
                act(a[i].Split(':'));
            }
            if (acted) move(0, 0, px, py);
            return true;
        }
    }
}
