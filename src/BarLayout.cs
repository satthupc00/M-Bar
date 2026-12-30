using System;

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
    }
}
