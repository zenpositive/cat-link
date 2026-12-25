using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Microsoft.Win32;

namespace CatLink
{
    enum Verdict { Fine, Careful, Blocked }

    sealed class Target
    {
        public IntPtr Window;
        public uint Process;
        public string Title, Path, Program, Note;
        public Verdict Verdict;
        public ImageSource Icon, Shot;
        public bool Whole;
        public string File { get { return Whole ? "whole PC" : System.IO.Path.GetFileName(Path); } }
        public string Named { get { return Whole ? "your whole PC" : Program; } }

        public static Target Pc(IntPtr window)
        {
            Target t = new Target();
            t.Whole = true;
            t.Window = window;
            t.Process = (uint)System.Diagnostics.Process.GetCurrentProcess().Id;
            t.Program = "This whole PC";
            t.Title = "They see this screen and can use everything on it";
            t.Path = "";
            t.Verdict = Verdict.Careful;
            return t;
        }
    }

    static class Targets
    {
        static readonly HashSet<string> terminals = Set("cmd conhost openconsole windowsterminal wt powershell pwsh powershell_ise wsl wslhost bash mintty git-bash putty kitty alacritty wezterm wezterm-gui hyper tabby conemu conemu64 cmder mobaxterm securecrt termius winscp warp");
        static readonly HashSet<string> files = Set("explorer totalcmd totalcmd64 doublecmd freecommander dopus xplorer2_64 onecommander files everything winrar 7zfm winzip64");
        static readonly HashSet<string> system = Set("regedit mmc taskmgr procexp procexp64 processhacker systeminformer systemsettings control msconfig perfmon resmon eventvwr services gpedit devmgmt diskpart autoruns autoruns64 consent logonui lockapp taskschd rundll32 mshta wscript cscript msiexec setup installer");
        static readonly HashSet<string> remote = Set("mstsc msrdc anydesk teamviewer rustdesk parsec parsecd vncviewer tvnviewer nomachine nxplayer splashtop dwagent chrome-remote-desktop quickassist virtualbox virtualboxvm vmware vmplayer vmconnect");
        static readonly HashSet<string> secrets = Set("1password bitwarden keepass keepassxc dashlane lastpass nordpass protonpass enpass roboform authy exodus electrum ledger trezor atomicwallet bitcoin-qt wasabi sparrow");
        static readonly HashSet<string> agents = Set("claude mingent codex cursor windsurf chatgpt copilot");
        static readonly HashSet<string> browsers = Set("chrome msedge firefox brave opera opera_gx vivaldi arc zen librewolf waterfox thorium chromium tor duckduckgo iexplore mullvadbrowser floorp palemoon seamonkey");
        static readonly HashSet<string> editors = Set("code code-insiders devenv idea64 pycharm64 webstorm64 rider64 clion64 goland64 studio64 sublime_text atom zed notepad++ eclipse arduino");
        static readonly HashSet<string> papers = Set("winword excel powerpnt onenote msaccess visio winproj mspub soffice swriter scalc simpress libreoffice wps et wpp acrobat acrord32 foxitpdfreader foxitphantompdf sumatrapdf notepad wordpad obsidian notion evernote onenoteim logseq typora joplin");
        static readonly HashSet<string> makers = Set("obs64 obs32 streamlabs photoshop illustrator afterfx premiere lightroom gimp blender krita inkscape unity unityhub unrealeditor ue4editor godot robloxstudiobeta rstudio matlab spyder jupyterlab audacity resolve vlc mpc-hc64 mpv qbittorrent utorrent transmission-qt filezilla winmerge onedrive dropbox googledrivefs");
        static readonly HashSet<string> social = Set("steam steamwebhelper epicgameslauncher battle.net origin eadesktop galaxyclient ubisoftconnect upc playnite discord telegram whatsapp signal slack teams ms-teams outlook olk thunderbird skype zoom messenger winstore.app wechat viber line element-desktop slack zalo threema gmail proton-mail");
        static readonly Dictionary<string, ImageSource> icons = new Dictionary<string, ImageSource>(StringComparer.OrdinalIgnoreCase);
        static readonly Dictionary<string, string> programs = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        static HashSet<string> Set(string words) { return new HashSet<string>(words.Split(' '), StringComparer.OrdinalIgnoreCase); }

        static HashSet<string> registered;

        static bool IsBrowser(string file)
        {
            if (registered == null)
            {
                registered = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                foreach (RegistryKey root in new RegistryKey[] { Registry.CurrentUser, Registry.LocalMachine })
                    using (RegistryKey list = root.OpenSubKey(@"Software\Clients\StartMenuInternet"))
                    {
                        if (list == null) continue;
                        foreach (string client in list.GetSubKeyNames())
                            using (RegistryKey c = list.OpenSubKey(client + @"\shell\open\command"))
                            {
                                string command = c == null ? null : c.GetValue(null) as string;
                                if (!string.IsNullOrEmpty(command)) registered.Add(command.Trim().Trim('"'));
                            }
                    }
            }
            return registered.Contains(file);
        }

        public static Verdict Judge(string file, string windowClass, out string note)
        {
            string name = Path.GetFileNameWithoutExtension(file ?? "");
            note = null;
            if (name.Length == 0) { note = "Windows won\u2019t say which program this is"; return Verdict.Blocked; }
            if (terminals.Contains(name) || windowClass == "ConsoleWindowClass" || windowClass == "CASCADIA_HOSTING_WINDOW_CLASS" || windowClass == "PseudoConsoleWindow" || windowClass == "mintty") { note = "Blocked. A terminal can run anything on your PC"; return Verdict.Blocked; }
            if (files.Contains(name)) { note = "Blocked. It opens every file on your PC"; return Verdict.Blocked; }
            if (system.Contains(name)) { note = "Blocked. It can change Windows itself"; return Verdict.Blocked; }
            if (remote.Contains(name)) { note = "Blocked. It controls another PC"; return Verdict.Blocked; }
            if (secrets.Contains(name)) { note = "Blocked. It holds passwords or money"; return Verdict.Blocked; }
            if (agents.Contains(name)) { note = "Blocked. An AI agent can run anything on your PC"; return Verdict.Blocked; }
            if (browsers.Contains(name) || IsBrowser(file)) { note = "They could use every account you\u2019re signed in to"; return Verdict.Careful; }
            if (editors.Contains(name)) { note = "They could open files and run code from it"; return Verdict.Careful; }
            if (papers.Contains(name) || makers.Contains(name)) { note = "They could open your files with it"; return Verdict.Careful; }
            if (social.Contains(name)) { note = "They could message and buy as you"; return Verdict.Careful; }
            return Verdict.Fine;
        }

        sealed class Shot
        {
            public ImageSource Picture;
            public int Age;
        }

        static readonly Dictionary<IntPtr, Shot> shots = new Dictionary<IntPtr, Shot>();
        const int ShotWide = 248, ShotHigh = 140, ShotsMs = 250;

        static void Picture(List<Target> list)
        {
            HashSet<IntPtr> here = new HashSet<IntPtr>();
            Stopwatch clock = Stopwatch.StartNew();
            byte[] film = null;
            using (Camera camera = new Camera())
                foreach (Target t in list)
                {
                    here.Add(t.Window);
                    if (t.Verdict == Verdict.Blocked) continue;
                    Shot s;
                    if (!shots.TryGetValue(t.Window, out s)) shots[t.Window] = s = new Shot();
                    if (s.Age % 5 != 0) s.Age++;
                    else if (clock.ElapsedMilliseconds < ShotsMs)
                    {
                        s.Age++;
                        bool black;
                        if (camera.Take(t.Window, t.Whole, ShotWide, ShotHigh, ref film, out black) && !black)
                        {
                            BitmapSource b = BitmapSource.Create(ShotWide, ShotHigh, 96, 96, PixelFormats.Bgr32, null, film, ShotWide * 4);
                            b.Freeze();
                            s.Picture = b;
                        }
                    }
                    t.Shot = s.Picture;
                }
            foreach (IntPtr old in new List<IntPtr>(shots.Keys)) if (!here.Contains(old)) shots.Remove(old);
        }

        static Task<List<Target>> early;

        public static void Begin() { early = Task.Factory.StartNew<List<Target>>(delegate { return Open(IntPtr.Zero); }); }

        public static Task<List<Target>> Look(IntPtr home)
        {
            Task<List<Target>> t = early;
            early = null;
            return t ?? Task.Factory.StartNew<List<Target>>(delegate { return Open(home); });
        }

        static List<Target> Open(IntPtr home)
        {
            List<Target> list = new List<Target>();
            uint mine = (uint)System.Diagnostics.Process.GetCurrentProcess().Id;
            Native.EnumWindows(delegate (IntPtr w, IntPtr state)
            {
                Target t = Read(w, mine);
                if (t != null) list.Add(t);
                return true;
            }, IntPtr.Zero);
            list.Add(Target.Pc(home));
            lock (shots) Picture(list);
            return list;
        }

        static Target Read(IntPtr w, uint mine)
        {
            if (!Native.IsWindowVisible(w) || Native.GetWindow(w, 4) != IntPtr.Zero) return null;
            long style = Native.Style(w, -20);
            if ((style & 0x80) != 0 && (style & 0x40000) == 0) return null;
            int cloaked;
            if (Native.DwmGetWindowAttribute(w, 14, out cloaked, 4) == 0 && cloaked != 0) return null;
            string title = Native.Title(w);
            if (title.Length == 0) return null;
            uint process;
            Native.GetWindowThreadProcessId(w, out process);
            if (process == 0 || process == mine) return null;
            string kind = Native.Class(w);
            if (kind == "Progman" || kind == "WorkerW" || kind == "Shell_TrayWnd") return null;
            if (!Native.IsIconic(w))
            {
                Native.Rect r = Native.Frame(w);
                if (r.Width < 160 || r.Height < 120) return null;
            }
            string path = Native.PathOf(process);
            if (kind == "ApplicationFrameWindow")
            {
                uint inner = 0;
                Native.EnumChildWindows(w, delegate (IntPtr c, IntPtr state)
                {
                    uint p;
                    Native.GetWindowThreadProcessId(c, out p);
                    if (p != process && Native.Class(c) == "Windows.UI.Core.CoreWindow") inner = p;
                    return inner == 0;
                }, IntPtr.Zero);
                if (inner == 0) return null;
                path = Native.PathOf(inner);
            }
            Target t = new Target();
            t.Window = w;
            t.Process = process;
            t.Title = title;
            t.Path = path;
            t.Verdict = Judge(path, kind, out t.Note);
            if (t.Verdict != Verdict.Blocked && Native.OutOfReach(process))
            {
                t.Verdict = Verdict.Blocked;
                t.Note = "Blocked. It runs as administrator, so Windows won\u2019t pass keys to it";
            }
            t.Program = ProgramName(path, title);
            t.Icon = IconOf(path);
            return t;
        }

        static string ProgramName(string path, string title)
        {
            string name;
            if (path.Length == 0) return "Unknown program";
            lock (programs) if (programs.TryGetValue(path, out name)) return name;
            try { name = FileVersionInfo.GetVersionInfo(path).FileDescription; } catch (FileNotFoundException) { }
            name = (name ?? "").Trim();
            if (name.Length == 0) name = title.Length <= 32 ? title : Path.GetFileNameWithoutExtension(path);
            lock (programs) programs[path] = name;
            return name;
        }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        struct FileInfoW
        {
            public IntPtr Icon;
            public int Index;
            public uint Attributes;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)] public string Name;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 80)] public string Type;
        }
        [DllImport("shell32.dll", CharSet = CharSet.Unicode)] static extern IntPtr SHGetFileInfoW(string path, uint attributes, ref FileInfoW info, int size, uint flags);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern uint PrivateExtractIconsW(string path, int first, int width, int height, IntPtr[] icons, int[] ids, uint count, uint flags);

        static ImageSource IconOf(string path)
        {
            ImageSource made;
            lock (icons) if (icons.TryGetValue(path, out made)) return made;
            IntPtr[] found = new IntPtr[1];
            if (path.Length > 0 && (PrivateExtractIconsW(path, 0, 64, 64, found, new int[1], 1, 0) != 1 || found[0] == IntPtr.Zero))
            {
                FileInfoW f = new FileInfoW();
                if (SHGetFileInfoW(path, 0, ref f, Marshal.SizeOf(typeof(FileInfoW)), 0x100) != IntPtr.Zero) found[0] = f.Icon;
            }
            if (found[0] != IntPtr.Zero)
            {
                try
                {
                    made = Imaging.CreateBitmapSourceFromHIcon(found[0], Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions());
                    made.Freeze();
                }
                catch (ArgumentException) { made = null; }
                catch (COMException) { made = null; }
                finally { Native.DestroyIcon(found[0]); }
            }
            lock (icons) icons[path] = made;
            return made;
        }
    }
}
