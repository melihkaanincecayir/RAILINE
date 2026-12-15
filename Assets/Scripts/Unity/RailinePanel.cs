// RAILINE arayüzü (IMGUI): HUD, harita üstü araçlar, yan panel sekmeleri, menü.
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Railine
{
    public partial class RailineView
    {
        // ---- Stil ----
        GUIStyle sBox, sItem, sBtn, sBtnOn, sGhost, sGhostOn, sDanger, sSmall, sBold, sTab, sTabOn, sHud, sHudBig, sPanel, sTitle, sTutBox, sToast;
        bool stylesDark; bool stylesInit;
        Texture2D Tx(Color c) { var t = new Texture2D(1, 1); t.SetPixel(0, 0, c); t.Apply(); t.hideFlags = HideFlags.HideAndDontSave; return t; }
        GUIStyle Mk(Color bg, Color fg, int fs = 13, FontStyle fst = FontStyle.Normal, TextAnchor an = TextAnchor.MiddleCenter, int pad = 8)
        {
            var s = new GUIStyle(GUI.skin.button); var t = Tx(bg);
            s.normal.background = t; s.hover.background = t; s.active.background = t; s.focused.background = t;
            s.normal.textColor = fg; s.hover.textColor = fg; s.active.textColor = fg; s.focused.textColor = fg;
            s.fontSize = fs; s.fontStyle = fst; s.alignment = an; s.padding = new RectOffset(pad, pad, 5, 5); s.margin = new RectOffset(2, 2, 2, 2); s.border = new RectOffset(0, 0, 0, 0);
            return s;
        }
        void InitStyles()
        {
            if (stylesInit && stylesDark == dark) return; stylesInit = true; stylesDark = dark;
            Color bg = dark ? C("#0d1b2a") : C("#ffffff"), card = dark ? C("#13283d") : C("#f2f5f9"), ink = dark ? C("#e9f0f7") : C("#0b1b2b"), acc = dark ? C("#4f74ff") : C("#2b59ff"), mut = dark ? C("#9bb0c4") : C("#5b6b7c");
            sPanel = new GUIStyle(GUI.skin.box); sPanel.normal.background = Tx(bg); sPanel.border = new RectOffset(0, 0, 0, 0);
            sItem = new GUIStyle(GUI.skin.box); sItem.normal.background = Tx(card); sItem.padding = new RectOffset(8, 8, 6, 6); sItem.margin = new RectOffset(2, 2, 3, 3); sItem.border = new RectOffset(0, 0, 0, 0);
            sBox = new GUIStyle(sItem); sBox.normal.background = Tx(dark ? C("#16304a") : C("#e7edf5"));
            sBtn = Mk(acc, Color.white); sBtnOn = Mk(dark ? C("#ffb02e") : C("#e07a00"), Color.white, 13, FontStyle.Bold);
            sGhost = Mk(dark ? C("#1d3550") : C("#dfe6ee"), ink, 12); sGhostOn = Mk(acc, Color.white, 12, FontStyle.Bold);
            sDanger = Mk(dark ? C("#6b2326") : C("#f7d6d7"), dark ? C("#ffd0d2") : C("#a11a1e"), 12);
            sSmall = new GUIStyle(GUI.skin.label); sSmall.fontSize = 12; sSmall.normal.textColor = mut; sSmall.wordWrap = true; sSmall.margin = new RectOffset(2, 2, 1, 1);
            sBold = new GUIStyle(sSmall); sBold.fontSize = 14; sBold.fontStyle = FontStyle.Bold; sBold.normal.textColor = ink;
            sTitle = new GUIStyle(sBold); sTitle.fontSize = 18;
            sTab = Mk(card, ink, 12); sTabOn = Mk(acc, Color.white, 12, FontStyle.Bold);
            sHud = new GUIStyle(GUI.skin.label); sHud.fontSize = 11; sHud.normal.textColor = mut; sHud.alignment = TextAnchor.LowerLeft;
            sHudBig = new GUIStyle(sHud); sHudBig.fontSize = 17; sHudBig.fontStyle = FontStyle.Bold; sHudBig.normal.textColor = ink; sHudBig.alignment = TextAnchor.UpperLeft;
            sTutBox = new GUIStyle(GUI.skin.box); sTutBox.normal.background = Tx(dark ? C("#13283d") : C("#ffffff")); sTutBox.padding = new RectOffset(12, 12, 8, 8); sTutBox.alignment = TextAnchor.UpperLeft; sTutBox.wordWrap = true;
            sToast = new GUIStyle(GUI.skin.box); sToast.normal.background = Tx(dark ? C("#e9f0f7") : C("#0b1b2b")); sToast.normal.textColor = dark ? C("#0b1b2b") : Color.white; sToast.fontSize = 14; sToast.alignment = TextAnchor.MiddleCenter; sToast.wordWrap = true; sToast.padding = new RectOffset(16, 16, 8, 8);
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

        // ---- HUD ----
        void DrawHud()
        {
            GUI.Box(new Rect(0, 0, Screen.width, HudH), GUIContent.none, sPanel);
            float x = 10; float cwid = Screen.width > 820 ? 150 : 100;
            Action<string, string, float> stat = (lab, val, w) => { GUI.Label(new Rect(x, 4, w, 16), lab, sHud); GUI.Label(new Rect(x, 22, w, 28), val, sHudBig); x += w + 6; };
            stat("Bakiye", Game.Fmt(g.money), cwid);
            stat("Net kazanç / sn", Game.Fmt(g.NetPerSec()), cwid);
            stat("Taşınan yolcu", Game.N0(g.delivered), cwid * .9f);
            stat("Tren", g.trains.Count.ToString(), 50);
            stat("Bağlı il", g.lv.Count(v => v > 0) + " / " + g.D.Count, 80);
            stat("Saat · tarih", g.ClockStr(), 190);
            float bx = Screen.width - (Screen.width > 820 ? PanelW : 0) - 330; if (bx < x) bx = x;
            var bar = new Rect(Mathf.Max(x, Screen.width - 340), 8, 332, 44);
            GUILayout.BeginArea(bar); GUILayout.BeginHorizontal();
            if (Btn(g.paused ? "▶ Devam" : "⏸ Duraklat", sGhost)) Do(() => SetPause(!g.paused));
            if (Btn("⏩ " + g.speed + "×", sGhost)) Do(() => g.speed = g.speed >= 8 ? 1 : g.speed * 2);
            if (Btn(g.muted != 0 ? "♪ Kapalı" : "♪ Açık", sGhost)) Do(() => { g.muted ^= 1; if (music != null) music.Muted = g.muted != 0; g.NeedSave = true; });
            if (Btn("☰", sGhost, true, GUILayout.Width(34))) Do(() => { inMenu = true; inSettings = false; g.paused = true; });
            GUILayout.EndHorizontal(); GUILayout.EndArea();
        }

        // ---- Harita üstü araçlar ----
        void DrawMapOverlays()
        {
            var r = new Rect(mapR.x + 8, mapR.y + 6, Mathf.Min(mapR.width - 16, 760), 40);
            GUILayout.BeginArea(r); GUILayout.BeginHorizontal();
            if (Btn("＋", sGhost, true, GUILayout.Width(34))) Do(() => ZoomAt(1.5, mapR.center.x, mapR.center.y));
            if (Btn("－", sGhost, true, GUILayout.Width(34))) Do(() => ZoomAt(1 / 1.5, mapR.center.x, mapR.center.y));
            if (Btn("⌂ Sığdır", sGhost)) Do(() => Fit());
            if (Btn("Ray çiz: " + (dm ? "Açık" : "Kapalı"), dm ? sGhostOn : sGhost)) Do(() => SetDm(!dm));
            if (dm && Btn("✕ İptal", sDanger)) Do(() => SetDm(false));
            if (dm)
            {
                string[] bn = { "Normal", "Hızlı tren", "Maglev" };
                for (int q = 0; q < 3; q++) { int qq = q; if (Btn(bn[q], g.bt == q ? sGhostOn : sGhost)) Do(() => g.bt = qq); }
                if (g.bt == 0) for (int q = 0; q < Game.RCc.Length; q++) { int qq = q; var col = Game.RCc[q] == null ? Color.gray : C(Game.RCc[q]); if (GUILayout.Button(new GUIContent(g.rcIdx == q ? "●" : " ", Game.RCn[q]), Mk(col, g.rcIdx == q ? Color.black : col, 12, FontStyle.Bold, TextAnchor.MiddleCenter, 2), GUILayout.Width(24))) Do(() => g.rcIdx = qq); }
            }
            GUILayout.EndHorizontal(); GUILayout.EndArea();

            string rm = dm ? (sel < 0 ? "Ray çiz modu açık · ilk şehri seç" : g.D[sel].n + " → ikinci şehri seç") : "";
            if (rm != "") { var cs = new GUIStyle(sToast); GUI.Box(new Rect(mapR.center.x - 170, mapR.y + 50, 340, 30), rm, cs); }
            if (g.paused && !inMenu) GUI.Box(new Rect(mapR.center.x - 70, mapR.y + 84, 140, 28), "⏸ Duraklatıldı", sToast);

            // olaylar
            if (g.EV.Count > 0)
            {
                float yy = mapR.yMax - 8;
                foreach (var e in g.EV.AsEnumerable().Reverse().Take(4)) { yy -= 24; GUI.Box(new Rect(mapR.x + 8, yy, Mathf.Min(520, mapR.width - 16), 22), e.msg, new GUIStyle(sTutBox) { fontSize = 12, padding = new RectOffset(8, 8, 2, 2), alignment = TextAnchor.MiddleLeft }); }
            }
            // eğitim
            var TS = g.TS();
            if (g.tu < TS.Length && !inMenu)
            {
                var s = TS[g.tu]; float tw0 = Mathf.Min(540, mapR.width - 16); float h = 30 + sSmall.CalcHeight(new GUIContent(s[1]), tw0 - 24) + (s[2] != null ? 38 : 0);
                var tr_ = new Rect(mapR.x + 8, mapR.yMax - h - 8 - (g.EV.Count > 0 ? Mathf.Min(4, g.EV.Count) * 24 : 0), tw0, h);
                GUILayout.BeginArea(tr_, sTutBox);
                GUILayout.Label((g.tu + 1) + "/" + TS.Length + " · " + s[0], sBold); GUILayout.Label(s[1], sSmall);
                if (s[2] != null && Btn(s[2], sBtn)) Do(() => { g.tu++; g.NeedSave = true; });
                GUILayout.EndArea();
            }
        }

        void DrawToast()
        {
            if (Time.realtimeSinceStartup < g.ToastUntil && g.ToastText != "")
            {
                float w = Mathf.Min(620, Screen.width - 40); var sz = sToast.CalcHeight(new GUIContent(g.ToastText), w - 32) + 4;
                GUI.Box(new Rect((Screen.width - w) / 2, Screen.height - sz - 26, w, sz), g.ToastText, sToast);
            }
        }

        // ---- Yan panel ----
        static readonly int[] TabOrder = { 1, 2, 0, 6, 5, 3, 4, 7 };
        static readonly string[] TabNames = { "Şehirler", "Raylar", "Trenler", "Turistik", "Yük", "Talep", "Rapor", "Başarımlar" };
        void DrawPanel(Rect r)
        {
            GUI.Box(r, GUIContent.none, sPanel);
            GUILayout.BeginArea(new Rect(r.x + 6, r.y + 6, r.width - 12, r.height - 12));
            for (int row = 0; row < 2; row++)
            {
                GUILayout.BeginHorizontal();
                for (int q = row * 4; q < row * 4 + 4; q++) { int t = TabOrder[q]; if (Btn(TabNames[q], tab == t ? sTabOn : sTab)) { int tt = t; Do(() => { tab = tt; scroll = Vector2.zero; if (tt == 3) g.Adv(3); }); } }
                GUILayout.EndHorizontal();
            }
            scroll = GUILayout.BeginScrollView(scroll);
            switch (tab)
            {
                case 0: TabTrains(); break; case 1: TabCities(); break; case 2: TabRails(); break; case 3: TabDemand(); break;
                case 4: TabReport(); break; case 5: TabFreight(); break; case 6: TabTour(); break; case 7: TabAch(); break;
            }
            GUILayout.Space(10);
            if (Btn(resetConfirm ? "Emin misin? Tekrar dokun" : "Oyunu sıfırla", sDanger)) Do(() => { if (!resetConfirm) { resetConfirm = true; resetT = Time.realtimeSinceStartup + 3; } else { resetConfirm = false; StartNew(); } });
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
        void DrawMenu()
        {
            var T = MenuT.ContainsKey(menuLang) ? MenuT[menuLang] : MenuT["en"];
            GUI.color = new Color(0, 0, 0, .65f); GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), Texture2D.whiteTexture); GUI.color = Color.white;
            float w = 360, h = 340; var r = new Rect((Screen.width - w) / 2, (Screen.height - h) / 2, w, h);
            GUILayout.BeginArea(r, sTutBox);
            var big = new GUIStyle(sTitle) { fontSize = 34, alignment = TextAnchor.MiddleCenter };
            GUILayout.Label("RAILINE", big); GUILayout.Label(T[4], new GUIStyle(sSmall) { alignment = TextAnchor.MiddleCenter });
            GUILayout.Space(12);
            if (!inSettings)
            {
                bool canCont = saved != null || gameStarted;
                if (Btn(T[0], sBtn, canCont, GUILayout.Height(38))) Do(() => { inMenu = false; g.paused = false; gameStarted = true; lastW = 0; });
                if (Btn(newConfirm ? (menuLang == "tr" ? "Mevcut kayıt silinecek: tekrar bas" : "This replaces your save: press again") : T[1], sGhost, true, GUILayout.Height(38)))
                    Do(() => { if ((saved != null || gameStarted) && !newConfirm) newConfirm = true; else { newConfirm = false; StartNew(); gameStarted = true; } });
                if (Btn(T[2], sGhost, true, GUILayout.Height(38))) Do(() => inSettings = true);
                if (Btn(T[3], sGhost, true, GUILayout.Height(38))) Do(() => { g.Toast(T[8]); Application.Quit(); });
            }
            else
            {
                GUILayout.Label(T[6], sBold);
                GUILayout.BeginHorizontal();
                if (Btn("English", menuLang == "en" ? sGhostOn : sGhost)) Do(() => { menuLang = "en"; PlayerPrefs.SetString("railine-menu-language-v1", "en"); });
                if (Btn("Türkçe", menuLang == "tr" ? sGhostOn : sGhost)) Do(() => { menuLang = "tr"; PlayerPrefs.SetString("railine-menu-language-v1", "tr"); });
                GUILayout.EndHorizontal();
                bool dk = GUILayout.Toggle(dark, T[9]); if (dk != dark) { dark = dk; PlayerPrefs.SetInt("railine-dark", dk ? 1 : 0); }
                if (Btn(T[7], sBtn, true, GUILayout.Height(34))) Do(() => inSettings = false);
            }
            GUILayout.FlexibleSpace(); GUILayout.Label(T[5], new GUIStyle(sSmall) { alignment = TextAnchor.MiddleCenter, fontSize = 10 });
            GUILayout.EndArea();
        }
    }
}
