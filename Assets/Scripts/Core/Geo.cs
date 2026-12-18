// RAILINE coğrafya katmanı: JS'teki PJ, inPoly, landMask, aStar, landPath, waterKm birebir karşılığı.
using System;
using System.Collections.Generic;
using System.Linq;

namespace Railine
{
    public struct P2
    {
        public double X, Y;
        public P2(double x, double y) { X = x; Y = y; }
    }

    public class LandPathResult
    {
        public List<P2> Pts = new List<P2>();
        public double Len;
    }

    public class Geo
    {
        public P2[] Out;
        public P2[][] Outlines = new P2[0][];
        public P2[][] Sea;
        public P2[][] Strait;

        class Mask { public int GS, W, H; public byte[] M; }
        Mask lm;
        readonly Dictionary<string, LandPathResult> lpc = new Dictionary<string, LandPathResult>();
        readonly Game g;

        public void SetCountryOutlines(P2[][] outlines)
        {
            if (outlines == null || outlines.Length == 0)
                throw new ArgumentException("Aktif ülke sınırları boş olamaz.", nameof(outlines));
            Outlines = outlines;
            Out = outlines.OrderByDescending(p => p == null ? 0 : p.Length).First();
            Sea = new P2[0][];
            Strait = new P2[0][];
            lm = null;
            lpc.Clear();
        }

        public Geo(Game game)
        {
            g = game;
            if (game.CountryOutline != null && game.CountryOutline.Length > 0)
            {
                Outlines = game.CountryOutline;
                Out = Outlines.OrderByDescending(p => p.Length).First();
                Sea = new P2[0][];
                Strait = new P2[0][];
                return;
            }
            Out = PJ(Data.Outline);
            Outlines = new[] { Out };
            Sea = new P2[Data.Seas.Length][];
            for (int i = 0; i < Sea.Length; i++) Sea[i] = PJ(Data.Seas[i]);
            Strait = new P2[Data.Straits.Length][];
            for (int i = 0; i < Strait.Length; i++) Strait[i] = PJ(Data.Straits[i]);
        }

        static P2[] ConvexHull(P2[] points)
        {
            var p = points.OrderBy(v => v.X).ThenBy(v => v.Y).ToList();
            if (p.Count == 0) return new[] { new P2(100,100), new P2(300,100), new P2(300,300), new P2(100,300) };
            if (p.Count == 1)
            {
                var c = p[0]; var ring = new P2[20];
                for (int i=0;i<ring.Length;i++){double a=i*Math.PI*2/ring.Length;ring[i]=new P2(c.X+55*Math.Cos(a),c.Y+55*Math.Sin(a));}
                return ring;
            }
            var lower = new List<P2>();
            foreach (var v in p) { while (lower.Count >= 2 && Cross(lower[lower.Count-2], lower[lower.Count-1], v) <= 0) lower.RemoveAt(lower.Count-1); lower.Add(v); }
            var upper = new List<P2>();
            for (int i=p.Count-1;i>=0;i--) { var v=p[i]; while (upper.Count>=2 && Cross(upper[upper.Count-2],upper[upper.Count-1],v)<=0) upper.RemoveAt(upper.Count-1); upper.Add(v); }
            lower.RemoveAt(lower.Count-1); upper.RemoveAt(upper.Count-1); lower.AddRange(upper);
            if (lower.Count < 3) return ConvexHull(new[] { new P2(p[0].X-40,p[0].Y-40), new P2(p[0].X+40,p[0].Y+40), new P2(p[p.Count-1].X+40,p[p.Count-1].Y-40) });
            double cx=lower.Average(v=>v.X), cy=lower.Average(v=>v.Y);
            return lower.Select(v=>new P2(cx+(v.X-cx)*1.16,cy+(v.Y-cy)*1.16)).ToArray();
        }
        static double Cross(P2 o, P2 a, P2 b) { return (a.X-o.X)*(b.Y-o.Y)-(a.Y-o.Y)*(b.X-o.X); }

        static double D(string s) { return double.Parse(s, System.Globalization.CultureInfo.InvariantCulture); }

        public static P2[] PJ(string str)
        {
            var parts = str.Split('|');
            var r = new P2[parts.Length];
            for (int i = 0; i < parts.Length; i++)
            {
                var a = parts[i].Split(',');
                r[i] = new P2((D(a[0]) - Data.Lon0) * Data.Kx, (Data.Lat0 - D(a[1])) * Data.Ky);
            }
            return r;
        }

        public static bool InPoly(double x, double y, P2[] P)
        {
            bool c = false;
            for (int i = 0, j = P.Length - 1; i < P.Length; j = i++)
            {
                double xi = P[i].X, yi = P[i].Y, xj = P[j].X, yj = P[j].Y;
                if ((yi > y) != (yj > y) && x < (xj - xi) * (y - yi) / (yj - yi) + xi) c = !c;
            }
            return c;
        }

        public bool IsLand(double X, double Y)
        {
            bool land = false;
            if (Outlines != null)
                for (int i = 0; i < Outlines.Length && !land; i++)
                    if (Outlines[i] != null && InPoly(X, Y, Outlines[i])) land = true;
            if (!land && g.WorldMap != null)
                for (int i = 0; i < g.WorldMap.Count && !land; i++)
                    if (g.WorldMap[i] != null && g.WorldMap[i].points != null && InPoly(X, Y, g.WorldMap[i].points)) land = true;
            if (!land) return false;
            for (int i = 0; i < Sea.Length; i++) if (InPoly(X, Y, Sea[i])) return false;
            return true;
        }

        Mask LandMask()
        {
            if (lm != null) return lm;
            int GS = 5, W = (int)Math.Ceiling(Data.MapW / GS) + 1, H = (int)Math.Ceiling(Data.MapH / GS) + 1;
            var m = new byte[W * H];
            for (int y = 0; y < H; y++) for (int x = 0; x < W; x++) m[y * W + x] = (byte)(IsLand(x * GS, y * GS) ? 1 : 0);
            lm = new Mask { GS = GS, W = W, H = H, M = m };
            return lm;
        }

        bool LandLine(P2 a, P2 b, double tol)
        {
            double L = Math.Sqrt((b.X - a.X) * (b.X - a.X) + (b.Y - a.Y) * (b.Y - a.Y));
            int n = Math.Max(2, (int)Math.Ceiling(L / 2.5));
            for (int i = 0; i <= n; i++)
            {
                double d = L * i / n;
                if (d < tol || L - d < tol) continue;
                if (!IsLand(a.X + (b.X - a.X) * i / n, a.Y + (b.Y - a.Y) * i / n)) return false;
            }
            return true;
        }

        // Basit ikili yığın (en küçük f önce)
        class Heap
        {
            readonly List<double> f = new List<double>();
            readonly List<int> id = new List<int>();
            public int Count { get { return f.Count; } }
            void Swap(int a, int b)
            {
                double tf = f[a]; f[a] = f[b]; f[b] = tf;
                int ti = id[a]; id[a] = id[b]; id[b] = ti;
            }
            public void Push(double fv, int i)
            {
                f.Add(fv); id.Add(i);
                int c = f.Count - 1;
                while (c > 0)
                {
                    int q = (c - 1) >> 1;
                    if (f[q] <= f[c]) break;
                    Swap(q, c); c = q;
                }
            }
            public int Pop()
            {
                int top = id[0];
                int last = f.Count - 1;
                f[0] = f[last]; id[0] = id[last];
                f.RemoveAt(last); id.RemoveAt(last);
                if (f.Count > 0)
                {
                    int c = 0;
                    for (;;)
                    {
                        int l = 2 * c + 1, r = l + 1, mm = c;
                        if (l < f.Count && f[l] < f[mm]) mm = l;
                        if (r < f.Count && f[r] < f[mm]) mm = r;
                        if (mm == c) break;
                        Swap(mm, c); c = mm;
                    }
                }
                return top;
            }
        }

        public List<P2> AStar(P2 sa, P2 sb)
        {
            var mk = LandMask();
            int GS = mk.GS, W = mk.W, H = mk.H; var m = mk.M;
            Func<P2, int> near = p =>
            {
                int x0 = (int)Math.Round(p.X / GS, MidpointRounding.AwayFromZero), y0 = (int)Math.Round(p.Y / GS, MidpointRounding.AwayFromZero);
                int best = -1; double bd = 1e9;
                for (int r = 0; r <= 8 && best < 0; r++)
                    for (int dy = -r; dy <= r; dy++)
                        for (int dx = -r; dx <= r; dx++)
                        {
                            int x = x0 + dx, y = y0 + dy;
                            if (x < 0 || y < 0 || x >= W || y >= H || m[y * W + x] == 0) continue;
                            double d = dx * dx + dy * dy;
                            if (d < bd) { bd = d; best = y * W + x; }
                        }
                return best;
            };
            int s0 = near(sa), t0 = near(sb);
            if (s0 < 0 || t0 < 0) return null;
            var gc = new float[W * H]; for (int i = 0; i < gc.Length; i++) gc[i] = 1e9f;
            var fr = new int[W * H]; for (int i = 0; i < fr.Length; i++) fr[i] = -1;
            var cl = new byte[W * H];
            var hp = new Heap();
            int tx = t0 % W, ty = t0 / W;
            Func<int, double> hz = i => Math.Sqrt((double)((i % W - tx) * (i % W - tx) + (i / W - ty) * (i / W - ty))) * GS;
            gc[s0] = 0; hp.Push(hz(s0), s0);
            bool found = false;
            while (hp.Count > 0)
            {
                int i = hp.Pop();
                if (cl[i] != 0) continue;
                cl[i] = 1;
                if (i == t0) { found = true; break; }
                int x = i % W, y = i / W;
                for (int dy = -1; dy <= 1; dy++)
                    for (int dx = -1; dx <= 1; dx++)
                    {
                        if (dx == 0 && dy == 0) continue;
                        int nx = x + dx, ny = y + dy;
                        if (nx < 0 || ny < 0 || nx >= W || ny >= H) continue;
                        int j = ny * W + nx;
                        if (m[j] == 0 || cl[j] != 0) continue;
                        float ng = gc[i] + (float)((dx != 0 && dy != 0 ? 1.414 : 1) * GS);
                        if (ng < gc[j]) { gc[j] = ng; fr[j] = i; hp.Push(ng + hz(j), j); }
                    }
            }
            if (!found) return null;
            var cells = new List<P2>();
            for (int i = t0; i >= 0; i = fr[i]) cells.Insert(0, new P2((i % W) * GS, (i / W) * GS));
            var P = new List<P2>(); P.Add(sa); P.AddRange(cells); P.Add(sb);
            var res = new List<P2>(); res.Add(sa);
            int i0 = 0;
            while (i0 < P.Count - 1)
            {
                int j = i0 + 1;
                while (j + 1 < P.Count && LandLine(P[i0], P[j + 1], 4)) j++;
                res.Add(P[j]);
                i0 = j;
            }
            return res;
        }

        public double WaterKm(int a, int b)
        {
            var A = g.D[a]; var B = g.D[b];
            double L = Math.Sqrt((B.X - A.X) * (B.X - A.X) + (B.Y - A.Y) * (B.Y - A.Y));
            int n = Math.Max(2, (int)Math.Ceiling(L / 3));
            double w = 0;
            for (int i = 0; i <= n; i++)
            {
                double t = (double)i / n, x = A.X + (B.X - A.X) * t, y = A.Y + (B.Y - A.Y) * t;
                if (!InPoly(x, y, Out)) { w += L / n; continue; }
                bool inSea = false;
                for (int s = 0; s < Sea.Length; s++) if (InPoly(x, y, Sea[s])) { inSea = true; break; }
                if (inSea) w += L / n;
            }
            return w;
        }

        public static double PLen(P2 A, List<P2> pts, P2 B)
        {
            double L = 0; P2 p = A;
            for (int i = 0; i <= pts.Count; i++)
            {
                P2 q = i < pts.Count ? pts[i] : B;
                L += Math.Sqrt((q.X - p.X) * (q.X - p.X) + (q.Y - p.Y) * (q.Y - p.Y));
                p = q;
            }
            return L;
        }

        public LandPathResult LandPath(int a, int b)
        {
            // Uluslararası bağlantı komşu ülkeler arasında sınır geçişi olarak çizilir.
            // Ülke projeksiyonları farklı olabildiğinden sınır ötesi hat düz çizgiyle kurulur.
            if (!string.IsNullOrEmpty(g.D[a].countryId) && !string.IsNullOrEmpty(g.D[b].countryId) && g.D[a].countryId != g.D[b].countryId)
            {
                var A = new P2(g.D[a].X, g.D[a].Y);
                var B = new P2(g.D[b].X, g.D[b].Y);
                return new LandPathResult { Pts = new List<P2>(), Len = PLen(A, new List<P2>(), B) };
            }
            int lo = Math.Min(a, b), hi = Math.Max(a, b);
            string key = lo + "_" + hi;
            LandPathResult r;
            if (!lpc.TryGetValue(key, out r))
            {
                var A = new P2(g.D[lo].X, g.D[lo].Y); var B = new P2(g.D[hi].X, g.D[hi].Y);
                var pts = new List<P2>();
                if (WaterKm(lo, hi) > 8)
                {
                    var w = AStar(A, B);
                    if (w != null)
                        for (int i = 1; i < w.Count - 1; i++)
                            pts.Add(new P2(Math.Round(w[i].X * 10, MidpointRounding.AwayFromZero) / 10, Math.Round(w[i].Y * 10, MidpointRounding.AwayFromZero) / 10));
                }
                r = new LandPathResult { Pts = pts, Len = PLen(A, pts, B) };
                lpc[key] = r;
            }
            if (a == lo) return r;
            var rev = new List<P2>(r.Pts); rev.Reverse();
            return new LandPathResult { Pts = rev, Len = r.Len };
        }
    }
}
