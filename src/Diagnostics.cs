using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using Microsoft.Win32;
using static MBar.Native;

namespace MBar
{
    /// <summary>
    /// Ghi lại hoạt động của taskbar trong vài giây để tìm lỗi. Chỉ chạy khi người dùng yêu cầu, chỉ lưu trên máy.
    /// Không ghi tiêu đề cửa sổ hay nội dung màn hình.
    /// </summary>
    class Diagnostics
    {
        public static volatile Diagnostics Current;

        readonly Stopwatch _clock = Stopwatch.StartNew();
        readonly SortedDictionary<string, int> _counts = new SortedDictionary<string, int>(StringComparer.Ordinal);
        readonly List<string> _notes = new List<string>();

        public static string FilePath => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "M Bar", "kiem-tra.txt");

        public void Count(string what)
        {
            lock (_counts) { _counts.TryGetValue(what, out int n); _counts[what] = n + 1; }
        }

        public void Note(string text)
        {
            lock (_notes) if (_notes.Count < 150) _notes.Add($"{_clock.ElapsedMilliseconds,6} {text}");
        }

        [DllImport("user32.dll")] static extern IntPtr GetDC(IntPtr h);
        [DllImport("user32.dll")] static extern int ReleaseDC(IntPtr h, IntPtr dc);
        [DllImport("gdi32.dll")] static extern uint GetPixel(IntPtr dc, int x, int y);
        [DllImport("shell32.dll")] static extern IntPtr SHAppBarMessage(uint msg, ref AppBar d);
        [StructLayout(LayoutKind.Sequential)] struct AppBar { public int Size; public IntPtr Hwnd; public uint Msg, Edge; public RECT Rect; public IntPtr Param; }

        public static async Task<string> Record(Settings s, int seconds, Action<int> countdown)
        {
            var d = new Diagnostics();
            var head = await Task.Run(() => Describe(s));
            Current = d;
            using (var stop = new CancellationTokenSource())
            {
                var watch = Task.Run(() => d.WatchPixels(stop.Token));
                for (int i = seconds; i > 0; i--) { countdown?.Invoke(i); await Task.Delay(1000); }
                Current = null;
                stop.Cancel();
                await watch;
            }
            var sb = new StringBuilder(head);
            sb.AppendLine().AppendLine($"== Đếm trong {seconds} giây");
            lock (d._counts) foreach (var kv in d._counts) sb.AppendLine($"{kv.Value,6} {kv.Key}");
            sb.AppendLine().AppendLine("== Diễn biến (mili giây)");
            lock (d._notes) foreach (var n in d._notes) sb.AppendLine(n);
            sb.AppendLine().AppendLine("== Sau khi ghi").Append(await Task.Run(() => Bars()));
            Directory.CreateDirectory(Path.GetDirectoryName(FilePath));
            File.WriteAllText(FilePath, sb.ToString(), Encoding.UTF8);
            return sb.ToString();
        }

        /// <summary>Theo dõi màu vài điểm trên taskbar để đếm số lần nhấp nháy.</summary>
        void WatchPixels(CancellationToken stop)
        {
            var last = new Dictionary<string, uint>();
            while (!stop.IsCancellationRequested)
            {
                int i = 0;
                foreach (var h in AllBars())
                {
                    i++;
                    if (!GetWindowRect(h, out var r) || r.Width < r.Height) continue;
                    int y = r.Top + r.Height / 2;
                    var points = new List<(string, int)> { ("mép trái", r.Left + 4), ("mép phải", r.Right - 8) };
                    if (GetWindowRgnBox(h, out var g) > 1) points.Add(("trong nền", r.Left + g.Left + 5));
                    var dc = GetDC(IntPtr.Zero);
                    try
                    {
                        foreach (var (name, x) in points)
                        {
                            uint c = GetPixel(dc, x, y);
                            var key = $"thanh {i} {name}";
                            if (last.TryGetValue(key, out uint o) && Diff(c, o) > 24) { Count("đổi màu: " + key); Note($"màu {key}: {Hex(o)} -> {Hex(c)}"); }
                            last[key] = c;
                        }
                    }
                    finally { ReleaseDC(IntPtr.Zero, dc); }
                }
                Thread.Sleep(15);
            }
            foreach (var kv in last) Note($"màu cuối {kv.Key}: {Hex(kv.Value)}");
        }

        static int Diff(uint a, uint b) => Math.Abs((int)(a & 255) - (int)(b & 255)) + Math.Abs((int)(a >> 8 & 255) - (int)(b >> 8 & 255)) + Math.Abs((int)(a >> 16 & 255) - (int)(b >> 16 & 255));
        static string Hex(uint c) => $"#{c & 255:X2}{c >> 8 & 255:X2}{c >> 16 & 255:X2}";

        static IEnumerable<IntPtr> AllBars()
        {
            var p = FindWindow("Shell_TrayWnd", null);
            if (p != IntPtr.Zero) yield return p;
            foreach (var h in Children(IntPtr.Zero, "Shell_SecondaryTrayWnd")) yield return h;
        }

        static object Reg(string key, string name) => Registry.GetValue(key, name, null) ?? "(không có)";

        static readonly string[] Suspects = { "translucent", "taskbar", "rounded", "explorerpatcher", "startallback", "startisback", "windhawk", "openshell", "startmenu", "classicstart",
            "wallpaper", "lively", "rainmeter", "displayfusion", "fences", "dock", "ultramon", "actual", "powertoys", "micamaster", "blur", "glass", "mbar" };

        static string Describe(Settings s)
        {
            const string nt = @"HKEY_LOCAL_MACHINE\SOFTWARE\Microsoft\Windows NT\CurrentVersion";
            const string theme = @"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize";
            var sb = new StringBuilder();
            sb.AppendLine($"M Bar {Updater.Current}, {IntPtr.Size * 8} bit");
            sb.AppendLine($"Windows: {Reg(nt, "ProductName")} {Reg(nt, "DisplayVersion")} build {Reg(nt, "CurrentBuild")}.{Reg(nt, "UBR")}");
            sb.AppendLine($"Hiệu ứng trong suốt: {Reg(theme, "EnableTransparency")}, theme sáng: {Reg(theme, "SystemUsesLightTheme")}, tô màu taskbar: {Reg(theme, "ColorPrevalence")}");
            sb.AppendLine($"OLED taskbar transparency: {Reg(@"HKEY_LOCAL_MACHINE\SOFTWARE\Microsoft\Windows\CurrentVersion\Explorer\Advanced", "UseOLEDTaskbarTransparency")}");
            var a = new AppBar(); a.Size = Marshal.SizeOf(a);
            sb.AppendLine($"Tự ẩn taskbar: {((long)SHAppBarMessage(4, ref a) & 1) == 1}, remote desktop: {System.Windows.Forms.SystemInformation.TerminalServerSession}, tương phản cao: {System.Windows.Forms.SystemInformation.HighContrast}");
            foreach (var m in System.Windows.Forms.Screen.AllScreens) sb.AppendLine($"Màn hình: {m.Bounds.Width}x{m.Bounds.Height} tại {m.Bounds.X},{m.Bounds.Y}{(m.Primary ? " (chính)" : "")}");
            var names = Process.GetProcesses().Select(p => { using (p) return p.ProcessName; }).Distinct();
            sb.AppendLine("App có thể ảnh hưởng: " + string.Join(", ", names.Where(n => Suspects.Any(x => n.IndexOf(x, StringComparison.OrdinalIgnoreCase) >= 0))));
            sb.AppendLine("Thư viện lạ trong Explorer: " + string.Join(", ", ForeignModules()));
            sb.AppendLine("Thiết lập: " + new JavaScriptSerializer().Serialize(s));
            sb.AppendLine().AppendLine("== Taskbar").Append(Bars());
            return sb.ToString();
        }

        static IEnumerable<string> ForeignModules()
        {
            try
            {
                GetWindowThreadProcessId(FindWindow("Shell_TrayWnd", null), out uint pid);
                var win = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
                using (var p = Process.GetProcessById((int)pid))
                    return p.Modules.Cast<ProcessModule>().Where(m => !m.FileName.StartsWith(win, StringComparison.OrdinalIgnoreCase)).Select(m => m.ModuleName).ToList();
            }
            catch (Exception e) { return new[] { "không đọc được (" + e.GetType().Name + ")" }; }
        }

        static string Bars()
        {
            var sb = new StringBuilder();
            foreach (var h in AllBars())
            {
                GetWindowRect(h, out var r);
                int k = GetWindowRgnBox(h, out var g);
                sb.AppendLine($"{ClassName(h)} {r.Left},{r.Top} {r.Width}x{r.Height} dpi {GetDpiForWindow(h)} vùng cắt: {(k == 0 ? "không" : $"kiểu {k} {g.Left}..{g.Right}")}");
                foreach (var c in Children(h))
                {
                    GetWindowRect(c, out var q);
                    sb.AppendLine($"   {ClassName(c)} x={q.Left - r.Left} rộng={q.Width}{(IsWindowVisible(c) ? "" : " ẩn")}");
                }
            }
            return sb.ToString();
        }
    }
}
