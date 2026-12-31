using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using Accessibility;
using System.Windows.Threading;
using static MBar.Native;

namespace MBar
{
    /// <summary>
    /// Điều khiển taskbar gốc của Windows 10 từ bên ngoài: chỉ dời vị trí các cụm con và đổi nền.
    /// Chạy trên luồng riêng. Bình thường kiểm tra thưa; khi Windows báo có thay đổi thì kiểm tra dày trong chốc lát.
    /// </summary>
    public class TaskbarEngine
    {
        class Bar
        {
            public IntPtr Hwnd, List;
            public bool Primary;
            public List<IntPtr> StartGroup = new List<IntPtr>(), TrayGroup = new List<IntPtr>();
            public double ContentLeft, ContentWidth;   // vùng có icon, tính trong cửa sổ danh sách
            public bool Measured, Colored, Moved;
            public string Shape;   // hình cắt đang áp dụng, null = nguyên thanh
        }

        const int BurstMs = 900;
        readonly Dispatcher _d;
        readonly DispatcherTimer _timer;
        readonly Stopwatch _clock = Stopwatch.StartNew();
        readonly WinEventProc _proc;
        readonly List<IntPtr> _globalHooks = new List<IntPtr>();
        IntPtr _explorerHook;
        List<Bar> _bars = new List<Bar>();
        HashSet<IntPtr> _watched = new HashSet<IntPtr>();
        HashSet<IntPtr> _maximized = new HashSet<IntPtr>();
        Settings _s;
        long _burstUntil, _lastScan = -99999, _lastMeasure = -99999;
        bool _stopped;

        public TaskbarEngine(Settings s)
        {
            _s = s.Clone();
            _proc = OnWinEvent;
            using (var ready = new ManualResetEventSlim())
            {
                Dispatcher d = null;
                var t = new Thread(() =>
                {
                    d = Dispatcher.CurrentDispatcher;
                    ready.Set();
                    Dispatcher.Run();
                }) { IsBackground = true, Name = "Taskbar" };
                t.SetApartmentState(ApartmentState.MTA);
                t.Start();
                ready.Wait();
                _d = d;
            }
            _timer = new DispatcherTimer(DispatcherPriority.Normal, _d) { Interval = TimeSpan.FromMilliseconds(10) };
            _timer.Tick += (o, e) => Guard(Tick);
            _d.BeginInvoke(new Action(() =>
            {
                Hook(0x0003, 0x0003);   // đổi cửa sổ đang dùng
                Hook(0x000B, 0x000B);   // kéo / đổi cỡ xong
                Hook(0x0016, 0x0017);   // thu nhỏ / mở lại
                Hook(0x8000, 0x8003);   // tạo / đóng / hiện / ẩn
                Hook(0x8017, 0x8018);   // bảng Start / Search hiện ra, ẩn đi
                Hook(0x800C, 0x800C);   // đổi tên (nút có chữ sẽ đổi bề ngang)
                Burst();
                _timer.Start();
            }));
        }

        // ---------- bảng Start và Search bung theo nút Start ----------

        class Flyout { public bool Start; public RECT Last; public bool Moved; public double Width; }
        readonly Dictionary<IntPtr, Flyout> _flyouts = new Dictionary<IntPtr, Flyout>();
        readonly HashSet<IntPtr> _otherCore = new HashSet<IntPtr>();

        void FindFlyouts()
        {
            foreach (var h in _flyouts.Keys.Where(h => !IsWindow(h)).ToList()) _flyouts.Remove(h);
            _otherCore.RemoveWhere(h => !IsWindow(h));
            foreach (var h in Children(IntPtr.Zero, "Windows.UI.Core.CoreWindow"))
            {
                if (_flyouts.ContainsKey(h) || _otherCore.Contains(h)) continue;
                GetWindowThreadProcessId(h, out uint pid);
                string name;
                try { using (var p = Process.GetProcessById((int)pid)) name = p.ProcessName; } catch { continue; }
                if (name == "StartMenuExperienceHost") _flyouts[h] = new Flyout { Start = true };
                else if (name == "SearchApp" || name == "SearchUI") _flyouts[h] = new Flyout();
                else _otherCore.Add(h);
            }
        }

        void PlaceFlyouts()
        {
            foreach (var kv in _flyouts)
            {
                if (!GetWindowRect(kv.Key, out var r)) continue;
                var mon = MonitorFromWindow(kv.Key, 2);
                var b = _bars.FirstOrDefault(x => MonitorFromWindow(x.Hwnd, 2) == mon);
                if (b == null || b.StartGroup.Count == 0 || !b.Measured) continue;
                if (!GetWindowRect(b.Hwnd, out var bar) || bar.Height > bar.Width) continue;
                var f = kv.Value;
                // Windows đặt vị trí qua vài bước: chỉ dời khi cửa sổ đã đứng yên, tránh ghi đè nửa chừng
                bool still = r.Left == f.Last.Left && r.Top == f.Last.Top && r.Bottom == f.Last.Bottom;
                f.Last = r;
                if (!still || !f.Start && IsCloaked(kv.Key)) continue;
                var box = f.Start ? IntPtr.Zero : b.StartGroup.FirstOrDefault(h => ClassName(h) == "TrayDummySearchControl");
                int width = FlyoutWidth(kv.Key, f, r, GetDpiForWindow(b.Hwnd) / 96.0);
                int place = _s.MenuCenter ? bar.Left + (bar.Width - width) / 2 : Left(b.StartGroup[0]);
                // ô tìm kiếm trên taskbar thì bảng Search phải dính vào ô đó; còn lại không để tràn mép phải
                int want = box != IntPtr.Zero ? Left(box) : Math.Max(bar.Left, Math.Min(place, bar.Right - width));
                if (r.Left == want) continue;
                SlideWindow(kv.Key, want, r.Top);
                f.Moved = true;
            }
        }

        /// <summary>
        /// Bề ngang phần nhìn thấy. Cửa sổ Start luôn rộng bằng màn hình, phần thật nằm trong vùng cắt của nó
        /// (gồm cả bóng đổ rộng bằng nhau ở hai bên, nên trái + phải = bề ngang bảng).
        /// </summary>
        static int FlyoutWidth(IntPtr h, Flyout f, RECT r, double scale)
        {
            if (!f.Start) return r.Width;
            if (!IsCloaked(h) && GetWindowRgnBox(h, out var v) > 1 && v.Left + v.Right > 200 * scale)
                f.Width = Math.Min(r.Width, v.Left + v.Right) / scale;
            return (int)Math.Round((f.Width > 0 ? f.Width : 648) * scale);
        }

        void RestoreFlyouts()
        {
            foreach (var kv in _flyouts.Where(k => k.Value.Start && k.Value.Moved))
            {
                var b = _bars.FirstOrDefault(x => MonitorFromWindow(x.Hwnd, 2) == MonitorFromWindow(kv.Key, 2));
                if (b != null && GetWindowRect(kv.Key, out var r)) SlideWindow(kv.Key, Left(b.Hwnd), r.Top);
            }
            _flyouts.Clear();
        }

        static void SlideWindow(IntPtr h, int x, int y) =>
            SetWindowPos(h, IntPtr.Zero, x, y, 0, 0, SWP_NOSIZE | SWP_NOZORDER | SWP_NOACTIVATE | SWP_ASYNC);

        void Hook(uint a, uint b) => _globalHooks.Add(SetWinEventHook(a, b, IntPtr.Zero, _proc, 0, 0, 0));

        public void Apply(Settings s)
        {
            var copy = s.Clone();
            _d.BeginInvoke(new Action(() => Guard(() =>
            {
                if (_stopped) return;
                bool rescan = copy.AllMonitors != _s.AllMonitors || copy.Enabled != _s.Enabled;
                _s = copy;
                if (rescan) Scan();
                if (!_s.Enabled) Guard(RestoreFlyouts);
                Burst();
                Tick();
            })));
        }

        /// <summary>Trả taskbar về nguyên trạng rồi dừng.</summary>
        public void Stop()
        {
            _d.Invoke(new Action(() =>
            {
                if (_stopped) return;
                _stopped = true;
                _timer.Stop();
                foreach (var h in _globalHooks) UnhookWinEvent(h);
                if (_explorerHook != IntPtr.Zero) UnhookWinEvent(_explorerHook);
                foreach (var b in _bars) Guard(() => Restore(b));
                Guard(RestoreFlyouts);
            }), TimeSpan.FromSeconds(3));
            _d.BeginInvokeShutdown(DispatcherPriority.Normal);
        }

        static void Guard(Action a)
        {
            try { a(); }
            catch (Exception e) { Log.Write(e.ToString()); }   // explorer có thể đóng bất cứ lúc nào
        }

        void Burst() => _burstUntil = _clock.ElapsedMilliseconds + BurstMs;

        void OnWinEvent(IntPtr hook, uint ev, IntPtr h, int idObject, int idChild, uint thread, uint time)
        {
            if (_stopped || idObject != 0) return;
            if (ev != 0x800B || _watched.Contains(h)) Diagnostics.Current?.Count($"sự kiện {ev:X4}");
            if (ev == 0x800B)
            {
                if (_watched.Contains(h)) { Burst(); Guard(PlaceAll); }
                return;
            }
            if (ev >= 0x8000 && idChild != 0) return;
            Burst();
        }

        void Tick()
        {
            long now = _clock.ElapsedMilliseconds;
            bool burst = now < _burstUntil;
            var want = TimeSpan.FromMilliseconds(burst ? 15 : 120);
            if (_timer.Interval != want) _timer.Interval = want;

            if (now - _lastScan > 1000 || _bars.Any(b => !IsWindow(b.Hwnd))) Scan();
            if (!_s.Enabled) return;
            if (_lastScan >= now) Guard(FindFlyouts);
            if (now - _lastMeasure > (burst ? 90 : 2000))
            {
                _lastMeasure = now;
                if (_s.SolidWhenMaximized) FindMaximized();
                foreach (var b in _bars) Guard(() => Measure(b));
            }
            foreach (var b in _bars) Guard(() => Paint(b));
            PlaceAll();
        }

        void PlaceAll()
        {
            if (!_s.Enabled) return;
            foreach (var b in _bars) Guard(() => Place(b));
            Guard(PlaceFlyouts);
        }

        // ---------- tìm taskbar ----------

        void Scan()
        {
            _lastScan = _clock.ElapsedMilliseconds;
            var found = new List<Bar>();
            var primary = FindWindow("Shell_TrayWnd", null);
            if (primary != IntPtr.Zero) found.Add(Describe(primary, true));
            foreach (var h in Children(IntPtr.Zero, "Shell_SecondaryTrayWnd")) found.Add(Describe(h, false));

            bool shellOpen = ClassName(GetForegroundWindow()) == "Windows.UI.Core.CoreWindow";
            var keep = new List<Bar>();
            foreach (var n in found)
            {
                var old = _bars.FirstOrDefault(b => b.Hwnd == n.Hwnd);
                bool use = _s.Enabled && (n.Primary || _s.AllMonitors);
                if (old != null)
                {
                    n.Colored = old.Colored; n.Moved = old.Moved; n.Shape = old.Shape;
                    n.ContentLeft = old.ContentLeft; n.ContentWidth = old.ContentWidth;
                    n.Measured = old.Measured && old.List == n.List;
                    if (shellOpen)
                    {
                        // Start / Search đang mở: Windows tạm ẩn vài cụm, giữ nguyên để icon không nhảy chỗ
                        n.StartGroup = old.StartGroup.Where(IsWindow).ToList();
                        n.TrayGroup = old.TrayGroup.Where(IsWindow).ToList();
                    }
                    else
                    {
                        n.StartGroup = Reorder(n.StartGroup, old.StartGroup);
                        n.TrayGroup = Reorder(n.TrayGroup, old.TrayGroup);
                    }
                }
                if (!use) { if (n.Colored || n.Moved || n.Shape != null) Guard(() => Restore(n)); }
                keep.Add(n);
            }
            bool changed = keep.Count != _bars.Count || keep.Any(n => _bars.All(o => o.Hwnd != n.Hwnd));
            _bars = keep.Where(n => n.Primary || _s.AllMonitors).ToList();
            _watched = new HashSet<IntPtr>(_bars.SelectMany(b => b.StartGroup.Concat(b.TrayGroup).Concat(new[] { b.List, b.Hwnd })));

            if (changed || _explorerHook == IntPtr.Zero)
            {
                if (_explorerHook != IntPtr.Zero) UnhookWinEvent(_explorerHook);
                _explorerHook = IntPtr.Zero;
                if (primary != IntPtr.Zero)
                {
                    GetWindowThreadProcessId(primary, out uint pid);
                    _explorerHook = SetWinEventHook(0x800B, 0x800B, IntPtr.Zero, _proc, pid, 0, 0);
                }
                _lastMeasure = -99999;
                Burst();
            }
        }

        /// <summary>Giữ thứ tự gốc đã ghi nhận trước khi dời; Start luôn đầu tiên, ô tìm kiếm kế tiếp.</summary>
        static List<IntPtr> Reorder(List<IntPtr> now, List<IntPtr> before) =>
            before.Where(now.Contains).Concat(now.Where(h => !before.Contains(h))).OrderBy(Rank).ToList();

        static int Rank(IntPtr h)
        {
            switch (ClassName(h)) { case "Start": return 0; case "TrayDummySearchControl": return 1; case "TrayNotifyWnd": return 9; default: return 2; }
        }

        static Bar Describe(IntPtr hwnd, bool primary)
        {
            var b = new Bar { Hwnd = hwnd, Primary = primary };
            foreach (var c in Children(hwnd))
            {
                var cls = ClassName(c);
                if (cls == "ReBarWindow32")
                {
                    var sw = FindWindowEx(c, IntPtr.Zero, "MSTaskSwWClass", null);
                    if (sw != IntPtr.Zero) b.List = FindWindowEx(sw, IntPtr.Zero, "MSTaskListWClass", null);
                    continue;
                }
                if (cls == "WorkerW")
                {
                    var l = FindWindowEx(c, IntPtr.Zero, "MSTaskListWClass", null);
                    if (l != IntPtr.Zero) b.List = l;
                    continue;
                }
                if (!IsWindowVisible(c) || !GetWindowRect(c, out var r) || r.Width <= 0) continue;
                if (cls == "TrayNotifyWnd" || cls == "ClockButton" || cls.StartsWith("DynamicContent")) b.TrayGroup.Add(c);
                else if (cls == "Start" || cls == "TrayButton" || cls == "TrayDummySearchControl") b.StartGroup.Add(c);
            }
            b.StartGroup = b.StartGroup.OrderBy(Rank).ThenBy(Left).ToList();
            b.TrayGroup = b.TrayGroup.OrderBy(Rank).ThenBy(Left).ToList();
            return b;
        }

        static int Left(IntPtr h) { GetWindowRect(h, out var r); return r.Left; }
        static int WidthOf(IEnumerable<IntPtr> hs) => hs.Sum(h => GetWindowRect(h, out var r) ? r.Width : 0);

        // ---------- đo cụm icon ----------

        static void Measure(Bar b)
        {
            if (b.List == IntPtr.Zero || !GetWindowRect(b.List, out var before)) return;
            var guid = typeof(IAccessible).GUID;
            if (AccessibleObjectFromWindow(b.List, 0xFFFFFFFC, ref guid, out var root) != 0 || root == null) return;
            double l = double.MaxValue, r = double.MinValue;
            Collect(root, 0, ref l, ref r);
            if (!GetWindowRect(b.List, out var after) || after.Left != before.Left) return;  // vừa bị dời, đo lại sau

            if (r > l) { b.ContentLeft = l - before.Left; b.ContentWidth = r - l; }
            else { b.ContentLeft = 0; b.ContentWidth = 0; }
            if (!b.Measured) Log.Write($"đo: x={b.ContentLeft} w={b.ContentWidth}");
            b.Measured = true;
        }

        /// <summary>Tìm mép trái và mép phải của các nút trong danh sách icon.</summary>
        static void Collect(IAccessible node, int depth, ref double l, ref double r)
        {
            int n = node.accChildCount;
            if (n <= 0 || depth > 3) return;
            var kids = new object[n];
            if (AccessibleChildren(node, 0, n, kids, out n) < 0) return;
            for (int i = 0; i < n; i++)
            {
                try
                {
                    var child = kids[i] as IAccessible;
                    var owner = child ?? node;
                    object id = child != null ? 0 : kids[i];
                    int role = owner.get_accRole(id) is int v ? v : 0;
                    if (role == 43 || role == 56 || role == 57 || role == 62)   // các loại nút
                    {
                        if (owner.get_accState(id) is int st && (st & 0x8000) != 0) continue;   // đang ẩn
                        owner.accLocation(out int x, out int y, out int w, out int h, id);
                        if (w > 0 && h > 0) { l = Math.Min(l, x); r = Math.Max(r, x + w); }
                    }
                    else if (child != null) Collect(child, depth + 1, ref l, ref r);
                }
                catch (System.Runtime.InteropServices.COMException) { }   // nút vừa biến mất
            }
        }

        // ---------- dời vị trí ----------

        void Place(Bar b)
        {
            if (!b.Measured || !GetWindowRect(b.Hwnd, out var bar)) return;
            if (bar.Height > bar.Width) { ClearShape(b); return; }   // taskbar dọc: chỉ đổi nền
            double start = WidthOf(b.StartGroup), tray = WidthOf(b.TrayGroup), scale = GetDpiForWindow(b.Hwnd) / 96.0;
            var p = BarLayout.Compute(bar.Width, start, b.ContentWidth, tray, _s, scale);
            if (_s.TrimSides) Shape(b, bar, p.Segments(bar.Width, start, b.ContentWidth, tray, _s, scale), (int)Math.Round(_s.Corner * scale));
            else ClearShape(b);
            bool moved = Pack(b.StartGroup, bar.Left, p.Start, true);
            moved |= Pack(b.TrayGroup, bar.Left, p.Tray, true);
            moved |= MoveList(b, bar.Left + (int)Math.Round(p.Apps - b.ContentLeft), !_s.CenterApps);
            if (moved) Repaint(b);
            b.Moved = true;
        }

        /// <summary>Vẽ lại toàn thanh để không còn vệt của vị trí cũ.</summary>
        static void Repaint(Bar b) => RedrawWindow(b.Hwnd, IntPtr.Zero, IntPtr.Zero, 0x1 | 0x4 | 0x80);

        static bool Pack(List<IntPtr> group, int barLeft, double x, bool raise)
        {
            bool moved = false;
            foreach (var h in group)
            {
                if (!GetWindowRect(h, out var r)) continue;
                moved |= MoveChild(h, r, barLeft, barLeft + (int)Math.Round(x), raise);
                x += r.Width;
            }
            return moved;
        }

        static bool MoveList(Bar b, int screenX, bool natural)
        {
            if (b.List == IntPtr.Zero || !GetWindowRect(b.List, out var r)) return false;
            var parent = GetParent(b.List);
            if (!GetWindowRect(parent, out var pr)) return false;
            return MoveChild(b.List, r, pr.Left, natural ? pr.Left : screenX, false);
        }

        [System.Runtime.InteropServices.DllImport("user32.dll")] static extern IntPtr GetParent(IntPtr h);

        static bool MoveChild(IntPtr h, RECT now, int parentLeft, int screenX, bool raise)
        {
            if (now.Left == screenX) return false;
            GetWindowRect(GetParent(h), out var pr);
            var diag = Diagnostics.Current;
            if (diag != null) { var c = ClassName(h); diag.Count("dời " + c); diag.Note($"dời {c}: {now.Left} -> {screenX}"); }
            SetWindowPos(h, IntPtr.Zero, screenX - parentLeft, now.Top - pr.Top, 0, 0,
                SWP_NOSIZE | SWP_NOACTIVATE | SWP_NOSENDCHANGING | SWP_NOCOPYBITS | SWP_ASYNC | (raise ? 0 : SWP_NOZORDER));
            return true;
        }

        // ---------- cắt bỏ nền thừa hai bên ----------

        void Shape(Bar b, RECT bar, List<(double Left, double Right)> parts, int radius)
        {
            var key = bar.Width + "x" + bar.Height + " r" + radius + " " + string.Join(" ", parts.Select(q => q.Left + "-" + q.Right));
            // Windows có thể tự bỏ hình cắt (đổi theme, đổi độ phân giải), khi đó áp lại
            if (key == b.Shape && GetWindowRgnBox(b.Hwnd, out _) != 0) return;
            var diag = Diagnostics.Current;
            if (diag != null)
            {
                diag.Count(key == b.Shape ? "Windows tự bỏ hình cắt" : "hình cắt đổi");
                diag.Note(key == b.Shape ? "Windows tự bỏ hình cắt" : $"hình cắt: {b.Shape ?? "chưa có"} -> {key}");
            }
            var all = CreateRectRgn(0, 0, 0, 0);
            foreach (var q in parts)
            {
                // chỉ bo 2 góc trên: kéo hình xuống quá đáy thanh để 2 góc dưới nằm ngoài
                var r = radius > 0
                    ? CreateRoundRectRgn((int)q.Left, 0, (int)q.Right + 1, bar.Height + radius + 1, radius * 2, radius * 2)
                    : CreateRectRgn((int)q.Left, 0, (int)q.Right, bar.Height);
                CombineRgn(all, all, r, 2);
                DeleteObject(r);
            }
            if (SetWindowRgn(b.Hwnd, all, true) == 0) { DeleteObject(all); return; }
            b.Shape = key;   // từ đây Windows giữ vùng này
            RefreshBackground(b);
        }

        void ClearShape(Bar b)
        {
            if (b.Shape == null) return;
            SetWindowRgn(b.Hwnd, IntPtr.Zero, true);
            b.Shape = null;
            RefreshBackground(b);
        }

        /// <summary>
        /// Nền không tự theo hình cắt mới. Đã thử 15 cách (tô lại, vẽ lại, đổi cỡ...), chỉ cách này có tác dụng:
        /// báo cho taskbar là chế độ hiển thị đã đổi, chờ nó xử lý xong rồi tô nền lại.
        /// </summary>
        void RefreshBackground(Bar b)
        {
            SendMessageTimeout(b.Hwnd, WM_DWMCOMPOSITIONCHANGED, (IntPtr)1, IntPtr.Zero, 2, 300, out _);
            Diagnostics.Current?.Count("báo taskbar vẽ lại nền");
            Paint(b);
        }

        // ---------- nền ----------

        void Paint(Bar b)
        {
            var c = (System.Windows.Media.Color)System.Windows.Media.ColorConverter.ConvertFromString(_s.Color);
            bool solid = _s.SolidWhenMaximized && _maximized.Contains(MonitorFromWindow(b.Hwnd, 2));
            uint a = solid ? 255u : (uint)Math.Round(255 * (1 - _s.Transparency / 100.0));
            if (_s.Blur && !solid && a == 0) a = 1;
            SetAccent(b.Hwnd, _s.Blur && !solid ? 3 : 2, a << 24 | (uint)c.B << 16 | (uint)c.G << 8 | c.R);
            b.Colored = true;
        }

        void FindMaximized()
        {
            var set = new HashSet<IntPtr>();
            EnumWindows((h, l) =>
            {
                if (IsZoomed(h) && IsWindowVisible(h) && !IsIconic(h) && !IsCloaked(h)) set.Add(MonitorFromWindow(h, 2));
                return true;
            }, IntPtr.Zero);
            if (!set.SetEquals(_maximized)) Diagnostics.Current?.Note($"số màn hình có cửa sổ phóng to: {_maximized.Count} -> {set.Count}");
            _maximized = set;
        }

        // ---------- hoàn trả ----------

        void Restore(Bar b)
        {
            ClearShape(b);
            if (b.Moved && GetWindowRect(b.Hwnd, out var bar) && bar.Width > bar.Height)
            {
                Pack(b.StartGroup, bar.Left, 0, false);
                Pack(b.TrayGroup, bar.Left, bar.Width - WidthOf(b.TrayGroup), false);
                MoveList(b, 0, true);
                Repaint(b);
            }
            if (b.Colored) PostMessage(b.Hwnd, WM_DWMCOMPOSITIONCHANGED, (IntPtr)1, IntPtr.Zero);
            b.Moved = b.Colored = false;
        }
    }
}
