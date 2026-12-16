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
        GUIStyle sCard14, sCard18, sIb, sTb, sTbOn, sTabBar, sReset, sPillAcc, sPillDark, sPillRed, sBrand, sMapFrame, sMapFrameRm, sHudSmall, sHudVal, sHudGold, sHudClock, sTutTitle, sTutText, sToggle, sMenuBrand, sMenuSub, sMenuFoot, sSetTitle, sDrop, sDropOn, sDropItem, sDropBox, sSectionDrop, sSectionDropOn;
        GUIStyle sStopOff, sStopOn, sNameCard, sNameField, sNameIcon, sNameHint;
        GUIStyle sFreightCard, sFreightCardOn, sFreightPick, sFreightPickOn;
        GUIStyle sFreightBadgeIdle, sFreightBadgeSelected, sFreightBadgeBusy;
        GUIStyle sContractButton, sContractButtonOn, sContractTitle, sContractMeta;
        string openDropdown = "";
        Vector2 dropdownScroll;
        Rect tutorialOverlayRect;
        Vector2 tutorialScroll;
        bool stylesDark; bool stylesInit; Font uiFont;
        bool touristExistingExpanded = true;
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
            Color bg = PageBg, ink = dark ? C("#f1f6fc") : C("#102033"), mut = dark ? C("#c0cedd") : C("#4b5d72"), card = dark ? C("#0f1e2e") : Color.white;
            Color line = dark ? C("#29435e") : C("#d9e1e9"), acc = dark ? C("#7c98ff") : C("#2b59ff"), gold = dark ? C("#ffb02e") : C("#c98400");
            Color orange = C("#e07a00"), red = C("#e5484d");

            sCard14 = CardS(card, line, 14, 0); sCard18 = CardS(card, line, 18, 0); sPanel = sCard18;
            sItem = new GUIStyle(GUI.skin.box); sItem.normal.background = TopLine(line); sItem.border = new RectOffset(0, 0, 1, 0);
            sItem.padding = new RectOffset(2, 2, 9, 9); sItem.margin = new RectOffset(0, 0, 0, 0); sItem.font = uiFont;
            sBox = new GUIStyle(sItem); sBox.normal.background = RR(new Color(1f, .176f, .176f, .13f), Color.clear, Color.clear, 6, 0f); sBox.border = new RectOffset(6, 6, 6, 6); sBox.padding = new RectOffset(6, 6, 9, 9);

            sBtn = RB(acc, Color.clear, Color.white, 14, FontStyle.Bold, 15, 0f, 12, 7);
            sBtnOn = RB(orange, orange, Color.white, 14, FontStyle.Bold, 15, 1f, 9, 6);
            sGhost = RB(Color.clear, line, mut, 14, FontStyle.Bold, 15, 1f, 9, 6);
            sGhostOn = RB(acc, acc, Color.white, 14, FontStyle.Bold, 15, 1f, 9, 6);
            sDanger = RB(Color.clear, red, Color.white, 14, FontStyle.Bold, 15, 1f, 9, 6);
            sIb = RB(card, line, ink, 13, FontStyle.Bold, 17, 1f, 14, 7);
            sTb = RB(card, line, ink, 13, FontStyle.Bold, 10, 1f, 12, 0);
            sTbOn = RB(acc, acc, Color.white, 13, FontStyle.Bold, 10, 1f, 12, 0);
            sReset = RB(Color.clear, line, mut, 12, FontStyle.Normal, 10, 1f, 8, 8);

            sTabBar = CardS(bg, Color.clear, 16, 4, 0f);
            sTab = RB(Color.clear, Color.clear, mut, 14, FontStyle.Bold, 14, 0f, 10, 7);
            sTabOn = RB(ink, ink, bg, 14, FontStyle.Bold, 14, 0f, 10, 7);
            // Alt alan seçimleri: sade, nötr ve form kontrolü görünümü.
            sDrop = RB(dark ? C("#102238") : C("#f6f9fc"), line, dark ? C("#e4edf7") : C("#24384d"), 14, FontStyle.Bold, 12, 1f, 14, 8);
            sDropOn = RB(dark ? C("#294766") : C("#e5edfa"), dark ? C("#678bb5") : C("#9db7dc"), dark ? Color.white : C("#1d3d63"), 14, FontStyle.Bold, 12, 1f, 14, 8);
            sDropItem = RB(dark ? C("#102238") : Color.white, line, dark ? C("#e4edf7") : C("#24384d"), 14, FontStyle.Bold, 10, 1f, 12, 7);
            sDropBox = CardS(dark ? C("#0b1a29") : C("#f0f4f8"), line, 12, 5, 1f);
            // Ara durak seçimleri: seçili satır mavi, seçilmemiş satır sade ve koyu.
            sStopOff = RB(dark ? C("#102238") : C("#f6f9fc"), line,
                          dark ? C("#c2d0df") : C("#344a60"), 13, FontStyle.Normal, 11, 1f, 14, 7);
            sStopOn = RB(dark ? C("#1c4264") : C("#e7f1ff"), dark ? C("#6e9bc4") : C("#85a9d2"),
                         dark ? C("#f5f9ff") : C("#173a5d"), 13, FontStyle.Bold, 11, 1.2f, 14, 7);
            sStopOff.alignment = TextAnchor.MiddleLeft; sStopOn.alignment = TextAnchor.MiddleLeft;
            sStopOff.fixedHeight = 38f; sStopOn.fixedHeight = 38f;
            sStopOff.margin = new RectOffset(0, 0, 3, 3); sStopOn.margin = new RectOffset(0, 0, 3, 3);

            // Yük treni seçimi: seçili kart mavi kenarlıkla ayrılır, durum etiketi renk ve metinle gösterilir.
            sFreightCard = CardS(dark ? C("#0d1b2a") : C("#f7f9fc"),
                                 dark ? C("#294158") : C("#d8e1ea"), 13, 8, 1f);
            sFreightCardOn = CardS(dark ? C("#122d45") : C("#e8f2ff"),
                                   dark ? C("#6e9bc4") : C("#6d9bcf"), 13, 8, 2f);
            sFreightPick = RB(dark ? C("#1a344d") : C("#edf3f9"),
                              dark ? C("#385a78") : C("#c7d5e3"),
                              dark ? C("#e3edf7") : C("#27425c"), 13, FontStyle.Bold, 10, 1f, 12, 6);
            sFreightPickOn = RB(dark ? C("#245783") : C("#2e6094"),
                                dark ? C("#77a8d5") : C("#2e6094"),
                                Color.white, 13, FontStyle.Bold, 10, 1.2f, 12, 6);
            sFreightBadgeIdle = RB(dark ? C("#173b32") : C("#e4f5ec"),
                                   dark ? C("#3e816b") : C("#acd6c1"),
                                   dark ? C("#a9efcf") : C("#236649"), 11, FontStyle.Bold, 9, 1f, 7, 4);
            sFreightBadgeSelected = RB(dark ? C("#244f78") : C("#dcecff"),
                                       dark ? C("#79a9d5") : C("#9bbce0"),
                                       dark ? C("#f3f8ff") : C("#194c7b"), 11, FontStyle.Bold, 9, 1f, 7, 4);
            sFreightBadgeBusy = RB(dark ? C("#273444") : C("#e8edf2"),
                                   dark ? C("#485c70") : C("#c5d0db"),
                                   dark ? C("#bdc9d6") : C("#65778a"), 11, FontStyle.Bold, 9, 1f, 7, 4);
            sFreightBadgeIdle.fixedHeight = 24f;
            sFreightBadgeSelected.fixedHeight = 24f;
            sFreightBadgeBusy.fixedHeight = 24f;

            // Yük sözleşmeleri: tüm satır bir buton; seçili sözleşme mavi ve belirgin.
            sContractButton = RB(dark ? C("#0d1c2a") : C("#f6f9fc"),
                                 dark ? C("#294158") : C("#d6e0ea"),
                                 dark ? C("#e7eff8") : C("#263c52"), 13, FontStyle.Normal, 12, 1f, 12, 8);
            sContractButton.alignment = TextAnchor.UpperLeft;
            sContractButton.wordWrap = true;
            sContractButton.padding = new RectOffset(14, 12, 8, 8);
            sContractButton.margin = new RectOffset(0, 0, 3, 3);
            sContractButton.fixedHeight = 78f;
            sContractButtonOn = RB(dark ? C("#173d5b") : C("#e4f0ff"),
                                   dark ? C("#6b9bc5") : C("#6a98c7"),
                                   dark ? C("#f7fbff") : C("#173b5d"), 13, FontStyle.Bold, 12, 2f, 12, 8);
            sContractButtonOn.alignment = TextAnchor.UpperLeft;
            sContractButtonOn.wordWrap = true;
            sContractButtonOn.padding = new RectOffset(14, 12, 8, 8);
            sContractButtonOn.margin = new RectOffset(0, 0, 3, 3);
            sContractButtonOn.fixedHeight = 78f;
            sContractTitle = LabelS(13, dark ? C("#f0f5fb") : C("#213b54"), FontStyle.Bold, TextAnchor.MiddleLeft, false);
            sContractMeta = LabelS(11, dark ? C("#b8cadb") : C("#61758a"), FontStyle.Normal, TextAnchor.MiddleLeft, false);

            // Tren adı alanı: ayrı kart, simgeli giriş yüzeyi ve kısa açıklama.
            sNameCard = CardS(dark ? C("#0c1a29") : C("#f3f7fb"),
                              dark ? C("#29445f") : C("#d5e0eb"), 13, 9, 1f);
            sNameField = new GUIStyle(GUI.skin.textField);
            Texture2D nameNormal = RR(dark ? C("#101f30") : Color.white,
                                      dark ? C("#36536f") : C("#bccbd9"), Color.clear, 10, 1f);
            Texture2D nameFocus = RR(dark ? C("#142b41") : C("#fbfdff"),
                                     dark ? C("#7c9fff") : C("#4778ba"), Color.clear, 10, 1.5f);
            sNameField.normal.background = nameNormal;
            sNameField.hover.background = nameFocus;
            sNameField.focused.background = nameFocus;
            sNameField.active.background = nameFocus;
            Color nameInk = dark ? C("#f1f6fc") : C("#172d43");
            sNameField.normal.textColor = nameInk;
            sNameField.hover.textColor = nameInk;
            sNameField.focused.textColor = nameInk;
            sNameField.font = uiFont; sNameField.fontSize = 15;
            sNameField.alignment = TextAnchor.MiddleLeft;
            sNameField.padding = new RectOffset(13, 13, 8, 8);
            sNameField.margin = new RectOffset(0, 0, 0, 0);
            sNameField.fixedHeight = 42f;
            sNameField.border = new RectOffset(10, 10, 10, 10);
            sNameIcon = RB(dark ? C("#244b70") : C("#e3efff"),
                           dark ? C("#416b92") : C("#bfd3eb"),
                           dark ? C("#eaf3ff") : C("#234d78"), 15, FontStyle.Bold, 10, 1f, 5, 5);
            sNameHint = LabelS(12, dark ? C("#91a8bf") : C("#718399"), FontStyle.Normal);

            // Ana panel bölüm seçicisi: form alanlarından belirgin biçimde ayrılan
            // mavi başlık yüzeyi, daha iri punto ve güçlü çerçeve.
            sSectionDrop = RB(dark ? C("#244b70") : C("#244e80"), dark ? C("#527da5") : C("#244e80"),
                              C("#ffffff"), 16, FontStyle.Bold, 13, 1.5f, 16, 9);
            sSectionDropOn = RB(dark ? C("#32628f") : C("#2f63a2"), dark ? C("#7fa9d8") : C("#2f63a2"),
                                Color.white, 16, FontStyle.Bold, 13, 1.5f, 16, 9);

            sSmall = LabelS(14, mut); sBold = LabelS(16, ink, FontStyle.Bold); sTitle = LabelS(20, ink, FontStyle.Bold);
            sBrand = LabelS(22, ink, FontStyle.Bold, TextAnchor.MiddleLeft, false);
            // HUD kartları: başlıklar ve değerler daha büyük, yüksek kontrastlı ve dikeyde ortalı.
            sHudSmall = LabelS(14, dark ? C("#d7e3f0") : C("#42546a"), FontStyle.Bold, TextAnchor.MiddleLeft, false);
            sHudVal = LabelS(23, dark ? C("#f6f9fd") : C("#172b40"), FontStyle.Bold, TextAnchor.MiddleLeft, false);
            sHudGold = LabelS(23, dark ? C("#ffbd52") : C("#b96500"), FontStyle.Bold, TextAnchor.MiddleLeft, false);
            sHudClock = LabelS(17, dark ? C("#f6f9fd") : C("#172b40"), FontStyle.Bold, TextAnchor.MiddleLeft, false);
            sHud = sHudSmall; sHudBig = sHudVal;

            sTutBox = CardS(dark ? new Color(.035f, .075f, .12f, .97f) : new Color(.98f, .99f, 1f, .97f), acc, 16, 14, 1.5f);
            sTutTitle = LabelS(17, dark ? C("#a9bcff") : C("#284fc0"), FontStyle.Bold);
            sTutText = LabelS(15, dark ? C("#edf3fa") : C("#1c3046"), FontStyle.Normal);
            sToast = CardS(ink, Color.clear, 18, 12, 0f); sToast.normal.textColor = bg; sToast.fontSize = 14; sToast.alignment = TextAnchor.MiddleCenter; sToast.wordWrap = false;
            sPillAcc = CardS(acc, Color.clear, 14, 12, 0f); sPillAcc.normal.textColor = Color.white; sPillAcc.fontSize = 13; sPillAcc.fontStyle = FontStyle.Bold; sPillAcc.alignment = TextAnchor.MiddleCenter; sPillAcc.wordWrap = false; sPillAcc.padding = new RectOffset(14, 14, 5, 5);
            sPillDark = CardS(C("#0b1b2b"), Color.clear, 14, 12, 0f); sPillDark.normal.textColor = Color.white; sPillDark.fontSize = 13; sPillDark.fontStyle = FontStyle.Bold; sPillDark.alignment = TextAnchor.MiddleCenter; sPillDark.wordWrap = false; sPillDark.padding = new RectOffset(14, 14, 5, 5);
            sPillRed = CardS(C("#b4232a"), Color.clear, 13, 12, 0f); sPillRed.normal.textColor = Color.white; sPillRed.fontSize = 12; sPillRed.fontStyle = FontStyle.Bold; sPillRed.alignment = TextAnchor.MiddleCenter; sPillRed.wordWrap = false; sPillRed.padding = new RectOffset(12, 12, 4, 4);
            sMapFrame = new GUIStyle(GUI.skin.box); sMapFrame.normal.background = RR(Color.clear, line, bg, 18, 1f); sMapFrame.border = new RectOffset(18, 18, 18, 18); sMapFrame.padding = new RectOffset(0, 0, 0, 0); sMapFrame.margin = new RectOffset(0, 0, 0, 0);
            sMapFrameRm = new GUIStyle(sMapFrame); sMapFrameRm.normal.background = RR(Color.clear, acc, bg, 18, 3f);

            sToggle = new GUIStyle(GUI.skin.toggle); sToggle.font = uiFont; sToggle.fontSize = 14; sToggle.normal.textColor = Color.white; sToggle.onNormal.textColor = Color.white; sToggle.hover.textColor = Color.white; sToggle.onHover.textColor = Color.white;
            sMenuBrand = LabelS(56, Color.white, FontStyle.Bold, TextAnchor.MiddleCenter, false);
            sMenuSub = LabelS(14, C("#d0dce9"), FontStyle.Normal, TextAnchor.MiddleCenter, false);
            sMenuFoot = LabelS(13, C("#b7c7d8"), FontStyle.Normal, TextAnchor.MiddleCenter, false);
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
            bool prev = GUI.enabled; GUI.enabled = prev && enabled; bool r = GUILayout.Button(txt, st ?? sBtn, o); GUI.enabled = prev;
            if (r) PlayUiSfx();
            return r;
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
        // Tüm seçim menüleri dikey açılır liste kullanır.
        void DrawOptionDropdown(string key, List<int> values, int current, Func<int, string> name, Action<int> set)
        {
            if (openDropdown != key || values == null || values.Count == 0) return;
            GUILayout.BeginVertical(sDropBox);
            float height = Mathf.Min(220f, Mathf.Max(34f, values.Count * 34f));
            dropdownScroll = GUILayout.BeginScrollView(dropdownScroll, false, true, GUIStyle.none, GUI.skin.verticalScrollbar, GUILayout.Height(height));
            foreach (int value in values)
            {
                int selectedValue = value;
                if (Btn(name(value), value == current ? sDropOn : sDropItem, true,
                    GUILayout.MinWidth(0f), GUILayout.ExpandWidth(true),
                    GUILayout.MaxWidth(Mathf.Max(140f, panelR.width - 24f)), GUILayout.Height(32)))
                    Do(() => { set(selectedValue); openDropdown = ""; dropdownScroll = Vector2.zero; });
            }
            GUILayout.EndScrollView();
            GUILayout.EndVertical();
        }
        void ToggleDropdown(string key)
        {
            if (openDropdown == key) openDropdown = "";
            else { openDropdown = key; dropdownScroll = Vector2.zero; }
        }
        void CitySel(string label, int cur, List<int> list, Action<int> set) { ListSel(label, cur, list, i => g.D[i].n, set); }
        void ListSel(string label, int cur, List<int> list, Func<int, string> nm, Action<int> set)
        {
            GUILayout.Label(label, sSmall);
            string key = "list:" + label;
            int pos = list != null ? list.IndexOf(cur) : -1;
            string value = list != null && pos >= 0 ? nm(cur) : "Seçiniz";
            if (Btn(value + "   ▾", openDropdown == key ? sDropOn : sDrop, list != null && list.Count > 0,
                GUILayout.MinWidth(0f), GUILayout.ExpandWidth(true),
                GUILayout.MaxWidth(Mathf.Max(140f, panelR.width - 24f)), GUILayout.Height(38)))
                ToggleDropdown(key);
            DrawOptionDropdown(key, list, cur, nm, set);
        }
        void IntSel(string label, int cur, int min, int max, Func<int, string> nm, Action<int> set)
        {
            GUILayout.Label(label, sSmall);
            string key = "int:" + label;
            if (Btn(nm(cur) + "   ▾", openDropdown == key ? sDropOn : sDrop, true,
                GUILayout.MinWidth(0f), GUILayout.ExpandWidth(true),
                GUILayout.MaxWidth(Mathf.Max(140f, panelR.width - 24f)), GUILayout.Height(38)))
                ToggleDropdown(key);
            DrawOptionDropdown(key, Enumerable.Range(min, Math.Max(0, max - min + 1)).ToList(), cur, nm, set);
        }
        bool StopToggle(bool selected, int city)
        {
            string mark = selected ? "✓" : "○";
            string name = g.D[city].n + (g.D[city].h ? "   ★ Hub" : "");
            return Btn(mark + "   " + name, selected ? sStopOn : sStopOff, true,
                GUILayout.MinWidth(0f), GUILayout.ExpandWidth(true),
                GUILayout.MaxWidth(Mathf.Max(140f, panelR.width - 24f)), GUILayout.Height(38f));
        }

        bool FormOptionToggle(bool selected, string title, string detail)
        {
            string mark = selected ? "✓" : "＋";
            return Btn(mark + "   " + title + "   ·   " + detail, selected ? sStopOn : sStopOff, true,
                GUILayout.MinWidth(0f), GUILayout.ExpandWidth(true),
                GUILayout.MaxWidth(Mathf.Max(140f, panelR.width - 24f)), GUILayout.Height(38f));
        }

        string TrainNameField(string controlName, string value, int maxLength)
        {
            GUILayout.Label("Tren adı", sSmall);
            GUILayout.BeginVertical(sNameCard);
            GUILayout.BeginHorizontal();
            GUILayout.Label("ADI", sNameIcon, GUILayout.Width(42f), GUILayout.Height(42f));
            GUI.SetNextControlName(controlName);
            value = GUILayout.TextField(value ?? "", maxLength, sNameField,
                GUILayout.MinWidth(0f), GUILayout.ExpandWidth(true),
                GUILayout.MaxWidth(Mathf.Max(140f, panelR.width - 86f)));
            GUILayout.EndHorizontal();
            GUILayout.Label("Bu alana trenine özel bir isim verebilirsin. Boş bırakılırsa otomatik adlandırılır.", sNameHint);
            GUILayout.EndVertical();
            return CleanName(value);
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
            GUI.SetNextControlName("railine-schedule-time");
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
            if (Btn("⏩ " + g.speed + "×", sIb, true, GUILayout.Height(34))) Do(() => CycleGameSpeed());
            if (Btn(g.muted != 0 ? "♪ Müzik kapalı" : "♪ Müzik açık", sIb, true, GUILayout.Height(34))) Do(() => ToggleMusic());
            if (Btn("☰", sIb, true, GUILayout.Height(34), GUILayout.Width(40))) Do(() => OpenGameMenu());
            GUILayout.EndHorizontal(); GUILayout.EndArea();

            string[] lab = { "Bakiye", "Net kazanç / sn", "Taşınan yolcu", "Tren", "Bağlı il", "Saat · tarih" };
            string[] val = { Game.Fmt(g.money), Game.Fmt(g.NetPerSec()), Game.N0(g.delivered), g.trains.Count.ToString(), g.lv.Count(v => v > 0) + " / " + g.D.Count, g.ClockStr() };
            const float gap = 10f, rowH = 72f;
            float clkW = Mathf.Max(210f, (hudR.width - 5 * gap) / 6f), oW = (hudR.width - clkW - 5 * gap) / 5f, colW3 = (hudR.width - 2 * gap) / 3f, x = hudR.x;
            for (int i = 0; i < 6; i++)
            {
                Rect rc;
                if (wideL) { float w = i == 5 ? clkW : oW; rc = new Rect(x, hudR.y, w, rowH); x += w + gap; }
                else rc = new Rect(hudR.x + (i % 3) * (colW3 + gap), hudR.y + (i / 3) * (rowH + gap), colW3, rowH);

                GUI.Box(rc, GUIContent.none, sCard14);
                // Başlık ve değer için ayrı, taşma yapmayan satırlar.
                GUI.Label(new Rect(rc.x + 14f, rc.y + 7f, rc.width - 26f, 22f), lab[i], sHudSmall);
                float valueFontHeight = 34f;
                GUI.Label(new Rect(rc.x + 14f, rc.y + 32f, rc.width - 26f, valueFontHeight),
                    val[i], i == 0 ? sHudGold : (i == 5 ? sHudClock : sHudVal));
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
        void DrawTutorialOverlay()
        {
            var steps = g.TS();
            if (inMenu || g == null || g.tu >= steps.Length)
            {
                tutorialOverlayRect = new Rect(0, 0, 0, 0);
                return;
            }

            string[] step = steps[g.tu];
            float cardW = Mathf.Min(700f, mapR.width * .70f);
            cardW = Mathf.Min(mapR.width - 20f, Mathf.Max(280f, cardW));
            float cardH = Mathf.Min(236f, Mathf.Max(176f, mapR.height * .32f));
            cardH = Mathf.Min(cardH, mapR.height - 20f);
            cardW = Mathf.Max(220f, cardW);
            cardH = Mathf.Max(150f, cardH);

            // Haritanın sol altına sabitlenir; üstteki şehir / ray araçlarını kapatmaz.
            tutorialOverlayRect = new Rect(mapR.x + 12f,
                mapR.yMax - cardH - 12f, cardW, cardH);
            GUI.Box(tutorialOverlayRect, GUIContent.none, sTutBox);

            float x = tutorialOverlayRect.x + 16f;
            float w = tutorialOverlayRect.width - 32f;
            float headerY = tutorialOverlayRect.y + 9f;

            float barW = Mathf.Min(76f, Mathf.Max(28f, w - 160f));
            bool compactHeader = w < 390f;
            float titleWidth = compactHeader ? Mathf.Max(90f, w - 42f) : w - 174f;
            GUI.Label(new Rect(x, headerY, titleWidth, 24f),
                (g.tu + 1) + " / " + steps.Length + "   " + step[0], sTutTitle);

            // Sağ üstte ilerleme çubuğu; dar kartta yalnızca kapatma düğmesi.
            if (!compactHeader)
            {
                Rect barBg = new Rect(x + w - barW - 68f, headerY + 9f, barW, 5f);
                GUI.color = dark ? new Color(.25f, .34f, .48f, 1f) : new Color(.78f, .83f, .9f, 1f);
                GUI.DrawTexture(barBg, Texture2D.whiteTexture);
                GUI.color = dark ? C("#7c98ff") : C("#315bd6");
                GUI.DrawTexture(new Rect(barBg.x, barBg.y, barBg.width * (g.tu + 1f) / steps.Length, barBg.height), Texture2D.whiteTexture);
                GUI.color = Color.white;
            }

            Rect skipRect = new Rect(x + w - 28f, headerY - 2f, 28f, 27f);
            if (GUI.Button(skipRect, "×", sGhost))
                Do(() => { g.tu = g.TS().Length; g.NeedSave = true; tutorialScroll = Vector2.zero; });

            float footerH = 35f;
            float bodyY = headerY + 31f;
            float bodyH = tutorialOverlayRect.height - (bodyY - tutorialOverlayRect.y) - footerH - 17f;
            Rect bodyRect = new Rect(x, bodyY, w, Mathf.Max(28f, bodyH));
            string body = step[1] ?? "";
            float contentH = Mathf.Max(bodyRect.height,
                sTutText.CalcHeight(new GUIContent(body), Mathf.Max(100f, bodyRect.width - 12f)));
            Rect contentRect = new Rect(0, 0, Mathf.Max(80f, bodyRect.width - 14f), contentH);
            tutorialScroll = GUI.BeginScrollView(bodyRect, tutorialScroll, contentRect, false, true);
            GUI.Label(new Rect(0, 0, contentRect.width, contentH), body, sTutText);
            GUI.EndScrollView();

            float buttonY = tutorialOverlayRect.yMax - footerH - 6f;
            float gap = 7f;
            float prevW = 82f, nextW = 112f, skipW = 105f;
            Rect prevRect = new Rect(x, buttonY, prevW, 31f);
            Rect skipBottom = new Rect(x + w - skipW, buttonY, skipW, 31f);
            Rect nextRect = new Rect(skipBottom.x - gap - nextW, buttonY, nextW, 31f);

            bool oldEnabled = GUI.enabled;
            GUI.enabled = oldEnabled && g.tu > 0;
            if (GUI.Button(prevRect, "← Önceki", sGhost))
                Do(() => { g.tu = Mathf.Max(0, g.tu - 1); g.NeedSave = true; tutorialScroll = Vector2.zero; });
            GUI.enabled = oldEnabled;

            if (GUI.Button(nextRect, g.tu == steps.Length - 1 ? "Bitir ✓" : "Sonraki →", sBtn))
                Do(() =>
                {
                    g.tu = g.tu >= g.TS().Length - 1 ? g.TS().Length : g.tu + 1;
                    g.NeedSave = true;
                    tutorialScroll = Vector2.zero;
                });
            if (GUI.Button(skipBottom, "Eğitimi atla", sGhost))
                Do(() => { g.tu = g.TS().Length; g.NeedSave = true; tutorialScroll = Vector2.zero; });
        }

        void DrawMapOverlays()
        {
            GUILayout.BeginArea(tbR); GUILayout.BeginHorizontal();
            if (Btn("+", sTb, true, GUILayout.Width(38), GUILayout.Height(36))) Do(() => ZoomAt(1.5, mapR.center.x, mapR.center.y));
            if (Btn("-", sTb, true, GUILayout.Width(38), GUILayout.Height(36))) Do(() => ZoomAt(1 / 1.5, mapR.center.x, mapR.center.y));
            if (Btn("⌂ Sığdır", sTb, true, GUILayout.Height(36))) Do(() => Fit());
            if (Btn("Yoğunluk", demandHeatmap ? sTbOn : sTb, true, GUILayout.Height(36), GUILayout.Width(100)))
                Do(() =>
                {
                    demandHeatmap = !demandHeatmap;
                    demandHeatmapRefreshAt = -1f;
                    if (!demandHeatmap) { edgePassengerDemand = null; demandHeatmapMax = 0; }
                });
            if (Btn("Ray çiz: " + (dm ? "Açık" : "Kapalı"), dm ? sTbOn : sTb, true, GUILayout.Height(36))) Do(() => SetDm(!dm));
            if (dm && Btn("✕ İptal", sDanger, true, GUILayout.Height(36))) Do(() => SetDm(false));
            if (dm)
            {
                string[] bn = { "Normal", "Hızlı tren", "Maglev" };
                if (Btn("Hat türü: " + bn[Mathf.Clamp(g.bt, 0, 2)] + "   ▾", openDropdown == "rail-type" ? sTbOn : sTb, true, GUILayout.Height(36)))
                    ToggleDropdown("rail-type");
                if (g.bt == 0) for (int q = 0; q < Game.RCc.Length; q++) { int qq = q; var col = Game.RCc[q] == null ? Color.gray : C(Game.RCc[q]); if (GUILayout.Button(new GUIContent("", Game.RCn[q]), SwatchS(col, g.rcIdx == q), GUILayout.Width(26), GUILayout.Height(26))) Do(() => g.rcIdx = qq); }
            }
            GUILayout.EndHorizontal(); GUILayout.EndArea();

            // Hat türü de tıklanınca aşağı doğru açılan menü olarak görünür.
            if (dm && openDropdown == "rail-type")
            {
                string[] bn = { "Normal", "Hızlı tren", "Maglev" };
                float w = 190f, h = 3 * 38f + 10f;
                float x = Mathf.Clamp(tbR.xMax - w, tbR.x, tbR.xMax - w);
                Rect popup = new Rect(x, tbR.yMax + 4f, w, h);
                GUI.Box(popup, GUIContent.none, sDropBox);
                for (int q = 0; q < 3; q++)
                {
                    int qq = q;
                    Rect item = new Rect(popup.x + 6, popup.y + 5 + q * 38f, popup.width - 12, 34f);
                    if (GUI.Button(item, bn[q], q == g.bt ? sDropOn : sDropItem))
                        Do(() => { g.bt = qq; openDropdown = ""; dropdownScroll = Vector2.zero; });
                }
            }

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
            if (demandHeatmap)
            {
                Rect legend = new Rect(mapR.x + 12f, mapR.yMax - 46f, 326f, 34f);
                GUI.Box(legend, GUIContent.none, sCard18);
                GUI.Label(new Rect(legend.x + 9f, legend.y + 5f, 100f, 23f), "YOLCU TALEBİ", sSmall);

                GUI.color = C("#3b82f6");
                GUI.DrawTexture(new Rect(legend.x + 113f, legend.y + 11f, 10f, 10f), Texture2D.whiteTexture);
                GUI.color = Color.white;
                GUI.Label(new Rect(legend.x + 128f, legend.y + 5f, 48f, 23f), "Düşük", sSmall);

                GUI.color = C("#facc15");
                GUI.DrawTexture(new Rect(legend.x + 180f, legend.y + 11f, 10f, 10f), Texture2D.whiteTexture);
                GUI.color = Color.white;
                GUI.Label(new Rect(legend.x + 195f, legend.y + 5f, 42f, 23f), "Orta", sSmall);

                GUI.color = C("#ef4444");
                GUI.DrawTexture(new Rect(legend.x + 241f, legend.y + 11f, 10f, 10f), Texture2D.whiteTexture);
                GUI.color = Color.white;
                GUI.Label(new Rect(legend.x + 256f, legend.y + 5f, 62f, 23f), "Yüksek", sSmall);
            }

            // Detaylı başlangıç rehberi haritanın üzerinde yüzer.
            DrawTutorialOverlay();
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
        static readonly int[] TabOrder = { 1, 2, 0, 6, 5, 8, 3, 4, 7 };
        static readonly string[] TabNames = { "İstasyonlar", "Ray Ağı", "Yolcu Trenleri", "Turistik Hatlar", "Yük & Lojistik", "Olay Merkezi", "Yolcu Talebi", "Performans", "Hedefler" };
        void DrawPanel(Rect r)
        {
            GUI.Box(r, GUIContent.none, sCard18);
            float panelContentWidth = Mathf.Max(140f, r.width - 24f);
            GUILayout.BeginArea(new Rect(r.x + 12, r.y + 12, panelContentWidth, r.height - 24));
            // Çocuk kontrollerin minimum içerik genişliği paneli büyütüp sağdan taşırmasını engelle.
            GUILayout.BeginVertical(GUILayout.Width(panelContentWidth), GUILayout.ExpandWidth(true));
            GUILayout.BeginVertical(sTabBar);

            string currentName = "Şehirler";
            for (int q = 0; q < TabOrder.Length; q++) if (TabOrder[q] == tab) { currentName = TabNames[q]; break; }
            if (Btn("☰  " + currentName + "   ▾", openDropdown == "panel-tabs" ? sSectionDropOn : sSectionDrop, true, GUILayout.ExpandWidth(true), GUILayout.Height(46)))
                ToggleDropdown("panel-tabs");

            // Ana panel bölümleri tek bir aşağı açılır listede sunulur.
            if (openDropdown == "panel-tabs")
            {
                GUILayout.BeginVertical(sDropBox);
                for (int q = 0; q < TabOrder.Length; q++)
                {
                    int tt = TabOrder[q];
                    if (Btn(TabNames[q], tab == tt ? sDropOn : sDropItem, true, GUILayout.ExpandWidth(true), GUILayout.Height(34)))
                        Do(() => { tab = tt; scroll = Vector2.zero; openDropdown = ""; dropdownScroll = Vector2.zero; });
                }
                GUILayout.EndVertical();
            }
            GUILayout.EndVertical();

            // Ana bölüm listesi açıkken içerik saklanır; liste aşağı doğru rahatça açılır.
            if (openDropdown != "panel-tabs")
            {
                GUILayout.Space(8);
                scroll = GUILayout.BeginScrollView(scroll, false, false, GUIStyle.none, GUI.skin.verticalScrollbar,
                    GUILayout.MinWidth(0f), GUILayout.ExpandWidth(true), GUILayout.MaxWidth(panelContentWidth));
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
                    case 8: TabEvents(); break;
                }
                GUILayout.Space(10);
                GUILayout.EndScrollView();
            }
            GUILayout.EndVertical();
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
                GUILayout.Label("GÜZERGÂH DURAKLARI  ·  " + Math.Round(km) + " km", sBold);
                GUILayout.Label("Ara durak eklemek veya çıkarmak için şehir satırına tıkla.", sSmall);
                for (int i = 0; i < P.Count; i++)
                {
                    int c = P[i];
                    if (i > 0 && i < P.Count - 1)
                    {
                        bool on = F.on != null && F.on.Contains(c);
                        if (StopToggle(on, c) && F.on != null)
                        {
                            if (on) F.on.Remove(c); else F.on.Add(c);
                        }
                    }
                    else GUILayout.Label((i == 0 ? "●  KALKIŞ  ·  " : "◆  VARIŞ  ·  ") + g.D[c].n, sBold);
                }
            }
            else GUILayout.Label(Pa != null ? "Bu tren tipi için " + Game.RQN[rq] + " gerekli (Raylar sekmesinden inşa et / elektrifiye et)." : "Bu iki şehir arasında açık bir hat yok.", sSmall);
            SchedEditor(F.sched, g.AddTime, x => F.sched.Remove(x), "(boş: her 2 saatte bir, 06:00–22:00 arası kalkar)" + (F.ty >= 3 ? " · hızlı tren ve maglev 00:00–06:00 arası çalışmaz" : ""));
            F.name = TrainNameField("railine-passenger-train-name", F.name, 24);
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
            GUILayout.BeginVertical(sItem);
            GUILayout.Label(ed == null ? "YENİ TURİSTİK HAT OLUŞTUR" : "TURİSTİK HATTI DÜZENLE", sBold);
            GUILayout.Label("Önce lokomotifi ve vagon düzenini seç; sonra kalkış/varış şehirlerini, ara durakları ve sefer saatlerini ayarla. Turistik trenler normal veya elektrikli hatta çalışır; hızlı tren ve Maglev hattını kullanamaz. Yaz aylarında turist talebi artar. Toplam turist: " + Math.Round(g.tourists), sSmall);
            if (ed != null) GUILayout.Label("Düzenleniyor: " + ed.name, sBold);
            IntSel("Hazır şablon (isteğe bağlı)", TF.tpl, -1, Data.Tourist.Length - 1, v => v < 0 ? "— Özel hat —" : Data.Tourist[v].n, v => g.TfSet("tpl", v));
            if (TF.tpl >= 0) { var miss = Data.Tourist[TF.tpl].stops.Select(g.Ix).Where(i => g.lv[i] == 0).Select(i => g.D[i].n).ToList(); if (miss.Count > 0) GUILayout.Label("Şablondaki açılmamış şehirler: " + string.Join(", ", miss), sSmall); }
            string[] rqs = { "normal veya elektrikli hat", "normal veya elektrikli hat", "yalnızca elektrifikasyonlu hat" };
            IntSel("Tren tipi (lokomotif)", TF.ty, 0, 2, t => Game.TLOCO[t].n + " · " + Game.TLOCO[t].sp + " km/sa · " + rqs[t], v => g.TfSet("ty", v));
            IntSel("Vagon düzeni", TF.cfg, 0, 2, c => Game.TCFG[c].n + " (" + (Game.TCFG[c].S + Game.TCFG[c].Z) + " yolcu)", v => g.TfSet("cfg", v));
            if (FormOptionToggle(TF.exK != 0, "+1 koltuklu vagon", "+30 yolcu")) TF.exK = TF.exK != 0 ? 0 : 1;
            if (FormOptionToggle(TF.exY != 0, "+1 yataklı vagon", "+20 yolcu")) TF.exY = TF.exY != 0 ? 0 : 1;
            GUILayout.Label("Toplam kapasite: " + sp.cap + " yolcu (" + sp.S + " koltuklu · " + sp.Z + " yataklı) · " + sp.sp + " km/sa", sSmall);
            CitySel("Nereden", TF.a, U, v => g.TfSet("a", v)); CitySel("Nereye", TF.b, U, v => g.TfSet("b", v));
            if (P != null)
            {
                GUILayout.Label("GÜZERGÂH DURAKLARI  ·  " + Math.Round(km) + " km", sBold);
                GUILayout.Label("Ara durak eklemek veya çıkarmak için şehir satırına tıkla.", sSmall);
                for (int i = 0; i < P.Count; i++)
                {
                    int c = P[i];
                    if (i > 0 && i < P.Count - 1)
                    {
                        bool on = TF.on != null && TF.on.Contains(c);
                        if (StopToggle(on, c) && TF.on != null)
                        {
                            if (on) TF.on.Remove(c); else TF.on.Add(c);
                        }
                    }
                    else GUILayout.Label((i == 0 ? "●  KALKIŞ  ·  " : "◆  VARIŞ  ·  ") + g.D[c].n, sBold);
                }
            }
            else GUILayout.Label("Bu tren tipi için " + (TF.ty == 2 ? "elektrifikasyonlu" : "normal veya elektrikli") + " hatta bu iki şehir arasında yol yok (hat tamamlanmış olmalı).", sSmall);
            SchedEditor(TF.sched, g.TAddTime, v => TF.sched.Remove(v), "(boş: 06:00–24:00 arası turist birikince kalkar)");
            TF.name = TrainNameField("railine-tourist-train-name", TF.name, 28);
            if (ed != null)
            {
                if (BuyBtn("Değişiklikleri kaydet" + (dif != 0 ? (dif > 0 ? " · " + Game.Fmt(dif) : " · iade " + Game.Fmt(-dif)) : ""), Math.Max(0, dif), P == null)) Do(() => g.TSave());
                if (Btn("Vazgeç", sGhost)) Do(() => { TF.edit = -1; TF.name = ""; TF.on = null; TF.sched = new List<int>(); });
            }
            else if (BuyBtn("Yeni turistik hattı oluştur · " + Game.Fmt(pr), pr, P == null)) Do(() => g.TCreate());
            GUILayout.EndVertical();

            var tl = g.trains.Select((t, i) => new { t, i }).Where(q => q.t.kind == 't').ToList();
            GUILayout.Space(10);
            GUILayout.BeginVertical(sItem);
            if (Btn("MEVCUT HATLAR  (" + tl.Count + ")   " + (touristExistingExpanded ? "▾" : "▸"),
                touristExistingExpanded ? sSectionDropOn : sSectionDrop, true, GUILayout.Height(40)))
                Do(() => touristExistingExpanded = !touristExistingExpanded);

            if (touristExistingExpanded)
            {
                if (tl.Count == 0) GUILayout.Label("Henüz turistik hat oluşturmadın. Yeni turistik hat oluşturma formunu yukarıdan doldur.", sSmall);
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
            GUILayout.EndVertical();
        }

        // ---- Sekme: Yük ----
        void TabFreight()
        {
            var FF = g.FF; var U = UnlockedSorted(); if (U.Count == 0) return;
            var fr = g.trains.Select((t, i) => new { t, i }).Where(q => q.t.kind == 'f').ToList();
            var idle = fr.Where(q => q.t.state == TState.Idle && q.t.broken <= g.Gm()).ToList();
            // Otomatik seçim yapma: oyuncu hangi yük trenini göndereceğini açıkça belirlesin.
            if (!idle.Any(q => q.i == FF.tr)) FF.tr = -1;
            var sel2 = g.REQ.FirstOrDefault(r => r.id == FF.req);
            var prods = sel2 != null ? g.CGfi[sel2.ci].Where(i => g.lv[i] > 0 && i != sel2.to && g.ND[i][sel2.to] < 1e8).ToList() : new List<int>();
            if (sel2 != null && !prods.Contains(FF.orig)) FF.orig = prods.Count > 0 ? prods[0] : -1;
            if (!U.Contains(FF.home)) FF.home = U[0];
            GUILayout.Label("Yük trenleri 00:00–06:00 arasında kalkar. Boşta bir tren, üretici şehir ve sözleşme seçerek gönder. Taşınan yük: " + Math.Round(g.ftons) + " t", sSmall);
            GUILayout.Label("Standart: 3 gün · Acil: 1 gün ve zamanında +%90 · Uzun mesafe: 5 gün ve zamanında +%75. Geciken özel sözleşmelerin ödülü azalır.", sSmall);
            if (g.REQ.Count == 0) GUILayout.Label("Şu an yük talebi yok. Üretici şehirleri ağa bağladıkça yeni talepler oluşur.", sSmall);
            foreach (var r in g.REQ)
            {
                int rid = r.id;
                var cg = g.CG[r.ci];
                bool selectedContract = FF.req == rid;
                string contractName = r.tier == 1 ? "⚡ ACİL" : r.tier == 2 ? "↗ UZUN MESAFE" : "STANDART";
                string routeName = cg.n + "  ·  " + r.tons + " t  →  " + g.D[r.to].n + (g.PORT.Contains(r.to) ? "  ⚓" : "");
                string deadline = r.tier == 1 ? "1 gün içinde teslim  ·  zamanında +%90"
                                : r.tier == 2 ? "5 gün içinde teslim  ·  zamanında +%75"
                                : "3 gün içinde teslim  ·  zamanında +%40";
                string remaining = "Kalan süre: " + Math.Max(0, (r.exp - g.Gm()) / 1440).ToString("0.0") + " gün";

                // Başlığın tamamı buton alanıdır; yalnızca yazıya değil kartın her yerine tıklanabilir.
                Rect contractRect = GUILayoutUtility.GetRect(1f, 78f,
                    GUILayout.MinWidth(0f), GUILayout.ExpandWidth(true),
                    GUILayout.MaxWidth(Mathf.Max(140f, panelR.width - 24f)));
                if (GUI.Button(contractRect, GUIContent.none,
                    selectedContract ? sContractButtonOn : sContractButton))
                    Do(() => FF.req = rid);

                Color stripe = r.tier == 1 ? C("#e5ad36")
                             : r.tier == 2 ? C("#9b8be8")
                             : C("#4388d8");
                GUI.color = stripe;
                GUI.DrawTexture(new Rect(contractRect.x + 5f, contractRect.y + 9f, 4f, contractRect.height - 18f), Texture2D.whiteTexture);
                GUI.color = Color.white;

                GUI.Label(new Rect(contractRect.x + 16f, contractRect.y + 7f,
                    contractRect.width - 116f, 20f), contractName, sContractMeta);
                if (selectedContract)
                    GUI.Label(new Rect(contractRect.xMax - 98f, contractRect.y + 5f, 88f, 23f),
                        "✓ SEÇİLDİ", sFreightBadgeSelected);

                GUI.Label(new Rect(contractRect.x + 16f, contractRect.y + 28f,
                    contractRect.width - 28f, 22f), routeName, sContractTitle);
                GUI.Label(new Rect(contractRect.x + 16f, contractRect.y + 51f,
                    contractRect.width - 28f, 18f), deadline + "  ·  " + remaining, sContractMeta);
            }
            GUILayout.Space(8);
            GUILayout.Label("YÜK TRENİ SEÇİMİ", sBold);
            GUILayout.Label("Gönderim için boşta olan trenlerden birini seç. Seçimin mavi kart ve ✓ işaretiyle gösterilir.", sSmall);
            if (fr.Count == 0)
            {
                GUILayout.BeginVertical(sFreightCard);
                GUILayout.Label("Henüz yük trenin yok.", sBold);
                GUILayout.Label("Aşağıdaki satın alma bölümünden ilk yük trenini alabilirsin.", sSmall);
                GUILayout.EndVertical();
            }
            else
            {
                GUILayout.BeginHorizontal();
                GUILayout.Label("Filodaki yük treni: " + fr.Count, sSmall);
                GUILayout.FlexibleSpace();
                GUILayout.Label("Boşta: " + idle.Count, sSmall);
                GUILayout.EndHorizontal();

                foreach (var q in fr)
                {
                    var train = q.t;
                    int trainIndex = q.i;
                    bool broken = train.broken > g.Gm();
                    bool available = train.state == TState.Idle && !broken;
                    bool selected = FF.tr == trainIndex && available;
                    string status = selected ? "✓ SEÇİLDİ"
                                  : broken ? "ARIZALI"
                                  : train.state == TState.Idle ? "BOŞTA"
                                  : train.state == TState.Queue ? "PERONDA"
                                  : train.hold ? "KALKIŞ BEKLİYOR"
                                  : "SEFERDE";
                    GUIStyle badge = selected ? sFreightBadgeSelected
                                    : available ? sFreightBadgeIdle
                                    : sFreightBadgeBusy;

                    GUILayout.BeginVertical(selected ? sFreightCardOn : sFreightCard);
                    GUILayout.BeginHorizontal();
                    Swatch(C(Game.FR[train.ty].col), 18f);
                    GUILayout.BeginVertical();
                    GUILayout.Label(train.name, sBold);
                    string location = train.P.Count > 0 ? g.D[train.P[0]].n : "Konum bilinmiyor";
                    string detail = Game.FR[train.ty].n + " · " + Game.FR[train.ty].cap + " t · " + location;
                    if (train.state != TState.Idle && train.P.Count > 1)
                        detail += " → " + g.D[train.P[train.P.Count - 1]].n;
                    GUILayout.Label(detail, sSmall);
                    GUILayout.EndVertical();
                    GUILayout.FlexibleSpace();
                    GUILayout.Label(status, badge, GUILayout.MinWidth(74f));
                    GUILayout.EndHorizontal();

                    if (available)
                    {
                        string buttonText = selected ? "✓  BU TREN SEÇİLDİ" : "＋  BU TRENİ SEÇ";
                        if (Btn(buttonText, selected ? sFreightPickOn : sFreightPick,
                            true, GUILayout.ExpandWidth(true), GUILayout.Height(34f)))
                            Do(() => FF.tr = trainIndex);
                    }
                    else
                    {
                        string reason = broken ? "Tamir edilene kadar gönderilemez."
                                      : train.state == TState.Queue ? "Peron kuyruğunda; seferini tamamlaması gerekiyor."
                                      : train.hold ? "Planlanan kalkış saatini bekliyor."
                                      : "Bu tren şu anda yük taşıyor.";
                        GUILayout.Label(reason, sSmall);
                    }
                    GUILayout.EndVertical();
                }
            }

            if (sel2 != null)
            {
                Func<int, int> st = o => (int)Math.Floor(g.stk[o][sel2.ci]);
                var t0 = FF.tr >= 0 && FF.tr < g.trains.Count &&
                         g.trains[FF.tr].kind == 'f' && g.trains[FF.tr].state == TState.Idle &&
                         g.trains[FF.tr].broken <= g.Gm() ? g.trains[FF.tr] : null;
                double ld = FF.orig >= 0 && t0 != null ? Math.Min(Game.FR[t0.ty].cap, Math.Min(st(FF.orig), sel2.tons)) : 0;
                double baseEstimate = FF.orig >= 0 && t0 != null ? Game.Nice(Math.Max(1, ld * g.ND[FF.orig][sel2.to] * g.CG[sel2.ci].rate * Game.FM)) : 0;
                double est = Game.Nice(baseEstimate * (sel2.tier == 1 ? 1.90 : sel2.tier == 2 ? 1.75 : 1.40));
                if (prods.Count > 0) CitySel("Çıkış şehri", FF.orig, prods, v => FF.orig = v);
                else GUILayout.Label("Bağlı üretici şehir yok; bu sözleşmeye çıkış noktası bulunamadı.", sSmall);

                if (t0 != null)
                {
                    GUILayout.Label("SEÇİLİ TREN  ·  " + t0.name, sBold);
                    GUILayout.Label(Game.FR[t0.ty].n + " · Kapasite " + Game.FR[t0.ty].cap + " ton · Yük " + ld + " ton", sSmall);
                }
                else if (idle.Count > 0)
                    GUILayout.Label("Gönderimden önce yukarıdaki kartlardan bir yük treni seç.", sSmall);
                else if (fr.Count > 0)
                    GUILayout.Label("Şu anda boşta yük treni yok. Seferdeki trenlerden biri boşaldığında seçebilirsin.", sSmall);
                else
                    GUILayout.Label("Gönderim yapabilmek için önce yük treni satın almalısın.", sSmall);

                string dispatchText = t0 == null ? "Önce yük treni seç"
                                    : FF.orig < 0 ? "Çıkış şehri seç"
                                    : ld <= 0 ? "Yeterli yük stoku yok"
                                    : "Gönder  ·  " + ld + " t  ·  zamanında " + Game.Fmt(est);
                bool canDispatch = t0 != null && FF.orig >= 0 && ld > 0;
                if (Btn(dispatchText, canDispatch ? sBtn : sGhost, canDispatch,
                    GUILayout.ExpandWidth(true), GUILayout.Height(40f)))
                    Do(() => g.Dispatch());
            }
            GUILayout.Space(8); GUILayout.Label("Yük treni satın al", sBold);
            CitySel("Üs şehri", FF.home, U, v => FF.home = v);
            IntSel("Tür", FF.ty, 0, Game.FR.Length - 1,
                i => Game.FR[i].n + " · " + Game.FR[i].cap + " t · " + Game.FR[i].sp + " km/sa · " + Game.Fmt(g.FPrice(i)),
                v => FF.ty = v);
            GUILayout.Label(FF.ty == 1 ? "Yalnızca elektrifikasyonlu hatlarda çalışır." : "Normal veya elektrikli hatlarda çalışır.", sSmall);
            FF.name = TrainNameField("railine-freight-train-name", FF.name, 24);
            if (BuyBtn("Yük treni al · " + Game.Fmt(g.FPrice(FF.ty)), g.FPrice(FF.ty), false,
                GUILayout.MinWidth(0f), GUILayout.ExpandWidth(true),
                GUILayout.MaxWidth(Mathf.Max(140f, panelR.width - 24f)), GUILayout.Height(40f)))
                Do(() => g.FBuy());
            GUILayout.Label("Yük trenlerim (" + fr.Count + ")", sBold);
            foreach (var q in fr)
            {
                var t = q.t; int ti = q.i;
                bool broken = t.broken > g.Gm();
                bool available = t.state == TState.Idle && !broken;
                GUILayout.BeginVertical(sFreightCard);
                GUILayout.BeginHorizontal();
                Swatch(C(Game.FR[t.ty].col));
                GUILayout.Label(t.name, sBold);
                GUILayout.FlexibleSpace();
                GUILayout.Label(broken ? "ARIZALI" : available ? "BOŞTA" : t.hold ? "BEKLİYOR" : "SEFERDE",
                    broken || !available ? sFreightBadgeBusy : sFreightBadgeIdle, GUILayout.MinWidth(72f));
                GUILayout.EndHorizontal();
                GUILayout.Label(Game.FR[t.ty].n + " · " + Game.FR[t.ty].cap + " t", sSmall);
                if (Btn(g.cfm == "f" + ti ? "Emin misin? · Sil" : "Yük trenini kaldır · " + Game.Fmt(Game.Nice(Game.FR[t.ty].cost / 2)), sDanger))
                    Do(() => g.FDel(ti));
                GUILayout.EndVertical();
            }
        }

        // ---- Sekme: Olay Merkezi ----
        void TabEvents()
        {
            GUILayout.Label("Ağını etkileyen olayları buradan takip et. Olumsuz olaylarda bakım veya operasyon ekibi göndererek kesintiyi hemen kaldırabilirsin.", sSmall);
            if (g.EV.Count == 0)
            {
                GUILayout.BeginVertical(sItem);
                GUILayout.Label("Şu anda aktif olay yok.", sBold);
                GUILayout.Label("Yeni bir olay oluştuğunda burada müdahale seçenekleriyle görünecek.", sSmall);
                GUILayout.EndVertical();
                return;
            }

            foreach (var ev in g.EV.OrderBy(e => e.until).ToList())
            {
                double cost = g.EventActionCost(ev);
                bool actionable = cost > 0;
                GUILayout.BeginVertical(sItem);
                GUILayout.Label(ev.msg, sBold);
                GUILayout.Label("Kalan süre: " + Game.FmtDur(ev.until - g.Gm()), sSmall);
                if (actionable)
                {
                    string action = ev.t == "ariza" ? "Teknik ekip gönder"
                                  : ev.t == "heyelan" ? "Hat temizleme ekibi gönder"
                                  : ev.t == "sinyal" ? "Sinyal bakım ekibi gönder"
                                  : ev.t == "elektrik" ? "Jeneratör / enerji ekibi gönder"
                                  : ev.t == "grev" ? "Uzlaşma sağla"
                                  : ev.t == "kar" ? "Kar temizleme ekibi gönder"
                                  : "Acil müdahale ekibi gönder";
                    if (BuyBtn(action + " · " + Game.Fmt(cost), cost))
                    {
                        Ev selectedEvent = ev;
                        Do(() => g.ResolveEvent(selectedEvent));
                    }
                    GUILayout.Label("Ödeme yapıldığında bu olayın etkisi hemen kaldırılır.", sSmall);
                }
                else if (ev.t == "acilis" || ev.t == "festival" || ev.t == "bayram")
                    GUILayout.Label("Olumlu olay · ağındaki yolcu talebini veya gelirini destekliyor.", sSmall);
                else
                    GUILayout.Label("Bu olay için müdahale seçeneği bulunmuyor.", sSmall);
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
            {"en", new[]{"Continue","New Game","Settings","Exit","Railway Network Simulator","BUILD YOUR NETWORK · CONNECT THE COUNTRY","Language","Back","You can close the game window to exit.","Dark theme","Controls"}},
            {"tr", new[]{"Devam Et","Yeni Oyun","Ayarlar","Çıkış","Demiryolu Ağı Simülatörü","AĞINI KUR · ÜLKEYİ BİRLEŞTİR","Dil","Geri","Oyundan çıkmak için oyun penceresini kapatabilirsin.","Koyu tema","Kontroller"}}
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
            bool prev = GUI.enabled; GUI.enabled = prev && enabled; bool res = GUI.Button(rr, txt, st); GUI.enabled = prev;
            if (res) PlayUiSfx();
            return res;
        }
        // ---- Açılış ve ana menü görselleri ----
        void MenuStroke(Vector2 a, Vector2 b, Color color, float thickness)
        {
            Vector2 delta = b - a;
            float length = delta.magnitude;
            if (length < .5f) return;
            Matrix4x4 previous = GUI.matrix;
            GUIUtility.RotateAroundPivot(Mathf.Atan2(delta.y, delta.x) * Mathf.Rad2Deg, a);
            GUI.color = color;
            GUI.DrawTexture(new Rect(a.x, a.y - thickness * .5f, length, thickness), Texture2D.whiteTexture);
            GUI.matrix = previous;
            GUI.color = Color.white;
        }

        void DrawMenuTrack(Vector2[] points, Color color)
        {
            for (int i = 0; i < points.Length - 1; i++)
            {
                Vector2 a = points[i], b = points[i + 1], direction = (b - a).normalized;
                Vector2 normal = new Vector2(-direction.y, direction.x);
                float length = Vector2.Distance(a, b);
                MenuStroke(a + normal * 2.4f, b + normal * 2.4f, color, 1.8f);
                MenuStroke(a - normal * 2.4f, b - normal * 2.4f, color, 1.8f);
                Color sleeper = new Color(color.r, color.g, color.b, color.a * .62f);
                for (float d = 18f; d < length - 8f; d += 27f)
                {
                    Vector2 center = a + direction * d;
                    MenuStroke(center - normal * 7f, center + normal * 7f, sleeper, 2f);
                }
            }
            foreach (Vector2 p in points) DrawMenuNode(p, color, 13f);
        }

        void DrawMenuNode(Vector2 p, Color color, float size)
        {
            Color ring = new Color(color.r, color.g, color.b, Mathf.Clamp01(color.a * 2.2f));
            GUI.Box(new Rect(p.x - size * .5f, p.y - size * .5f, size, size), GUIContent.none,
                CardS(C("#071021"), ring, Mathf.Max(4, Mathf.RoundToInt(size * .5f)), 0, 1.4f));
            float inner = Mathf.Max(3f, size * .34f);
            GUI.Box(new Rect(p.x - inner * .5f, p.y - inner * .5f, inner, inner), GUIContent.none,
                CardS(color, Color.clear, 4, 0, 0f));
        }

        void DrawMenuNetwork()
        {
            float w = Screen.width, h = Screen.height;
            Color cyan = new Color(.09f, .72f, .98f, .22f);
            Color orange = new Color(1f, .58f, .17f, .20f);
            Color silver = new Color(.73f, .84f, .94f, .13f);
            Vector2[][] routes =
            {
                new[] { new Vector2(-.03f,.22f), new Vector2(.15f,.22f), new Vector2(.25f,.33f), new Vector2(.42f,.33f), new Vector2(.49f,.26f) },
                new[] { new Vector2(.52f,.70f), new Vector2(.67f,.70f), new Vector2(.77f,.59f), new Vector2(1.03f,.59f) },
                new[] { new Vector2(-.03f,.78f), new Vector2(.14f,.78f), new Vector2(.25f,.66f), new Vector2(.43f,.66f) },
                new[] { new Vector2(.60f,.15f), new Vector2(.76f,.15f), new Vector2(.87f,.27f), new Vector2(1.03f,.27f) }
            };
            Color[] colors = { cyan, orange, silver, cyan };
            for (int r = 0; r < routes.Length; r++)
            {
                Vector2[] points = routes[r];
                for (int i = 0; i < points.Length; i++) points[i] = new Vector2(points[i].x * w, points[i].y * h);
                DrawMenuTrack(points, colors[r]);
            }

            // Küçük ışık noktası hat üzerinde ilerleyerek arka planı canlı tutar.
            Vector2[] active = routes[0];
            float phase = Mathf.Repeat(Time.realtimeSinceStartup * .095f, 1f) * (active.Length - 1);
            int segment = Mathf.Min(active.Length - 2, Mathf.FloorToInt(phase));
            Vector2 train = Vector2.Lerp(active[segment], active[segment + 1], phase - segment);
            DrawMenuNode(train, new Color(.35f, .88f, 1f, .9f), 10f);
        }

        void DrawIntroScreen()
        {
            if (introStartedAt < 0f) introStartedAt = Time.realtimeSinceStartup;
            float elapsed = Time.realtimeSinceStartup - introStartedAt;
            if (elapsed >= 2.5f)
            {
                introPlaying = false;
                menuRevealStartedAt = Time.realtimeSinceStartup;
                return;
            }
            if (Event.current.type != EventType.Repaint) return;

            GUI.color = C("#071021");
            GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), Texture2D.whiteTexture);
            GUI.color = Color.white;

            float appear = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / .48f));
            float fadeOut = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(1.82f, 2.48f, elapsed));
            float alpha = appear * fadeOut;

            // Yakınlaşma, girişten kayboluşa kadar tek ve kesintisiz bir hareket.
            // Önceki iki kademeli eğride kalan kısa bekleme kaldırıldı.
            float zoomProgress = Mathf.Clamp01(elapsed / 2.5f);
            float scale = Mathf.Lerp(.76f, 1.31f, zoomProgress);
            float aspect = menuLogo != null ? menuLogo.width / (float)menuLogo.height : 2.285f;
            float width = Mathf.Min(Screen.width * .72f, 920f);
            float height = width / aspect;
            Rect logoRect = new Rect((Screen.width - width * scale) * .5f,
                                     (Screen.height - height * scale) * .5f,
                                     width * scale, height * scale);
            GUI.color = new Color(1f, 1f, 1f, alpha);
            if (menuLogo != null)
                GUI.DrawTexture(logoRect, menuLogo, ScaleMode.ScaleToFit, false);
            else
                GUI.Label(logoRect, "RAILINE", sMenuBrand);
            GUI.color = Color.white;

            // Logonun altında kısa bir ray ışığı da logoyla birlikte belirip kaybolur.
            float progress = Mathf.Clamp01(elapsed / 2.5f);
            float barWidth = Mathf.Min(176f, Screen.width * .24f);
            float barX = (Screen.width - barWidth) * .5f;
            float barY = Screen.height * .5f + height * .5f + 30f;
            GUI.color = new Color(.52f, .66f, .79f, alpha * .22f);
            GUI.DrawTexture(new Rect(barX, barY, barWidth, 2f), Texture2D.whiteTexture);
            GUI.color = new Color(.15f, .75f, .98f, alpha * .85f);
            GUI.DrawTexture(new Rect(barX, barY, barWidth * progress, 2f), Texture2D.whiteTexture);
            GUI.color = Color.white;
        }

        void DrawMenu()
        {
            var T = MenuT.ContainsKey(menuLang) ? MenuT[menuLang] : MenuT["en"];
            if (Event.current.type == EventType.Repaint)
            {
                GUI.color = C("#071021");
                GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), Texture2D.whiteTexture);
                GUI.color = Color.white;
                DrawMenuNetwork();
            }

            float cardW = Mathf.Min(1060f, Screen.width - 48f);
            float cardH = Mathf.Min(600f, Screen.height - 42f);
            Rect card = new Rect((Screen.width - cardW) * .5f, (Screen.height - cardH) * .5f, cardW, cardH);
            GUI.Box(new Rect(card.x + 8f, card.y + 14f, card.width - 16f, card.height),
                GUIContent.none, CardS(new Color(0f, 0f, 0f, .24f), Color.clear, 26, 0, 0f));
            GUI.Box(card, GUIContent.none, CardS(C("#071021"), C("#203951"), 24, 0, 1.2f));

            float leftW = card.width * .52f;
            if (Event.current.type == EventType.Repaint)
                MenuStroke(new Vector2(card.x + leftW, card.y + 42f),
                           new Vector2(card.x + leftW, card.yMax - 42f),
                           new Color(.33f, .51f, .68f, .32f), 1f);

            // Sol taraf: gönderdiğin logo ve slogan. Logonun arka planı ile menü
            // aynı lacivertte olduğu için görsel kartın içine doğal biçimde karışır.
            float logoW = Mathf.Min(leftW - 62f, 500f);
            float logoH = logoW / (menuLogo != null ? menuLogo.width / (float)menuLogo.height : 2.285f);
            // Logo sol panelin hem yatay hem dikey merkezinde; altında ek metin yok.
            Rect logoRect = new Rect(
                card.x + (leftW - logoW) * .5f,
                card.y + (card.height - logoH) * .5f,
                logoW, logoH);
            if (menuLogo != null)
                GUI.DrawTexture(logoRect, menuLogo, ScaleMode.ScaleToFit, false);
            else
                GUI.Label(logoRect, "RAILINE", sMenuBrand);

            // Sağ taraf yalnızca dört menü düğmesinden oluşur; başlık/açıklama kaldırıldı.
            float rightX = card.x + leftW + 42f;
            float rightW = card.xMax - rightX - 42f;

            bool canCont = saved != null || gameStarted;
            float buttonH = 52f, buttonGap = 12f;
            float totalButtonsH = buttonH * 5f + buttonGap * 4f;
            float buttonY = card.y + (card.height - totalButtonsH) * .5f;
            if (MBtn(new Rect(rightX, buttonY, rightW, buttonH), T[0], canCont, canCont))
                Do(() => { inMenu = false; g.paused = false; gameStarted = true; lastW = 0; });
            buttonY += buttonH + buttonGap;

            string nt = newConfirm
                ? (menuLang == "tr" ? "KAYIT SİLİNECEK · TEKRAR BAS" : "SAVE WILL BE REPLACED · PRESS AGAIN")
                : T[1];
            if (MBtn(new Rect(rightX, buttonY, rightW, buttonH), nt, !canCont))
                Do(() =>
                {
                    if ((saved != null || gameStarted) && !newConfirm) newConfirm = true;
                    else { newConfirm = false; StartNew(); gameStarted = true; }
                });
            buttonY += buttonH + buttonGap;

            if (MBtn(new Rect(rightX, buttonY, rightW, buttonH), T[2], false))
                Do(() => { inSettings = true; inControls = false; });
            buttonY += buttonH + buttonGap;

            if (MBtn(new Rect(rightX, buttonY, rightW, buttonH), T[10], false))
                Do(() => { inControls = true; inSettings = false; });
            buttonY += buttonH + buttonGap;

            if (MBtn(new Rect(rightX, buttonY, rightW, buttonH), T[3], false))
                Do(() => { g.Toast(T[8]); Application.Quit(); });

            if (inSettings)
            {
                GUI.color = new Color(0f, .015f, .04f, .82f);
                GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), Texture2D.whiteTexture);
                GUI.color = Color.white;

                float sw = Mathf.Min(420f, Screen.width - 40f), sh = 310f;
                Rect sc = new Rect((Screen.width - sw) * .5f, (Screen.height - sh) * .5f, sw, sh);
                GUI.Box(new Rect(sc.x + 6f, sc.y + 12f, sc.width - 12f, sc.height),
                    GUIContent.none, CardS(new Color(0f, 0f, 0f, .3f), Color.clear, 20, 0, 0f));
                GUI.Box(sc, GUIContent.none, CardS(C("#0b1b2d"), C("#35516c"), 20, 0, 1f));

                float sy = sc.y + 26f, sx = sc.x + 28f, sww = sc.width - 56f;
                GUI.Label(new Rect(sx, sy, sww, 30f), T[2], sSetTitle);
                sy += 42f;
                GUI.Label(new Rect(sx, sy, sww, 18f), T[6],
                    LabelS(13, C("#b8c8d9"), FontStyle.Normal, TextAnchor.UpperLeft, false));
                sy += 24f;
                float hw = (sww - 8f) / 2f;
                if (MBtn(new Rect(sx, sy, hw, 42f), "English", menuLang == "en"))
                    Do(() => { menuLang = "en"; PlayerPrefs.SetString("railine-menu-language-v1", "en"); });
                if (MBtn(new Rect(sx + hw + 8f, sy, hw, 42f), "Türkçe", menuLang == "tr"))
                    Do(() => { menuLang = "tr"; PlayerPrefs.SetString("railine-menu-language-v1", "tr"); });
                sy += 56f;
                bool dk = GUI.Toggle(new Rect(sx, sy, sww, 26f), dark, T[9], sToggle);
                if (dk != dark) { dark = dk; PlayerPrefs.SetInt("railine-dark", dk ? 1 : 0); }
                sy += 42f;
                if (MBtn(new Rect(sx, sy, sww, 46f), T[7], true))
                    Do(() => inSettings = false);
            }

            if (inControls)
            {
                GUI.color = new Color(0f, .015f, .04f, .86f);
                GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), Texture2D.whiteTexture);
                GUI.color = Color.white;

                float sw = Mathf.Min(760f, Screen.width - 36f);
                float sh = Mathf.Min(650f, Screen.height - 36f);
                Rect cc = new Rect((Screen.width - sw) * .5f, (Screen.height - sh) * .5f, sw, sh);
                GUI.Box(new Rect(cc.x + 6f, cc.y + 10f, cc.width - 12f, cc.height),
                    GUIContent.none, CardS(new Color(0f, 0f, 0f, .32f), Color.clear, 20, 0, 0f));
                GUI.Box(cc, GUIContent.none, CardS(C("#0b1b2d"), C("#35516c"), 20, 0, 1f));

                float px = cc.x + 28f, pw = cc.width - 56f;
                GUI.Label(new Rect(px, cc.y + 22f, pw, 32f),
                    menuLang == "tr" ? "Kontroller" : "Controls", sSetTitle);
                GUI.Label(new Rect(px, cc.y + 58f, pw, 24f),
                    menuLang == "tr"
                        ? "Klavye kısayolları ve fare hareketleri"
                        : "Keyboard shortcuts and mouse actions",
                    LabelS(13, C("#b8c8d9"), FontStyle.Normal, TextAnchor.UpperLeft, false));

                string[][] rows = menuLang == "tr"
                    ? new[]
                    {
                        new[]{"W A S D  /  ↑ ↓ ← →", "Haritayı yukarı, aşağı, sağa ve sola kaydır."},
                        new[]{"Sol fare tuşu + sürükle", "Haritayı fareyle tutup kaydır."},
                        new[]{"Fare tekerleği", "İmlecin bulunduğu noktaya yakınlaş veya uzaklaş."},
                        new[]{"+  /  =", "Haritaya yakınlaş."},
                        new[]{"-", "Haritadan uzaklaş."},
                        new[]{"0", "Haritayı ekrana sığdır."},
                        new[]{"R", "Ray çizme modunu aç veya kapat."},
                        new[]{"Y", "Yolcu yoğunluğu haritasını aç veya kapat."},
                        new[]{"Esc", "Ray modu açıksa çizimi iptal eder; kapalıysa sağ üstteki ☰ menüsünü açar."},
                        new[]{"Space", "Oyunu duraklat veya devam ettir."},
                        new[]{"1  /  2  /  3  /  4", "Oyun hızını 1× / 2× / 4× / 8× olarak ayarla."},
                        new[]{"M", "Arka plan müziğini aç veya kapat. Ses efektleri açık kalır."},
                        new[]{"Şehre sol tık", "Şehri seç; ray modunda ilk ve ikinci şehri sırayla belirle."}
                    }
                    : new[]
                    {
                        new[]{"W A S D  /  ↑ ↓ ← →", "Pan the map up, down, left, and right."},
                        new[]{"Left mouse + drag", "Grab the map and move it."},
                        new[]{"Mouse wheel", "Zoom toward or away from the pointer."},
                        new[]{"+  /  =", "Zoom in."},
                        new[]{"-", "Zoom out."},
                        new[]{"0", "Fit the whole map on screen."},
                        new[]{"R", "Toggle rail drawing mode."},
                        new[]{"Y", "Toggle the passenger demand heatmap."},
                        new[]{"Esc", "Cancels rail drawing mode; otherwise opens the top-right menu."},
                        new[]{"Space", "Pause or resume the simulation."},
                        new[]{"1  /  2  /  3  /  4", "Set game speed to 1× / 2× / 4× / 8×."},
                        new[]{"M", "Toggle background music. Sound effects remain on."},
                        new[]{"Left-click a city", "Select a city; in rail mode choose the first and second city."}
                    };

                Rect body = new Rect(px, cc.y + 94f, pw, sh - 164f);
                float rowH = 43f;
                Rect content = new Rect(0, 0, pw - 12f, rows.Length * rowH);
                controlsScroll = GUI.BeginScrollView(body, controlsScroll, content, false, true);
                for (int i = 0; i < rows.Length; i++)
                {
                    float y = i * rowH;
                    GUI.Box(new Rect(0, y + 2f, content.width, rowH - 4f), GUIContent.none,
                        CardS(i % 2 == 0 ? new Color(.12f, .20f, .31f, .56f) : new Color(.08f, .15f, .24f, .56f),
                              new Color(.20f, .32f, .45f, .34f), 8, 6, .6f));
                    float keyW = Mathf.Min(210f, pw * .38f);
                    GUI.Box(new Rect(8f, y + 7f, keyW, 27f), rows[i][0],
                        RB(C("#213c58"), C("#46617d"), Color.white, 12, FontStyle.Bold, 7, 1f, 7, 3));
                    GUI.Label(new Rect(keyW + 22f, y + 6f, content.width - keyW - 28f, 31f),
                        rows[i][1], LabelS(13, C("#e0e9f3"), FontStyle.Normal, TextAnchor.MiddleLeft));
                }
                GUI.EndScrollView();

                if (MBtn(new Rect(px, cc.yMax - 54f, pw, 38f), T[7], true))
                    Do(() => { inControls = false; controlsScroll = Vector2.zero; });
            }

            // Açılıştan menüye siyah kare göstermeden, logonun kaybolduğu yerden
            // başlayan kısa ve yumuşak bir geçiş.
            if (menuRevealStartedAt >= 0f)
            {
                float reveal = Mathf.SmoothStep(0f, 1f,
                    Mathf.Clamp01((Time.realtimeSinceStartup - menuRevealStartedAt) / .62f));
                if (reveal >= .999f) menuRevealStartedAt = -1f;
                else
                {
                    GUI.color = new Color(0f, 0f, 0f, 1f - reveal);
                    GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), Texture2D.whiteTexture);
                    GUI.color = Color.white;
                }
            }
        }
    }
}