// RAILINE Unity görünüm katmanı. Sahne kurulumu gerektirmez: oyun açılınca kendini kurar.
// Çizim: OnGUI içinde GL ile (her render pipeline'da çalışır), arayüz: IMGUI.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

namespace Railine
{
    public partial class RailineView : MonoBehaviour
    {
        static bool created;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (created) return; created = true;
            if (Camera.allCamerasCount == 0)
            {
                var c = new GameObject("RailineCamera").AddComponent<Camera>();
                c.clearFlags = CameraClearFlags.SolidColor; c.backgroundColor = Color.black;
            }
            var go = new GameObject("RAILINE");
            DontDestroyOnLoad(go);
            go.AddComponent<RailineView>();
            go.AddComponent<LofiMusic>();
        }

        // ---- Durum ----
        Game g; SaveData saved; LofiMusic music;
        bool inMenu = true, inSettings; string menuLang = "en";
        public bool dark;
        bool dm; int sel = -1; int tab = 1; Vector2 scroll;
        double k = 1, k0 = 1, ox, oy; float cw, ch; Rect mapR; int lastW, lastH;
        Vector2 mp; bool hasMp, pressing; Vector2 pressPos; float mv;
        float acc, sv; bool resetConfirm; float resetT;
        const float PanelW = 410f, HudH = 62f;
        string SavePath { get { return Path.Combine(Application.persistentDataPath, "railine_save.json"); } }

        void Awake()
        {
            menuLang = PlayerPrefs.GetString("railine-menu-language-v1", "en");
            dark = PlayerPrefs.GetInt("railine-dark", 1) == 1;
            try { if (File.Exists(SavePath)) saved = JsonUtility.FromJson<SaveData>(File.ReadAllText(SavePath)); } catch (Exception) { saved = null; }
            g = new Game(saved);
            g.paused = true;
            music = GetComponent<LofiMusic>();
            Application.targetFrameRate = 60;
        }

        void Start() { if (music != null) music.Muted = g.muted != 0; }

        void StartNew()
        {
            try { if (File.Exists(SavePath)) File.Delete(SavePath); } catch (Exception) { }
            saved = null; g = new Game(null); g.paused = false; inMenu = false; lastW = 0; tab = 1; scroll = Vector2.zero;
            if (music != null) music.Muted = false;
        }

        void SaveNow()
        {
            try { File.WriteAllText(SavePath, JsonUtility.ToJson(g.ToSave())); saved = g.ToSave(); } catch (Exception) { }
        }

        void OnApplicationPause(bool p) { if (p && g != null && !inMenu) SaveNow(); }
        void OnApplicationQuit() { if (g != null && !inMenu) SaveNow(); }

        void Update()
        {
            if (g == null) return;
            g.Now = Time.realtimeSinceStartup; g.TickAsk();
            float dt = Mathf.Min(.1f, Time.unscaledDeltaTime);
            if (!inMenu && !g.paused) for (int q = 0; q < g.speed; q++) g.Step(dt);
            acc += dt; sv += dt;
            if (acc > .25f) { acc = 0; g.Housekeeping(); }
            if (!inMenu && (g.NeedSave || sv > 4f)) { SaveNow(); g.NeedSave = false; sv = 0; }
            if (resetConfirm && Time.realtimeSinceStartup > resetT) resetConfirm = false;
        }

        // ---- Harita dönüşümü ----
        float sx(double X) { return (float)(X * k + ox); }
        float sy(double Y) { return (float)(Y * k + oy); }
        void Fit()
        {
            k = k0 = Math.Min(cw / (Data.MapW + 50), ch / (Data.MapH + 47));
            ox = mapR.x + (cw - Data.MapW * k) / 2; oy = mapR.y + (ch - Data.MapH * k) / 2 + 10 * k;
        }
        // Yerleşim: tüm pencere genişliği; başlık, HUD kartları, araç çubuğu + harita | yan panel (haritayla aynı yükseklik)
        Rect hdrR, hudR, tbR, panelR, tutR; bool wideL, lastTut;
        void Layout()
        {
            bool tutOn = g != null && g.tu < g.TS().Length && !inMenu;
            if (Screen.width == lastW && Screen.height == lastH && tutOn == lastTut) return;
            wideL = Screen.width > 900;
            float W = Mathf.Min(Screen.width, 2400f), pad = Mathf.Clamp(Screen.width * .015f, 10f, 28f);
            float x0 = (Screen.width - W) / 2f + pad, w = W - 2 * pad;
            hdrR = new Rect(x0, 10, w, 36);
            hudR = new Rect(x0, 52, w, wideL ? 56f : 122f);
            float top = hudR.yMax + 12f;
            tbR = new Rect(x0, top, w, 36);
            float mt = top + 44f;
            if (wideL)
            {
                float gap = 14f, rw = Mathf.Clamp(w * .27f, 380f, 520f), lw = w - gap - rw;
                float reserve = tutOn ? 150f : 0f;
                float mh = Screen.height - mt - 16f - reserve;
                mapR = new Rect(x0, mt, lw, Mathf.Max(240f, mh));
                tbR.width = lw;
                panelR = new Rect(x0 + lw + gap, top, rw, mapR.yMax - top);
                tutR = new Rect(x0, mapR.yMax + 10f, lw, reserve > 0 ? reserve - 10f : 0f);
            }
            else
            {
                float mh = Mathf.Max(200f, Screen.height * .42f);
                mapR = new Rect(x0, mt, w, mh);
                panelR = new Rect(x0, mapR.yMax + 10f, w, Mathf.Max(120f, Screen.height - mapR.yMax - 20f));
                tutR = new Rect(0, 0, 0, 0);
            }
            cw = mapR.width; ch = mapR.height;
            bool first = lastW == 0; bool atFit = first || Math.Abs(k - k0) < 1e-9;
            double old = k0; k0 = Math.Min(cw / (Data.MapW + 50), ch / (Data.MapH + 47));
            if (atFit || old <= 0) Fit();
            lastW = Screen.width; lastH = Screen.height; lastTut = tutOn;
        }
        void ZoomAt(double f, float x, float y)
        {
            double n = Math.Max(k0, Math.Min(k0 * 8, k * f));
            ox = x - (x - ox) * n / k; oy = y - (y - oy) * n / k; k = n;
            if (Math.Abs(k - k0) < 1e-9) Fit();
        }

        // ---- Renk ----
        static readonly Dictionary<string, Color> cc = new Dictionary<string, Color>();
        public static Color C(string hex)
        {
            Color c; if (cc.TryGetValue(hex, out c)) return c;
            if (!ColorUtility.TryParseHtmlString(hex, out c)) c = Color.magenta; cc[hex] = c; return c;
        }
        static Color A(Color c, float a) { return new Color(c.r, c.g, c.b, a); }

        // ---- GL ilkelleri (üçgen toplu çizim) ----
        Material mat; bool glOn;
        void GlBegin()
        {
            if (mat == null)
            {
                var sh = Shader.Find("Hidden/Internal-Colored");
                mat = new Material(sh); mat.hideFlags = HideFlags.HideAndDontSave;
                mat.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
                mat.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                mat.SetInt("_Cull", (int)UnityEngine.Rendering.CullMode.Off);
                mat.SetInt("_ZWrite", 0);
            }
            mat.SetPass(0);
            GL.PushMatrix(); GL.LoadPixelMatrix(0, Screen.width, Screen.height, 0);
            GL.Begin(GL.TRIANGLES); glOn = true;
        }
        void GlEnd() { GL.End(); GL.PopMatrix(); glOn = false; }
        void V(Vector2 p, Color c) { GL.Color(c); GL.Vertex3(p.x, p.y, 0); }
        void Tri(Vector2 a, Vector2 b, Vector2 c, Color col) { V(a, col); V(b, col); V(c, col); }
        void Quad(Vector2 a, Vector2 b, Vector2 c, Vector2 d, Color col) { Tri(a, b, c, col); Tri(a, c, d, col); }
        void FillRect(float x, float y, float w, float h, Color c) { Quad(new Vector2(x, y), new Vector2(x + w, y), new Vector2(x + w, y + h), new Vector2(x, y + h), c); }
        void Seg(Vector2 a, Vector2 b, float w, Color c)
        {
            Vector2 d = b - a; float l = d.magnitude; if (l < 1e-4f) return;
            Vector2 n = new Vector2(-d.y, d.x) / l * (w * .5f);
            Quad(a + n, b + n, b - n, a - n, c);
        }
        void Disc(Vector2 c, float r, Color col, int n = 18)
        {
            for (int i = 0; i < n; i++)
            {
                float a0 = i * 6.2832f / n, a1 = (i + 1) * 6.2832f / n;
                Tri(c, c + new Vector2(Mathf.Cos(a0), Mathf.Sin(a0)) * r, c + new Vector2(Mathf.Cos(a1), Mathf.Sin(a1)) * r, col);
            }
        }
        void Arc(Vector2 c, float r, float a0, float a1, float w, Color col)
        {
            int n = Mathf.Max(4, (int)(Mathf.Abs(a1 - a0) / 6.2832f * 28));
            Vector2 prev = c + new Vector2(Mathf.Cos(a0), Mathf.Sin(a0)) * r;
            for (int i = 1; i <= n; i++)
            {
                float a = a0 + (a1 - a0) * i / n; Vector2 p = c + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * r;
                Seg(prev, p, w, col); prev = p;
            }
        }
        void Ring(Vector2 c, float r, float w, Color col) { Arc(c, r, 0, 6.2832f, w, col); }
        void RotQuad(Vector2 c, float ang, float L, float H, Color col)
        {
            float ca = Mathf.Cos(ang), sa = Mathf.Sin(ang);
            Func<float, float, Vector2> t = (x, y) => new Vector2(c.x + x * ca - y * sa, c.y + x * sa + y * ca);
            Quad(t(-L / 2, -H / 2), t(L / 2, -H / 2), t(L / 2, H / 2), t(-L / 2, H / 2), col);
        }
        void Polyline(IList<Vector2> p, float w, Color c, bool closed = false)
        {
            for (int i = 1; i < p.Count; i++) Seg(p[i - 1], p[i], w, c);
            if (closed && p.Count > 2) Seg(p[p.Count - 1], p[0], w, c);
            if (w > 3f) for (int i = 1; i < p.Count - 1; i++) Disc(p[i], w * .5f, c, 8);
        }
        void Dashed(IList<Vector2> p, float dash, float gap, float w, Color c)
        {
            float need = 0; bool on = true; float left = dash;
            for (int i = 1; i < p.Count; i++)
            {
                Vector2 a = p[i - 1], b = p[i]; float L = (b - a).magnitude; if (L < 1e-4f) continue; Vector2 d = (b - a) / L; float pos = 0;
                while (pos < L)
                {
                    float step = Mathf.Min(left, L - pos);
                    if (on) Seg(a + d * pos, a + d * (pos + step), w, c);
                    pos += step; left -= step;
                    if (left <= 1e-5f) { on = !on; left = on ? dash : gap; }
                }
            }
            need = 0; if (need > 0) { }
        }

        // ---- Çokgen üçgenleme (kulak kesme), bir kez hesaplanır ----
        static int[] Triangulate(P2[] pts)
        {
            int n = pts.Length; var idx = new List<int>(); for (int i = 0; i < n; i++) idx.Add(i);
            double area = 0; for (int i = 0; i < n; i++) { int j = (i + 1) % n; area += pts[i].X * pts[j].Y - pts[j].X * pts[i].Y; }
            bool ccw = area > 0; var res = new List<int>(); int guard = 0;
            Func<int, int, int, bool> convex = (a, b, c) =>
            {
                double cr = (pts[b].X - pts[a].X) * (pts[c].Y - pts[b].Y) - (pts[b].Y - pts[a].Y) * (pts[c].X - pts[b].X);
                return ccw ? cr > 0 : cr < 0;
            };
            while (idx.Count > 3 && guard++ < 20000)
            {
                bool cut = false;
                for (int i = 0; i < idx.Count; i++)
                {
                    int a = idx[(i + idx.Count - 1) % idx.Count], b = idx[i], c = idx[(i + 1) % idx.Count];
                    if (!convex(a, b, c)) continue;
                    bool inside = false;
                    foreach (int q in idx)
                    {
                        if (q == a || q == b || q == c) continue;
                        if (PtInTri(pts[q], pts[a], pts[b], pts[c])) { inside = true; break; }
                    }
                    if (inside) continue;
                    res.Add(a); res.Add(b); res.Add(c); idx.RemoveAt(i); cut = true; break;
                }
                if (!cut) { res.Add(idx[0]); res.Add(idx[1]); res.Add(idx[2]); idx.RemoveAt(1); }
            }
            if (idx.Count == 3) { res.Add(idx[0]); res.Add(idx[1]); res.Add(idx[2]); }
            return res.ToArray();
        }
        static bool PtInTri(P2 p, P2 a, P2 b, P2 c)
        {
            double d1 = (p.X - b.X) * (a.Y - b.Y) - (a.X - b.X) * (p.Y - b.Y);
            double d2 = (p.X - c.X) * (b.Y - c.Y) - (b.X - c.X) * (p.Y - c.Y);
            double d3 = (p.X - a.X) * (c.Y - a.Y) - (c.X - a.X) * (p.Y - a.Y);
            bool neg = d1 < 0 || d2 < 0 || d3 < 0, pos = d1 > 0 || d2 > 0 || d3 > 0;
            return !(neg && pos);
        }
        int[] outTri; int[][] seaTri;
        void FillWorldPoly(P2[] P, int[] tri, Color col)
        {
            for (int i = 0; i + 2 < tri.Length; i += 3)
                Tri(new Vector2(sx(P[tri[i]].X), sy(P[tri[i]].Y)), new Vector2(sx(P[tri[i + 1]].X), sy(P[tri[i + 1]].Y)), new Vector2(sx(P[tri[i + 2]].X), sy(P[tri[i + 2]].Y)), col);
        }
        List<Vector2> ScreenPoly(P2[] P) { var l = new List<Vector2>(P.Length); foreach (var q in P) l.Add(new Vector2(sx(q.X), sy(q.Y))); return l; }

        // ---- Ray geometrisi (ePoly/polyAt/pathPoly) ----
        class Poly { public Vector2[] p; public float[] c; public float L; }
        readonly Dictionary<int, Poly> epc = new Dictionary<int, Poly>();
        Poly EPoly(int i)
        {
            Poly cached; if (epc.TryGetValue(i, out cached)) return cached;
            var E = g.E; var D = g.D; var e = E[i];
            int lo = Math.Min(e.a, e.b), hi = Math.Max(e.a, e.b);
            var L0 = new List<int>(g.eidT[lo][hi]); var f = E[L0.Min()];
            var bs = new List<Vector2>(); bs.Add(new Vector2(sx(D[f.a].X), sy(D[f.a].Y)));
            foreach (var q in f.pts) bs.Add(new Vector2(sx(q.X), sy(q.Y)));
            bs.Add(new Vector2(sx(D[f.b].X), sy(D[f.b].Y)));
            var cum = new List<float> { 0 };
            for (int q = 1; q < bs.Count; q++) cum.Add(cum[q - 1] + (bs[q] - bs[q - 1]).magnitude);
            float Lt = cum[cum.Count - 1]; if (Lt <= 0) Lt = 1;
            float dx = bs[bs.Count - 1].x - bs[0].x, dy = bs[bs.Count - 1].y - bs[0].y, len = Mathf.Sqrt(dx * dx + dy * dy); if (len <= 0) len = 1;
            float sg = (Mathf.Abs(dy) <= Mathf.Abs(dx) && dx / len > 0) ? -1 : 1;
            L0 = L0.OrderBy(q => E[q].kl).ToList();
            float off = (L0.IndexOf(i) - (L0.Count - 1) / 2f) * 8f * Mathf.Pow((float)(k / k0), .45f) * sg;
            float R = Mathf.Min(40, Lt * .3f); int n = Mathf.Max(2, Mathf.CeilToInt(Lt / 5));
            var pts = new List<Vector2>(); int seg = 1;
            for (int q = 0; q <= n; q++)
            {
                float s = Lt * q / n;
                while (seg < cum.Count - 1 && cum[seg] < s) seg++;
                Vector2 a = bs[seg - 1], b = bs[seg]; float den = cum[seg] - cum[seg - 1]; if (den == 0) den = 1; float t = (s - cum[seg - 1]) / den;
                float tx = b.x - a.x, ty = b.y - a.y, tl = Mathf.Sqrt(tx * tx + ty * ty); if (tl <= 0) tl = 1; tx /= tl; ty /= tl;
                float u = Mathf.Min(1, Mathf.Min(s / R, (Lt - s) / R)), rp = u * u * (3 - 2 * u);
                pts.Add(new Vector2(a.x + (b.x - a.x) * t - ty * off * rp, a.y + (b.y - a.y) * t + tx * off * rp));
            }
            if (e.a != f.a) pts.Reverse();
            var c = new float[pts.Count]; for (int q = 1; q < pts.Count; q++) c[q] = c[q - 1] + (pts[q] - pts[q - 1]).magnitude;
            var r = new Poly { p = pts.ToArray(), c = c, L = c[c.Length - 1] > 0 ? c[c.Length - 1] : 1 };
            epc[i] = r; return r;
        }
        Vector3 PolyAt(int i, int from, double p)
        {
            var e = g.E[i]; var P = EPoly(i); double q = from == e.a ? p : 1 - p;
            float tg = (float)Math.Max(0, Math.Min(1, q)) * P.L; var c = P.c; int s = 1;
            while (s < c.Length - 1 && c[s] < tg) s++;
            Vector2 a = P.p[s - 1], b = P.p[s]; float den = c[s] - c[s - 1]; if (den == 0) den = 1; float t = (tg - c[s - 1]) / den;
            float ang = Mathf.Atan2(b.y - a.y, b.x - a.x); if (from != e.a) ang += Mathf.PI;
            return new Vector3(a.x + (b.x - a.x) * t, a.y + (b.y - a.y) * t, ang);
        }
        List<Vector2> PathTo(Poly P, float f)
        {
            var r = new List<Vector2>(); float t = f * P.L; r.Add(P.p[0]);
            for (int q = 1; q < P.p.Length; q++)
            {
                if (P.c[q] <= t) r.Add(P.p[q]);
                else { float den = P.c[q] - P.c[q - 1]; if (den == 0) den = 1; float s = (t - P.c[q - 1]) / den; r.Add(P.p[q - 1] + (P.p[q] - P.p[q - 1]) * s); break; }
            }
            return r;
        }
        Color KCol(Edge e) { return e.kl == 1 ? C("#e5484d") : e.kl == 2 ? C("#a855f7") : C(e.col ?? "#8b97a4"); }

        // ---- Etiketler ----
        struct Lbl { public string s; public float x, y; public int b; public float alpha; }
        readonly List<Lbl> lbls = new List<Lbl>();
        struct Pal { public Color sea, land, edge, rail, acc, gold, ink, lockc, hub; }
        Pal pal;
        void SetPal()
        {
            pal = dark ? new Pal { sea = C("#0a1826"), land = C("#183a36"), edge = C("#2f6b5f"), rail = C("#6b7f93"), acc = C("#7c98ff"), gold = C("#ffb02e"), ink = C("#e9f0f7"), lockc = C("#9bb0c4"), hub = C("#ffb02e") }
                       : new Pal { sea = C("#bfe0f2"), land = C("#dfeccf"), edge = C("#9bbf86"), rail = C("#8b97a4"), acc = C("#2b59ff"), gold = C("#c98400"), ink = C("#0b1b2b"), lockc = C("#7b8794"), hub = C("#e07a00") };
        }

        // ---- Harita çizimi ----
        void DrawMapShapes(float t)
        {
            var D = g.D; var E = g.E; var geo = g.geo; SetPal();
            if (outTri == null) { outTri = Triangulate(geo.Out); seaTri = geo.Sea.Select(Triangulate).ToArray(); }
            FillRect(mapR.x, mapR.y, mapR.width, mapR.height, pal.sea);
            FillWorldPoly(geo.Out, outTri, pal.land);
            Polyline(ScreenPoly(geo.Out), 2f, pal.edge, true);
            for (int s = 0; s < geo.Sea.Length; s++) { FillWorldPoly(geo.Sea[s], seaTri[s], pal.sea); Polyline(ScreenPoly(geo.Sea[s]), 1.2f, pal.edge, true); }
            foreach (var st in geo.Strait) Polyline(ScreenPoly(st), (float)Math.Max(2.5, 6 * k), pal.sea);

            epc.Clear(); double gm = g.Gm();
            for (int i = 0; i < E.Count; i++)
            {
                var e = E[i];
                if (!e.done) { DrawBuild(e, i, gm); continue; }
                var P = EPoly(i); var pl = new List<Vector2>(P.p);
                if (e.kl > 0 || (e.col != null && e.col != "#8b97a4")) Polyline(pl, 6f, dark ? C("#05101a") : C("#3b4b5c"));
                float w = e.kl > 0 ? 3f : 1.8f; Color rc = e.kl > 0 ? KCol(e) : C(e.col ?? (dark ? "#6b7f93" : "#8b97a4"));
                Polyline(pl, w, rc);
                Dashed(pl, 1.5f, 5f, w + 4f, A(rc, .6f));
                if (e.el || e.HasEE)
                {
                    float f = e.el ? 1 : (float)Math.Max(0, Math.Min(1, (gm - e.eb) / (e.ee - e.eb)));
                    Dashed(PathTo(P, f), 2f, 6f, 1.6f, C("#facc15"));
                }
            }
            var hs = new HashSet<int>(); if (g.selE >= 0) hs.Add(g.selE);
            if (g.selT >= 0 && g.selT < g.trains.Count)
            {
                var tp = g.trains[g.selT].P;
                for (int q = 1; q < tp.Count; q++) { int kk = g.EAt(tp[q - 1], tp[q], g.ReqT(g.trains[g.selT])); if (kk >= 0) hs.Add(kk); }
            }
            foreach (int i in hs) if (i < E.Count && E[i].done) Polyline(new List<Vector2>(EPoly(i).p), 5f, C("#ff2d2d"));

            // trenler
            foreach (var tr in g.trains)
            {
                bool qq = tr.state == TState.Queue;
                int ia = qq ? tr.idx - tr.dir : tr.idx, ib = qq ? tr.idx : tr.idx + tr.dir;
                int ca = tr.P[Mathf.Clamp(ia, 0, tr.P.Count - 1)]; int cbi = ib >= 0 && ib < tr.P.Count ? tr.P[ib] : ca;
                var A_ = D[ca]; var B_ = D[cbi]; int ei = cbi != ca ? g.EAt(ca, cbi, g.ReqT(tr)) : -1;
                double p = tr.state == TState.Wait || tr.state == TState.Idle ? 0 : qq ? 1 : tr.p;
                float x, y, an;
                if (ei >= 0 && E[ei].done) { var pa = PolyAt(ei, ca, p); x = pa.x; y = pa.y; an = pa.z; }
                else { x = sx(A_.X + (B_.X - A_.X) * p); y = sy(A_.Y + (B_.Y - A_.Y) * p); an = Mathf.Atan2((float)(B_.Y - A_.Y), (float)(B_.X - A_.X)); }
                float L = tr.kind == 'f' ? 20 : tr.kind == 't' ? 22 : 8 + tr.ty * 3;
                RotQuad(new Vector2(x, y), an, L + 3, 9, Color.white);
                RotQuad(new Vector2(x, y), an, L, 6, C(g.TY(tr).col));
                tr.sx = x; tr.sy = y;
            }
            // gece örtüsü
            {
                double h = (gm % 1440) / 60.0; double n = h < 5 ? 1 : h < 7 ? (7 - h) / 2 : h < 19 ? 0 : h < 21 ? (h - 19) / 2 : 1;
                if (n > 0) FillRect(mapR.x, mapR.y, mapR.width, mapR.height, new Color(6 / 255f, 14 / 255f, 40 / 255f, (float)(.5 * n)));
            }
            // şehirler
            lbls.Clear();
            var TSx = g.TS(); var st2 = g.tu < TSx.Length ? TSx[g.tu] : null;
            for (int i = 0; i < D.Count; i++)
            {
                var d = D[i]; float x = sx(d.X), y = sy(d.Y), r = d.h ? 8 : 4.5f; bool u = g.lv[i] > 0;
                if (u) { float f = Mathf.Min(1, (float)(g.w[i] / g.Cap(i))); if (f > 0) Arc(new Vector2(x, y), r + 4, -Mathf.PI / 2, -Mathf.PI / 2 + 6.283f * f, 2.5f, pal.acc); }
                Vector2 c = new Vector2(x, y);
                if (u)
                {
                    Color fill = d.h ? pal.hub : pal.acc;
                    if (d.h) { FillRect(x - r - 1.5f, y - r - 1.5f, 2 * r + 3, 2 * r + 3, Color.white); FillRect(x - r, y - r, 2 * r, 2 * r, fill); }
                    else { Disc(c, r + 1.5f, Color.white); Disc(c, r, fill); }
                }
                else
                {
                    Color bg = dark ? C("#0b1824") : C("#f4f6f9");
                    if (d.h) { FillRect(x - r - 1.5f, y - r - 1.5f, 2 * r + 3, 2 * r + 3, pal.lockc); FillRect(x - r + .5f, y - r + .5f, 2 * r - 1, 2 * r - 1, bg); }
                    else { Disc(c, r + 1.5f, pal.lockc); Disc(c, r - .3f, bg); }
                    float lx = x + r + 2, ly = y - r - 1; FillRect(lx - 3, ly - 1, 6, 5, pal.lockc); Arc(new Vector2(lx, ly - 1), 2, Mathf.PI, 6.283f, 1.3f, pal.lockc);
                }
                if (sel == i) Ring(c, r + 4 + Mathf.Sin(t * 4) * 1.5f, 1.5f, pal.acc);
                if (dm && u) Ring(c, r + 4, 1.5f, A(pal.acc, .5f));
            }
            // yeni ray önizleme
            if (dm && sel >= 0 && hasMp)
            {
                float tx = mp.x, ty = mp.y; int tj = -1; float bd = 22;
                for (int j = 0; j < D.Count; j++) if (g.lv[j] > 0 && j != sel) { float q = Mathf.Sqrt(Mathf.Pow(sx(D[j].X) - mp.x, 2) + Mathf.Pow(sy(D[j].Y) - mp.y, 2)); if (q < bd) { bd = q; tj = j; } }
                if (tj >= 0) { tx = sx(D[tj].X); ty = sy(D[tj].Y); }
                var pr = new List<Vector2> { new Vector2(sx(D[sel].X), sy(D[sel].Y)) };
                if (tj >= 0) foreach (var q in g.geo.LandPath(sel, tj).Pts) pr.Add(new Vector2(sx(q.X), sy(q.Y)));
                pr.Add(new Vector2(tx, ty));
                Polyline(pr, 3f, pal.acc); Dashed(pr, 1.5f, 5f, 7f, A(pal.acc, .7f));
                if (tj >= 0)
                {
                    List<int> L; bool has = g.eidT[sel].TryGetValue(tj, out L) && L.Any(ii => E[ii].kl == g.bt);
                    string txt = has ? "zaten var" : Game.Fmt(g.Rcost(sel, tj, g.bt)) + " · " + Game.FmtDur(g.Bdur(sel, tj, g.bt)) + (g.PathF(sel, tj, new[] { 0, 2, 3 }[g.bt]) != null ? " (dolaylı bağlı)" : "");
                    lbls.Add(new Lbl { s = txt, x = tx, y = ty + 26, b = 2, alpha = 1 });
                }
            }
            // eğitim vurgusu
            if (st2 != null && st2[3] != null) { var d = D[g.Ix(st2[3])]; Ring(new Vector2(sx(d.X), sy(d.Y)), 18 + Mathf.Sin(t * 5) * 4, 3f, C("#ff3b6b")); }
        }

        void DrawBuild(Edge e, int i, double gm)
        {
            var P = EPoly(i); float f = (float)Math.Max(0, Math.Min(1, (gm - e.bs) / (e.be - e.bs)));
            var pl = new List<Vector2>(P.p);
            Dashed(pl, 4f, 5f, 1.5f, A(C("#ff8a1f"), .55f));
            var part = PathTo(P, f); Color kc = KCol(e);
            Polyline(part, 3f, kc); Dashed(part, 1.5f, 5f, 7f, A(kc, .6f));
            var h = PolyAt(i, e.a, f);
            RotQuad(new Vector2(h.x, h.y), h.z, 22, 8, C("#7c4a1e"));
            Disc(new Vector2(h.x, h.y - 12), 6, C("#facc15"), 10);
            lbls.Add(new Lbl { s = "%" + (int)Math.Floor(f * 100), x = h.x, y = h.y - 36, b = 5, alpha = 1 });
        }

        // Etiketleri GUI ile çiz (şehir adları + yer tutucular)
        GUIStyle lblS;
        void EnsureLblStyle() { if (lblS == null) { lblS = new GUIStyle(GUI.skin.label); lblS.alignment = TextAnchor.MiddleCenter; lblS.wordWrap = false; lblS.clipping = TextClipping.Overflow; lblS.padding = new RectOffset(0, 0, 0, 0); } }
        void DrawLabel(string s, float x, float y, int b, float alpha = 1)
        {
            EnsureLblStyle();
            int fs = (b == 4 || b == 1) ? 12 : (b == 2 || b == 5) ? (b == 5 ? 10 : 12) : 9;
            if (b == 0 || b == 3) fs = 9; if (b == 1 || b == 4) fs = 12; if (b == 2) fs = 12;
            lblS.fontSize = fs; lblS.fontStyle = (b == 1 || b == 2 || b == 4 || b == 5) ? FontStyle.Bold : (b == 3 ? FontStyle.Italic : FontStyle.Normal);
            var sz = lblS.CalcSize(new GUIContent(s)); var r = new Rect(x - sz.x / 2 - 2, y - fs - 1, sz.x + 4, fs + 6);
            Color main = b == 3 ? pal.lockc : b == 4 ? (dark ? C("#b68a45") : C("#c08a3e")) : b == 2 ? pal.ink : b == 5 ? C("#b45309") : b == 1 ? pal.hub : (dark ? C("#b8c7d6") : C("#41556b"));
            Color halo = dark ? C("#08121d") : Color.white;
            GUI.color = A(halo, alpha);
            foreach (var o in new[] { new Vector2(-1, -1), new Vector2(1, -1), new Vector2(-1, 1), new Vector2(1, 1), new Vector2(0, 1.5f), new Vector2(0, -1.5f) })
                GUI.Label(new Rect(r.x + o.x, r.y + o.y, r.width, r.height), s, lblS);
            GUI.color = A(main, alpha); GUI.Label(r, s, lblS); GUI.color = Color.white;
        }

        void DrawMapLabels(float t)
        {
            var D = g.D;
            foreach (var l in lbls) DrawLabel(l.s, l.x, l.y, l.b, l.alpha);
            EnsureLblStyle();
            var pl = new List<float[]>();
            for (int i = 0; i < D.Count; i++) { float r = D[i].h ? 8 : 4.5f, x = sx(D[i].X), y = sy(D[i].Y); pl.Add(new[] { x - r - 2, y - r - 2, x + r + 2, y + r + 2 }); }
            var order = Enumerable.Range(0, D.Count).OrderByDescending(i => D[i].h ? 1 : 0).ThenByDescending(i => g.lv[i] > 0 ? 1 : 0).ThenByDescending(i => g.POP[i]).ToList();
            foreach (int i in order)
            {
                var d = D[i]; float r = d.h ? 8 : 4.5f, x = sx(d.X), y = sy(d.Y), hg = d.h ? 12 : 9;
                lblS.fontSize = d.h ? 12 : 9; lblS.fontStyle = d.h ? FontStyle.Bold : FontStyle.Normal;
                float tw = lblS.CalcSize(new GUIContent(d.n)).x;
                var cd = new[] { new Vector2(x, y - r - 5), new Vector2(x, y + r + hg + 3), new Vector2(x + r + 4 + tw / 2, y + hg / 3), new Vector2(x - r - 4 - tw / 2, y + hg / 3), new Vector2(x, y - r - 5 - hg), new Vector2(x, y + r + hg * 2 + 4) };
                bool placed = false; int b = g.lv[i] > 0 ? (d.h ? 1 : 0) : (d.h ? 4 : 3);
                foreach (var c in cd)
                {
                    var R = new[] { c.x - tw / 2 - 1, c.y - hg, c.x + tw / 2 + 1, c.y + 1 };
                    if (R[0] < mapR.x || R[2] > mapR.xMax || R[1] < mapR.y || R[3] > mapR.yMax) continue;
                    bool hit = false; foreach (var q in pl) if (R[0] < q[2] && R[2] > q[0] && R[1] < q[3] && R[3] > q[1]) { hit = true; break; }
                    if (hit) continue;
                    pl.Add(R); DrawLabel(d.n, c.x, c.y, b); placed = true; break;
                }
                if (!placed && d.h) DrawLabel(d.n, cd[0].x, cd[0].y, b);
            }
            if (k > k0 * 2.5) foreach (var tr in g.trains) DrawLabel(tr.name, (float)tr.sx, (float)tr.sy - 11, 0);
            foreach (var f in g.fl) { float a = (float)((g.Now - f.t) / 1.4); if (a >= 0 && a <= 1) DrawLabel(f.s, sx(f.X), sy(f.Y) - 14 - a * 30, 2, 1 - a); }
        }

        // ---- Giriş (harita) ----
        void MapInput()
        {
            var e = Event.current; if (e == null) return;
            if (e.type == EventType.MouseMove || e.type == EventType.MouseDrag) { mp = e.mousePosition; hasMp = mapR.Contains(mp); }
            if (e.type == EventType.Used) return;
            if (inMenu) return;
            if (e.type == EventType.ScrollWheel && mapR.Contains(e.mousePosition)) { ZoomAt(e.delta.y < 0 ? 1.2 : 1 / 1.2, e.mousePosition.x, e.mousePosition.y); e.Use(); return; }
            if (e.type == EventType.MouseDown && e.button == 0 && mapR.Contains(e.mousePosition)) { pressing = true; pressPos = e.mousePosition; mv = 0; e.Use(); }
            else if (e.type == EventType.MouseDrag && pressing)
            {
                mv += Mathf.Abs(e.delta.x) + Mathf.Abs(e.delta.y);
                if (k > k0 + 1e-9) { ox += e.delta.x; oy += e.delta.y; }
                e.Use();
            }
            else if (e.type == EventType.MouseUp && pressing) { pressing = false; if (mv < 8) Tap(e.mousePosition); e.Use(); }
            else if (e.type == EventType.KeyDown) HandleKey(e);
        }

        void HandleKey(Event e)
        {
            var q = e.keyCode; char ch2 = e.character;
            if (q == KeyCode.Escape && dm) { SetDm(false); e.Use(); }
            else if (ch2 == '+' || ch2 == '=') { ZoomAt(1.3, mapR.center.x, mapR.center.y); e.Use(); }
            else if (ch2 == '-') { ZoomAt(1 / 1.3, mapR.center.x, mapR.center.y); e.Use(); }
            else if (ch2 == '0') { Fit(); e.Use(); }
            else if (ch2 == 'r' || ch2 == 'R') { SetDm(!dm); e.Use(); }
            else if (q == KeyCode.Space) { SetPause(!g.paused); e.Use(); }
        }

        void SetPause(bool v) { g.paused = v; g.Toast(v ? "Oyun duraklatıldı" : "Oyun devam ediyor"); }
        void SetDm(bool v) { dm = v; sel = -1; g.Toast(v ? "Ray modu: sırayla iki şehre dokun" : "Ray modu kapalı"); }

        int tapUnlock = -1; float tapUnlockT;
        void Tap(Vector2 pos)
        {
            var D = g.D; int bi = -1; float bd = 18;
            for (int i = 0; i < D.Count; i++) { float q = Mathf.Sqrt(Mathf.Pow(sx(D[i].X) - pos.x, 2) + Mathf.Pow(sy(D[i].Y) - pos.y, 2)); if (q < bd) { bd = q; bi = i; } }
            if (bi < 0)
            {
                if (dm) return;
                epc.Clear(); int be = -1; float bq = 10;
                for (int j = 0; j < g.E.Count; j++)
                {
                    var pp = EPoly(j).p;
                    for (int s2 = 1; s2 < pp.Length; s2++)
                    {
                        float ax = pp[s2 - 1].x, ay = pp[s2 - 1].y, dx = pp[s2].x - ax, dy = pp[s2].y - ay;
                        float tt = Mathf.Clamp01(((pos.x - ax) * dx + (pos.y - ay) * dy) / (dx * dx + dy * dy + 1e-9f));
                        float q = Mathf.Sqrt(Mathf.Pow(ax + tt * dx - pos.x, 2) + Mathf.Pow(ay + tt * dy - pos.y, 2));
                        if (q < bq) { bq = q; be = j; }
                    }
                }
                g.selT = -1; g.selE = be; if (be >= 0) tab = 2;
                return;
            }
            int ci = bi;
            if (g.lv[ci] == 0)
            {
                if (tapUnlock != ci || Time.realtimeSinceStartup > tapUnlockT) { tapUnlock = ci; tapUnlockT = Time.realtimeSinceStartup + 3; g.Toast(D[ci].n + " kapalı · açmak için tekrar dokun: " + Game.Fmt(g.cost[ci])); return; }
                tapUnlock = -1; g.Unlock(ci); return;
            }
            if (!dm) { g.Toast(D[ci].n + ": " + (int)Math.Floor(g.w[ci]) + " yolcu bekliyor"); return; }
            if (sel < 0 || sel == ci) { sel = sel == ci ? -1 : ci; return; }
            if (g.Build(sel, ci)) { /* JS: build()!==false -> sel=i */ sel = ci; }
        }

        // ---- OnGUI ----
        void OnGUI()
        {
            if (g == null) return;
            Layout(); InitStyles();
            var ev = Event.current;
            if (ev.type == EventType.Repaint)
            {
                float t = Time.realtimeSinceStartup;
                GUI.color = PageBg; GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), Texture2D.whiteTexture); GUI.color = Color.white;
                GlBegin(); DrawMapShapes(t); GlEnd();
                DrawMapLabels(t);
            }
            DrawMapMasks();
            DrawHud(); DrawMapOverlays();
            DrawPanel(panelR);
            DrawToast();
            if (inMenu) DrawMenu();
            else MapInput();
            RunPending();
        }
    }
}
