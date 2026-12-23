using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace CatLink
{
    sealed class Settings
    {
        public string LastPath = "", Name = "";
        public bool Keyboard = true, Mouse = true, Controller = true, Plays;
        public int Lines = 1080, Fps = 60, Picture;
        readonly Dictionary<string, Dictionary<string, string>> pads = new Dictionary<string, Dictionary<string, string>>(StringComparer.OrdinalIgnoreCase);

        static string FilePath { get { return Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Cat Link.settings.txt"); } }

        public static Settings Load()
        {
            Settings s = new Settings();
            string[] lines;
            try { lines = File.ReadAllLines(FilePath, Encoding.UTF8); }
            catch (IOException) { return s; }
            catch (UnauthorizedAccessException) { return s; }
            foreach (string line in lines)
            {
                int cut = line.IndexOf('=');
                if (cut <= 0) continue;
                string key = line.Substring(0, cut), value = line.Substring(cut + 1);
                switch (key)
                {
                    case "program": s.LastPath = value; break;
                    case "name": s.Name = Codec.Clean(value, 24); break;
                    case "side": s.Plays = value == "play"; break;
                    case "keyboard": s.Keyboard = value != "off"; break;
                    case "mouse": s.Mouse = value != "off"; break;
                    case "controller": s.Controller = value != "off"; break;
                    case "picture": s.Lines = value == "720" ? 720 : value == "1440" ? 1440 : value == "2160" ? 2160 : 1080; break;
                    case "frames": s.Fps = value == "30" ? 30 : value == "120" ? 120 : value == "unlimited" ? 0 : 60; break;
                    case "picture mode": int.TryParse(value, out s.Picture); break;
                    default:
                        int bar = value.LastIndexOf('|');
                        if (bar <= 0 || !key.StartsWith("pad ", StringComparison.Ordinal)) break;
                        string control = key.Substring(4), code = value.Substring(bar + 1);
                        if (Array.IndexOf(KeyMap.PadControls, control) >= 0 && (code.Length == 0 || KeyMap.Known(code))) s.PadFor(value.Substring(0, bar))[control] = code;
                        break;
                }
            }
            return s;
        }

        public Dictionary<string, string> PadFor(string exe)
        {
            Dictionary<string, string> m;
            if (!pads.TryGetValue(exe, out m)) pads[exe] = m = KeyMap.DefaultPad();
            return m;
        }

        public void Save()
        {
            List<string> lines = new List<string>
            {
                "program=" + LastPath, "name=" + Name, "side=" + (Plays ? "play" : "share"), "picture=" + Lines, "frames=" + (Fps == 0 ? "unlimited" : Fps.ToString()), "picture mode=" + Picture,
                "keyboard=" + (Keyboard ? "on" : "off"), "mouse=" + (Mouse ? "on" : "off"), "controller=" + (Controller ? "on" : "off")
            };
            Dictionary<string, string> plain = KeyMap.DefaultPad();
            foreach (KeyValuePair<string, Dictionary<string, string>> p in pads)
                foreach (string c in KeyMap.PadControls)
                {
                    string now, normal;
                    p.Value.TryGetValue(c, out now);
                    plain.TryGetValue(c, out normal);
                    if ((now ?? "") != (normal ?? "")) lines.Add("pad " + c + "=" + p.Key + "|" + now);
                }
            try { File.WriteAllLines(FilePath, lines.ToArray(), new UTF8Encoding(false)); }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }
    }
}
