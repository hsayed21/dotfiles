// Drives Windows apps on a separate, never-displayed desktop. Input is posted to windows, so the real mouse and keyboard are untouched.
// Compiled on first use by hd.ps1 with the .NET Framework compiler (C# 5).
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Automation;

class HiddenDesktop
{
    delegate bool EnumProc(IntPtr h, IntPtr l);
    [StructLayout(LayoutKind.Sequential)] struct RECT { public int L, T, R, B; }
    [StructLayout(LayoutKind.Sequential)] struct POINT { public int X, Y; }
    [StructLayout(LayoutKind.Sequential)] struct GUITHREADINFO { public int cb, flags; public IntPtr active, focus, capture, menu, move, caret; public RECT rc; }
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)] struct STARTUPINFO { public int cb; public string r, desktop, title; public int x, y, w, h, cx, cy, fill, flags; public short show, r2; public IntPtr r3, i, o, e; }
    [StructLayout(LayoutKind.Sequential)] struct PROCESS_INFORMATION { public IntPtr process, thread; public int pid, tid; }

    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)] static extern IntPtr CreateDesktop(string n, IntPtr a, IntPtr b, int f, uint access, IntPtr s);
    [DllImport("user32.dll", SetLastError = true)] static extern bool SetThreadDesktop(IntPtr d);
    [DllImport("user32.dll")] static extern bool EnumDesktopWindows(IntPtr d, EnumProc e, IntPtr l);
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
    [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr h);
    [DllImport("user32.dll")] static extern bool IsWindowEnabled(IntPtr h);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetWindowText(IntPtr h, StringBuilder s, int n);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetClassName(IntPtr h, StringBuilder s, int n);
    [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr h, out RECT r);
    [DllImport("user32.dll")] static extern bool PrintWindow(IntPtr h, IntPtr dc, uint f);
    [DllImport("user32.dll")] static extern bool SetProcessDPIAware();
    [DllImport("user32.dll")] static extern bool ScreenToClient(IntPtr h, ref POINT p);
    [DllImport("user32.dll")] static extern IntPtr ChildWindowFromPointEx(IntPtr h, POINT p, uint f);
    [DllImport("user32.dll", EntryPoint = "PostMessageW", SetLastError = true)] static extern bool PostMessage(IntPtr h, uint m, IntPtr w, IntPtr l);
    [DllImport("user32.dll")] static extern bool GetGUIThreadInfo(uint tid, ref GUITHREADINFO i);
    [DllImport("user32.dll")] static extern bool AttachThreadInput(uint a, uint b, bool attach);
    [DllImport("user32.dll")] static extern bool GetKeyboardState(byte[] s);
    [DllImport("user32.dll")] static extern bool SetKeyboardState(byte[] s);
    [DllImport("user32.dll")] static extern uint MapVirtualKey(uint c, uint t);
    [DllImport("user32.dll")] static extern IntPtr SetFocus(IntPtr h);
    [DllImport("kernel32.dll")] static extern uint GetCurrentThreadId();
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)] static extern bool CreateProcess(string app, StringBuilder cmd, IntPtr a, IntPtr b, bool inherit, uint f, IntPtr env, string dir, ref STARTUPINFO s, out PROCESS_INFORMATION p);

    static IntPtr desk;
    static string deskName, outDir;
    static int exitCode;

    class Fail : Exception { public Fail(string m) : base(m) { } }

    static string PidFile { get { return Path.Combine(outDir, "started.txt"); } }

    static List<IntPtr> Windows()
    {
        var r = new List<IntPtr>();
        EnumDesktopWindows(desk, (h, l) =>
        {
            RECT q; GetWindowRect(h, out q);
            if (IsWindowVisible(h) && q.R - q.L > 5 && q.B - q.T > 5) r.Add(h);
            return true;
        }, IntPtr.Zero);
        return r; // front to back
    }

    static string Text(IntPtr h) { var s = new StringBuilder(300); GetWindowText(h, s, 300); return s.ToString(); }
    static string Class(IntPtr h) { var s = new StringBuilder(200); GetClassName(h, s, 200); return s.ToString(); }
    static RECT Rect(IntPtr h) { RECT r; GetWindowRect(h, out r); return r; }

    static IntPtr picked;
    // The window commands act on: the one chosen with "use", else the front enabled window wider than 100 px.
    static IntPtr Target()
    {
        var all = Windows();
        if (picked != IntPtr.Zero && all.Contains(picked)) return picked;
        picked = IntPtr.Zero;
        foreach (var h in all) { var r = Rect(h); if (IsWindowEnabled(h) && r.R - r.L > 100) return h; }
        throw new Fail("no usable window on the hidden desktop");
    }

    static void List()
    {
        int i = 0;
        foreach (var h in Windows())
        {
            uint pid; GetWindowThreadProcessId(h, out pid); var r = Rect(h);
            Console.WriteLine("[{0}] {1}x{2} enabled={3} pid={4} class={5} '{6}'", i++, r.R - r.L, r.B - r.T, IsWindowEnabled(h), pid, Class(h), Text(h));
        }
        if (i == 0) Console.WriteLine("no windows");
    }

    static bool OneColour(Bitmap b)
    {
        int first = b.GetPixel(b.Width / 2, b.Height / 2).ToArgb();
        for (int x = 0; x < b.Width; x += Math.Max(1, b.Width / 40))
            for (int y = 0; y < b.Height; y += Math.Max(1, b.Height / 40))
                if (b.GetPixel(x, y).ToArgb() != first) return false;
        return true;
    }

    static void Shot(string tag)
    {
        int i = 0;
        foreach (var h in Windows())
        {
            var r = Rect(h);
            using (var b = new Bitmap(r.R - r.L, r.B - r.T))
            {
                foreach (uint flag in new uint[] { 0, 2 }) // 2 = PW_RENDERFULLCONTENT, for windows that draw nothing with 0
                {
                    using (var g = Graphics.FromImage(b)) { var dc = g.GetHdc(); PrintWindow(h, dc, flag); g.ReleaseHdc(dc); }
                    if (!OneColour(b)) break;
                }
                string f = Path.Combine(outDir, tag + "_" + i + ".png");
                b.Save(f);
                Console.WriteLine("[{0}] {1}x{2} enabled={3} '{4}' {5}{6}", i, b.Width, b.Height, IsWindowEnabled(h), Text(h), f, OneColour(b) ? "  WARNING: blank image" : "");
            }
            i++;
        }
        if (i == 0) throw new Fail("shot: no windows");
    }

    static IntPtr ChildAt(int x, int y, out POINT screen)
    {
        IntPtr h = Target(); var r = Rect(h);
        if (x < 0 || y < 0 || x >= r.R - r.L || y >= r.B - r.T) throw new Fail(x + "," + y + " is outside '" + Text(h) + "'");
        screen.X = r.L + x; screen.Y = r.T + y;
        while (true)
        {
            var c = screen; ScreenToClient(h, ref c);
            IntPtr n = ChildWindowFromPointEx(h, c, 3); // skip invisible and disabled
            if (n == IntPtr.Zero || n == h) return h;
            h = n;
        }
    }

    static IntPtr Pack(int x, int y) { return (IntPtr)((y << 16) | (x & 0xffff)); }
    static void Post(IntPtr h, uint m, IntPtr w, IntPtr l) { if (!PostMessage(h, m, w, l)) throw new Fail("PostMessage error " + Marshal.GetLastWin32Error()); }

    static void Click(int x, int y, string kind)
    {
        POINT s; IntPtr h = ChildAt(x, y, out s); var c = s; ScreenToClient(h, ref c); var p = Pack(c.X, c.Y);
        bool right = kind == "rclick"; uint down = right ? 0x204u : 0x201u, up = right ? 0x205u : 0x202u; var btn = (IntPtr)(right ? 2 : 1);
        string label = Text(h);
        Post(h, 0x200, IntPtr.Zero, p); Post(h, down, btn, p); Thread.Sleep(60); Post(h, up, IntPtr.Zero, p);
        if (kind == "dblclick") { Post(h, 0x203, btn, p); Thread.Sleep(60); Post(h, up, IntPtr.Zero, p); }
        Console.WriteLine("{0} {1},{2} -> {3} '{4}'", kind, x, y, Class(h), label);
        Thread.Sleep(400);
    }

    static void Drag(int x1, int y1, int x2, int y2)
    {
        POINT s; IntPtr h = ChildAt(x1, y1, out s); var a = s; ScreenToClient(h, ref a);
        Post(h, 0x200, IntPtr.Zero, Pack(a.X, a.Y)); Post(h, 0x201, (IntPtr)1, Pack(a.X, a.Y));
        for (int i = 1; i <= 10; i++) { Thread.Sleep(25); Post(h, 0x200, (IntPtr)1, Pack(a.X + (x2 - x1) * i / 10, a.Y + (y2 - y1) * i / 10)); }
        Post(h, 0x202, IntPtr.Zero, Pack(a.X + x2 - x1, a.Y + y2 - y1));
        Console.WriteLine("drag {0},{1} to {2},{3}", x1, y1, x2, y2); Thread.Sleep(400);
    }

    static void Scroll(int x, int y, int notches)
    {
        POINT s; IntPtr h = ChildAt(x, y, out s);
        Post(h, 0x20A, (IntPtr)((notches * 120) << 16), Pack(s.X, s.Y));
        Console.WriteLine("scroll {0} at {1},{2}", notches, x, y); Thread.Sleep(400);
    }

    static IntPtr Focused()
    {
        IntPtr top = Target(); uint pid, tid = GetWindowThreadProcessId(top, out pid);
        var g = new GUITHREADINFO(); g.cb = Marshal.SizeOf(typeof(GUITHREADINFO));
        return GetGUIThreadInfo(tid, ref g) && g.focus != IntPtr.Zero ? g.focus : top;
    }

    static void Type(string text)
    {
        IntPtr h = Focused();
        foreach (char c in text) { Post(h, 0x102, (IntPtr)c, (IntPtr)1); Thread.Sleep(10); }
        Console.WriteLine("typed {0} characters into {1}", text.Length, Class(h)); Thread.Sleep(300);
    }

    static readonly Dictionary<string, byte> Keys = new Dictionary<string, byte>(StringComparer.OrdinalIgnoreCase) {
        {"enter",13},{"tab",9},{"esc",27},{"space",32},{"backspace",8},{"delete",46},{"insert",45},{"home",36},{"end",35},{"pageup",33},{"pagedown",34},
        {"left",37},{"up",38},{"right",39},{"down",40},{"ctrl",17},{"shift",16},{"alt",18}};

    static byte Vk(string k)
    {
        byte v; int f;
        if (Keys.TryGetValue(k, out v)) return v;
        if (k.Length == 1 && char.IsLetterOrDigit(k[0]) && k[0] < 128) return (byte)char.ToUpperInvariant(k[0]);
        if (k.Length > 1 && (k[0] == 'f' || k[0] == 'F') && int.TryParse(k.Substring(1), out f) && f >= 1 && f <= 24) return (byte)(0x6F + f);
        throw new Fail("unknown key '" + k + "'");
    }

    // Posted keys do not change the key state an app reads for Ctrl/Shift/Alt, so share the target's input queue and set it there.
    static void Key(string combo)
    {
        var vks = combo.Split('+').Select(Vk).ToArray(); byte key = vks[vks.Length - 1]; var mods = vks.Take(vks.Length - 1).ToArray();
        IntPtr h = Focused(); uint pid, tid = GetWindowThreadProcessId(h, out pid), me = GetCurrentThreadId();
        bool alt = mods.Contains((byte)18); uint down = alt ? 0x104u : 0x100u, up = alt ? 0x105u : 0x101u; int altBit = alt ? 1 << 29 : 0;
        bool extended = key >= 33 && key <= 46 && key != 44;
        int l = 1 | (int)(MapVirtualKey(key, 0) << 16) | (extended ? 1 << 24 : 0) | altBit;
        if (mods.Length > 0 && !AttachThreadInput(me, tid, true)) throw new Fail("cannot attach to the app's input queue");
        var before = new byte[256];
        try
        {
            if (mods.Length > 0) { GetKeyboardState(before); var s = (byte[])before.Clone(); foreach (var m in mods) s[m] = 0x80; SetKeyboardState(s); }
            Post(h, down, (IntPtr)key, (IntPtr)l); Thread.Sleep(150);
            Post(h, up, (IntPtr)key, (IntPtr)(l | unchecked((int)0xC0000000))); Thread.Sleep(80);
        }
        finally { if (mods.Length > 0) { SetKeyboardState(before); AttachThreadInput(me, tid, false); } }
        Console.WriteLine("key {0} -> {1}", combo, Class(h)); Thread.Sleep(250);
    }

    static IEnumerable<AutomationElement> Elements()
    {
        return AutomationElement.FromHandle(Target()).FindAll(TreeScope.Descendants, Condition.TrueCondition).Cast<AutomationElement>();
    }

    static void Tree()
    {
        var w = Rect(Target());
        foreach (var e in Elements())
        {
            try
            {
                var c = e.Current; var b = c.BoundingRectangle;
                if (b.IsEmpty || (c.Name == "" && c.AutomationId == "")) continue;
                Console.WriteLine("{0},{1} {2} name='{3}' id='{4}'{5}", (int)(b.X + b.Width / 2) - w.L, (int)(b.Y + b.Height / 2) - w.T, c.ControlType.ProgrammaticName.Replace("ControlType.", ""), c.Name, c.AutomationId, c.IsEnabled ? "" : " disabled");
            }
            catch (ElementNotAvailableException) { }
        }
    }

    static AutomationElement Find(string n)
    {
        var hits = Elements().Where(e => { try { return e.Current.Name == n || e.Current.AutomationId == n; } catch (ElementNotAvailableException) { return false; } }).ToList();
        if (hits.Count == 0) throw new Fail("no element with name or id '" + n + "'");
        // A label often has the same name as its input: prefer the element that can be used.
        return hits.FirstOrDefault(e => e.Current.IsEnabled && e.GetSupportedPatterns().Length > 0 && e.Current.ControlType != ControlType.Text) ?? hits[0];
    }

    static void Invoke(string n)
    {
        var e = Find(n); object p;
        if (e.TryGetCurrentPattern(InvokePattern.Pattern, out p)) ((InvokePattern)p).Invoke();
        else if (e.TryGetCurrentPattern(TogglePattern.Pattern, out p)) ((TogglePattern)p).Toggle();
        else if (e.TryGetCurrentPattern(SelectionItemPattern.Pattern, out p)) ((SelectionItemPattern)p).Select();
        else if (e.TryGetCurrentPattern(ExpandCollapsePattern.Pattern, out p)) ((ExpandCollapsePattern)p).Expand();
        else throw new Fail("'" + n + "' cannot be invoked, use click");
        Console.WriteLine("invoked '" + n + "'"); Thread.Sleep(400);
    }

    static void Set(string n, string v)
    {
        object p; if (!Find(n).TryGetCurrentPattern(ValuePattern.Pattern, out p)) throw new Fail("'" + n + "' has no value to set, use click and type");
        ((ValuePattern)p).SetValue(v); Console.WriteLine("set '" + n + "'"); Thread.Sleep(200);
    }

    static void Until(string title, int seconds)
    {
        var t = Stopwatch.StartNew();
        while (t.Elapsed.TotalSeconds < seconds)
        {
            if (Windows().Any(h => IsWindowEnabled(h) && Text(h).IndexOf(title, StringComparison.OrdinalIgnoreCase) >= 0)) { Console.WriteLine("found '" + title + "'"); return; }
            Thread.Sleep(300);
        }
        List(); throw new Fail("no enabled window titled '" + title + "' after " + seconds + " s");
    }

    static void Use(string w)
    {
        var all = Windows(); int i;
        picked = int.TryParse(w, out i) ? (i >= 0 && i < all.Count ? all[i] : IntPtr.Zero) : all.FirstOrDefault(h => Text(h).IndexOf(w, StringComparison.OrdinalIgnoreCase) >= 0);
        if (picked == IntPtr.Zero) throw new Fail("no window '" + w + "'");
        Console.WriteLine("using '" + Text(picked) + "'");
    }

    static void Launch(string cmd)
    {
        var s = new STARTUPINFO(); s.cb = Marshal.SizeOf(typeof(STARTUPINFO)); s.desktop = "winsta0\\" + deskName;
        string exe = cmd.StartsWith("\"") ? cmd.Substring(1, Math.Max(0, cmd.IndexOf('"', 1) - 1)) : File.Exists(cmd) ? cmd : cmd.Split(' ')[0];
        if (exe == cmd) cmd = "\"" + cmd + "\"";
        string dir = Path.IsPathRooted(exe) ? Path.GetDirectoryName(exe) : null; PROCESS_INFORMATION p;
        // 0x10 = CREATE_NEW_CONSOLE: a console app would otherwise hold this tool's output open and hang the caller's pipe
        if (!CreateProcess(null, new StringBuilder(cmd), IntPtr.Zero, IntPtr.Zero, false, 0x10, IntPtr.Zero, dir, ref s, out p))
        {
            int e = Marshal.GetLastWin32Error();
            throw new Fail("launch error " + e + (e == 740 ? ": the app asks for administrator rights" : e == 2 ? ": file not found" : ""));
        }
        using (var pr = Process.GetProcessById(p.pid)) File.AppendAllText(PidFile, p.pid + " " + pr.StartTime.Ticks + "\r\n");
        Console.WriteLine("started pid " + p.pid + " on desktop '" + deskName + "'");
    }

    // Only processes that own a window on this desktop, or that this tool started (pid + start time, so a reused pid is never hit).
    static void Stop()
    {
        var pids = new HashSet<int>();
        EnumDesktopWindows(desk, (h, l) => { if (IsWindowVisible(h)) { uint pid; GetWindowThreadProcessId(h, out pid); pids.Add((int)pid); } return true; }, IntPtr.Zero);
        if (File.Exists(PidFile))
            foreach (var line in File.ReadAllLines(PidFile))
            {
                var f = line.Split(' ');
                try { using (var p = Process.GetProcessById(int.Parse(f[0]))) if (p.StartTime.Ticks.ToString() == f[1]) pids.Add(p.Id); } catch (ArgumentException) { } catch (InvalidOperationException) { }
            }
        foreach (var h in Windows()) PostMessage(h, 0x10, IntPtr.Zero, IntPtr.Zero); // ask politely first
        Thread.Sleep(1500);
        foreach (int id in pids)
            try { using (var p = Process.GetProcessById(id)) { string n = p.ProcessName; p.Kill(); p.WaitForExit(5000); Console.WriteLine("killed " + n + " " + id); } }
            catch (ArgumentException) { Console.WriteLine("closed " + id); } catch (InvalidOperationException) { Console.WriteLine("closed " + id); }
        File.Delete(PidFile);
    }

    static void Run(string[] a)
    {
        int i = 0;
        Func<string> next = () => { if (++i >= a.Length) throw new Fail("missing argument at the end"); return a[i]; };
        Func<int> num = () => { int v; string s = next(); if (!int.TryParse(s, out v)) throw new Fail("'" + s + "' is not a number"); return v; };
        try
        {
            if (!SetThreadDesktop(desk)) throw new Fail("SetThreadDesktop error " + Marshal.GetLastWin32Error());
            for (; i < a.Length; i++)
                switch (a[i])
                {
                    case "launch": Launch(next()); break;
                    case "list": List(); break;
                    case "use": Use(next()); break;
                    case "until": { string t = next(); Until(t, num()); break; }
                    case "wait": Thread.Sleep(num()); break;
                    case "shot": Shot(next()); break;
                    case "tree": Tree(); break;
                    case "click": case "rclick": case "dblclick": { string k = a[i]; int x = num(); Click(x, num(), k); break; }
                    case "drag": { int x = num(), y = num(), x2 = num(); Drag(x, y, x2, num()); break; }
                    case "scroll": { int x = num(), y = num(); Scroll(x, y, num()); break; }
                    case "type": Type(next()); break;
                    case "typefile": Type(File.ReadAllText(next()).Trim()); break;
                    case "key": Key(next()); break;
                    case "invoke": Invoke(next()); break;
                    case "set": { string n = next(); Set(n, next()); break; }
                    case "stop": Stop(); break;
                    default: throw new Fail("unknown command '" + a[i] + "'");
                }
        }
        catch (Exception e) { Console.WriteLine("FAILED at step " + (i + 1) + ": " + (e is Fail ? e.Message : e.ToString())); exitCode = 1; }
    }

    static int Main(string[] a)
    {
        SetProcessDPIAware(); Console.OutputEncoding = new UTF8Encoding(false);
        if (a.Length < 3) { Console.WriteLine("usage: <desktop> <output folder> <commands...>"); return 2; }
        deskName = a[0]; outDir = a[1]; Directory.CreateDirectory(outDir);
        desk = CreateDesktop(deskName, IntPtr.Zero, IntPtr.Zero, 0, 0x1FF | 0x20000, IntPtr.Zero); // opens it when it already exists
        if (desk == IntPtr.Zero) { Console.WriteLine("CreateDesktop error " + Marshal.GetLastWin32Error()); return 1; }
        var t = new Thread(() => Run(a.Skip(2).ToArray())); t.SetApartmentState(ApartmentState.MTA); t.Start(); t.Join();
        return exitCode;
    }
}
