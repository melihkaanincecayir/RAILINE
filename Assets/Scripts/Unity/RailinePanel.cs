// RAILINE arayüzü (IMGUI): HUD, harita üstü araçlar, yan panel sekmeleri, menü.
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Railine
{
    public partial class RailineView
    {
        // ---- Stil (HTML'deki CSS değişkenleri: --bg --ink --mut --card --line --acc --gold) ----
        GUIStyle sBox, sItem, sBtn, sBtnOn, sGhost, sGhostOn, sDanger, sSmall, sBold, sTab, sTabOn, sHud, sHudBig, sPanel, sTitle, sTutBox, sToast;
        GUIStyle sCard14, sCard18, sIb, sTb, sTbOn, sTabBar, sReset, sPillAcc, sPillDark, sPillRed, sBrand, sMapFrame, sMapFrameRm, sHudSmall, sHudVal, sHudGold, sHudClock, sTutTitle, sTutText, sToggle, sMenuBrand, sMenuSub, sMenuFoot, sSetTitle;
        bool stylesDark; bool stylesInit; Font uiFont;
        Color PageBg { get { return dark ? C("#08121d") : C("#eef2f6"); } }
        Texture2D Tx(Color c) { var t = new Texture2D(1, 1); t.SetPixel(0, 0, c); t.Apply(); t.hideFlags = HideFlags.HideAndDontSave; return t; }

        // Yuvarlak köşeli 9-dilimli doku (dolgu + kenarlık + köşe dışı rengi)
        readonly Dictionary<string, Texture2D> rrc = new Dictionary<string, Texture2D>();
        Texture2D RR(Color fill, Color border, Color outside, int r, float bw)
        {
            string key = ColorUtility.ToHtmlStringRGBA(fill) + ColorUtility.ToHtmlStringRGBA(border) + ColorUtility.ToHtmlStringRGBA(outside) + r + "_" + bw;
            Texture2D t; if (rrc.TryGetValue(key, out t) && t != null) return t;
            int n = 2 * r + 2; t = new Texture2D(n, n, TextureFormat.RGBA32, false);
            t.wrapMode = TextureWrapMode.Clamp; t.filterMode = FilterMode.Bilinear; t.hideFlags = HideFlags.HideAndDontSave;
            if (outside.a < .01f) outside = new Color(border.r, border.g, border.b, 0f);
            if (fill.a < .01f) fill = new Color(border.r, border.g, border.b, 0f);
            float half = n / 2f; var px = new Color[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float qx = Mathf.Abs(x + .5f - half) - (half - r), qy = Mathf.Abs(y + .5f - half) - (half - r);
                    float d = new Vector2(Mathf.Max(qx, 0f), Mathf.Max(qy, 0f)).magnitude + Mathf.Min(Mathf.Max(qx, qy), 0f) - r;
                    float covO = Mathf.Clamp01(.5f - d), covI = Mathf.Clamp01(.5f - (d + bw));
                    Color c = Color.Lerp(outside, border, covO);
                    px[y * n + x] = Color.Lerp(c, fill, covI);
                }
            t.SetPixels(px); t.Apply(); rrc[key] = t; return t;
        }
        Texture2D TopLine(Color line)
        {
            string key = "tl" + ColorUtility.ToHtmlStringRGBA(line); Texture2D t; if (rrc.TryGetValue(key, out t) && t != null) return t;
            t = new Texture2D(1, 3, TextureFormat.RGBA32, false); t.filterMode = FilterMode.Point; t.wrapMode = TextureWrapMode.Clamp; t.hideFlags = HideFlags.HideAndDontSave;
            t.SetPixels(new[] { new Color(line.r, line.g, line.b, 0f), new Color(line.r, line.g, line.b, 0f), line }); t.Apply(); rrc[key] = t; return t;
        }
        readonly Dictionary<string, GUIStyle> cardCache = new Dictionary<string, GUIStyle>();
        GUIStyle CardS(Color fill, Color border, int r, int pad, float bw = 1f)
        {
            string key = ColorUtility.ToHtmlStringRGBA(fill) + ColorUtility.ToHtmlStringRGBA(border) + r + "_" + pad + "_" + bw; GUIStyle st;
            if (cardCache.TryGetValue(key, out st)) return st;
            st = new GUIStyle(GUI.skin.box); st.normal.background = RR(fill, border, Color.clear, r, bw);
            st.border = new RectOffset(r, r, r, r); st.padding = new RectOffset(pad, pad, pad, pad); st.margin = new RectOffset(0, 0, 0, 0);
            st.alignment = TextAnchor.UpperLeft; st.wordWrap = true; st.font = uiFont; cardCache[key] = st; return st;
        }
        // Yuvarlak düğme stili (hover'da hafif aydınlanır)
        GUIStyle RB(Color fill, Color border, Color fg, int fs, FontStyle fst, int r, float bw, int padX = 14, int padY = 6)
        {
            var s = new GUIStyle(GUI.skin.button);
            Color hf = fill.a < .05f ? new Color(fg.r, fg.g, fg.b, .10f) : Color.Lerp(fill, Color.white, .12f);
            var n = RR(fill, border, Color.clear, r, bw); var h = RR(hf, border, Color.clear, r, bw);
            s.normal.background = n; s.hover.background = h; s.active.background = h; s.focused.background = n;
            s.normal.textColor = fg; s.hover.textColor = fg; s.active.textColor = fg; s.focused.textColor = fg;
            s.fontSize = fs; s.fontStyle = fst; s.font = uiFont; s.alignment = TextAnchor.MiddleCenter;
            s.border = new RectOffset(r, r, r, r); s.padding = new RectOffset(padX, padX, padY, padY); s.margin = new RectOffset(2, 2, 2, 2);
            return s;
        }
        GUIStyle Mk(Color bg, Color fg, int fs = 13, FontStyle fst = FontStyle.Normal, TextAnchor an = TextAnchor.MiddleCenter, int pad = 8)
        {
            var s = new GUIStyle(GUI.skin.button); var t = Tx(bg);
            s.normal.background = t; s.hover.background = t; s.active.background = t; s.focused.background = t;
            s.normal.textColor = fg; s.hover.textColor = fg; s.active.textColor = fg; s.focused.textColor = fg;
            s.fontSize = fs; s.fontStyle = fst; s.alignment = an; s.padding = new RectOffset(pad, pad, 5, 5); s.margin = new RectOffset(2, 2, 2, 2); s.border = new RectOffset(0, 0, 0, 0);
            return s;
        }
        GUIStyle LabelS(int fs, Color col, FontStyle fst = FontStyle.Normal, TextAnchor an = TextAnchor.UpperLeft, bool wrap = true)
        {
            var s = new GUIStyle(GUI.skin.label); s.fontSize = fs; s.fontStyle = fst; s.normal.textColor = col; s.alignment = an; s.wordWrap = wrap; s.font = uiFont; s.margin = new RectOffset(2, 2, 1, 1); return s;
        }
        void InitStyles()
        {
            if (stylesInit && stylesDark == dark) return; stylesInit = true; stylesDark = dark;
            if (uiFont == null) uiFont = Font.CreateDynamicFontFromOSFont(new[] { "Segoe UI", "Segoe UI Emoji", "Segoe UI Symbol", "Arial" }, 14);
            cardCache.Clear();
            Color bg = PageBg, ink = dark ? C("#e9f0f7") : C("#0b1b2b"), mut = dark ? C("#8fa3b8") : C("#5a6b7d"), card = dark ? C("#0f1e2e") : Color.white;
            Color line = dark ? C("#1d3045") : C("#d9e1e9"), acc = dark ? C("#7c98ff") : C("#2b59ff"), gold = dark ? C("#ffb02e") : C("#c98400");
            Color orange = C("#e07a00"), red = C("#e5484d");

            sCard14 = CardS(card, line, 14, 0); sCard18 = CardS(card, line, 18, 0); sPanel = sCard18;
            sItem = new GUIStyle(GUI.skin.box); sItem.normal.background = TopLine(line); sItem.border = new RectOffset(0, 0, 1, 0);
            sItem.padding = new RectOffset(2, 2, 9, 9); sItem.margin = new RectOffset(0, 0, 0, 0); sItem.font = uiFont;
            sBox = new GUIStyle(sItem); sBox.normal.background = RR(new Color(1f, .176f, .176f, .13f), Color.clear, Color.clear, 6, 0f); sBox.border = new RectOffset(6, 6, 6, 6); sBox.padding = new RectOffset(6, 6, 9, 9);

            sBtn = RB(acc, Color.clear, Color.white, 12, FontStyle.Bold, 15, 0f, 12, 7);
            sBtnOn = RB(orange, orange, Color.white, 12, FontStyle.Bold, 15, 1f, 9, 6);
            sGhost = RB(Color.clear, line, mut, 12, FontStyle.Bold, 15, 1f, 9, 6);
            sGhostOn = RB(acc, acc, Color.white, 12, FontStyle.Bold, 15, 1f, 9, 6);
            sDanger = RB(Color.clear, red, red, 12, FontStyle.Bold, 15, 1f, 9, 6);
            sIb = RB(card, line, ink, 13, FontStyle.Bold, 17, 1f, 14, 7);
            sTb = RB(card, line, ink, 13, FontStyle.Bold, 10, 1f, 12, 0);
            sTbOn = RB(acc, acc, Color.white, 13, FontStyle.Bold, 10, 1f, 12, 0);
            sReset = RB(Color.clear, line, mut, 12, FontStyle.Normal, 10, 1f, 8, 8);

            sTabBar = CardS(bg, Color.clear, 16, 4, 0f);
            sTab = RB(Color.clear, Color.clear, mut, 12, FontStyle.Bold, 14, 0f, 10, 7);
            sTabOn = RB(ink, ink, bg, 12, FontStyle.Bold, 14, 0f, 10, 7);

            sSmall = LabelS(12, mut); sBold = LabelS(14, ink, FontStyle.Bold); sTitle = LabelS(18, ink, FontStyle.Bold);
            sBrand = LabelS(22, ink, FontStyle.Bold, TextAnchor.MiddleLeft, false);
            sHudSmall = LabelS(12, mut, FontStyle.Normal, TextAnchor.UpperLeft, false);
            sHudVal = LabelS(19, ink, FontStyle.Bold, TextAnchor.UpperLeft, false);
            sHudGold = LabelS(19, gold, FontStyle.Bold, TextAnchor.UpperLeft, false);
            sHudClock = LabelS(15, ink, FontStyle.Bold, TextAnchor.UpperLeft, false);
            sHud = sHudSmall; sHudBig = sHudVal;

            sTutBox = CardS(card, acc, 14, 14);
            sTutTitle = LabelS(13, acc, FontStyle.Bold); sTutText = LabelS(14, ink);
            sToast = CardS(ink, Color.clear, 18, 12, 0f); sToast.normal.textColor = bg; sToast.fontSize = 14; sToast.alignment = TextAnchor.MiddleCenter; sToast.wordWrap = false;
            sPillAcc = CardS(acc, Color.clear, 14, 12, 0f); sPillAcc.normal.textColor = Color.white; sPillAcc.fontSize = 13; sPillAcc.fontStyle = FontStyle.Bold; sPillAcc.alignment = TextAnchor.MiddleCenter; sPillAcc.wordWrap = false; sPillAcc.padding = new RectOffset(14, 14, 5, 5);
            sPillDark = CardS(C("#0b1b2b"), Color.clear, 14, 12, 0f); sPillDark.normal.textColor = Color.white; sPillDark.fontSize = 13; sPillDark.fontStyle = FontStyle.Bold; sPillDark.alignment = TextAnchor.MiddleCenter; sPillDark.wordWrap = false; sPillDark.padding = new RectOffset(14, 14, 5, 5);
            sPillRed = CardS(C("#b4232a"), Color.clear, 13, 12, 0f); sPillRed.normal.textColor = Color.white; sPillRed.fontSize = 12; sPillRed.fontStyle = FontStyle.Bold; sPillRed.alignment = TextAnchor.MiddleCenter; sPillRed.wordWrap = false; sPillRed.padding = new RectOffset(12, 12, 4, 4);
            sMapFrame = new GUIStyle(GUI.skin.box); sMapFrame.normal.background = RR(Color.clear, line, bg, 18, 1f); sMapFrame.border = new RectOffset(18, 18, 18, 18); sMapFrame.padding = new RectOffset(0, 0, 0, 0); sMapFrame.margin = new RectOffset(0, 0, 0, 0);
            sMapFrameRm = new GUIStyle(sMapFrame); sMapFrameRm.normal.background = RR(Color.clear, acc, bg, 18, 3f);

            sToggle = new GUIStyle(GUI.skin.toggle); sToggle.font = uiFont; sToggle.fontSize = 14; sToggle.normal.textColor = Color.white; sToggle.onNormal.textColor = Color.white; sToggle.hover.textColor = Color.white; sToggle.onHover.textColor = Color.white;
            sMenuBrand = LabelS(56, Color.white, FontStyle.Bold, TextAnchor.MiddleCenter, false);
            sMenuSub = LabelS(12, C("#a9bdd2"), FontStyle.Normal, TextAnchor.MiddleCenter, false);
            sMenuFoot = LabelS(11, C("#8196ad"), FontStyle.Normal, TextAnchor.MiddleCenter, false);
            sSetTitle = LabelS(22, Color.white, FontStyle.Bold, TextAnchor.MiddleLeft, false);

            var sb = GUI.skin.verticalScrollbar; sb.normal.background = RR(new Color(line.r, line.g, line.b, .35f), Color.clear, Color.clear, 4, 0f); sb.border = new RectOffset(4, 4, 4, 4); sb.fixedWidth = 8; sb.margin = new RectOffset(4, 0, 0, 0);
            var th = GUI.skin.verticalScrollbarThumb; th.normal.background = RR(dark ? C("#3a5775") : C("#b9c6d4"), Color.clear, Color.clear, 4, 0f); th.hover.background = th.normal.background; th.active.background = th.normal.background; th.border = new RectOffset(4, 4, 4, 4); th.fixedWidth = 8;
        }

        // ---- Ertelenmiş eylemler ----
        readonly List<Action> pending = new List<Action>();
        void Do(Action a) { pending.Add(a); }
        void RunPending() { if (pending.Count == 0) return; var l = pending.ToArray(); pending.Clear(); foreach (var a in l) a(); }
        bool Btn(string txt, GUIStyle st = null, bool enabled = true, params GUILayoutOption[] o)
        {
            bool prev = GUI.enabled; GUI.enabled = prev && enabled; bool r = GUILayout.Button(txt, st ?? sBtn, o); GUI.enabled = prev; return r;
        }
        bool BuyBtn(string txt, double need, bool extraDisabled = false, params GUILayoutOption[] o) { return Btn(txt, sBtn, g.money >= need && !extraDisabled, o); }
        static readonly string TrOrder = "abcçdefgğhıijklmnoöprsştuüvyz";
        static string TrKey(string s)
        {
            var sb = new System.Text.StringBuilder();
            foreach (char ch0 in s.ToLowerInvariant().Replace("i̇", "i")) { int ix = TrOrder.IndexOf(ch0); sb.Append(ix >= 0 ? (char)('a' + ix) : ch0); }
            return sb.ToString();
        }
        List<int> UnlockedSorted() { return Enumerable.Range(0, g.D.Count).Where(i => g.lv[i] > 0).OrderBy(i => TrKey(g.D[i].n), StringComparer.Ordinal).ToList(); }
        string Pop(int i) { double p = g.POP[i]; return p >= 1000 ? (p / 1000).ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) + " milyon" : p + " bin"; }

        void Bar(float f, Color c)
        {
            var r = GUILayoutUtility.GetRect(10, 5, GUILayout.ExpandWidth(true));
            GUI.color = dark ? C("#2a4059") : C("#d8e0ea"); GUI.DrawTexture(r, Texture2D.whiteTexture);
            GUI.color = c; GUI.DrawTexture(new Rect(r.x, r.y, r.width * Mathf.Clamp01(f), r.height), Texture2D.whiteTexture); GUI.color = Color.white;
        }
        void Swatch(Color c, float w = 14)
        {
            var r = GUILayoutUtility.GetRect(w, w, GUILayout.Width(w), GUILayout.Height(w));
            GUI.color = c; GUI.DrawTexture(r, Texture2D.whiteTexture); GUI.color = Color.white;
        }
        // ◀ ad ▶ seçici; yeni değeri ertelemeli eylemle uygular
        void CitySel(string label, int cur, List<int> list, Action<int> set) { ListSel(label, cur, list, i => g.D[i].n, set); }
        void ListSel(string label, int cur, List<int> list, Func<int, string> nm, Action<int> set)
        {
            GUILayout.Label(label, sSmall); GUILayout.BeginHorizontal();
            int pos = list.IndexOf(cur);
            if (Btn("◀", sGhost, list.Count > 0, GUILayout.Width(34))) { int n = list[((pos < 0 ? 0 : pos) - 1 + list.Count) % list.Count]; Do(() => set(n)); }
            GUILayout.Label(list.Count > 0 && pos >= 0 ? nm(cur) : "—", sBold);
            if (Btn("▶", sGhost, list.Count > 0, GUILayout.Width(34))) { int n = list[((pos < 0 ? -1 : pos) + 1) % list.Count]; Do(() => set(n)); }
            GUILayout.EndHorizontal();
        }
        void IntSel(string label, int cur, int min, int max, Func<int, string> nm, Action<int> set)
        {
            GUILayout.Label(label, sSmall); GUILayout.BeginHorizontal();
            if (Btn("◀", sGhost, true, GUILayout.Width(34))) { int n = cur - 1 < min ? max : cur - 1; Do(() => set(n)); }
            GUILayout.Label(nm(cur), sBold);
            if (Btn("▶", sGhost, true, GUILayout.Width(34))) { int n = cur + 1 > max ? min : cur + 1; Do(() => set(n)); }
            GUILayout.EndHorizontal();
        }
        string timeStr = "08:00";
        bool ParseTime(string s, out int mm)
        {
            mm = 0; var p = s.Split(':'); int h, mi;
            if (p.Length == 2 && int.TryParse(p[0], out h) && int.TryParse(p[1], out mi) && h >= 0 && h < 24 && mi >= 0 && mi < 60) { mm = h * 60 + mi; return true; }
            return false;
        }
        void SchedEditor(List<int> sched, Action<int> add, Action<int> remove, string hint)
        {
            GUILayout.Label("Sefer saatleri " + (sched.Count > 0 ? "" : hint), sSmall);
            GUILayout.BeginHorizontal();
            foreach (int x in sched.ToList()) { int xx = x; if (Btn(Game.FmtT(x) + " ✕", sGhost)) Do(() => remove(xx)); }
            GUILayout.EndHorizontal();
            GUILayout.BeginHorizontal();
            timeStr = GUILayout.TextField(timeStr, 5, GUILayout.Width(70));
            int mm; if (Btn("Saat ekle", sGhost)) { if (ParseTime(timeStr, out mm)) { int m2 = mm; Do(() => add(m2)); } else Do(() => g.Toast("Saat 08:00 biçiminde yazılmalı")); }
            GUILayout.EndHorizontal();
        }
        string CleanName(string s) { return (s ?? "").Replace("<", "").Replace(">", "").Replace("\"", "").Replace("&", ""); }

        // ---- HUD (başlık + istatistik kartları) ----
        void DrawHud()
        {
            GUI.Label(new Rect(hdrR.x, hdrR.y, 220, hdrR.height), "RAILINE", sBrand);
            GUILayout.BeginArea(hdrR); GUILayout.BeginHorizontal(); GUILayout.FlexibleSpace();
            if (Btn(g.paused ? "▶ Devam" : "⏸ Duraklat", sIb, true, GUILayout.Height(34))) Do(() => SetPause(!g.paused));
            if (Btn("⏩ " + g.speed + "×", sIb, true, GUILayout.Height(34))) Do(() => g.speed = g.speed >= 8 ? 1 : g.speed * 2);
            if (Btn(g.muted != 0 ? "♪ Müzik kapalı" : "♪ Müzik açık", sIb, true, GUILayout.Height(34))) Do(() => { g.muted ^= 1; if (music != null) music.Muted = g.muted != 0; g.NeedSave = true; });
            if (Btn("☰", sIb, true, GUILayout.Height(34), GUILayout.Width(40))) Do(() => { inMenu = true; inSettings = false; g.paused = true; });
            GUILayout.EndHorizontal(); GUILayout.EndArea();

            string[] lab = { "Bakiye", "Net kazanç / sn", "Taşınan yolcu", "Tren", "Bağlı il", "Saat · tarih" };
            string[] val = { Game.Fmt(g.money), Game.Fmt(g.NetPerSec()), Game.N0(g.delivered), g.trains.Count.ToString(), g.lv.Count(v => v > 0) + " / " + g.D.Count, g.ClockStr() };
            const float gap = 10f, rowH = 56f;
            float clkW = Mathf.Max(210f, (hudR.width - 5 * gap) / 6f), oW = (hudR.width - clkW - 5 * gap) / 5f, colW3 = (hudR.width - 2 * gap) / 3f, x = hudR.x;
            for (int i = 0; i < 6; i++)
            {
                Rect rc;
                if (wideL) { float w = i == 5 ? clkW : oW; rc = new Rect(x, hudR.y, w, rowH); x += w + gap; }
                else rc = new Rect(hudR.x + (i % 3) * (colW3 + gap), hudR.y + (i / 3) * (rowH + gap), colW3, rowH);
                GUI.Box(rc, GUIContent.none, sCard14);
                GUI.Label(new Rect(rc.x + 14, rc.y + 6, rc.width - 20, 18), lab[i], sHudSmall);
                GUI.Label(new Rect(rc.x + 14, rc.y + (i == 5 ? 26 : 22), rc.width - 18, 30), val[i], i == 0 ? sHudGold : (i == 5 ? sHudClock : sHudVal));
            }
        }

        Rect PillRect(string txt, GUIStyle st, float x, float y) { var sz = st.CalcSize(new GUIContent(txt)); return new Rect(x, y, sz.x, Mathf.Max(sz.y, 26f)); }
        GUIStyle SwatchS(Color col, bool on)
        {
            var sw = new GUIStyle(GUI.skin.button); var tx = RR(col, on ? (dark ? C("#7c98ff") : C("#2b59ff")) : (dark ? C("#1d3045") : C("#d9e1e9")), Color.clear, 11, 2f);
            sw.normal.background = tx; sw.hover.background = tx; sw.active.background = tx; sw.focused.background = tx; sw.border = new RectOffset(11, 11, 11, 11); sw.margin = new RectOffset(2, 2, 2, 2); sw.padding = new RectOffset(0, 0, 0, 0);
            return sw;
        }

        // ---- Harita üstü araç çubuğu ve rozetler ----
        void DrawMapOverlays()
        {
            GUILayout.BeginArea(tbR); GUILayout.BeginHorizontal();
            if (Btn("+", sTb, true, GUILayout.Width(38), GUILayout.Height(36))) Do(() => ZoomAt(1.5, mapR.center.x, mapR.center.y));
            if (Btn("-", sTb, true, GUILayout.Width(38), GUILayout.Height(36))) Do(() => ZoomAt(1 / 1.5, mapR.center.x, mapR.center.y));
            if (Btn("⌂ Sığdır", sTb, true, GUILayout.Height(36))) Do(() => Fit());
            if (Btn("Ray çiz: " + (dm ? "Açık" : "Kapalı"), dm ? sTbOn : sTb, true, GUILayout.Height(36))) Do(() => SetDm(!dm));
            if (dm && Btn("✕ İptal", sDanger, true, GUILayout.Height(36))) Do(() => SetDm(false));
            if (dm)
            {
                string[] bn = { "Normal", "Hızlı tren", "Maglev" };
                for (int q = 0; q < 3; q++) { int qq = q; if (Btn(bn[q], g.bt == q ? sTbOn : sTb, true, GUILayout.Height(36))) Do(() => g.bt = qq); }
                if (g.bt == 0) for (int q = 0; q < Game.RCc.Length; q++) { int qq = q; var col = Game.RCc[q] == null ? Color.gray : C(Game.RCc[q]); if (GUILayout.Button(new GUIContent("", Game.RCn[q]), SwatchS(col, g.rcIdx == q), GUILayout.Width(26), GUILayout.Height(26))) Do(() => g.rcIdx = qq); }
            }
            GUILayout.EndHorizontal(); GUILayout.EndArea();

            if (dm)
            {
                string rm = sel < 0 ? "Ray çiz modu açık · ilk şehri seç" : g.D[sel].n + " → ikinci şehri seç";
                GUI.Box(PillRect(rm, sPillAcc, mapR.x + 10, mapR.y + 10), rm, sPillAcc);
            }
            if (g.paused && !inMenu) { string ps = "⏸ Duraklatıldı"; var pr = PillRect(ps, sPillDark, 0, mapR.y + 12); pr.x = mapR.center.x - pr.width / 2; GUI.Box(pr, ps, sPillDark); }

            // olaylar: haritanın sağ üstünde kırmızı hap rozetler
            float yy = mapR.y + 10;
            foreach (var e in g.EV.AsEnumerable().Reverse().Take(4))
            {
                var pr = PillRect(e.msg, sPillRed, 0, yy); pr.width = Mathf.Min(pr.width, mapR.width * .6f); pr.x = mapR.xMax - 10 - pr.width;
                GUI.Box(pr, e.msg, sPillRed); yy += pr.height + 6;
            }
            // eğitim: geniş ekranda haritanın altında
            var TS = g.TS();
            if (g.tu < TS.Length && !inMenu)
            {
                var s = TS[g.tu]; bool below = wideL && tutR.height > 100f;
                float tw0 = below ? tutR.width : Mathf.Min(540f, mapR.width - 16f);
                float h = 28f + sTutTitle.CalcHeight(new GUIContent("1/1"), tw0) + sTutText.CalcHeight(new GUIContent(s[1]), tw0 - 28f) + (s[2] != null ? 40f : 4f);
                var tr_ = below ? new Rect(tutR.x, tutR.y, tw0, h) : new Rect(mapR.x + 8, mapR.yMax - h - 8, tw0, h);
                GUILayout.BeginArea(tr_, sTutBox);
                GUILayout.Label((g.tu + 1) + "/" + TS.Length + " · " + s[0], sTutTitle); GUILayout.Label(s[1], sTutText);
                if (s[2] != null) { GUILayout.Space(4); GUILayout.BeginHorizontal(); if (Btn(s[2], sBtn, true, GUILayout.Height(30), GUILayout.ExpandWidth(false))) Do(() => { g.tu++; g.NeedSave = true; }); GUILayout.EndHorizontal(); }
                GUILayout.EndArea();
            }
        }

        // ---- Haritanın dışını kapat + yuvarlak çerçeve ----
        void DrawMapMasks()
        {
            var wt = Texture2D.whiteTexture; GUI.color = PageBg;
            GUI.DrawTexture(new Rect(0, 0, Screen.width, mapR.y), wt);
            GUI.DrawTexture(new Rect(0, mapR.yMax, Screen.width, Screen.height - mapR.yMax), wt);
            GUI.DrawTexture(new Rect(0, mapR.y, mapR.x, mapR.height), wt);
            GUI.DrawTexture(new Rect(mapR.xMax, mapR.y, Screen.width - mapR.xMax, mapR.height), wt);
            GUI.color = Color.white;
            GUI.Box(mapR, GUIContent.none, dm ? sMapFrameRm : sMapFrame);
        }

        // ---- Toast: 0.25 sn'de solup yukarı kayarak belirir ----
        float toastA; string toastShown = "";
        void DrawToast()
        {
            bool on = Time.realtimeSinceStartup < g.ToastUntil && !string.IsNullOrEmpty(g.ToastText);
            if (on) toastShown = g.ToastText;
            if (Event.current.type == EventType.Repaint) toastA = Mathf.MoveTowards(toastA, on ? 1f : 0f, Time.unscaledDeltaTime / .25f);
            if (toastA <= .002f || toastShown == "") return;
            var sz = sToast.CalcSize(new GUIContent(toastShown)); float w = Mathf.Min(Screen.width - 40f, sz.x + 6f), h = Mathf.Max(sz.y, 38f);
            GUI.color = new Color(1, 1, 1, toastA);
            GUI.Box(new Rect((Screen.width - w) / 2f, Screen.height - h - 24f + 20f * (1f - toastA), w, h), toastShown, sToast);
            GUI.color = Color.white;
        }

        // ---- Yan panel ----
        static readonly int[] TabOrder = { 1, 2, 0, 6, 5, 3, 4, 7 };
        static readonly string[] TabNames = { "Şehirler", "Raylar", "Trenler", "Turistik", "Yük", "Talep", "Rapor", "Başarımlar" };
        void DrawPanel(Rect r)
        {
            GUI.Box(r, GUIContent.none, sCard18);
            GUILayout.BeginArea(new Rect(r.x + 12, r.y + 12, r.width - 24, r.height - 24));
            GUILayout.BeginVertical(sTabBar);
            for (int row = 0; row < 2; row++)
            {
                GUILayout.BeginHorizontal();
                for (int q = row * 4; q < row * 4 + 4; q++) { int t = TabOrder[q]; if (Btn(TabNames[q], tab == t ? sTabOn : sTab, true, GUILayout.Height(30))) { int tt = t; Do(() => { tab = tt; scroll = Vector2.zero; if (tt == 3) g.Adv(3); }); } }
                GUILayout.EndHorizontal();
            }
            GUILayout.EndVertical();
            GUILayout.Space(8);
            scroll = GUILayout.BeginScrollView(scroll, false, false, GUIStyle.none, GUI.skin.verticalScrollbar);
            switch (tab)
            {
                case 0: TabTrains(); break;
                case 1: TabCities(); break;
                case 2: TabRails(); break;
                case 3: TabDemand(); break;
                case 4: TabReport(); break;
                case 5: TabFreight(); break;
                case 6: TabTour(); break;
                case 7: TabAch(); break;
            }
            GUILayout.Space(10);
            if (Btn(resetConfirm ? "Emin misin? Tekrar dokun" : "Oyunu sıfırla", sReset, true, GUILayout.Height(32))) Do(() => { if (!resetConfirm) { resetConfirm = true; resetT = Time.realtimeSinceStartup + 3; } else { resetConfirm = false; StartNew(); } });
            GUILayout.EndScrollView();
            GUILayout.EndArea();
        }

        // ---- Sekme: Şehirler ----
        void TabCities()
        {
            var L = Enumerable.Range(0, g.D.Count).OrderByDescending(i => g.lv[i] > 0 ? 1 : 0).ThenByDescending(i => g.D[i].h ? 1 : 0).ThenBy(i => TrKey(g.D[i].n), StringComparer.Ordinal).ToList();
            foreach (int i in L)
            {
                var d = g.D[i]; int ii = i;
                GUILayout.BeginVertical(sItem);
                if (g.lv[i] > 0)
                {
                    GUILayout.Label(d.n + (d.h ? " ★ Hub" : ""), sBold);
                    GUILayout.Label(Pop(i) + " nüfus · Sev. " + g.lv[i] + " · kapasite " + g.Cap(i) + " · " + g.Spawn(i).ToString("0.0") + " yolcu/sn · " + g.plat[i] + " peron", sSmall);
                    if (g.lv[i] < 8) GUILayout.Label("Seviye " + g.lv[i] + " → " + (g.lv[i] + 1) + ": kapasite " + g.Cap(i) + " → " + g.CapAt(i, g.lv[i] + 1) + " · " + g.Spawn(i).ToString("0.0") + " → " + g.SpawnAt(i, g.lv[i] + 1).ToString("0.0") + " yolcu/sn", sSmall);
                    GUILayout.BeginHorizontal();
                    if (Btn(d.h ? "★ Hub" : "☆ Hub", d.h ? sGhostOn : sGhost)) Do(() => g.HubT(ii));
                    if (g.plat[i] < 6 && BuyBtn("Peron: " + Game.Fmt(g.Pcost(i)), g.Pcost(i))) Do(() => g.PlatUp(ii));
                    if (g.lv[i] < 8) { if (BuyBtn("Yükselt: " + Game.Fmt(Game.Upc(g.lv[i])), Game.Upc(g.lv[i]))) Do(() => g.Upgrade(ii)); } else GUILayout.Label("Maks", sSmall);
                    GUILayout.EndHorizontal();
                }
                else
                {
                    GUILayout.Label(d.n + (d.h ? " ★ Hub" : ""), sBold); GUILayout.Label("Kilitli · bağlanabilir", sSmall);
                    if (BuyBtn(Game.Fmt(g.cost[i]), g.cost[i])) Do(() => g.Unlock(ii));
                }
                GUILayout.EndVertical();
            }
        }

        // ---- Sekme: Raylar ----
        void TabRails()
        {
            var U = UnlockedSorted(); int k = g.bt;
            GUILayout.Label("Yeni ray döşe (haritada “Ray çiz” ile de yapabilirsin)", sSmall);
            if (!dm) GUILayout.Label("Hat türü ve renk seçenekleri için haritanın üstündeki “Ray çiz” modunu aç. Mod kapalıyken hat normal türde döşenir.", sSmall);
            if (U.Count > 0)
            {
                if (!U.Contains(g.RB.a)) g.RB.a = U[0]; if (!U.Contains(g.RB.b)) g.RB.b = U[U.Count - 1];
                CitySel("Nereden", g.RB.a, U, v => g.RB.a = v); CitySel("Nereye", g.RB.b, U, v => g.RB.b = v);
                int kk = dm ? k : 0; List<int> lst;
                bool exists = g.eidT[g.RB.a].TryGetValue(g.RB.b, out lst) && lst.Any(i => g.E[i].kl == kk);
                bool ok = g.RB.a != g.RB.b && !exists; double c = g.Rcost(g.RB.a, g.RB.b, kk);
                var cp = g.RB.a != g.RB.b ? g.PathF(g.RB.a, g.RB.b, new[] { 0, 2, 3 }[kk]) : null;
                string txt = ok ? (cp != null ? "Yine de doğrudan bağla · " : "Bağla · ") + Game.Fmt(c) + " · " + Game.FmtDur(g.Bdur(g.RB.a, g.RB.b, kk)) : (g.RB.a == g.RB.b ? "Aynı şehir seçildi" : "Bu iki şehir arasında zaten " + Game.BTN[kk] + " var");
                if (BuyBtn(txt, c, !ok)) { int a = g.RB.a, b = g.RB.b; int sv = g.bt; Do(() => { g.bt = kk; g.Build(a, b); g.bt = sv; }); }
            }
            GUILayout.Space(6);
            GUILayout.Label("Normal hatta buharlı ve dizel çalışır. Elektrikli tren için hat elektrifiye edilmeli. Hızlı tren ve maglev kendi özel hatlarını ister.", sSmall);
            var order = Enumerable.Range(0, g.E.Count).OrderByDescending(i => g.E[i].km).ToList();
            foreach (int i in order)
            {
                var e = g.E[i]; int ii = i; double ec = Game.Nice(e.km * .5);
                GUILayout.BeginVertical(g.selE == i ? sBox : sItem);
                GUILayout.BeginHorizontal(); Swatch(KCol(e));
                if (GUILayout.Button(g.Rn(i), sBold)) Do(() => { g.selE = ii; g.selT = -1; });
                GUILayout.EndHorizontal();
                GUILayout.Label(e.km + " km · " + new[] { "Normal hat", "Hızlı tren hattı", "Maglev hattı" }[e.kl] + (e.done ? "" : " · 🚧 inşaatta"), sSmall);
                GUILayout.BeginHorizontal();
                if (!e.done) GUILayout.Label(g.BpText(e), sSmall);
                else if (e.kl == 0)
                {
                    if (e.el) GUILayout.Label("Elektrikli ⚡", sSmall);
                    else if (e.HasEE) GUILayout.Label("Elektrifikasyon ⚡ " + g.EpText(e), sSmall);
                    else if (BuyBtn("Elektrifikasyon: " + Game.Fmt(ec), ec)) Do(() => g.Elec(ii));
                }
                if (Btn(g.cfm == "e" + i ? "Emin misin?" : "Sil", sDanger)) Do(() => g.DelE(ii));
                GUILayout.EndHorizontal();
                if (g.selE == i && e.kl == 0)
                {
                    GUILayout.BeginHorizontal(); GUILayout.Label("Renk:", sSmall);
                    for (int q = 0; q < Game.RCc.Length; q++) { int qq = q; var col = Game.RCc[q] == null ? Color.gray : C(Game.RCc[q]); if (GUILayout.Button(new GUIContent(" ", Game.RCn[q]), Mk(col, col, 12, FontStyle.Normal, TextAnchor.MiddleCenter, 2), GUILayout.Width(22))) Do(() => { g.E[ii].col = Game.RCc[qq]; g.Struct(); }); }
                    GUILayout.EndHorizontal();
                }
                GUILayout.EndVertical();
            }
        }

        // ---- Sekme: Trenler ----
        void TabTrains()
        {
            var U = UnlockedSorted(); var F = g.F;
            if (U.Count == 0) return;
            if (!U.Contains(F.a)) F.a = U[0]; if (!U.Contains(F.b)) F.b = U[U.Count - 1];
            var ed = F.edit >= 0 && F.edit < g.trains.Count ? g.trains[F.edit] : null;
            if (ed != null) GUILayout.Label("Düzenleniyor: " + ed.name, sBold);
            CitySel("Nereden", F.a, U, v => { F.a = v; F.on = null; }); CitySel("Nereye", F.b, U, v => { F.b = v; F.on = null; });
            int rq = Game.RQT[F.ty]; var P = g.PathF(F.a, F.b, rq); var Pa = P ?? g.PathF(F.a, F.b, -1);
            if (F.on == null && P != null) { F.on = new HashSet<int>(); foreach (int c in P) if (g.D[c].h) F.on.Add(c); }
            if (P != null)
            {
                double km = 0; for (int i = 1; i < P.Count; i++) km += g.E[g.eid[P[i - 1]][P[i]]].km;
                GUILayout.Label("Duraklar · " + Math.Round(km) + " km", sSmall);
                for (int i = 0; i < P.Count; i++)
                {
                    int c = P[i];
                    if (i > 0 && i < P.Count - 1) { bool on = F.on != null && F.on.Contains(c); bool nv = GUILayout.Toggle(on, g.D[c].n + (g.D[c].h ? " ★" : "")); if (nv != on && F.on != null) { if (nv) F.on.Add(c); else F.on.Remove(c); } }
                    else GUILayout.Label(g.D[c].n + " · " + (i > 0 ? "varış" : "kalkış"), sBold);
                }
            }
            else GUILayout.Label(Pa != null ? "Bu tren tipi için " + Game.RQN[rq] + " gerekli (Raylar sekmesinden inşa et / elektrifiye et)." : "Bu iki şehir arasında açık bir hat yok.", sSmall);
            SchedEditor(F.sched, g.AddTime, x => F.sched.Remove(x), "(boş: her 2 saatte bir, 06:00–22:00 arası kalkar)" + (F.ty >= 3 ? " · hızlı tren ve maglev 00:00–06:00 arası çalışmaz" : ""));
            GUILayout.Label("Tren adı", sSmall); F.name = CleanName(GUILayout.TextField(F.name ?? "", 24));
            IntSel("Tren tipi", F.ty, 0, Game.TT.Length - 1, t => Game.TT[t].n + " · " + Game.TT[t].cap + " yolcu · " + Game.TT[t].sp + " km/sa · " + Game.Fmt(g.PriceJs(t)) + (Game.RQT[t] > 0 ? " · " + Game.RQN[Game.RQT[t]] : ""), v => F.ty = v);
            double p = g.PriceJs(F.ty), dif = ed != null && F.ty != ed.ty ? p - Game.Nice(Game.TT[ed.ty].cost / 2) : 0;
            if (ed != null)
            {
                if (BuyBtn(dif != 0 ? "Kaydet · " + (dif > 0 ? Game.Fmt(dif) : "iade " + Game.Fmt(-dif)) : "Değişiklikleri kaydet", Math.Max(0, dif), P == null)) Do(() => g.SaveT());
                if (Btn("Vazgeç", sGhost)) Do(() => { F.edit = -1; F.name = ""; F.on = null; });
            }
            else if (BuyBtn(P != null ? "Hattı kur · " + Game.Fmt(p) : (Pa != null ? Game.RQN[rq] + " gerekli · Raylar sekmesi" : "Hat yok"), p, P == null)) Do(() => g.Buy());
            GUILayout.Label("Trenlerim (" + g.trains.Count(t => t.kind == 'p') + ")", sBold);
            for (int ti = 0; ti < g.trains.Count; ti++)
            {
                var t = g.trains[ti]; if (t.kind != 'p') continue; int tti = ti;
                GUILayout.BeginVertical(g.selT == ti ? sBox : sItem);
                GUILayout.BeginHorizontal(); Swatch(C(Game.TT[t.ty].col));
                if (GUILayout.Button(t.name, sBold)) Do(() => { g.selT = tti; g.selE = -1; }); GUILayout.EndHorizontal();
                GUILayout.Label(Game.TT[t.ty].n + " · " + g.D[t.P[0]].n + " – " + g.D[t.P[t.P.Count - 1]].n + " · " + t.st.Count(b => b) + " durak" + (t.sched.Count > 0 ? " · ⏰ " + string.Join(", ", t.sched.Select(Game.FmtT)) : "") + (t.age > 8 ? " · kâr " + Game.Fmt(t.rev - t.cost) : ""), sSmall);
                GUILayout.BeginHorizontal();
                if (Btn("Düzenle", sGhost)) Do(() => g.EditT(tti));
                if (Btn(g.cfm == "t" + ti ? "Emin misin?" : "Sil", sDanger)) Do(() => g.DelT(tti));
                GUILayout.EndHorizontal(); GUILayout.EndVertical();
            }
        }

        // ---- Sekme: Turistik ----
        void TabTour()
        {
            var U = UnlockedSorted(); var TF = g.TF; if (U.Count == 0) return;
            if (!U.Contains(TF.a)) TF.a = U[0]; if (!U.Contains(TF.b)) TF.b = U[U.Count - 1];
            var P = g.PathF(TF.a, TF.b, TF.ty == 2 ? 1 : 0);
            if (TF.on == null && P != null) { TF.on = new HashSet<int>(); foreach (int c in P) if (g.D[c].h) TF.on.Add(c); }
            var x = g.TXNow(); var sp = Game.TSpec(TF.ty, x); double km = P != null ? g.TKm(P) : 0, pr = Game.TCost(km, TF.ty, x);
            var ed = TF.edit >= 0 && TF.edit < g.trains.Count ? g.trains[TF.edit] : null; double dif = ed != null ? pr - ed.price : 0;
            GUILayout.Label("Turistik tren: lokomotif tipini, vagonları, iki şehri, durakları ve sefer saatlerini sen seç. Tren her durakta 3 oyun saati bekler; turistler uçtan uca öder (koltuklu 3 kat, yataklı 5 kat ücret). Turistik ve yük trenleri hızlı tren/maglev hattına giremez. Yazın turist akını artar. Toplam turist: " + Math.Round(g.tourists), sSmall);
            if (ed != null) GUILayout.Label("Düzenleniyor: " + ed.name, sBold);
            IntSel("Hazır şablon (isteğe bağlı)", TF.tpl, -1, Data.Tourist.Length - 1, v => v < 0 ? "— Özel hat —" : Data.Tourist[v].n, v => g.TfSet("tpl", v));
            if (TF.tpl >= 0) { var miss = Data.Tourist[TF.tpl].stops.Select(g.Ix).Where(i => g.lv[i] == 0).Select(i => g.D[i].n).ToList(); if (miss.Count > 0) GUILayout.Label("Şablondaki açılmamış şehirler: " + string.Join(", ", miss), sSmall); }
            string[] rqs = { "normal veya elektrikli hat", "normal veya elektrikli hat", "yalnızca elektrifikasyonlu hat" };
            IntSel("Tren tipi (lokomotif)", TF.ty, 0, 2, t => Game.TLOCO[t].n + " · " + Game.TLOCO[t].sp + " km/sa · " + rqs[t], v => g.TfSet("ty", v));
            IntSel("Vagon düzeni", TF.cfg, 0, 2, c => Game.TCFG[c].n + " (" + (Game.TCFG[c].S + Game.TCFG[c].Z) + " yolcu)", v => g.TfSet("cfg", v));
            bool eK = GUILayout.Toggle(TF.exK != 0, "+1 koltuklu vagon (+30 yolcu)"); if (eK != (TF.exK != 0)) TF.exK = eK ? 1 : 0;
            bool eY = GUILayout.Toggle(TF.exY != 0, "+1 yataklı vagon (+20 yolcu)"); if (eY != (TF.exY != 0)) TF.exY = eY ? 1 : 0;
            GUILayout.Label("Toplam kapasite: " + sp.cap + " yolcu (" + sp.S + " koltuklu · " + sp.Z + " yataklı) · " + sp.sp + " km/sa", sSmall);
            CitySel("Nereden", TF.a, U, v => g.TfSet("a", v)); CitySel("Nereye", TF.b, U, v => g.TfSet("b", v));
            if (P != null)
            {
                GUILayout.Label("Duraklar · " + Math.Round(km) + " km", sSmall);
                for (int i = 0; i < P.Count; i++)
                {
                    int c = P[i];
                    if (i > 0 && i < P.Count - 1) { bool on = TF.on != null && TF.on.Contains(c); bool nv = GUILayout.Toggle(on, g.D[c].n + (g.D[c].h ? " ★" : "")); if (nv != on && TF.on != null) { if (nv) TF.on.Add(c); else TF.on.Remove(c); } }
                    else GUILayout.Label(g.D[c].n + " · " + (i > 0 ? "varış" : "kalkış"), sBold);
                }
            }
            else GUILayout.Label("Bu tren tipi için " + (TF.ty == 2 ? "elektrifikasyonlu" : "normal veya elektrikli") + " hatta bu iki şehir arasında yol yok (hat tamamlanmış olmalı).", sSmall);
            SchedEditor(TF.sched, g.TAddTime, v => TF.sched.Remove(v), "(boş: 06:00–24:00 arası turist birikince kalkar)");
            GUILayout.Label("Tren adı", sSmall); TF.name = CleanName(GUILayout.TextField(TF.name ?? "", 28));
            if (ed != null)
            {
                if (BuyBtn("Değişiklikleri kaydet" + (dif != 0 ? (dif > 0 ? " · " + Game.Fmt(dif) : " · iade " + Game.Fmt(-dif)) : ""), Math.Max(0, dif), P == null)) Do(() => g.TSave());
                if (Btn("Vazgeç", sGhost)) Do(() => { TF.edit = -1; TF.name = ""; TF.on = null; TF.sched = new List<int>(); });
            }
            else if (BuyBtn("Turistik treni kur · " + Game.Fmt(pr), pr, P == null)) Do(() => g.TCreate());
            var tl = g.trains.Select((t, i) => new { t, i }).Where(q => q.t.kind == 't').ToList();
            GUILayout.Label("Turistik trenlerim (" + tl.Count + ")", sBold);
            foreach (var q in tl)
            {
                var t = q.t; int ti = q.i;
                GUILayout.BeginVertical(g.selT == ti ? sBox : sItem);
                GUILayout.BeginHorizontal(); Swatch(C(t.spec.col)); if (GUILayout.Button(t.name, sBold)) Do(() => { g.selT = ti; g.selE = -1; }); GUILayout.EndHorizontal();
                GUILayout.Label(t.spec.n + " · " + Game.TCFG[t.x.cfg].n + (t.x.exK != 0 ? " +koltuklu" : "") + (t.x.exY != 0 ? " +yataklı" : "") + " · " + g.D[t.P[0]].n + " → " + g.D[t.P[t.P.Count - 1]].n + " · " + t.st.Count(b => b) + " durak" + (t.sched.Count > 0 ? " · ⏰ " + string.Join(", ", t.sched.Select(Game.FmtT)) : ""), sSmall);
                GUILayout.Label("Seferde · " + t.spec.cap + " yolcu · gelir " + Game.Fmt(t.rev) + " · gider " + Game.Fmt(t.cost) + " · bekleyen turist " + Math.Floor(t.ts[0]) + " / " + Math.Floor(t.ts[1]), sSmall);
                GUILayout.BeginHorizontal();
                if (Btn("Düzenle", sGhost)) Do(() => g.TEdit(ti));
                if (Btn(g.cfm == "k" + ti ? "Emin misin?" : "Kaldır", sDanger)) Do(() => g.TourDel(ti));
                GUILayout.EndHorizontal(); GUILayout.EndVertical();
            }
        }

        // ---- Sekme: Yük ----
        void TabFreight()
        {
            var FF = g.FF; var U = UnlockedSorted(); if (U.Count == 0) return;
            var fr = g.trains.Select((t, i) => new { t, i }).Where(q => q.t.kind == 'f').ToList(); var idle = fr.Where(q => q.t.state == TState.Idle).ToList();
            if (!idle.Any(q => q.i == FF.tr)) FF.tr = idle.Count > 0 ? idle[0].i : -1;
            var sel2 = g.REQ.FirstOrDefault(r => r.id == FF.req);
            var prods = sel2 != null ? g.CGfi[sel2.ci].Where(i => g.lv[i] > 0 && i != sel2.to && g.ND[i][sel2.to] < 1e8).ToList() : new List<int>();
            if (sel2 != null && !prods.Contains(FF.orig)) FF.orig = prods.Count > 0 ? prods[0] : -1;
            if (!U.Contains(FF.home)) FF.home = U[0];
            GUILayout.Label("Yük trenleri yalnızca 00:00–06:00 arasında kalkar. Bir talep seç, çıkış şehri ve boşta bir tren seçip gönder. Süresinde teslimde %40 ek ödül. Toplam taşınan yük: " + Math.Round(g.ftons) + " t", sSmall);
            if (g.REQ.Count == 0) GUILayout.Label("Şu an yük talebi yok. Ağ büyüdükçe ve üretici şehirler (Zonguldak, Konya, Mersin…) bağlandıkça talepler çıkar.", sSmall);
            foreach (var r in g.REQ)
            {
                int rid = r.id; var cg = g.CG[r.ci];
                GUILayout.BeginVertical(r.id == FF.req ? sBox : sItem);
                GUILayout.BeginHorizontal(); Swatch(C(cg.col));
                if (GUILayout.Button(cg.n + " · " + r.tons + " t → " + g.D[r.to].n + (g.PORT.Contains(r.to) ? " ⚓" : ""), sBold)) Do(() => FF.req = rid);
                GUILayout.EndHorizontal(); GUILayout.Label("Kalan süre: " + Math.Max(0, (r.exp - g.Gm()) / 1440).ToString("0.0") + " gün", sSmall); GUILayout.EndVertical();
            }
            if (sel2 != null)
            {
                Func<int, int> st = o => (int)Math.Floor(g.stk[o][sel2.ci]);
                var t0 = FF.tr >= 0 && FF.tr < g.trains.Count ? g.trains[FF.tr] : null;
                double ld = FF.orig >= 0 && t0 != null ? Math.Min(Game.FR[t0.ty].cap, Math.Min(st(FF.orig), sel2.tons)) : 0;
                double est = FF.orig >= 0 ? Game.Nice(Math.Max(1, ld * g.ND[FF.orig][sel2.to] * g.CG[sel2.ci].rate * Game.FM * 1.4)) : 0;
                if (prods.Count > 0) CitySel("Çıkış şehri", FF.orig, prods, v => FF.orig = v); else GUILayout.Label("Bağlı üretici yok", sSmall);
                if (idle.Count > 0) { var il = idle.Select(q => q.i).ToList(); ListSel("Tren", FF.tr, il, v => { var q = g.trains[v]; return q.name + " (" + g.D[q.P[0]].n + ") · " + Game.FR[q.ty].cap + " t"; }, v => FF.tr = v); }
                else GUILayout.Label("Boşta yük treni yok", sSmall);
                if (Btn("Gönder · " + ld + " t · tahmini " + Game.Fmt(est), sBtn, FF.orig >= 0 && FF.tr >= 0)) Do(() => g.Dispatch());
            }
            GUILayout.Space(8); GUILayout.Label("Yük treni satın al", sBold);
            CitySel("Üs şehri", FF.home, U, v => FF.home = v);
            IntSel("Tür", FF.ty, 0, Game.FR.Length - 1, i => Game.FR[i].n + " · " + Game.FR[i].cap + " t · " + Game.FR[i].sp + " km/sa · " + Game.Fmt(g.FPrice(i)) + " · " + (i == 1 ? "yalnızca elektrifikasyonlu hat" : "normal veya elektrikli hat"), v => FF.ty = v);
            FF.name = CleanName(GUILayout.TextField(FF.name ?? "", 24));
            if (BuyBtn("Yük treni al · " + Game.Fmt(g.FPrice(FF.ty)), g.FPrice(FF.ty))) Do(() => g.FBuy());
            GUILayout.Label("Yük trenlerim (" + fr.Count + ")", sBold);
            foreach (var q in fr)
            {
                var t = q.t; int ti = q.i;
                GUILayout.BeginVertical(sItem); GUILayout.BeginHorizontal(); Swatch(C(Game.FR[t.ty].col)); GUILayout.Label(t.name, sBold); GUILayout.EndHorizontal();
                GUILayout.Label(Game.FR[t.ty].n + " · " + (t.state == TState.Idle ? "Boşta · " + g.D[t.P[0]].n : t.hold ? "00:00’da kalkacak" : "Yolda → " + g.D[t.P[t.P.Count - 1]].n), sSmall);
                if (Btn(g.cfm == "f" + ti ? "Emin misin?" : "Sil", sDanger)) Do(() => g.FDel(ti));
                GUILayout.EndVertical();
            }
        }

        // ---- Sekme: Talep ----
        void TabDemand()
        {
            GUILayout.Label("Bekleyen yolcular ve gitmek istedikleri şehirler. Doğrudan hat yoksa hub’larda aktarma yaparlar.", sSmall);
            var L = Enumerable.Range(0, g.D.Count).Where(i => g.lv[i] > 0 && (g.w[i] >= 1 || g.eid[i].Count == 0)).OrderByDescending(i => g.w[i] / g.Cap(i)).ToList();
            if (L.Count == 0) GUILayout.Label("Henüz bekleyen yolcu yok.", sSmall);
            foreach (int i in L)
            {
                float f = Mathf.Min(1, (float)(g.w[i] / g.Cap(i)));
                int q = g.trains.Count(t => t.state == TState.Queue && t.P[t.idx] == i);
                var top = Enumerable.Range(0, g.D.Count).Select(j => new { j, v = g.wq[i][j] }).Where(x => x.v >= 1).OrderByDescending(x => x.v).Take(3).Select(x => g.D[x.j].n + " " + Math.Floor(x.v));
                GUILayout.BeginVertical(sItem);
                GUILayout.Label(g.D[i].n + (g.D[i].h ? " ★" : ""), sBold);
                GUILayout.Label(Math.Floor(g.w[i]) + " / " + g.Cap(i) + " bekliyor · +" + g.Spawn(i).ToString("0.0") + "/sn" + (g.eid[i].Count > 0 ? "" : " · rayı yok!") + (f >= 1 ? " · DOLU" : "") + (q > 0 ? " · ⏳ " + q + " tren peron bekliyor" : ""), sSmall);
                string ts = string.Join(" · ", top); if (ts != "") GUILayout.Label("→ " + ts, sSmall);
                Bar(f, f > .8f ? C("#e5484d") : (dark ? C("#4f74ff") : C("#2b59ff"))); GUILayout.EndVertical();
            }
        }

        // ---- Sekme: Rapor ----
        void TabReport()
        {
            var T = g.trains.Select((t, i) => new { t, i, r = t.age > 8 ? (double?)((t.rev - t.cost) / t.age * 60) : null }).OrderByDescending(x => x.r ?? -1e18).ToList();
            var Eg = g.E.Select((e, i) => new { e, i, r = g.gT - e.t0 > 8 ? (double?)(e.rev / (g.gT - e.t0) * 60) : null }).OrderByDescending(x => x.r ?? -1e18).ToList();
            double tot = T.Sum(x => x.r ?? 0);
            Func<IEnumerable<double?>, double> av = a => { var v = a.Where(x => x != null).Select(x => x.Value).ToList(); return v.Count > 1 ? v.Average() : 0; };
            double at = av(T.Select(x => x.r)), ae = av(Eg.Select(x => x.r));
            GUILayout.Label("Net kâr toplamı: " + Game.Fmt(tot) + "/dk · veriler bu oturuma ait. Kırmızı: zarar eden ya da ortalamanın çok altındaki hat; düzenle veya sil.", sSmall);
            GUILayout.Label("Trenler", sBold);
            if (T.Count == 0) GUILayout.Label("Tren yok.", sSmall);
            foreach (var x in T)
            {
                var t = x.t; GUILayout.BeginVertical(g.selT == x.i ? sBox : sItem); int ti = x.i;
                GUILayout.BeginHorizontal(); Swatch(C(g.TY(t).col)); if (GUILayout.Button(t.name, sBold)) Do(() => { g.selT = ti; g.selE = -1; });
                bool bad = x.r != null && (x.r < 0 || x.r < at * .35); GUI.color = x.r == null ? Color.gray : bad ? C("#e5484d") : C("#c98400");
                GUILayout.Label(x.r == null ? "…" : Game.Fmt(x.r.Value) + "/dk", sBold, GUILayout.Width(110)); GUI.color = Color.white; GUILayout.EndHorizontal();
                GUILayout.Label(g.TY(t).n + " · doluluk %" + (t.dep > 0 ? Math.Round(t.lsum / t.dep * 100) : 0) + " · gelir " + Game.Fmt(t.rev) + " · gider " + Game.Fmt(t.cost) + " · kâr " + Game.Fmt(t.rev - t.cost), sSmall); GUILayout.EndVertical();
            }
            GUILayout.Label("Raylar", sBold);
            foreach (var x in Eg)
            {
                var e = x.e; int ei = x.i; GUILayout.BeginVertical(g.selE == x.i ? sBox : sItem);
                GUILayout.BeginHorizontal(); Swatch(C(Game.KC[e.kl])); if (GUILayout.Button(g.Rn(x.i), sBold)) Do(() => { g.selE = ei; g.selT = -1; });
                bool bad = x.r != null && (x.r < 0 || x.r < ae * .35); GUI.color = x.r == null ? Color.gray : bad ? C("#e5484d") : C("#c98400");
                GUILayout.Label(x.r == null ? "…" : Game.Fmt(x.r.Value) + "/dk", sBold, GUILayout.Width(110)); GUI.color = Color.white; GUILayout.EndHorizontal();
                GUILayout.Label(e.km + " km · " + Game.KN[e.kl] + " · toplam " + Game.Fmt(e.rev), sSmall); GUILayout.EndVertical();
            }
        }

        // ---- Sekme: Başarımlar ----
        void TabAch()
        {
            int done = g.AC.Count(a => g.AU.Contains(a.id));
            GUILayout.Label("Başarımlar: " + done + " / " + g.AC.Count + " · görev tamamlama: " + g.ST.qdone + " · Başarım ve görevler tamamlanınca ödül otomatik verilir.", sBold);
            Bar((float)done / g.AC.Count, dark ? C("#4f74ff") : C("#2b59ff"));
            GUILayout.Label("Günlük görevler (her biri 3 oyun günü sürer)", sBold);
            if (g.QS.Count == 0) GUILayout.Label("Şu an görev yok, yarın yenileri gelecek.", sSmall);
            foreach (var q in g.QS) Row("📋", g.QD[q.k].n(q.t), q.d ? "" : "Kalan süre: " + Game.FmtDur(q.u - g.Gm()), g.QV[q.k]() - q.b, q.t, q.r, q.d);
            foreach (var cat in Game.CATS)
            {
                var L = g.AC.Where(a => a.cat == cat).Select(a => { double[] v; try { v = a.fn(); } catch (Exception) { v = new double[] { 0, 1 }; } return new { a, v, ok = g.AU.Contains(a.id) }; })
                    .OrderBy(x => x.ok ? 1 : 0).ThenByDescending(x => x.v[0] / x.v[1]).ToList();
                GUILayout.Label(cat + " · " + L.Count(x => x.ok) + " / " + L.Count, sBold);
                foreach (var x in L) Row(x.ok ? "🏆" : "🔒", x.a.n, x.a.d, x.v[0], x.v[1], x.a.r, x.ok);
            }
        }
        void Row(string ic, string n, string d, double cur, double tg, double r, bool ok)
        {
            GUILayout.BeginVertical(sItem);
            GUILayout.BeginHorizontal(); GUILayout.Label(ic + " " + n, sBold);
            GUI.color = ok ? C("#16a34a") : C("#c98400"); GUILayout.Label(ok ? "✓" : "+" + Game.Fmt(r), sBold, GUILayout.Width(100)); GUI.color = Color.white; GUILayout.EndHorizontal();
            if (d != "") GUILayout.Label(d, sSmall);
            GUILayout.Label(ok ? "Tamamlandı" : Game.N0(Math.Min(cur, tg)) + " / " + Game.N0(tg), sSmall);
            Bar(ok ? 1 : (float)(tg > 0 ? cur / tg : 0), ok ? C("#16a34a") : (dark ? C("#4f74ff") : C("#2b59ff")));
            GUILayout.EndVertical();
        }

        // ---- Ana menü ----
        static readonly Dictionary<string, string[]> MenuT = new Dictionary<string, string[]>
        {
            {"en", new[]{"Continue","New Game","Settings","Exit","Railway Network Simulator","BUILD YOUR NETWORK · CONNECT THE COUNTRY","Language","Back","You can close the game window to exit.","Dark theme"}},
            {"tr", new[]{"Devam Et","Yeni Oyun","Ayarlar","Çıkış","Demiryolu Ağı Simülatörü","AĞINI KUR · ÜLKEYİ BİRLEŞTİR","Dil","Geri","Oyundan çıkmak için oyun penceresini kapatabilirsin.","Koyu tema"}}
        };
        bool gameStarted; bool newConfirm;
        Texture2D menuBg;
        Texture2D MenuBg()
        {
            if (menuBg != null) return menuBg;
            int n = 128; menuBg = new Texture2D(n, n, TextureFormat.RGBA32, false); menuBg.wrapMode = TextureWrapMode.Clamp; menuBg.filterMode = FilterMode.Bilinear; menuBg.hideFlags = HideFlags.HideAndDontSave;
            Color c0 = C("#203d60"), c1 = C("#101f33"), c2 = C("#08121d"); var px = new Color[n * n];
            for (int y = 0; y < n; y++) for (int x = 0; x < n; x++)
            {
                float u = (x + .5f) / n, vc = 1f - (y + .5f) / n;
                float d = Mathf.Sqrt(Mathf.Pow((u - .5f) / 2.06f, 2) + Mathf.Pow((vc - .2f) / .825f, 2));
                px[y * n + x] = d < .48f ? Color.Lerp(c0, c1, d / .48f) : Color.Lerp(c1, c2, Mathf.Clamp01((d - .48f) / .52f));
            }
            menuBg.SetPixels(px); menuBg.Apply(); return menuBg;
        }
        readonly Dictionary<string, float> hov = new Dictionary<string, float>();
        // Menü düğmesi: üzerine gelince 0.15 sn'de 2px yukarı kalkar ve parlar
        bool MBtn(Rect r, string txt, bool primary, bool enabled = true)
        {
            float a; hov.TryGetValue(txt, out a);
            bool over = enabled && r.Contains(Event.current.mousePosition);
            if (Event.current.type == EventType.Repaint) a = Mathf.MoveTowards(a, over ? 1f : 0f, Time.unscaledDeltaTime / .15f);
            hov[txt] = a; float q = Mathf.Round(a * 5f) / 5f;
            var rr = new Rect(r.x, r.y - 2f * a, r.width, r.height);
            Color fill = primary ? Color.Lerp(C("#3868ed"), C("#4777ff"), q) : Color.Lerp(new Color(1, 1, 1, .043f), new Color(1, 1, 1, .094f), q);
            Color bor = primary ? C("#6387ff") : Color.Lerp(new Color(1, 1, 1, .14f), new Color(.545f, .682f, 1f, .53f), q);
            if (primary && enabled) GUI.Box(new Rect(rr.x + 3, rr.y + 7, rr.width - 6, rr.height), GUIContent.none, CardS(new Color(.14f, .33f, .85f, .28f), Color.clear, 12, 0, 0f));
            var st = RB(fill, bor, C("#eaf1fa"), 15, FontStyle.Bold, 12, 1f, 10, 10);
            if (primary) { st.normal.textColor = Color.white; st.hover.textColor = Color.white; st.active.textColor = Color.white; }
            bool prev = GUI.enabled; GUI.enabled = prev && enabled; bool res = GUI.Button(rr, txt, st); GUI.enabled = prev; return res;
        }
        void DrawMenu()
        {
            var T = MenuT.ContainsKey(menuLang) ? MenuT[menuLang] : MenuT["en"];
            GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), MenuBg(), ScaleMode.StretchToFill);
            float cwid = Mathf.Min(440f, Screen.width - 48f), chei = Mathf.Min(485f, Screen.height - 24f);
            var card = new Rect((Screen.width - cwid) / 2f, (Screen.height - chei) / 2f, cwid, chei);
            GUI.Box(new Rect(card.x + 10, card.y + 22, card.width - 20, card.height), GUIContent.none, CardS(new Color(0, 0, 0, .22f), Color.clear, 24, 0, 0f));
            GUI.Box(new Rect(card.x + 4, card.y + 12, card.width - 8, card.height), GUIContent.none, CardS(new Color(0, 0, 0, .16f), Color.clear, 24, 0, 0f));
            GUI.Box(card, GUIContent.none, CardS(C("#132438"), new Color(1, 1, 1, .14f), 24, 0, 1f));
            float y = card.y + 40f, bx = card.x + 36f, bw = card.width - 72f;
            GUI.Label(new Rect(card.x, y, card.width, 72), "R\u200AA\u200AI\u200AL\u200AI\u200AN\u200AE", sMenuBrand); y += 72f + 4f;
            string sub = menuLang == "tr" ? T[4].ToUpper(new System.Globalization.CultureInfo("tr-TR")) : T[4].ToUpperInvariant();
            GUI.Label(new Rect(card.x, y, card.width, 18), sub, sMenuSub); y += 18f + 26f;
            bool canCont = saved != null || gameStarted;
            if (MBtn(new Rect(bx, y, bw, 48), T[0], true, canCont)) Do(() => { inMenu = false; g.paused = false; gameStarted = true; lastW = 0; }); y += 59f;
            string nt = newConfirm ? (menuLang == "tr" ? "Mevcut kayıt silinecek: tekrar bas" : "This replaces your save: press again") : T[1];
            if (MBtn(new Rect(bx, y, bw, 48), nt, false)) Do(() => { if ((saved != null || gameStarted) && !newConfirm) newConfirm = true; else { newConfirm = false; StartNew(); gameStarted = true; } }); y += 59f;
            if (MBtn(new Rect(bx, y, bw, 48), T[2], false)) Do(() => inSettings = true); y += 59f;
            if (MBtn(new Rect(bx, y, bw, 48), T[3], false)) Do(() => { g.Toast(T[8]); Application.Quit(); }); y += 59f;
            GUI.Label(new Rect(card.x, y + 8f, card.width, 16), T[5], sMenuFoot);

            if (inSettings)
            {
                GUI.color = new Color(.008f, .031f, .071f, .73f); GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), Texture2D.whiteTexture); GUI.color = Color.white;
                float sw = Mathf.Min(390f, Screen.width - 40f), sh = 300f; var sc = new Rect((Screen.width - sw) / 2f, (Screen.height - sh) / 2f, sw, sh);
                GUI.Box(new Rect(sc.x + 6, sc.y + 16, sc.width - 12, sc.height), GUIContent.none, CardS(new Color(0, 0, 0, .25f), Color.clear, 20, 0, 0f));
                GUI.Box(sc, GUIContent.none, CardS(C("#13263b"), new Color(1, 1, 1, .15f), 20, 0, 1f));
                float sy = sc.y + 26f, sx = sc.x + 28f, sww = sc.width - 56f;
                GUI.Label(new Rect(sx, sy, sww, 30), T[2], sSetTitle); sy += 30f + 16f;
                GUI.Label(new Rect(sx, sy, sww, 18), T[6], LabelS(13, C("#b8c8d9"), FontStyle.Normal, TextAnchor.UpperLeft, false)); sy += 22f;
                float hw = (sww - 8f) / 2f;
                if (MBtn(new Rect(sx, sy, hw, 40), "English", menuLang == "en")) Do(() => { menuLang = "en"; PlayerPrefs.SetString("railine-menu-language-v1", "en"); });
                if (MBtn(new Rect(sx + hw + 8f, sy, hw, 40), "Türkçe", menuLang == "tr")) Do(() => { menuLang = "tr"; PlayerPrefs.SetString("railine-menu-language-v1", "tr"); });
                sy += 54f;
                bool dk = GUI.Toggle(new Rect(sx, sy, sww, 24), dark, T[9], sToggle); if (dk != dark) { dark = dk; PlayerPrefs.SetInt("railine-dark", dk ? 1 : 0); }
                sy += 40f;
                if (MBtn(new Rect(sx, sy, sww, 46), T[7], true)) Do(() => inSettings = false);
            }
        }
    }
}
