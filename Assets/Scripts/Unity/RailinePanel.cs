// RAILINE arayüzü (IMGUI): HUD, harita üstü araçlar, yan panel sekmeleri, menü.
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Railine
{
    public partial class RailineView
    {
        string L(string key) { return Localization.Get(key); }

        // ---- Stil (HTML'deki CSS değişkenleri: --bg --ink --mut --card --line --acc --gold) ----
        GUIStyle sBox, sItem, sBtn, sBtnOn, sGhost, sGhostOn, sDanger, sSmall, sBold, sTab, sTabOn, sHud, sHudBig, sPanel, sTitle, sTutBox, sToast;
        GUIStyle sCard14, sCard18, sIb, sTb, sTbOn, sTabBar, sReset, sPillAcc, sPillDark, sPillRed, sBrand, sMapFrame, sMapFrameRm, sHudSmall, sHudVal, sHudGold, sHudClock, sTutTitle, sTutText, sToggle, sMenuBrand, sMenuSub, sMenuFoot, sSetTitle, sDrop, sDropOn, sDropItem, sDropBox, sSectionDrop, sSectionDropOn;
        GUIStyle sStopOff, sStopOn, sNameCard, sNameField, sNameIcon, sNameHint;
        GUIStyle sFreightCard, sFreightCardOn, sFreightPick, sFreightPickOn;
        GUIStyle sFreightBadgeIdle, sFreightBadgeSelected, sFreightBadgeBusy;
        GUIStyle sContractButton, sContractButtonOn, sContractTitle, sContractMeta;
        string openDropdown = "";
        Vector2 dropdownScroll;
        string citySearchText = "";
        Rect tutorialOverlayRect;
        Vector2 tutorialScroll;
        int tutorialAutoTabStep = -1;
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
            sTutTitle = LabelS(20, dark ? C("#a9bcff") : C("#284fc0"), FontStyle.Bold);
            sTutTitle.wordWrap = false;
            sTutTitle.clipping = TextClipping.Overflow;
            sTutText = LabelS(18, dark ? C("#edf3fa") : C("#1c3046"), FontStyle.Normal);
            sTutText.wordWrap = true;
            sTutText.richText = false;
            sTutText.padding = new RectOffset(2, 8, 3, 5);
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
            txt = Localization.TranslateLegacy(txt);
            bool prev = GUI.enabled; GUI.enabled = prev && enabled; bool r = GUILayout.Button(txt, st ?? sBtn, o); GUI.enabled = prev;
            if (r) PlayUiSfx();
            return r;
        }
        bool BuyBtn(string txt, double need, bool extraDisabled = false, params GUILayoutOption[] o) { return Btn(txt, sBtn, g.money >= need && !extraDisabled, o); }
        static readonly string TrOrder = "abcçdefgğhıijklmnoöprsştuüvyz";
        static string TrKey(string s)
        {
            var sb = new System.Text.StringBuilder();
            foreach (char ch0 in s.ToLower(new System.Globalization.CultureInfo("tr-TR"))) { int ix = TrOrder.IndexOf(ch0); sb.Append(ix >= 0 ? (char)('a' + ix) : ch0); }
            return sb.ToString();
        }
        List<int> UnlockedSorted() { return Enumerable.Range(0, g.D.Count).Where(i => g.lv[i] > 0 && (string.IsNullOrEmpty(g.D[i].countryId) || string.Equals(g.D[i].countryId, g.CountryId, StringComparison.OrdinalIgnoreCase))).OrderBy(i => TrKey(g.D[i].n), StringComparer.Ordinal).ToList(); }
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
        void DrawOptionDropdown(string key, List<int> values, int current, Func<int, string> name, Action<int> set, bool wrapOptions = false, Func<int, bool> isOptionEnabled = null, Func<int, string> disabledReason = null)
        {
            if (openDropdown != key || values == null || values.Count == 0) return;
            GUILayout.BeginVertical(sDropBox);
            float optionWidth = Mathf.Max(140f, panelR.width - 24f);
            float height = wrapOptions ? Mathf.Min(300f, Mathf.Max(34f, values.Count * 42f))
                                       : Mathf.Min(220f, Mathf.Max(34f, values.Count * 34f));
            dropdownScroll = GUILayout.BeginScrollView(dropdownScroll, false, true, GUIStyle.none, GUI.skin.verticalScrollbar, GUILayout.Height(height));
            foreach (int value in values)
            {
                int selectedValue = value;
                bool enabled = isOptionEnabled == null || isOptionEnabled(value);
                string optionText = name(value);
                if (!enabled && disabledReason != null) optionText += " · " + disabledReason(value);
                GUIStyle optionStyle = value == current ? sDropOn : sDropItem;
                if (!enabled)
                {
                    optionStyle = new GUIStyle(sDropItem);
                    Color disabledColor = dark ? C("#718096") : C("#9aa6b2");
                    optionStyle.normal.textColor = disabledColor;
                    optionStyle.hover.textColor = disabledColor;
                    optionStyle.active.textColor = disabledColor;
                    optionStyle.focused.textColor = disabledColor;
                }
                float optionHeight = 32f;
                if (wrapOptions)
                {
                    optionStyle = new GUIStyle(optionStyle);
                    optionStyle.wordWrap = true;
                    optionStyle.alignment = TextAnchor.MiddleLeft;
                    optionStyle.padding = new RectOffset(12, 12, 7, 7);
                    optionHeight = Mathf.Max(38f, optionStyle.CalcHeight(new GUIContent(optionText), optionWidth - 30f) + 10f);
                }
                if (Btn(optionText, optionStyle, enabled,
                    GUILayout.MinWidth(0f), GUILayout.ExpandWidth(true),
                    GUILayout.MaxWidth(optionWidth), GUILayout.Height(optionHeight)) && enabled)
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
        void CitySel(string label, int cur, List<int> list, Action<int> set)
        {
            label = Localization.TranslateLegacy(label);
            GUILayout.Label(label, sSmall);
            string key = "city:" + label;
            int pos = list != null ? list.IndexOf(cur) : -1;
            string value = list != null && pos >= 0 ? Localization.TranslateLegacy(g.D[cur].n) : L("common.select");
            if (Btn(value + "   ▾", openDropdown == key ? sDropOn : sDrop,
                list != null && list.Count > 0, GUILayout.MinWidth(0f),
                GUILayout.ExpandWidth(true), GUILayout.MaxWidth(Mathf.Max(140f, panelR.width - 24f)),
                GUILayout.Height(38)))
            {
                if (openDropdown == key) ToggleDropdown(key);
                else { openDropdown = key; dropdownScroll = Vector2.zero; citySearchText = ""; }
            }
            if (openDropdown != key || list == null || list.Count == 0) return;

            GUILayout.BeginVertical(sDropBox);
            GUILayout.Label(Localization.TranslateLegacy("Şehir ara"), sSmall);
            citySearchText = GUILayout.TextField(citySearchText ?? "", sNameField,
                GUILayout.MinWidth(0f), GUILayout.ExpandWidth(true), GUILayout.Height(34f));
            string query = TrKey(citySearchText.Trim());
            List<int> filtered = string.IsNullOrEmpty(query)
                ? list
                : list.Where(i => TrKey(Localization.TranslateLegacy(g.D[i].n)).Contains(query)).ToList();
            GUILayout.Label(Localization.TranslateLegacy(filtered.Count + " / " + list.Count + " şehir"), sSmall);
            if (filtered.Count == 0)
                GUILayout.Label(Localization.TranslateLegacy("Eşleşen şehir bulunamadı."), sSmall);
            else
            {
                float optionWidth = Mathf.Max(140f, panelR.width - 24f);
                float height = Mathf.Min(220f, Mathf.Max(34f, filtered.Count * 34f));
                dropdownScroll = GUILayout.BeginScrollView(dropdownScroll, false, true,
                    GUIStyle.none, GUI.skin.verticalScrollbar, GUILayout.Height(height));
                foreach (int cityIndex in filtered)
                {
                    int selectedCity = cityIndex;
                    GUIStyle optionStyle = selectedCity == cur ? sDropOn : sDropItem;
                    if (Btn(Localization.TranslateLegacy(g.D[selectedCity].n), optionStyle, true,
                        GUILayout.MinWidth(0f), GUILayout.ExpandWidth(true),
                        GUILayout.MaxWidth(optionWidth), GUILayout.Height(32f)))
                        Do(() => { set(selectedCity); openDropdown = ""; dropdownScroll = Vector2.zero; citySearchText = ""; });
                }
                GUILayout.EndScrollView();
            }
            GUILayout.EndVertical();
        }
        void ListSel(string label, int cur, List<int> list, Func<int, string> nm, Action<int> set)
        {
            label = Localization.TranslateLegacy(label);
            GUILayout.Label(label, sSmall);
            string key = "list:" + label;
            int pos = list != null ? list.IndexOf(cur) : -1;
            string value = list != null && pos >= 0 ? Localization.TranslateLegacy(nm(cur)) : L("common.select");
            if (Btn(value + "   ▾", openDropdown == key ? sDropOn : sDrop, list != null && list.Count > 0,
                GUILayout.MinWidth(0f), GUILayout.ExpandWidth(true),
                GUILayout.MaxWidth(Mathf.Max(140f, panelR.width - 24f)), GUILayout.Height(38)))
                ToggleDropdown(key);
            DrawOptionDropdown(key, list, cur, nm, set);
        }
        void IntSel(string label, int cur, int min, int max, Func<int, string> nm, Action<int> set, bool wrapOptions = false, Func<int, bool> isOptionEnabled = null, Func<int, string> disabledReason = null)
        {
            label = Localization.TranslateLegacy(label);
            GUILayout.Label(label, sSmall);
            string key = "int:" + label;
            if (Btn(Localization.TranslateLegacy(nm(cur)) + "   ▾", openDropdown == key ? sDropOn : sDrop, true,
                GUILayout.MinWidth(0f), GUILayout.ExpandWidth(true),
                GUILayout.MaxWidth(Mathf.Max(140f, panelR.width - 24f)), GUILayout.Height(38)))
                ToggleDropdown(key);
            DrawOptionDropdown(key, Enumerable.Range(min, Math.Max(0, max - min + 1)).ToList(), cur, nm, set, wrapOptions, isOptionEnabled, disabledReason);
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
            GUILayout.Label(L("common.train_name"), sSmall);
            GUILayout.BeginVertical(sNameCard);
            GUILayout.BeginHorizontal();
            GUILayout.Label(L("common.name"), sNameIcon, GUILayout.Width(42f), GUILayout.Height(42f));
            GUI.SetNextControlName(controlName);
            value = GUILayout.TextField(value ?? "", maxLength, sNameField,
                GUILayout.MinWidth(0f), GUILayout.ExpandWidth(true),
                GUILayout.MaxWidth(Mathf.Max(140f, panelR.width - 86f)));
            GUILayout.EndHorizontal();
            GUILayout.Label(L("common.train_name_hint"), sNameHint);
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
            GUILayout.Label(Localization.TranslateLegacy("Sefer saatleri " + (sched.Count > 0 ? "" : hint)), sSmall);
            GUILayout.BeginHorizontal();
            foreach (int x in sched.ToList()) { int xx = x; if (Btn(Game.FmtT(x) + " ✕", sGhost)) Do(() => remove(xx)); }
            GUILayout.EndHorizontal();
            GUILayout.BeginHorizontal();
            GUI.SetNextControlName("railine-schedule-time");
            timeStr = GUILayout.TextField(timeStr, 5, GUILayout.Width(70));
            int mm; if (Btn(L("common.add_time"), sGhost)) { if (ParseTime(timeStr, out mm)) { int m2 = mm; Do(() => add(m2)); } else Do(() => g.Toast(L("common.invalid_time"))); }
            GUILayout.EndHorizontal();
        }
        string CleanName(string s) { return (s ?? "").Replace("<", "").Replace(">", "").Replace("\"", "").Replace("&", ""); }

        // ---- HUD (başlık + istatistik kartları) ----
        void DrawHud()
        {
            GUI.Label(new Rect(hdrR.x, hdrR.y, 220, hdrR.height), "RAILINE", sBrand);
            GUILayout.BeginArea(hdrR); GUILayout.BeginHorizontal(); GUILayout.FlexibleSpace();
            if (Btn(g.paused ? L("hud.resume") : L("hud.pause"), sIb, true, GUILayout.Height(34))) Do(() => SetPause(!g.paused));
            if (Btn(L("hud.speed") + "  " + g.speed + "x", sIb, true, GUILayout.Height(34))) Do(() => CycleGameSpeed());
            if (Btn(g.muted != 0 ? L("hud.music_off") : L("hud.music_on"), sIb, true, GUILayout.Height(34))) Do(() => ToggleMusic());
            if (Btn(L("hud.currency") + ": " + Game.CurrencyCode, sIb, true, GUILayout.Height(34), GUILayout.Width(170))) Do(() => CycleCurrency());
            if (Btn(L("tutorial.replay"), sIb, true, GUILayout.Height(34), GUILayout.Width(92)))
                Do(() =>
                {
                    PlayerPrefs.DeleteKey(TutorialCompletedPref);
                    PlayerPrefs.Save();
                    g.tu = 0;
                    g.NeedSave = true;
                    tutorialScroll = Vector2.zero;
                });
            if (Btn(L("hud.menu"), sIb, true, GUILayout.Height(34), GUILayout.Width(72))) Do(() => OpenGameMenu());
            GUILayout.EndHorizontal(); GUILayout.EndArea();

            string[] lab = { L("hud.balance"), L("hud.net_income"), L("hud.passengers"), L("hud.trains"), L("hud.connected_cities"), L("hud.time_date") };
            string balanceText = Game.Fmt(g.money);
            balanceText = balanceText.Replace("TL ", "").Replace("USD ", "").Replace("EUR ", "") + " " + Game.CurrencyCode;
            string netIncomeText = Game.Fmt(g.NetPerSec());
            netIncomeText = netIncomeText.Replace("TL ", "").Replace("USD ", "").Replace("EUR ", "") + " " + Game.CurrencyCode;
            string[] val = { balanceText, netIncomeText, Game.N0(g.delivered), g.trains.Count.ToString(), g.lv.Count(v => v > 0) + " / " + g.D.Count, g.ClockStr() };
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
            if (inMenu || g == null)
            {
                tutorialOverlayRect = new Rect(0, 0, 0, 0);
                return;
            }

            // İlk tren dersi başladığında ilgili paneli bir kez otomatik aç.
            if (g.tu == 5 && tutorialAutoTabStep != g.tu)
            {
                tab = 0; // Yolcu Trenleri
                openDropdown = "";
                tutorialAutoTabStep = g.tu;
            }
            else if (g.tu != 5) tutorialAutoTabStep = -1;

            var steps = g.TS();
            if (steps == null || steps.Length == 0 || g.tu >= steps.Length)
            {
                tutorialOverlayRect = new Rect(0, 0, 0, 0);
                return;
            }
            if (g.tu < 0) g.tu = 0;

            string[] step = steps[g.tu];
            // Eğitim kartı build çözünürlüğünde de rahat okunacak genişlik/yükseklik alır.
            // Küçük pencerelerde harita alanına uyum sağlar, büyük ekranda gereksiz küçülmez.
            float cardW = Mathf.Min(820f, mapR.width * .80f);
            cardW = Mathf.Min(mapR.width - 24f, Mathf.Max(300f, cardW));
            // Önceki dengeli eğitim kartı boyutları korunur.
            float cardH = Mathf.Min(520f, Mathf.Max(360f, mapR.height * .66f));
            cardH = Mathf.Min(cardH, mapR.height - 24f);
            cardW = Mathf.Max(240f, cardW);
            cardH = Mathf.Max(190f, cardH);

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
            float titleH = Mathf.Max(34f, Mathf.Ceil(sTutTitle.lineHeight + sTutTitle.padding.vertical + 4f));
            GUI.Label(new Rect(x, headerY, titleWidth, titleH),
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
                Do(() => { g.tu = g.TS().Length; MarkTutorialCompleted(); g.NeedSave = true; tutorialScroll = Vector2.zero; });

            float footerH = 35f;
            // Metin alanı, başlığın gerçek yüksekliğine göre başlar.
            float bodyY = headerY + titleH + 9f;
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
            if (GUI.Button(prevRect, L("tutorial.previous"), sGhost))
                Do(() => { g.tu = Mathf.Max(0, g.tu - 1); g.NeedSave = true; tutorialScroll = Vector2.zero; });
            GUI.enabled = oldEnabled;

            bool thirdStationReady = g.tu != 4 || g.lv.Count(v => v > 0) >= 3;
            bool nextWasEnabled = GUI.enabled;
            GUI.enabled = nextWasEnabled && thirdStationReady;
            if (GUI.Button(nextRect, g.tu == steps.Length - 1 ? L("tutorial.finish") : L("tutorial.next"), sBtn))
                Do(() =>
                {
                    g.tu = g.tu >= g.TS().Length - 1 ? g.TS().Length : g.tu + 1;
                    if (g.tu >= g.TS().Length) MarkTutorialCompleted();
                    g.NeedSave = true;
                    tutorialScroll = Vector2.zero;
                });
            GUI.enabled = nextWasEnabled;
            if (GUI.Button(skipBottom, L("tutorial.skip"), sGhost))
                Do(() => { g.tu = g.TS().Length; MarkTutorialCompleted(); g.NeedSave = true; tutorialScroll = Vector2.zero; });
        }

        void DrawMapOverlays()
        {
            GUILayout.BeginArea(tbR); GUILayout.BeginHorizontal();
            if (Btn("+", sTb, true, GUILayout.Width(38), GUILayout.Height(36))) Do(() => ZoomAt(1.5, mapR.center.x, mapR.center.y));
            if (Btn("-", sTb, true, GUILayout.Width(38), GUILayout.Height(36))) Do(() => ZoomAt(1 / 1.5, mapR.center.x, mapR.center.y));
            if (Btn(L("map.fit"), sTb, true, GUILayout.Height(36))) Do(() => Fit());
            if (Btn(L("map.heatmap"), demandHeatmap ? sTbOn : sTb, true, GUILayout.Height(36), GUILayout.Width(100)))
                Do(() =>
                {
                    demandHeatmap = !demandHeatmap;
                    demandHeatmapRefreshAt = -1f;
                    if (!demandHeatmap) { edgePassengerDemand = null; demandHeatmapMax = 0; }
                });
            if (Btn(L("map.draw_rail") + ": " + (dm ? L("map.on") : L("map.off")), dm ? sTbOn : sTb, true, GUILayout.Height(36))) Do(() => SetDm(!dm));
            if (dm && Btn(L("map.cancel"), sDanger, true, GUILayout.Height(36))) Do(() => SetDm(false));
            if (dm)
            {
                string[] bn = { L("rail.normal"), L("rail.high_speed"), L("rail.maglev") };
                if (Btn(L("map.rail_type") + ": " + bn[Mathf.Clamp(g.bt, 0, 2)] + "   ▾", openDropdown == "rail-type" ? sTbOn : sTb, true, GUILayout.Height(36)))
                    ToggleDropdown("rail-type");
                if (g.bt == 0) for (int q = 0; q < Game.RCc.Length; q++) { int qq = q; var col = Game.RCc[q] == null ? Color.gray : C(Game.RCc[q]); if (GUILayout.Button(new GUIContent("", Game.RCn[q]), SwatchS(col, g.rcIdx == q), GUILayout.Width(26), GUILayout.Height(26))) Do(() => g.rcIdx = qq); }
            }
            GUILayout.EndHorizontal(); GUILayout.EndArea();

            // Hat türü de tıklanınca aşağı doğru açılan menü olarak görünür.
            if (dm && openDropdown == "rail-type")
            {
                string[] bn = { L("rail.normal"), L("rail.high_speed"), L("rail.maglev") };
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
                string rm = Localization.TranslateLegacy(sel < 0 ? "Ray çiz modu açık · ilk şehri seç" : g.D[sel].n + " → ikinci şehri seç");
                GUI.Box(PillRect(rm, sPillAcc, mapR.x + 10, mapR.y + 10), rm, sPillAcc);
            }

            // Haritada seçilen tamamlanmış normal ray için hızlı elektrifikasyon paneli.
            int selectedRail = g.selE;
            if (!inMenu && !dm && selectedRail >= 0 && selectedRail < g.E.Count)
            {
                var selectedEdge = g.E[selectedRail];
                if (selectedEdge != null && selectedEdge.done && selectedEdge.kl == 0)
                {
                    float panelW = Mathf.Min(340f, mapR.width - 24f);
                    float panelH = 88f;
                    Rect panel = new Rect(mapR.xMax - panelW - 12f, mapR.yMax - panelH - 12f, panelW, panelH);
                    GUI.Box(panel, GUIContent.none, sCard18);

                    // Keep the route name on its own high-contrast line so long city pairs
                    // cannot collide with the action or become unreadable in narrow views.
                    GUIStyle routeTitle = new GUIStyle(sBold);
                    routeTitle.fontSize = Mathf.Max(12, sBold.fontSize);
                    routeTitle.wordWrap = false;
                    routeTitle.clipping = TextClipping.Clip;
                    routeTitle.alignment = TextAnchor.MiddleLeft;
                    GUI.Label(new Rect(panel.x + 12f, panel.y + 7f, panelW - 24f, 23f),
                        Localization.TranslateLegacy(g.Rn(selectedRail)), routeTitle);
                    GUI.Label(new Rect(panel.x + 12f, panel.y + 29f, panelW - 24f, 17f),
                        Localization.TranslateLegacy("Normal hat"), sSmall);

                    if (selectedEdge.el)
                    {
                        GUI.Label(new Rect(panel.x + 12f, panel.y + 52f, panelW - 24f, 27f),
                            Localization.TranslateLegacy("Elektrifikasyon tamamlandı ⚡"), sSmall);
                    }
                    else if (selectedEdge.HasEE)
                    {
                        GUI.Label(new Rect(panel.x + 12f, panel.y + 52f, panelW - 24f, 27f),
                            Localization.TranslateLegacy("Elektrifikasyon sürüyor · " + g.EpText(selectedEdge)), sSmall);
                    }
                    else
                    {
                        double electrificationCost = Game.Nice(selectedEdge.km * .5);
                        bool wasEnabled = GUI.enabled;
                        GUI.enabled = wasEnabled && g.money >= electrificationCost;
                        if (GUI.Button(new Rect(panel.x + 12f, panel.y + 51f, panelW - 24f, 29f),
                            Localization.TranslateLegacy("Elektrifikasyon yap · " + Game.Fmt(electrificationCost)), sBtn))
                        {
                            int edgeIndex = selectedRail;
                            Do(() => g.Elec(edgeIndex));
                        }
                        GUI.enabled = wasEnabled;
                    }
                }
            }

            if (g.paused && !inMenu) { string ps = "DURAKLATILDI"; var pr = PillRect(ps, sPillDark, 0, mapR.y + 12); pr.x = mapR.center.x - pr.width / 2; GUI.Box(pr, ps, sPillDark); }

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
                GUI.Label(new Rect(legend.x + 9f, legend.y + 5f, 100f, 23f), Localization.TranslateLegacy("YOLCU TALEBİ"), sSmall);

                GUI.color = C("#3b82f6");
                GUI.DrawTexture(new Rect(legend.x + 113f, legend.y + 11f, 10f, 10f), Texture2D.whiteTexture);
                GUI.color = Color.white;
                GUI.Label(new Rect(legend.x + 128f, legend.y + 5f, 48f, 23f), Localization.TranslateLegacy("Düşük"), sSmall);

                GUI.color = C("#facc15");
                GUI.DrawTexture(new Rect(legend.x + 180f, legend.y + 11f, 10f, 10f), Texture2D.whiteTexture);
                GUI.color = Color.white;
                GUI.Label(new Rect(legend.x + 195f, legend.y + 5f, 42f, 23f), Localization.TranslateLegacy("Orta"), sSmall);

                GUI.color = C("#ef4444");
                GUI.DrawTexture(new Rect(legend.x + 241f, legend.y + 11f, 10f, 10f), Texture2D.whiteTexture);
                GUI.color = Color.white;
                GUI.Label(new Rect(legend.x + 256f, legend.y + 5f, 62f, 23f), Localization.TranslateLegacy("Yüksek"), sSmall);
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
        static readonly int[] TabOrder = { 1, 2, 0, 6, 10, 5, 8, 3, 4, 7 };
        static readonly string[] TabNames = { "İstasyonlar", "Ray Ağı", "Yolcu Trenleri", "Turistik Hatlar", "Uluslararası Trenler", "Yük & Lojistik", "Olay Merkezi", "Yolcu Talebi", "Performans", "Hedefler" };
        void DrawPanel(Rect r)
        {
            GUI.Box(r, GUIContent.none, sCard18);
            float panelContentWidth = Mathf.Max(140f, r.width - 24f);
            GUILayout.BeginArea(new Rect(r.x + 12, r.y + 12, panelContentWidth, r.height - 24));
            // Çocuk kontrollerin minimum içerik genişliği paneli büyütüp sağdan taşırmasını engelle.
            GUILayout.BeginVertical(GUILayout.Width(panelContentWidth), GUILayout.ExpandWidth(true));
            GUILayout.BeginVertical(sTabBar);

            string currentName = tab == 9 ? "Ülkeler" : "İstasyonlar";
            for (int q = 0; q < TabOrder.Length; q++) if (TabOrder[q] == tab) { currentName = TabNames[q]; break; }
            if (Btn(Localization.TranslateLegacy("☰  " + currentName + "   ▾"), openDropdown == "panel-tabs" ? sSectionDropOn : sSectionDrop, true, GUILayout.ExpandWidth(true), GUILayout.Height(46)))
                ToggleDropdown("panel-tabs");

            // Ana panel bölümleri tek bir aşağı açılır listede sunulur.
            if (openDropdown == "panel-tabs")
            {
                GUILayout.BeginVertical(sDropBox);
                if (Btn(Localization.TranslateLegacy("Ülkeler"), tab == 9 ? sDropOn : sDropItem, true, GUILayout.ExpandWidth(true), GUILayout.Height(34)))
                    Do(() => { tab = 9; scroll = Vector2.zero; openDropdown = ""; dropdownScroll = Vector2.zero; });
                for (int q = 0; q < TabOrder.Length; q++)
                {
                    int tt = TabOrder[q];
                    if (Btn(Localization.TranslateLegacy(TabNames[q]), tab == tt ? sDropOn : sDropItem, true, GUILayout.ExpandWidth(true), GUILayout.Height(34)))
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
                    case 9: TabCountries(); break;
                    case 10: TabInternational(); break;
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
            if (choosingCountry) { DrawCountrySelection(); return; }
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

            // Ayarlar/kontroller açıkken ana menü butonlarını çizme; tıklama arkaya geçmesin.
            if (!inSettings && !inControls)
            {
                bool canCont = saved != null || gameStarted;
                float buttonH = 52f, buttonGap = 12f;
                float totalButtonsH = buttonH * 5f + buttonGap * 4f;
                float buttonY = card.y + (card.height - totalButtonsH) * .5f;
                if (MBtn(new Rect(rightX, buttonY, rightW, buttonH), L("menu.continue"), canCont, canCont))
                    Do(() => { inMenu = false; g.paused = false; gameStarted = true; lastW = 0; });
                buttonY += buttonH + buttonGap;
    
                string nt = newConfirm
                    ? (menuLang == "tr" ? "KAYIT SİLİNECEK · TEKRAR BAS" : "SAVE WILL BE REPLACED · PRESS AGAIN")
                    : L("menu.new_game");
                if (MBtn(new Rect(rightX, buttonY, rightW, buttonH), nt, !canCont))
                    Do(() =>
                    {
                        if ((saved != null || gameStarted) && !newConfirm) newConfirm = true;
                        else { newConfirm = false; choosingCountry = true; selectedCountryId = ""; countryScroll = Vector2.zero; }
                    });
                buttonY += buttonH + buttonGap;
    
                if (MBtn(new Rect(rightX, buttonY, rightW, buttonH), L("menu.settings"), false))
                    Do(() => { inSettings = true; inControls = false; });
                buttonY += buttonH + buttonGap;
    
                if (MBtn(new Rect(rightX, buttonY, rightW, buttonH), L("menu.controls"), false))
                    Do(() => { inControls = true; inSettings = false; });
                buttonY += buttonH + buttonGap;
    
                if (MBtn(new Rect(rightX, buttonY, rightW, buttonH), L("menu.exit"), false))
                    Do(() => { g.Toast(L("menu.quit_hint")); Application.Quit(); });
            }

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
                GUI.Label(new Rect(sx, sy, sww, 30f), L("menu.settings"), sSetTitle);
                sy += 42f;
                GUI.Label(new Rect(sx, sy, sww, 18f), L("menu.language"),
                    LabelS(13, C("#b8c8d9"), FontStyle.Normal, TextAnchor.UpperLeft, false));
                sy += 24f;
                int languageCount = Localization.AvailableLanguages.Count;
                float hw = languageCount > 0 ? (sww - 8f) / languageCount : sww;
                for (int languageIndex = 0; languageIndex < languageCount; languageIndex++)
                {
                    LocalizationLanguage languageOption = Localization.AvailableLanguages[languageIndex];
                    string languageName = L("language.name." + languageOption.code);
                    if (string.IsNullOrEmpty(languageName) || languageName == "language.name." + languageOption.code)
                        languageName = languageOption.displayName;
                    if (MBtn(new Rect(sx + languageIndex * (hw + 8f), sy, hw, 42f),
                        languageName, menuLang == languageOption.code))
                        Do(() => SetLanguage(languageOption.code));
                }
                sy += 56f;
                // Özel tema anahtarı: varsayılan checkbox yerine kart içinde net bir aç/kapat kontrolü.
                Rect themeRow = new Rect(sx, sy, sww, 42f);
                GUI.Box(themeRow, GUIContent.none, CardS(new Color(1f, 1f, 1f, .045f),
                    new Color(1f, 1f, 1f, .12f), 11, 0, .8f));
                GUI.Label(new Rect(themeRow.x + 13f, themeRow.y + 1f, themeRow.width - 92f, 40f),
                    L("menu.dark_theme"), LabelS(13, C("#dce7f5"), FontStyle.Normal,
                    TextAnchor.MiddleLeft, false));
                Rect themeTrack = new Rect(themeRow.xMax - 67f, themeRow.y + 8f, 54f, 26f);
                Color trackFill = dark ? C("#3569ed") : new Color(.22f, .29f, .38f, .95f);
                GUI.Box(themeTrack, GUIContent.none, CardS(trackFill,
                    dark ? C("#6790ff") : C("#53657a"), 14, 0, 1f));
                float knobX = dark ? themeTrack.xMax - 23f : themeTrack.x + 3f;
                GUI.Box(new Rect(knobX, themeTrack.y + 3f, 20f, 20f), GUIContent.none,
                    CardS(Color.white, new Color(1f, 1f, 1f, .75f), 10, 0, .5f));
                // IMGUI MouseDown olayıyla satırın tamamını tıklanabilir yap.
                // Böylece GUI.Toggle/GUI.Button stillerinin hit-test davranışına bağlı kalmaz.
                if (Event.current.type == EventType.MouseDown &&
                    themeTrack.Contains(Event.current.mousePosition))
                {
                    dark = !dark;
                    PlayerPrefs.SetInt("railine-dark", dark ? 1 : 0);
                    PlayerPrefs.Save();
                    SaveProfileSettings();
                    stylesInit = false;
                    InitStyles();
                    Event.current.Use();
                }
                sy += 54f;
                if (MBtn(new Rect(sx, sy, sww, 46f), L("menu.back"), true))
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
                    L("controls.title"), sSetTitle);
                GUI.Label(new Rect(px, cc.y + 58f, pw, 24f),
                    L("controls.subtitle"),
                    LabelS(13, C("#b8c8d9"), FontStyle.Normal, TextAnchor.UpperLeft, false));

                string[][] rows =
                {
                    new[]{"W A S D  /  ↑ ↓ ← →", L("controls.pan")},
                    new[]{L("controls.left_drag"), L("controls.drag")},
                    new[]{L("controls.mouse_wheel"), L("controls.zoom")},
                    new[]{"+  /  =", L("controls.zoom_in")},
                    new[]{"-", L("controls.zoom_out")},
                    new[]{"0", L("controls.fit")},
                    new[]{"R", L("controls.rail")},
                    new[]{"Y", L("controls.heatmap")},
                    new[]{"Esc", L("controls.escape")},
                    new[]{"Space", L("controls.pause")},
                    new[]{"1  /  2  /  3  /  4", L("controls.speed")},
                    new[]{"M", L("controls.music")},
                    new[]{L("controls.city_click"), L("controls.city")},
                    new[]{L("controls.locked_city_click"), L("controls.locked_city")},
                    new[]{L("controls.country_map_click"), L("controls.country_map")},
                    new[]{L("controls.station_upgrade"), L("controls.upgrade")},
                    new[]{L("controls.train_management"), L("controls.train")},
                    new[]{L("controls.freight_tourism"), L("controls.freight")},
                    new[]{L("controls.currency"), L("controls.currency_help")},
                    new[]{L("controls.tabs"), L("controls.tabs_help")}
                };

                Rect body = new Rect(px, cc.y + 94f, pw, sh - 164f);
                float rowH = 46f;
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

                if (MBtn(new Rect(px, cc.yMax - 54f, pw, 38f), L("menu.back"), true))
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