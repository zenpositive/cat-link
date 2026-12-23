using System;
using System.Collections.Generic;

namespace CatLink
{
    static class KeyMap
    {
        static readonly Dictionary<string, int> scans = new Dictionary<string, int>(StringComparer.Ordinal), wider = new Dictionary<string, int>(StringComparer.Ordinal);
        static readonly Dictionary<string, string> names = new Dictionary<string, string>(StringComparer.Ordinal);
        static readonly Dictionary<int, string> byScan = new Dictionary<int, string>(), wideByScan = new Dictionary<int, string>();

        static KeyMap()
        {
            Row("Digit", "1234567890", 0x02);
            Row("Key", "QWERTYUIOP", 0x10);
            Row("Key", "ASDFGHJKL", 0x1E);
            Row("Key", "ZXCVBNM", 0x2C);
            for (int i = 1; i <= 10; i++) Add("F" + i, 0x3A + i, "F" + i);
            Add("F11", 0x57, "F11");
            Add("F12", 0x58, "F12");
            Add("Escape", 0x01, "Esc");
            Add("Minus", 0x0C, "-");
            Add("Equal", 0x0D, "=");
            Add("Backspace", 0x0E, "Backspace");
            Add("Tab", 0x0F, "Tab");
            Add("BracketLeft", 0x1A, "[");
            Add("BracketRight", 0x1B, "]");
            Add("Enter", 0x1C, "Enter");
            Add("ControlLeft", 0x1D, "Left Ctrl");
            Add("Semicolon", 0x27, ";");
            Add("Quote", 0x28, "'");
            Add("Backquote", 0x29, "`");
            Add("ShiftLeft", 0x2A, "Left Shift");
            Add("Backslash", 0x2B, "\\");
            Add("Comma", 0x33, ",");
            Add("Period", 0x34, ".");
            Add("Slash", 0x35, "/");
            Add("ShiftRight", 0x36, "Right Shift");
            Add("NumpadMultiply", 0x37, "Num *");
            Add("AltLeft", 0x38, "Left Alt");
            Add("Space", 0x39, "Space");
            Add("Numpad7", 0x47, "Num 7");
            Add("Numpad8", 0x48, "Num 8");
            Add("Numpad9", 0x49, "Num 9");
            Add("NumpadSubtract", 0x4A, "Num -");
            Add("Numpad4", 0x4B, "Num 4");
            Add("Numpad5", 0x4C, "Num 5");
            Add("Numpad6", 0x4D, "Num 6");
            Add("NumpadAdd", 0x4E, "Num +");
            Add("Numpad1", 0x4F, "Num 1");
            Add("Numpad2", 0x50, "Num 2");
            Add("Numpad3", 0x51, "Num 3");
            Add("Numpad0", 0x52, "Num 0");
            Add("NumpadDecimal", 0x53, "Num .");
            Add("IntlBackslash", 0x56, "<");
            Add("NumpadEnter", 0x11C, "Num Enter");
            Add("ControlRight", 0x11D, "Right Ctrl");
            Add("NumpadDivide", 0x135, "Num /");
            Add("AltRight", 0x138, "Right Alt");
            Add("Home", 0x147, "Home");
            Add("ArrowUp", 0x148, "Up");
            Add("PageUp", 0x149, "Page Up");
            Add("ArrowLeft", 0x14B, "Left");
            Add("ArrowRight", 0x14D, "Right");
            Add("End", 0x14F, "End");
            Add("ArrowDown", 0x150, "Down");
            Add("PageDown", 0x151, "Page Down");
            Add("Insert", 0x152, "Insert");
            Add("Delete", 0x153, "Delete");
            wider["MetaLeft"] = 0x15B;
            wider["MetaRight"] = 0x15C;
            wider["ContextMenu"] = 0x15D;
            wider["CapsLock"] = 0x3A;
            wider["PrintScreen"] = 0x137;
            wider["ScrollLock"] = 0x46;
            foreach (KeyValuePair<string, int> w in wider) wideByScan[w.Value] = w.Key;
            names["Mouse0"] = "Left click";
            names["Mouse1"] = "Middle click";
            names["Mouse2"] = "Right click";
        }

        static void Row(string prefix, string letters, int first)
        {
            for (int i = 0; i < letters.Length; i++) Add(prefix + letters[i], first + i, letters[i].ToString());
        }

        static void Add(string code, int scan, string name)
        {
            scans[code] = scan;
            names[code] = name;
            byScan[scan] = code;
        }

        public static bool Scan(string code, bool whole, out int scan) { return scans.TryGetValue(code, out scan) || (whole && wider.TryGetValue(code, out scan)); }

        public static bool Known(string code) { return names.ContainsKey(code); }

        public static string Name(string code)
        {
            string n;
            return code != null && names.TryGetValue(code, out n) ? n : "Nothing";
        }

        public static string FromScan(int scan, bool whole)
        {
            string c;
            return byScan.TryGetValue(scan, out c) || (whole && wideByScan.TryGetValue(scan, out c)) ? c : null;
        }

        static bool Function(string code) { return code[0] == 'F' && code.Length <= 3 && char.IsDigit(code[1]); }

        static bool Modifier(string code)
        {
            return code.StartsWith("Shift", StringComparison.Ordinal) || code.StartsWith("Control", StringComparison.Ordinal) || code.StartsWith("Alt", StringComparison.Ordinal);
        }

        public static bool Reserved(string code, bool alt, bool ctrl, bool shift, bool win)
        {
            if (win) return true;
            if (Modifier(code)) return false;
            if (alt && ctrl) return true;
            if (alt) return Function(code) || code == "Tab" || code == "Escape" || code == "Space" || code == "Backquote" || code == "KeyZ" || code == "KeyR";
            if (ctrl) return code == "Escape" || code == "Tab" || (shift && Function(code));
            if (shift) return code == "Tab" || code == "Backquote" || Function(code);
            return false;
        }

        public static readonly string[] PadControls = { "Up", "Down", "Left", "Right", "LSUp", "LSDown", "LSLeft", "LSRight", "A", "B", "X", "Y", "LB", "RB", "LT", "RT", "Back", "Start", "LS", "RS", "RSUp", "RSDown", "RSLeft", "RSRight" };

        public static string PadName(string control)
        {
            switch (control)
            {
                case "Up": return "D-pad up";
                case "Down": return "D-pad down";
                case "Left": return "D-pad left";
                case "Right": return "D-pad right";
                case "LSUp": return "Left stick up";
                case "LSDown": return "Left stick down";
                case "LSLeft": return "Left stick left";
                case "LSRight": return "Left stick right";
                case "RSUp": return "Right stick up";
                case "RSDown": return "Right stick down";
                case "RSLeft": return "Right stick left";
                case "RSRight": return "Right stick right";
                case "LS": return "Left stick press";
                case "RS": return "Right stick press";
                case "LB": return "Left bumper";
                case "RB": return "Right bumper";
                case "LT": return "Left trigger";
                case "RT": return "Right trigger";
                default: return control;
            }
        }

        public static Dictionary<string, string> DefaultPad()
        {
            Dictionary<string, string> m = new Dictionary<string, string>(StringComparer.Ordinal);
            m["Up"] = m["LSUp"] = "ArrowUp";
            m["Down"] = m["LSDown"] = "ArrowDown";
            m["Left"] = m["LSLeft"] = "ArrowLeft";
            m["Right"] = m["LSRight"] = "ArrowRight";
            m["A"] = "KeyZ";
            m["X"] = "KeyX";
            m["B"] = "KeyA";
            m["Y"] = "KeyD";
            m["RT"] = "KeyC";
            m["LT"] = "KeyS";
            m["RB"] = "KeyF";
            m["LB"] = "Tab";
            m["Back"] = "KeyI";
            m["Start"] = "Escape";
            return m;
        }
    }
}
