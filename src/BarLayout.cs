using System;
using System.Collections.Generic;

namespace MBar
{
    /// <summary>Tính vị trí 3 cụm trên thanh taskbar. Dùng chung cho taskbar thật và khung xem trước.</summary>
    public struct BarLayout
    {
        public double Start, Apps, Tray;

        public static BarLayout Compute(double width, double start, double apps, double tray, Settings s, double scale)
        {
            var r = new BarLayout { Start = 0, Apps = start, Tray = width - tray };
            bool cs = s.CenterStart, ca = s.CenterApps, ct = s.CenterTray;
            double total = (cs ? start : 0) + (ca ? apps : 0) + (ct ? tray : 0);
            if (total <= 0) return r;

            double gap = 0;
            if (ct && (cs || ca))
                gap = Math.Max(0, Math.Min(s.Gap * scale, width - start - apps - tray));
            total += gap;

            double lo = !ca ? start + apps : (cs ? 0 : start);
            double hi = width - (ct ? 0 : tray) - total;
            double free = (width - total) / 2;
            double x = free + s.Offset / 100.0 * free;
            x = Math.Round(Math.Max(lo, Math.Min(hi, x)));

            if (cs) { r.Start = x; x += start; }
            if (ca) { r.Apps = x; x += apps; }
            if (ct) r.Tray = x + gap;
            return r;
        }

        /// <summary>Các đoạn nền ôm sát nội dung (trái, phải). Cụm nào đứng gần nhau thì nối thành một đoạn.</summary>
        public List<(double Left, double Right)> Segments(double width, double start, double apps, double tray, Settings s, double scale)
        {
            double pad = 8 * scale, join = Math.Max(s.Gap * scale, 2 * pad) + 2;
            var parts = new List<(double Left, double Right)>();
            if (start > 0) parts.Add((Start, Start + start));
            if (apps > 0) parts.Add((Apps, Apps + apps));
            if (tray > 0) parts.Add((Tray, Tray + tray));
            parts.Sort((a, b) => a.Left.CompareTo(b.Left));

            var result = new List<(double Left, double Right)>();
            foreach (var p in parts)
            {
                int last = result.Count - 1;
                if (last >= 0 && p.Left - result[last].Right <= join)
                    result[last] = (result[last].Left, Math.Max(result[last].Right, p.Right));
                else result.Add(p);
            }
            for (int i = 0; i < result.Count; i++)
                result[i] = (Math.Max(0, Math.Floor(result[i].Left - pad)), Math.Min(width, Math.Ceiling(result[i].Right + pad)));
            return result;
        }
    }
}
