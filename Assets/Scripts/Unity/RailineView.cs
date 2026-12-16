// RAILINE Unity görünüm katmanı. Sahne kurulumu gerektirmez: oyun açılınca kendini kurar.
// Çizim: OnGUI içinde GL ile (her render pipeline'da çalışır), arayüz: IMGUI.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;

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
                c.clearFlags = CameraClearFlags.SolidColor;
                c.backgroundColor = Color.black;
            }

            // Boş sahnede kamera otomatik AudioListener ile gelmez.
            // Müzik bileşeninin gerçekten duyulabilmesi için tek listener ekle.
            if (FindObjectOfType<AudioListener>() == null)
            {
                var audioCamera = Camera.allCameras.FirstOrDefault();
                if (audioCamera != null) audioCamera.gameObject.AddComponent<AudioListener>();
            }

            var go = new GameObject("RAILINE");
            DontDestroyOnLoad(go);
            go.AddComponent<RailineView>();
            go.AddComponent<LofiMusic>();
        }

        // ---- Durum ----
        Game g; SaveData saved; LofiMusic music;
        bool inMenu = true, inSettings, inControls; string menuLang = "en";
        Vector2 controlsScroll;
        bool introPlaying = true;
        float introStartedAt = -1f, menuRevealStartedAt = -1f;
        Texture2D menuLogo;
        public bool dark;
        bool dm; int sel = -1; int tab = 1; Vector2 scroll;
        double k = 1, k0 = 1, ox, oy; float cw, ch; Rect mapR; int lastW, lastH;
        Vector2 mp; bool hasMp, pressing; Vector2 pressPos, lastPointer; float mv;
        float simAccumulator;
        bool demandHeatmap;
        float demandHeatmapRefreshAt = -1f;
        double[] edgePassengerDemand;
        double demandHeatmapMax;
        const float SimulationStep = 1f / 60f;
        bool drawingTrain;
        float trainVisualScale = 1f;
        readonly Dictionary<Train, float> visualTrainAngles = new Dictionary<Train, float>();
        readonly Dictionary<Train, TState> audioTrainStates = new Dictionary<Train, TState>();
        int lastAudioTrainCount = -1, lastAudioOpenCities = -1, lastAudioCompletedRails = -1;
        Texture2D handCursorTexture, railCursorTexture;
        int activeCursorMode = -1; // -1: henüz ayarlanmadı, 0: varsayılan, 1: el, 2: ray artısı
        // HTML prototipindeki canvas çizim ölçüsü: harita ile birlikte büyür.
        float MapScale { get { return Mathf.Clamp((float)(k / Math.Max(k0, .0001)), 1f, 8f); } }
        float acc, sv;
        const float PanelW = 410f, HudH = 62f;
        string SavePath { get { return Path.Combine(Application.persistentDataPath, "railine_save.json"); } }

        void Awake()
        {
            menuLang = PlayerPrefs.GetString("railine-menu-language-v1", "en");
            dark = PlayerPrefs.GetInt("railine-dark", 1) == 1;
            // Kullanıcının gönderdiği RAILINE logosu Resources içinden yüklenir.
            menuLogo = Resources.Load<Texture2D>("RAILINE_Logo_Menu");
            introPlaying = true;
            introStartedAt = -1f;
            menuRevealStartedAt = -1f;
            try { if (File.Exists(SavePath)) saved = JsonUtility.FromJson<SaveData>(File.ReadAllText(SavePath)); } catch (Exception) { saved = null; }
            g = new Game(saved);
            g.paused = true;
            music = GetComponent<LofiMusic>();
            ResetGameAudioCounters();
            Application.targetFrameRate = 60;
        }

        // Unity oyun imleci: normalde şehirlerin üzerinde el, ray modunda artı.
        // Bu küçük dokular koddan üretilir; Assets içine ayrıca PNG koymak gerekmez.
        static void AddCursorBezier(List<Vector2> path, Vector2 p0, Vector2 p1, Vector2 p2, Vector2 p3, int steps = 8)
        {
            for (int i = 1; i <= steps; i++)
            {
                float t = i / (float)steps, u = 1f - t;
                Vector2 p = u * u * u * p0 + 3f * u * u * t * p1 + 3f * u * t * t * p2 + t * t * t * p3;
                path.Add(p);
            }
        }

        static float CursorSegmentDistance(Vector2 p, Vector2 a, Vector2 b)
        {
            Vector2 d = b - a;
            float t = Mathf.Clamp01(Vector2.Dot(p - a, d) / Mathf.Max(.0001f, Vector2.Dot(d, d)));
            return Vector2.Distance(p, a + d * t);
        }

        static bool CursorInsidePolygon(Vector2 p, IList<Vector2> polygon)
        {
            bool inside = false;
            for (int i = 0, j = polygon.Count - 1; i < polygon.Count; j = i++)
            {
                Vector2 a = polygon[i], b = polygon[j];
                bool crosses = (a.y > p.y) != (b.y > p.y);
                if (crosses && p.x < (b.x - a.x) * (p.y - a.y) / (b.y - a.y) + a.x)
                    inside = !inside;
            }
            return inside;
        }

        static float CursorPolygonDistance(Vector2 p, IList<Vector2> polygon)
        {
            float best = float.MaxValue;
            for (int i = 0; i < polygon.Count; i++)
            {
                Vector2 a = polygon[i], b = polygon[(i + 1) % polygon.Count];
                best = Mathf.Min(best, CursorSegmentDistance(p, a, b));
            }
            return best;
        }

        // Referanstaki klasik link-hand: yukarı bakan işaret parmağı,
        // sağa doğru üç kademeli parmak ve sola açılan başparmak.
        // 4x örnekleme sayesinde kenarları piksel piksel değil, yumuşak görünür.
        // Birebir kullanıcının gönderdiği el imleci: şeffaf PNG, siyah kontur, beyaz dolgu.
        const string HandCursorPngBase64 =
            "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";

        static Texture2D MakeOutlinedHandCursor()
        {
            byte[] png = Convert.FromBase64String(HandCursorPngBase64);
            var texture = new Texture2D(2, 2, TextureFormat.RGBA32, false, true);
            if (!texture.LoadImage(png, true))
            {
                Destroy(texture);
                throw new InvalidOperationException("RAILINE el imleci görseli yüklenemedi.");
            }
            texture.name = "RAILINE_UserReferenceHandCursor";
            texture.hideFlags = HideFlags.HideAndDontSave;
            texture.filterMode = FilterMode.Bilinear;
            texture.wrapMode = TextureWrapMode.Clamp;
            return texture;
        }

        static Texture2D MakeCrosshairCursor()
        {
            const int n = 32, center = 15;
            var pixels = new Color32[n * n];
            var mask = new bool[n, n];
            for (int y = 2; y < 30; y++)
                for (int x = 2; x < 30; x++)
                {
                    // İnce, ekran görüntüsündeki gibi dört kollu artı; merkezde küçük boşluk.
                    bool horizontal = (y == center || y == center + 1) && (x < 12 || x > 19);
                    bool vertical = (x == center || x == center + 1) && (y < 12 || y > 19);
                    bool centerRing = Mathf.Abs(x - center) <= 2 && Mathf.Abs(y - center) <= 2 &&
                                      (Mathf.Abs(x - center) == 2 || Mathf.Abs(y - center) == 2);
                    mask[x, y] = horizontal || vertical || centerRing;
                }

            Color32 outline = new Color32(8, 16, 28, 255);
            Color32 fill = new Color32(255, 255, 255, 255);
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    bool edge = false;
                    for (int oy = -1; oy <= 1 && !edge; oy++)
                        for (int ox2 = -1; ox2 <= 1; ox2++)
                        {
                            int px = x + ox2, py = y + oy;
                            if (px >= 0 && px < n && py >= 0 && py < n && mask[px, py])
                            { edge = true; break; }
                        }
                    pixels[y * n + x] = mask[x, y] ? fill : edge ? outline : new Color32(0, 0, 0, 0);
                }

            var texture = new Texture2D(n, n, TextureFormat.RGBA32, false, true);
            texture.name = "RAILINE_RailCrosshairCursor";
            texture.hideFlags = HideFlags.HideAndDontSave;
            texture.filterMode = FilterMode.Point;
            texture.wrapMode = TextureWrapMode.Clamp;
            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            return texture;
        }

        void EnsureCursorTextures()
        {
            if (handCursorTexture == null) handCursorTexture = MakeOutlinedHandCursor();
            if (railCursorTexture == null) railCursorTexture = MakeCrosshairCursor();
        }

        void SetMapCursor(int mode)
        {
            if (activeCursorMode == mode) return;
            activeCursorMode = mode;
            EnsureCursorTextures();
            Cursor.visible = true;
            if (mode == 1)
                Cursor.SetCursor(handCursorTexture, new Vector2(20, 3), CursorMode.Auto);
            else if (mode == 2)
                Cursor.SetCursor(railCursorTexture, new Vector2(16, 16), CursorMode.Auto);
            else
                Cursor.SetCursor(null, Vector2.zero, CursorMode.Auto);
        }

        int CityAt(Vector2 pos, float radius)
        {
            if (g == null) return -1;
            int found = -1;
            float best = radius;
            for (int i = 0; i < g.D.Count; i++)
            {
                float dx = sx(g.D[i].X) - pos.x, dy = sy(g.D[i].Y) - pos.y;
                float distance = Mathf.Sqrt(dx * dx + dy * dy);
                if (distance < best) { best = distance; found = i; }
            }
            return found;
        }

        void RefreshMapCursor()
        {
            if (!Application.isFocused)
            {
                SetMapCursor(0);
                return;
            }

            Mouse mouse = Mouse.current;
            if (mouse == null)
            {
                SetMapCursor(1);
                return;
            }

            Vector2 screen = mouse.position.ReadValue();
            Vector2 gui = new Vector2(screen.x, Screen.height - screen.y);

            // Oyun penceresi içindeyken varsayılan ok yerine el kullan.
            // Yalnızca ray modu haritasında artı imleç gösterilir.
            if (dm && !inMenu && mapR.Contains(gui)) SetMapCursor(2);
            else SetMapCursor(1);
        }

        void OnDisable()
        {
            Cursor.SetCursor(null, Vector2.zero, CursorMode.Auto);
            activeCursorMode = 0;
        }

        void OnDestroy()
        {
            Cursor.SetCursor(null, Vector2.zero, CursorMode.Auto);
            if (handCursorTexture != null) Destroy(handCursorTexture);
            if (railCursorTexture != null) Destroy(railCursorTexture);
        }

        void EnsureMusic()
        {
            // RailineView.Awake, Boot içindeki LofiMusic eklenmeden önce çalışır.
            // Bu nedenle Start ve düğme eyleminde bileşeni yeniden al.
            if (music == null) music = GetComponent<LofiMusic>();
            if (music == null) music = gameObject.AddComponent<LofiMusic>();
            if (music != null) music.Muted = g != null && g.muted != 0;
        }

        void Start() { EnsureMusic(); }

        void ToggleMusic()
        {
            if (g == null) return;
            if (music == null) music = GetComponent<LofiMusic>();
            if (music == null) music = gameObject.AddComponent<LofiMusic>();
            g.muted = g.muted == 0 ? 1 : 0;
            if (music != null) music.Muted = g.muted != 0;
            g.NeedSave = true;
            g.Toast(g.muted != 0 ? "Müzik kapatıldı" : "Müzik açıldı");
        }

        void StartNew()
        {
            try { if (File.Exists(SavePath)) File.Delete(SavePath); } catch (Exception) { }
            saved = null; g = new Game(null); g.paused = false; inMenu = false; lastW = 0; tab = 1; scroll = Vector2.zero;
            EnsureMusic();
            if (music != null) music.Muted = false;
            ResetGameAudioCounters();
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

            // Harita imlecini her kare güncelle: ray önizlemesi MouseMove olayına
            // bağlı kalmasın, imleç hareket ettiği anda çizginin ucu da hareket etsin.
            Layout();
            UpdateMapPointerInput();
            RefreshMapCursor();

            g.Now = Time.realtimeSinceStartup;
            g.TickAsk();

            float dt = Mathf.Clamp(Time.unscaledDeltaTime, 0f, .1f);
            if (!inMenu && !g.paused)
            {
                // 1x/2x/4x/8x: gerçek zamana hız çarpanı uygula ve sabit 1/60 sn
                // simülasyon adımlarıyla ilerle. Böylece düşük FPS'de hız kaybolmaz
                // ve trenler yüksek hızda ray düğümlerini atlamaz.
                int rate = (g.speed == 2 || g.speed == 4 || g.speed == 8) ? g.speed : 1;
                simAccumulator += dt * rate;
                int steps = 0;
                while (simAccumulator + 0.000001f >= SimulationStep && steps < 64)
                {
                    g.Step(SimulationStep);
                    simAccumulator -= SimulationStep;
                    steps++;
                }
            }
            else simAccumulator = 0f;

            if (demandHeatmap && Time.unscaledTime >= demandHeatmapRefreshAt)
                RefreshDemandHeatmap();

            SyncGameAudioEvents();
            acc += dt; sv += dt;
            if (acc > .25f) { acc = 0; g.Housekeeping(); }
            if (!inMenu && (g.NeedSave || sv > 4f)) { SaveNow(); g.NeedSave = false; sv = 0; }
        }

        void SetGameSpeed(int speed)
        {
            if (g == null) return;
            g.speed = speed == 2 || speed == 4 || speed == 8 ? speed : 1;
            g.Toast("Oyun hızı: " + g.speed + "×");
        }

        void CycleGameSpeed()
        {
            if (g == null) return;
            SetGameSpeed(g.speed == 1 ? 2 : g.speed == 2 ? 4 : g.speed == 4 ? 8 : 1);
        }

        void PlayUiSfx() { if (music != null) music.PlayUiTick(); }

        void ResetGameAudioCounters()
        {
            if (g == null) return;
            lastAudioTrainCount = g.trains.Count;
            lastAudioOpenCities = g.lv.Count(x => x > 0);
            lastAudioCompletedRails = g.E.Count(x => x.done);
            audioTrainStates.Clear();
            foreach (var train in g.trains) audioTrainStates[train] = train.state;
        }

        void SyncGameAudioEvents()
        {
            if (g == null || music == null) return;

            int openCities = g.lv.Count(x => x > 0);
            if (lastAudioOpenCities >= 0 && openCities > lastAudioOpenCities)
                music.PlayUnlockChime();
            lastAudioOpenCities = openCities;

            int trainCount = g.trains.Count;
            if (lastAudioTrainCount >= 0 && trainCount > lastAudioTrainCount)
                music.PlayPurchaseChime();
            lastAudioTrainCount = trainCount;

            int completedRails = g.E.Count(x => x.done);
            if (lastAudioCompletedRails >= 0 && completedRails > lastAudioCompletedRails)
                music.PlayRailComplete();
            lastAudioCompletedRails = completedRails;

            var alive = new HashSet<Train>(g.trains);
            foreach (var train in g.trains)
            {
                TState previous;
                if (audioTrainStates.TryGetValue(train, out previous))
                {
                    if (previous != TState.Run && train.state == TState.Run)
                        music.PlayTrainDepart();
                    else if (previous == TState.Run && train.state == TState.Queue)
                        music.PlayTrainArrive();
                }
                audioTrainStates[train] = train.state;
            }
            foreach (var dead in audioTrainStates.Keys.Where(x => !alive.Contains(x)).ToList())
                audioTrainStates.Remove(dead);
        }

        void UpdateMapPointerInput()
        {
            if (inMenu || !Application.isFocused) { hasMp = false; pressing = false; return; }
            Mouse mouse = Mouse.current;
            if (mouse == null) return;

            // Sürekli pozisyon okuması, IMGUI MouseMove üretmediği karelerde yedektir.
            // MouseDown/Drag/Up olayları MapInput içinde aynı GUI koordinat sisteminde
            // işlenir ve bu değeri doğrudan günceller.
            Vector2 screen = mouse.position.ReadValue();
            Vector2 gui = new Vector2(screen.x, Screen.height - screen.y);
            if (mapR.Contains(gui))
            {
                mp = gui;
                hasMp = true;
            }
            else if (!pressing) hasMp = false;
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
        Rect hdrR, hudR, tbR, panelR; bool wideL;
        void Layout()
        {
            if (Screen.width == lastW && Screen.height == lastH) return;
            wideL = Screen.width > 900;
            float W = Mathf.Min(Screen.width, 2400f), pad = Mathf.Clamp(Screen.width * .015f, 10f, 28f);
            float x0 = (Screen.width - W) / 2f + pad, w = W - 2 * pad;
            hdrR = new Rect(x0, 10, w, 36);
            hudR = new Rect(x0, 52, w, wideL ? 76f : 158f);
            float top = hudR.yMax + 12f;
            tbR = new Rect(x0, top, w, 36);
            float mt = top + 44f;
            if (wideL)
            {
                float gap = 14f, rw = Mathf.Clamp(w * .27f, 380f, 520f), lw = w - gap - rw;
                // Eğitim kartı artık haritanın içinde yüzer; harita yüksekliğinden yer ayırma.
                float mh = Screen.height - mt - 16f;
                mapR = new Rect(x0, mt, lw, Mathf.Max(240f, mh));
                tbR.width = lw;
                panelR = new Rect(x0 + lw + gap, top, rw, mapR.yMax - top);
            }
            else
            {
                float mh = Mathf.Max(200f, Screen.height * .42f);
                mapR = new Rect(x0, mt, w, mh);
                panelR = new Rect(x0, mapR.yMax + 10f, w, Mathf.Max(120f, Screen.height - mapR.yMax - 20f));
            }
            cw = mapR.width; ch = mapR.height;
            bool first = lastW == 0; bool atFit = first || Math.Abs(k - k0) < 1e-9;
            double old = k0; k0 = Math.Min(cw / (Data.MapW + 50), ch / (Data.MapH + 47));
            if (atFit || old <= 0) Fit();
            lastW = Screen.width; lastH = Screen.height;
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
            if (drawingTrain) w *= trainVisualScale;
            Vector2 d = b - a; float l = d.magnitude; if (l < 1e-4f) return;
            Vector2 n = new Vector2(-d.y, d.x) / l * (w * .5f);
            Quad(a + n, b + n, b - n, a - n, c);
        }
        void Disc(Vector2 c, float r, Color col, int n = 18)
        {
            if (drawingTrain) r *= trainVisualScale;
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
            if (drawingTrain) { L *= trainVisualScale; H *= trainVisualScale; }
            float ca = Mathf.Cos(ang), sa = Mathf.Sin(ang);
            Func<float, float, Vector2> t = (x, y) => new Vector2(c.x + x * ca - y * sa, c.y + x * sa + y * ca);
            Quad(t(-L / 2, -H / 2), t(L / 2, -H / 2), t(L / 2, H / 2), t(-L / 2, H / 2), col);
        }

        Vector2 TrainPoint(Vector2 center, float angle, float along, float side)
        {
            if (drawingTrain) { along *= trainVisualScale; side *= trainVisualScale; }
            float cs = Mathf.Cos(angle), sn = Mathf.Sin(angle);
            return center + new Vector2(along * cs - side * sn, along * sn + side * cs);
        }

        // ---- Tren setleri: yük, buharlı ve yüksek hızlı ----
        void DrawTrainWheel(Vector2 origin, float angle, float along, float side, float radius)
        {
            Vector2 p = TrainPoint(origin, angle, along, side);
            Disc(p, radius, C("#172434"), 12);
            Disc(p, radius * .52f, C("#b9c8d8"), 10);
            Disc(p, radius * .2f, C("#41566b"), 8);
        }

        void DrawTrainLink(Vector2 origin, float angle, float from, float to)
        {
            Seg(TrainPoint(origin, angle, from, 0), TrainPoint(origin, angle, to, 0),
                2.1f, C("#aab9c9"));
            Disc(TrainPoint(origin, angle, (from + to) * .5f, 0), 1.35f, C("#34485d"), 8);
        }

        void DrawFreightEngine(Vector2 center, float angle, Color paint)
        {
            Color chassis = C("#202d3b");
            Color rim = C("#e4ebf1");
            float h = 10f;
            RotQuad(TrainPoint(center, angle, 0, 4.9f), angle, 23f, 2.2f, chassis);

            // Üç akslı dizel yük lokomotifi.
            DrawTrainWheel(center, angle, -7f, 5.5f, 3.5f);
            DrawTrainWheel(center, angle, 0f, 5.5f, 3.5f);
            DrawTrainWheel(center, angle, 7f, 5.5f, 3.5f);

            // Ana motor gövdesi ve uzun kaput.
            RotQuad(center, angle, 21f, 8.8f, rim);
            RotQuad(TrainPoint(center, angle, 1.2f, -.15f), angle, 17.5f, 7.1f, paint);
            RotQuad(TrainPoint(center, angle, 1.8f, -1.7f), angle, 11f, 1.1f,
                Color.Lerp(paint, Color.white, .3f));

            // Arka sürücü kabini, ön ızgara ve farlar.
            RotQuad(TrainPoint(center, angle, -6.1f, -4.6f), angle, 6.8f, 5.8f,
                Color.Lerp(paint, Color.white, .18f));
            RotQuad(TrainPoint(center, angle, -6.1f, -4.9f), angle, 3.8f, 3.3f,
                C("#bde9f6"));
            RotQuad(TrainPoint(center, angle, 9.8f, -.2f), angle, 1.3f, 5.5f, chassis);
            Disc(TrainPoint(center, angle, 11.5f, 0), 1.8f, C("#fff0b6"), 10);
        }

        void DrawFreightWagon(Vector2 origin, float angle, float offset, int wagonIndex)
        {
            Vector2 c = TrainPoint(origin, angle, offset, 0);
            Color chassis = C("#202d3b");
            Color rim = C("#dce5ed");
            Color[] cargo = { C("#9a5a25"), C("#586a7e"), C("#b38a32") };
            Color load = cargo[wagonIndex % cargo.Length];
            const float l = 17.5f, h = 9f;

            // Vagon platformu, tamponlar ve iki teker takımı.
            RotQuad(TrainPoint(c, angle, 0, 4.7f), angle, l + 2f, 1.8f, chassis);
            DrawTrainWheel(c, angle, -5.8f, 5.1f, 2.9f);
            DrawTrainWheel(c, angle, 5.8f, 5.1f, 2.9f);

            // Ayrı yük konteyneri: belirgin çerçeve ve renkli gövde.
            RotQuad(c, angle, l, h, rim);
            RotQuad(TrainPoint(c, angle, 0, -.4f), angle, l - 2f, h - 2f, load);
            RotQuad(TrainPoint(c, angle, 0, -4.1f), angle, l - 3f, 1.1f,
                Color.Lerp(load, Color.white, .28f));

            // Konteyner olukları.
            for (int i = -2; i <= 2; i++)
            {
                float x = i * 2.65f;
                Seg(TrainPoint(c, angle, x, -3.15f), TrainPoint(c, angle, x, 2.8f),
                    .75f, Color.Lerp(load, Color.black, .28f));
            }
            // Yan yük kilitleri.
            foreach (float x in new[] { -6.5f, 6.5f })
                Disc(TrainPoint(c, angle, x, 4.1f), .8f, rim, 8);
        }

        void DrawFreightTrain(Vector2 center, float angle, Color paint)
        {
            // Lokomotif önde, arkasında birbirinden ayrılmış üç yük vagonu.
            DrawFreightWagon(center, angle, -26f, 0);
            DrawFreightWagon(center, angle, -47f, 1);
            DrawFreightWagon(center, angle, -68f, 2);
            DrawTrainLink(center, angle, -12f, -17f);
            DrawTrainLink(center, angle, -34.8f, -38.2f);
            DrawTrainLink(center, angle, -55.8f, -59.2f);
            DrawFreightEngine(center, angle, paint);
        }

        void DrawPassengerCoach(Vector2 origin, float angle, float offset, Color stripe, bool tourist)
        {
            Vector2 c = TrainPoint(origin, angle, offset, 0);
            Color rim = C("#edf3f8");
            Color body = C("#d8e1e9");
            Color glass = tourist ? C("#a5e4f5") : C("#28465c");
            const float l = 19f, h = 8.5f;

            RotQuad(TrainPoint(c, angle, 0, 4.4f), angle, l + 1f, 1.8f, C("#26384b"));
            DrawTrainWheel(c, angle, -6f, 4.9f, 2.8f);
            DrawTrainWheel(c, angle, 6f, 4.9f, 2.8f);

            RotQuad(c, angle, l, h, rim);
            RotQuad(c, angle, l - 1.7f, h - 1.6f, body);
            RotQuad(TrainPoint(c, angle, 0, 2.3f), angle, l - 2f, 1.5f, stripe);

            for (int i = -2; i <= 2; i++)
                RotQuad(TrainPoint(c, angle, i * 3.1f, -.6f), angle, 2.3f, 3.0f, glass);
        }

        void DrawSteamLocomotive(Vector2 center, float angle, Color paint)
        {
            Color chassis = C("#242a34");
            Color boiler = Color.Lerp(paint, C("#7c1d2b"), .38f);

            // Şasi ve üç büyük tahrik tekerleği.
            RotQuad(TrainPoint(center, angle, -1f, 4.6f), angle, 24f, 2.2f, chassis);
            DrawTrainWheel(center, angle, -7f, 5.1f, 4.1f);
            DrawTrainWheel(center, angle, 0f, 5.1f, 4.1f);
            DrawTrainWheel(center, angle, 7f, 5.1f, 4.1f);
            Seg(TrainPoint(center, angle, -7f, 5.1f), TrainPoint(center, angle, 7f, 5.1f),
                1.4f, C("#e5a0a6"));

            // Kazan, duman sandığı ve ön tampon.
            RotQuad(center, angle, 15f, 6.4f, C("#f0d8cb"));
            RotQuad(TrainPoint(center, angle, .7f, 0), angle, 13.5f, 5f, boiler);
            Disc(TrainPoint(center, angle, -6f, 0), 2.5f, boiler, 12);
            Disc(TrainPoint(center, angle, 7.2f, 0), 2.5f, boiler, 12);
            RotQuad(TrainPoint(center, angle, 9.1f, 1f), angle, 3.2f, 6.5f, chassis);

            // Sürücü kabini ve penceresi.
            RotQuad(TrainPoint(center, angle, -7.2f, -3.2f), angle, 7.2f, 7f, paint);
            RotQuad(TrainPoint(center, angle, -7.2f, -4.7f), angle, 4.2f, 3.2f,
                C("#bde9f6"));

            // Baca ve parlak ön far.
            RotQuad(TrainPoint(center, angle, 5.3f, -4.8f), angle, 3.1f, 4.2f, C("#252b35"));
            RotQuad(TrainPoint(center, angle, 5.3f, -6.5f), angle, 4.3f, 1.1f, C("#d8e0e8"));
            Disc(TrainPoint(center, angle, 11.3f, 0), 1.8f, C("#fff0b6"), 10);

            // Bacadan çıkan, büyüyüp dağılan üç ayrı buhar bulutu.
            Vector2 chimney = TrainPoint(center, angle, 5.3f, -7.2f);
            float now = Time.realtimeSinceStartup;
            for (int i = 0; i < 3; i++)
            {
                float phase = Mathf.Repeat(now * 1.12f + i * .34f, 1f);
                float rise = 2.5f + phase * 12f;
                float drift = -phase * 3.5f + i * .7f;
                Vector2 puff = chimney + new Vector2(drift, -rise) * (drawingTrain ? trainVisualScale : 1f);
                float radius = 1.25f + phase * 2.4f;
                float alpha = (1f - phase) * .62f;
                Color smoke = new Color(.78f, .86f, .94f, alpha);
                Disc(puff, radius, smoke, 12);
                Disc(puff + new Vector2(radius * .7f, -radius * .25f) * (drawingTrain ? trainVisualScale : 1f), radius * .62f,
                    new Color(.87f, .92f, .97f, alpha * .72f), 10);
            }
        }

        void DrawSteamTrain(Vector2 center, float angle, Color paint, bool tourist)
        {
            // Buharlı lokomotifin arkasında iki yolcu vagonu bulunur.
            DrawPassengerCoach(center, angle, -26f, paint, tourist);
            DrawPassengerCoach(center, angle, -48f, paint, tourist);
            DrawTrainLink(center, angle, -12f, -16f);
            DrawTrainLink(center, angle, -35.5f, -38.5f);
            DrawSteamLocomotive(center, angle, paint);
        }

        void DrawHighSpeedCar(Vector2 c, float angle, float length, Color stripe,
            bool frontNose, bool rearNose)
        {
            Color rim = C("#f4f8fc");
            Color shell = C("#dce7ef");
            Color glass = C("#173c56");
            const float h = 9.2f;

            RotQuad(TrainPoint(c, angle, 0, 4.5f), angle, length, 1.7f, C("#26384b"));
            DrawTrainWheel(c, angle, -length * .28f, 5f, 2.6f);
            DrawTrainWheel(c, angle, length * .28f, 5f, 2.6f);
            RotQuad(c, angle, length, h, rim);
            RotQuad(c, angle, length - 2f, h - 1.8f, shell);
            RotQuad(TrainPoint(c, angle, 0, 2.1f), angle, length - 2.4f, 1.6f, stripe);

            for (int i = -2; i <= 2; i++)
                RotQuad(TrainPoint(c, angle, i * 3.0f, -.8f), angle, 2.35f, 3.2f, glass);

            // Uç vagonlarda uzun, aerodinamik burun.
            if (frontNose)
            {
                Vector2 top = TrainPoint(c, angle, length * .42f, -h * .47f);
                Vector2 tip = TrainPoint(c, angle, length * .5f + 4f, 0);
                Vector2 bottom = TrainPoint(c, angle, length * .42f, h * .47f);
                Vector2 inner = TrainPoint(c, angle, length * .27f, 0);
                Quad(top, tip, bottom, inner, shell);
            }
            if (rearNose)
            {
                Vector2 top = TrainPoint(c, angle, -length * .42f, -h * .47f);
                Vector2 tip = TrainPoint(c, angle, -length * .5f - 4f, 0);
                Vector2 bottom = TrainPoint(c, angle, -length * .42f, h * .47f);
                Vector2 inner = TrainPoint(c, angle, -length * .27f, 0);
                Quad(top, tip, bottom, inner, shell);
            }
        }

        void DrawHighSpeedTrain(Vector2 center, float angle, Color paint)
        {
            // Beş parçalı, birbirine bağlı uzun hızlı tren seti.
            const float spacing = 21.5f, carLength = 20f;
            for (int i = -2; i <= 2; i++)
            {
                Vector2 car = TrainPoint(center, angle, i * spacing, 0);
                DrawHighSpeedCar(car, angle, carLength, paint, i == 2, i == -2);
                if (i < 2)
                    DrawTrainLink(center, angle, i * spacing + carLength * .5f,
                        (i + 1) * spacing - carLength * .5f);
            }
            // Öndeki beyaz far.
            Disc(TrainPoint(center, angle, spacing * 2f + 13.5f, 0),
                1.8f, C("#fff5c4"), 10);
        }

        // Dizel yolcu treninin arkasındaki üç ayrı yolcu vagonu.
        void DrawDieselConsist(Vector2 center, float angle, Color paint, bool tourist)
        {
            DrawPassengerCoach(center, angle, -25f, paint, tourist);
            DrawPassengerCoach(center, angle, -47f, paint, tourist);
            DrawPassengerCoach(center, angle, -69f, paint, tourist);
            DrawTrainLink(center, angle, -11.5f, -15.5f);
            DrawTrainLink(center, angle, -34.5f, -37.5f);
            DrawTrainLink(center, angle, -56.5f, -59.5f);
        }

        // Maglev vagonu: tekerlek yerine manyetik kaldırma alanı ve kılavuz kirişi.
        void DrawMaglevCar(Vector2 center, float angle, float length, Color paint,
            bool frontNose, bool rearNose)
        {
            const float h = 9.2f;
            Color shell = C("#f4f7fc");
            Color body = C("#dce7f1");
            Color glass = C("#102b4a");
            Color violet = C("#9b6cff");
            Color cyan = C("#61e7ff");

            Vector2 beamA = TrainPoint(center, angle, -length * .43f, 6.2f);
            Vector2 beamB = TrainPoint(center, angle, length * .43f, 6.2f);
            Seg(beamA, beamB, 5.2f, A(violet, .20f));
            Seg(beamA, beamB, 1.8f, A(cyan, .9f));

            foreach (float x in new[] { -length * .28f, length * .28f })
            {
                Vector2 magnet = TrainPoint(center, angle, x, 5.3f);
                RotQuad(magnet, angle, 4.8f, 2.2f, violet);
                Disc(magnet, 1.2f, C("#e1baff"), 10);
            }

            RotQuad(center, angle, length, h, shell);
            RotQuad(center, angle, length - 2.2f, h - 1.9f, body);
            RotQuad(TrainPoint(center, angle, 0, 2.2f), angle, length - 2.4f, 1.35f, paint);
            RotQuad(TrainPoint(center, angle, 0, -.45f), angle, length - 4.2f, 3.5f, glass);

            for (int i = -2; i <= 2; i++)
            {
                float x = i * 3.0f;
                Seg(TrainPoint(center, angle, x, -2.0f),
                    TrainPoint(center, angle, x, 1.1f), .55f, A(cyan, .8f));
            }

            Seg(TrainPoint(center, angle, -length * .38f, -4.2f),
                TrainPoint(center, angle, length * .38f, -4.2f), 1.1f, violet);
            Seg(TrainPoint(center, angle, -length * .36f, 4.25f),
                TrainPoint(center, angle, length * .36f, 4.25f), 1.1f, cyan);

            if (frontNose)
            {
                Vector2 top = TrainPoint(center, angle, length * .36f, -h * .47f);
                Vector2 tip = TrainPoint(center, angle, length * .5f + 6.5f, 0);
                Vector2 bottom = TrainPoint(center, angle, length * .36f, h * .47f);
                Vector2 inner = TrainPoint(center, angle, length * .20f, 0);
                Quad(top, tip, bottom, inner, shell);
                Seg(TrainPoint(center, angle, length * .39f, 0), tip, 1.4f, cyan);
                Disc(TrainPoint(center, angle, length * .5f + 3.7f, 0), 1.6f, C("#f6ffff"), 10);
            }
            if (rearNose)
            {
                Vector2 top = TrainPoint(center, angle, -length * .36f, -h * .47f);
                Vector2 tip = TrainPoint(center, angle, -length * .5f - 6.5f, 0);
                Vector2 bottom = TrainPoint(center, angle, -length * .36f, h * .47f);
                Vector2 inner = TrainPoint(center, angle, -length * .20f, 0);
                Quad(top, tip, bottom, inner, shell);
                Seg(TrainPoint(center, angle, -length * .39f, 0), tip, 1.1f, violet);
            }
        }

        void DrawMaglevTrain(Vector2 center, float angle, Color paint)
        {
            // Beş parçalı, tekerleksiz, manyetik olarak havada süzülen Maglev seti.
            const float spacing = 20.5f, carLength = 20f;
            for (int i = -2; i <= 2; i++)
            {
                Vector2 car = TrainPoint(center, angle, i * spacing, 0);
                DrawMaglevCar(car, angle, carLength, paint, i == 2, i == -2);
                if (i < 2)
                {
                    float from = i * spacing + carLength * .5f;
                    float to = (i + 1) * spacing - carLength * .5f;
                    DrawTrainLink(center, angle, from, to);
                    Seg(TrainPoint(center, angle, from, 5.8f),
                        TrainPoint(center, angle, to, 5.8f), 2.4f, A(C("#61e7ff"), .75f));
                }
            }
        }

        // Standart dizel/elektrikli lokomotif görünümü.
        void DrawTrainGlyph(Vector2 center, float angle, float length, Color paint, char kind, int typeIndex)
        {
            if (kind == 'f')
            {
                DrawFreightTrain(center, angle, paint);
                return;
            }
            if (typeIndex == 0)
            {
                DrawSteamTrain(center, angle, paint, kind == 't');
                return;
            }
            if (kind != 'f' && typeIndex == 4)
            {
                DrawMaglevTrain(center, angle, paint);
                return;
            }
            if (kind == 'p' && typeIndex == 3)
            {
                DrawHighSpeedTrain(center, angle, paint);
                return;
            }

            if (typeIndex == 1 && kind != 'f')
                DrawDieselConsist(center, angle, paint, kind == 't');

            float h = 9f;
            float half = length * .5f;
            Color chassis = C("#26384b");
            Color window = kind == 't' ? C("#bcecff") : C("#14283a");
            Color rim = C("#f4f8fc");
            Color body = paint;

            foreach (float x in new[] { -length * .27f, length * .27f })
                DrawTrainWheel(center, angle, x, h * .48f, 2.1f);
            RotQuad(TrainPoint(center, angle, 0, h * .34f), angle, length * .72f, 1.8f, chassis);
            RotQuad(center, angle, length + 4f, h + 2f, rim);
            Disc(TrainPoint(center, angle, -half, 0), (h + 2f) * .5f, rim, 14);
            Disc(TrainPoint(center, angle, half, 0), (h + 2f) * .5f, rim, 14);
            RotQuad(center, angle, length, h - 1.2f, body);
            Disc(TrainPoint(center, angle, -half, 0), (h - 1.2f) * .5f, body, 14);
            Disc(TrainPoint(center, angle, half, 0), (h - 1.2f) * .5f, body, 14);

            float[] windows = length > 23f
                ? new[] { -length * .27f, -length * .08f, length * .11f }
                : new[] { -length * .2f, length * .12f };
            foreach (float x in windows)
                RotQuad(TrainPoint(center, angle, x, -.6f), angle, 3.6f, 3.1f, window);
            RotQuad(TrainPoint(center, angle, half * .62f, 0), angle, length * .16f,
                h * .78f, Color.Lerp(body, Color.white, .16f));
            Disc(TrainPoint(center, angle, half + 1.5f, 0), 1.35f, C("#fff2c2"), 10);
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

        // Açık şehirlerin yolcu hedeflerini en kısa tamamlanmış güzergâhlara dağıtır.
        // Değer, bekleyen yolcular ile bir dakikalık tahmini yeni talebi birlikte dikkate alır.
        void RefreshDemandHeatmap()
        {
            demandHeatmapRefreshAt = Time.unscaledTime + 1.25f;
            int n = g.D.Count;
            edgePassengerDemand = new double[g.E.Count];
            demandHeatmapMax = 0;
            if (g.WTw == null || g.WTs == null) return;

            for (int origin = 0; origin < n; origin++)
            {
                if (g.lv[origin] <= 0 || g.WTs[origin] <= 0 ||
                    g.WTw[origin] == null || g.WTw[origin].Length != n)
                    continue;

                // Her kalkış şehri için Dijkstra ağacını bir kez hesapla.
                var distance = new double[n];
                var previous = new int[n];
                var previousEdge = new int[n];
                var visited = new bool[n];
                for (int i = 0; i < n; i++)
                {
                    distance[i] = 1e9;
                    previous[i] = -1;
                    previousEdge[i] = -1;
                }
                distance[origin] = 0;

                for (int step = 0; step < n; step++)
                {
                    int u = -1;
                    for (int i = 0; i < n; i++)
                        if (!visited[i] && distance[i] < 1e9 &&
                            (u < 0 || distance[i] < distance[u]))
                            u = i;

                    if (u < 0) break;
                    visited[u] = true;

                    foreach (var adjacent in g.eidT[u])
                    {
                        int v = adjacent.Key;
                        if (v < 0 || v >= n || g.lv[v] <= 0) continue;

                        int bestEdge = -1;
                        double bestLength = double.MaxValue;
                        foreach (int edgeIndex in adjacent.Value)
                        {
                            if (edgeIndex < 0 || edgeIndex >= g.E.Count) continue;
                            var edge = g.E[edgeIndex];
                            if (edge.done && edge.km < bestLength)
                            {
                                bestLength = edge.km;
                                bestEdge = edgeIndex;
                            }
                        }

                        if (bestEdge < 0) continue;
                        double candidate = distance[u] + bestLength;
                        if (candidate < distance[v])
                        {
                            distance[v] = candidate;
                            previous[v] = u;
                            previousEdge[v] = bestEdge;
                        }
                    }
                }

                for (int destination = 0; destination < n; destination++)
                {
                    if (destination == origin || previous[destination] < 0) continue;
                    double destinationWeight = g.WTw[origin][destination];
                    if (destinationWeight <= 0) continue;

                    // Spawn() saniyelik üretimdir; 60 ile çarparak dakikalık
                    // tahmini talebe çeviriyoruz. Bekleyen kuyruk da yoğunluğa eklenir.
                    double demand = g.Spawn(origin) * destinationWeight / g.WTs[origin] * 60.0
                                  + g.wq[origin][destination];
                    if (demand <= 0) continue;

                    int current = destination, guard = 0;
                    while (current != origin && guard++ < n)
                    {
                        int edgeIndex = previousEdge[current];
                        int parent = previous[current];
                        if (edgeIndex < 0 || parent < 0) break;
                        edgePassengerDemand[edgeIndex] += demand;
                        current = parent;
                    }
                }
            }

            for (int i = 0; i < edgePassengerDemand.Length; i++)
                if (edgePassengerDemand[i] > demandHeatmapMax)
                    demandHeatmapMax = edgePassengerDemand[i];
        }

        Color DemandHeatColor(double demand)
        {
            double ratio = demandHeatmapMax > 0 ? demand / demandHeatmapMax : 0;
            if (ratio >= .70) return C("#ef4444"); // yüksek
            if (ratio >= .33) return C("#facc15"); // orta
            return C("#3b82f6");                   // düşük
        }

        void DrawDemandHeatmap()
        {
            if (edgePassengerDemand == null || demandHeatmapMax <= 0) return;
            int count = Math.Min(g.E.Count, edgePassengerDemand.Length);
            for (int i = 0; i < count; i++)
            {
                var edge = g.E[i];
                double demand = edgePassengerDemand[i];
                if (!edge.done || demand <= 0) continue;

                Color heat = DemandHeatColor(demand);
                var points = new List<Vector2>(EPoly(i).p);
                // Geniş, yarı saydam dış çizgi ve net iç çizgi uzaktan da ayırt edilir.
                Polyline(points, edge.kl > 0 ? 8f : 6.5f, A(heat, .28f));
                Polyline(points, edge.kl > 0 ? 4.8f : 3.4f, A(heat, .96f));
            }
        }

        // ---- Harita çizimi ----
        void DrawMapShapes(float t)
        {
            float z = MapScale;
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

            if (demandHeatmap) DrawDemandHeatmap();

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
                float L = tr.kind == 'f' ? 24f : tr.kind == 't' ? 25f : 22f + Mathf.Clamp(tr.ty, 0, 2);
                float smoothAngle = an;
                float previousAngle;
                if (visualTrainAngles.TryGetValue(tr, out previousAngle))
                {
                    float turnBlend = 1f - Mathf.Exp(-Time.unscaledDeltaTime * 7.5f);
                    smoothAngle = Mathf.LerpAngle(previousAngle, an, turnBlend);
                }
                visualTrainAngles[tr] = smoothAngle;

                // Harita uzaktan görünürken trenler şehir simgelerinin önüne geçmesin.
                // Yakınlaştırıldıkça vagon ve lokomotif detayları kademeli olarak belirginleşir.
                bool oldDrawingTrain = drawingTrain;
                float oldTrainScale = trainVisualScale;
                drawingTrain = true;
                trainVisualScale = Mathf.Clamp(.30f + (MapScale - 1f) * .10f, .30f, 1f);
                try
                {
                    DrawTrainGlyph(new Vector2(x, y), smoothAngle, L, C(g.TY(tr).col), tr.kind, tr.ty);
                }
                finally
                {
                    drawingTrain = oldDrawingTrain;
                    trainVisualScale = oldTrainScale;
                }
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
                var d = D[i]; float x = sx(d.X), y = sy(d.Y), r = (d.h ? 8 : 4.5f) * z; bool u = g.lv[i] > 0;
                if (u) { float f = Mathf.Min(1, (float)(g.w[i] / g.Cap(i))); if (f > 0) Arc(new Vector2(x, y), r + 4 * z, -Mathf.PI / 2, -Mathf.PI / 2 + 6.283f * f, 2.5f * z, pal.acc); }
                Vector2 c = new Vector2(x, y);
                if (u)
                {
                    Color fill = d.h ? pal.hub : pal.acc;
                    if (d.h) { FillRect(x - r - 1.5f * z, y - r - 1.5f * z, 2 * r + 3 * z, 2 * r + 3 * z, Color.white); FillRect(x - r, y - r, 2 * r, 2 * r, fill); }
                    else { Disc(c, r + 1.5f * z, Color.white); Disc(c, r, fill); }
                }
                else
                {
                    Color bg = dark ? C("#0b1824") : C("#f4f6f9");
                    if (d.h) { FillRect(x - r - 1.5f * z, y - r - 1.5f * z, 2 * r + 3 * z, 2 * r + 3 * z, pal.lockc); FillRect(x - r + .5f * z, y - r + .5f * z, 2 * r - z, 2 * r - z, bg); }
                    else { Disc(c, r + 1.5f * z, pal.lockc); Disc(c, r - .3f * z, bg); }
                    float lx = x + r + 2 * z, ly = y - r - z; FillRect(lx - 3 * z, ly - z, 6 * z, 5 * z, pal.lockc); Arc(new Vector2(lx, ly - z), 2 * z, Mathf.PI, 6.283f, 1.3f * z, pal.lockc);
                }
                if (sel == i) Ring(c, r + (4 + Mathf.Sin(t * 4) * 1.5f) * z, 1.5f * z, pal.acc);
                if (dm && u) Ring(c, r + 4 * z, 1.5f * z, A(pal.acc, .5f));
            }
            // yeni ray önizleme
            if (dm && sel >= 0 && hasMp)
            {
                float tx = mp.x, ty = mp.y; int tj = -1; float bd = 22 * MapScale;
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
                    lbls.Add(new Lbl { s = txt, x = tx, y = ty + 26 * z, b = 2, alpha = 1 });
                }
                // Prototipte ray modunda görünen artı imleç.
                Color cross = dark ? C("#e9f0f7") : C("#0b1b2b");
                Seg(new Vector2(mp.x - 7, mp.y), new Vector2(mp.x + 7, mp.y), 1.2f, cross);
                Seg(new Vector2(mp.x, mp.y - 7), new Vector2(mp.x, mp.y + 7), 1.2f, cross);
            }
            // eğitim vurgusu
            if (st2 != null && st2[3] != null) { var d = D[g.Ix(st2[3])]; Ring(new Vector2(sx(d.X), sy(d.Y)), (18 + Mathf.Sin(t * 5) * 4) * z, 3f * z, C("#ff3b6b")); }
        }

        static Vector2 RotateLocal(Vector2 p, float angle)
        {
            float cs = Mathf.Cos(angle), sn = Mathf.Sin(angle);
            return new Vector2(p.x * cs - p.y * sn, p.x * sn + p.y * cs);
        }

        // HTML prototipindeki dRailWork(): ray traversleri, çift ray, baret ve
        // oyun zamanına bağlı sallanan kürek.
        void DrawRailWork(Vector2 center, float angle, double gameTime)
        {
            const float sc = 1.3f;
            Color wood = C("#7c4a1e");
            Color darkRail = C("#0f172a");
            Color lightRail = C("#e2e8f0");

            // Ahşap traversler
            foreach (float x in new[] { -8f, -2f, 4f, 10f })
            {
                Vector2 p = center + RotateLocal(new Vector2(x * sc, 0), angle);
                RotQuad(p, angle, 2.4f * sc, 12f * sc, wood);
            }

            // İki ray: koyu dış hat ve açık metal iç çizgi
            foreach (float y in new[] { -3.5f, 3.5f })
            {
                Vector2 p = center + RotateLocal(new Vector2(0, y * sc), angle);
                RotQuad(p, angle, 24f * sc, 4.2f * sc, darkRail);
                RotQuad(p, angle, 24f * sc, 2.2f * sc, lightRail);
            }

            // Sarı baret
            Vector2 hat = center + new Vector2(0, -14f * sc);
            const int arcSteps = 12;
            Vector2 left = hat + new Vector2(-6f * sc, 0);
            Vector2 prev = left;
            for (int i = 1; i <= arcSteps; i++)
            {
                float a = Mathf.PI - Mathf.PI * i / arcSteps;
                Vector2 next = hat + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * (6f * sc);
                Tri(hat, prev, next, C("#facc15"));
                Seg(prev, next, 1.2f * sc, C("#92400e"));
                prev = next;
            }
            Seg(left, hat + new Vector2(6f * sc, 0), 1.2f * sc, C("#92400e"));
            FillRect(hat.x - 8f * sc, hat.y, 16f * sc, 2.4f * sc, C("#facc15"));
            Polyline(new List<Vector2> {
                new Vector2(hat.x - 8f * sc, hat.y),
                new Vector2(hat.x + 8f * sc, hat.y),
                new Vector2(hat.x + 8f * sc, hat.y + 2.4f * sc),
                new Vector2(hat.x - 8f * sc, hat.y + 2.4f * sc)
            }, 1.2f * sc, C("#92400e"), true);

            // Sallanan kürek / iş aleti
            float swing = -.5f + Mathf.Sin((float)gameTime * 10f) * .6f;
            Vector2 tool = center + new Vector2(15f * sc, -4f * sc);
            Vector2 handle = tool + RotateLocal(new Vector2(0, -5f * sc), swing);
            Vector2 blade = tool + RotateLocal(new Vector2(0, -13f * sc), swing);
            RotQuad(handle, swing, 2f * sc, 12f * sc, C("#8b5a2b"));
            RotQuad(blade, swing, 9f * sc, 4.5f * sc, C("#374151"));
        }

        void DrawBuild(Edge e, int i, double gm)
        {
            // Prototipteki dBuild(): zoom seviyesinden bağımsız sabit çizgi/etiket ölçüleri.
            const float zw = 1f;
            var P = EPoly(i);
            float f = (float)Math.Max(0, Math.Min(1, (gm - e.bs) / (e.be - e.bs)));
            var pl = new List<Vector2>(P.p);
            Dashed(pl, 4f * zw, 5f * zw, 1.5f * zw, A(C("#ff8a1f"), .55f));
            var part = PathTo(P, f); Color kc = KCol(e);
            Polyline(part, 3f * zw, kc);
            Dashed(part, 1.5f * zw, 5f * zw, 7f * zw, A(kc, .6f));
            var h = PolyAt(i, e.a, f);

            // Prototipteki baret + travers + sallanan kürek animasyonu aynen korunur.
            DrawRailWork(new Vector2(h.x, h.y), h.z, g.gT);
            lbls.Add(new Lbl { s = "%" + (int)Math.Floor(f * 100), x = h.x, y = h.y - 36f, b = 6, alpha = 1 });
        }

        // Etiketleri GUI ile çiz (şehir adları + yer tutucular)
        GUIStyle lblS;
        void EnsureLblStyle() { if (lblS == null) { lblS = new GUIStyle(GUI.skin.label); lblS.alignment = TextAnchor.MiddleCenter; lblS.wordWrap = false; lblS.clipping = TextClipping.Overflow; lblS.padding = new RectOffset(0, 0, 0, 0); } }
        static void SetLabelStyleColor(GUIStyle style, Color color)
        {
            style.normal.textColor = color;
            style.hover.textColor = color;
            style.active.textColor = color;
            style.focused.textColor = color;
        }

        void DrawLabel(string s, float x, float y, int b, float alpha = 1)
        {
            EnsureLblStyle();
            // İnşa yüzdesi ve tren adları ekran ölçüsünde kalır; şehir adları harita ile büyür.
            float z = (b == 6 || b == 7) ? 1f : MapScale;

            int baseFs = b == 6 ? 10 : b == 7 ? 11 :
                         (b == 4 || b == 1) ? 16 : b == 5 ? 13 : (b == 2 ? 14 : 12);
            int fs = (b == 6 || b == 7) ? baseFs : Mathf.Clamp(Mathf.RoundToInt(baseFs * z), 8, 104);
            lblS.fontSize = fs;
            lblS.fontStyle = b == 3 ? FontStyle.Normal : FontStyle.Bold;

            var sz = lblS.CalcSize(new GUIContent(s));
            float pad = 2.5f * z;
            var r = new Rect(x - sz.x / 2 - pad, y - fs - z, sz.x + 2 * pad, fs + 6 * z);

            // Koyu haritada açık metin + koyu kontur, açık haritada koyu metin + beyaz kontur.
            Color main = b == 6 ? C("#b45309")
                       : b == 7 ? (dark ? C("#f2f7fc") : C("#1d334a"))
                       : b == 3 ? (dark ? C("#d4e0ec") : C("#465b70"))
                       : b == 4 ? (dark ? C("#ffd28b") : C("#965400"))
                       : b == 1 ? (dark ? C("#ffd078") : C("#a64f00"))
                       : b == 2 ? pal.ink
                       : b == 5 ? (dark ? C("#ffd28b") : C("#955000"))
                       : (dark ? C("#f0f5fb") : C("#1d334a"));
            Color halo = b == 6 ? Color.white : (dark ? C("#030a12") : Color.white);

            SetLabelStyleColor(lblS, halo);
            GUI.color = A(Color.white, alpha);
            foreach (var o in new[] { new Vector2(-z, -z), new Vector2(z, -z), new Vector2(-z, z), new Vector2(z, z), new Vector2(0, 1.7f * z), new Vector2(0, -1.7f * z) })
                GUI.Label(new Rect(r.x + o.x, r.y + o.y, r.width, r.height), s, lblS);

            SetLabelStyleColor(lblS, main);
            GUI.color = A(Color.white, alpha);
            GUI.Label(r, s, lblS);
            GUI.color = Color.white;
        }

        void DrawMapLabels(float t)
        {
            var D = g.D;
            foreach (var l in lbls) DrawLabel(l.s, l.x, l.y, l.b, l.alpha);
            EnsureLblStyle();
            var pl = new List<float[]>();
            float z = MapScale;
            for (int i = 0; i < D.Count; i++) { float r = (D[i].h ? 8 : 4.5f) * z, x = sx(D[i].X), y = sy(D[i].Y); pl.Add(new[] { x - r - 2 * z, y - r - 2 * z, x + r + 2 * z, y + r + 2 * z }); }
            var order = Enumerable.Range(0, D.Count).OrderByDescending(i => D[i].h ? 1 : 0).ThenByDescending(i => g.lv[i] > 0 ? 1 : 0).ThenByDescending(i => g.POP[i]).ToList();
            foreach (int i in order)
            {
                var d = D[i]; float r = (d.h ? 8 : 4.5f) * z, x = sx(d.X), y = sy(d.Y), hg = (d.h ? 17 : 13) * z;
                lblS.fontSize = Mathf.Clamp(Mathf.RoundToInt((d.h ? 16 : 12) * z), 8, 104); lblS.fontStyle = FontStyle.Bold;
                float tw = lblS.CalcSize(new GUIContent(d.n)).x;
                var cd = new[] { new Vector2(x, y - r - 5 * z), new Vector2(x, y + r + hg + 3 * z), new Vector2(x + r + 4 * z + tw / 2, y + hg / 3), new Vector2(x - r - 4 * z - tw / 2, y + hg / 3), new Vector2(x, y - r - 5 * z - hg), new Vector2(x, y + r + hg * 2 + 4 * z) };
                bool placed = false; int b = g.lv[i] > 0 ? (d.h ? 1 : 0) : (d.h ? 4 : 3);
                foreach (var c in cd)
                {
                    var R = new[] { c.x - tw / 2 - z, c.y - hg, c.x + tw / 2 + z, c.y + z };
                    if (R[0] < mapR.x || R[2] > mapR.xMax || R[1] < mapR.y || R[3] > mapR.yMax) continue;
                    bool hit = false; foreach (var q in pl) if (R[0] < q[2] && R[2] > q[0] && R[1] < q[3] && R[3] > q[1]) { hit = true; break; }
                    if (hit) continue;
                    pl.Add(R); DrawLabel(d.n, c.x, c.y, b); placed = true; break;
                }
                if (!placed && d.h) DrawLabel(d.n, cd[0].x, cd[0].y, b);
            }
            if (k > k0 * 2.5)
                foreach (var tr in g.trains)
                    DrawLabel(tr.name, (float)tr.sx, (float)tr.sy - 17f, 7);
            foreach (var f in g.fl) { float a = (float)((g.Now - f.t) / 1.4); if (a >= 0 && a <= 1) DrawLabel(f.s, sx(f.X), sy(f.Y) - (14 + a * 30) * z, 2, 1 - a); }
        }

        // Harita üstündeki ray türü açılır listesi mapR alanına taşar.
        // Popup üzerindeki fare olayları harita pan/tap kodu tarafından tüketilmemelidir.
        bool IsRailTypePopupPointer(Vector2 point)
        {
            if (!dm || openDropdown != "rail-type") return false;
            const float popupWidth = 190f;
            const float popupHeight = 3f * 38f + 10f;
            float popupX = Mathf.Clamp(tbR.xMax - popupWidth, tbR.x, tbR.xMax - popupWidth);
            Rect popup = new Rect(popupX, tbR.yMax + 4f, popupWidth, popupHeight);
            return popup.Contains(point);
        }

        // ---- Giriş (harita) ----
        void MapInput()
        {
            var e = Event.current;
            if (e == null || inMenu || e.type == EventType.Used) return;

            // Eğitim kartındaki tıklamalar harita şehir seçimini / kaydırmayı tetiklemesin.
            if (g != null && g.tu < g.TS().Length &&
                (e.type == EventType.MouseDown || e.type == EventType.MouseUp ||
                 e.type == EventType.MouseDrag || e.type == EventType.ScrollWheel) &&
                tutorialOverlayRect.Contains(e.mousePosition))
                return;

            // Hat türü popup'ı haritanın üzerinde olduğundan önce GUI.Button işlemeli.
            // MouseDown/Up olaylarını burada kullanırsak alttaki harita bunları yutar.
            if ((e.type == EventType.MouseDown || e.type == EventType.MouseUp ||
                 e.type == EventType.MouseDrag || e.type == EventType.ScrollWheel) &&
                IsRailTypePopupPointer(e.mousePosition))
                return;

            // Mouse event koordinatları mapR ve GL çizim koordinatlarıyla aynıdır.
            if (e.type == EventType.MouseMove)
            {
                mp = e.mousePosition;
                hasMp = mapR.Contains(mp);
            }
            else if (e.type == EventType.ScrollWheel && mapR.Contains(e.mousePosition))
            {
                mp = e.mousePosition; hasMp = true;
                ZoomAt(e.delta.y < 0 ? 1.2 : 1 / 1.2, mp.x, mp.y);
                e.Use();
                return;
            }
            else if (e.type == EventType.MouseDown && e.button == 0 && mapR.Contains(e.mousePosition))
            {
                mp = e.mousePosition; hasMp = true;
                pressing = true; pressPos = mp; lastPointer = mp; mv = 0f;
                e.Use();
                return;
            }
            else if (e.type == EventType.MouseDrag && pressing)
            {
                mp = e.mousePosition;
                hasMp = true; // Pointer capture: çizgi/drag imleci harita dışına da izlenir.
                Vector2 delta = mp - lastPointer;
                mv += Mathf.Abs(delta.x) + Mathf.Abs(delta.y);
                // Harita başlangıç zoom seviyesindeyken de sol tuşla her zaman sürüklenebilir.
                ox += delta.x;
                oy += delta.y;
                lastPointer = mp;
                e.Use();
                return;
            }
            else if (e.type == EventType.MouseUp && pressing && e.button == 0)
            {
                mp = e.mousePosition;
                hasMp = mapR.Contains(mp);
                pressing = false;
                if (mv < 8f && mapR.Contains(mp)) Tap(mp);
                e.Use();
                return;
            }
            else if (e.type == EventType.KeyDown)
            {
                HandleKey(e);
            }
        }

        void HandleKey(Event e)
        {
            var q = e.keyCode; char ch2 = e.character;
            string focusedControl = GUI.GetNameOfFocusedControl();
            bool textEntry = focusedControl == "railine-schedule-time" ||
                             focusedControl == "railine-passenger-train-name" ||
                             focusedControl == "railine-tourist-train-name" ||
                             focusedControl == "railine-freight-train-name";
            if (q == KeyCode.Escape)
            {
                if (textEntry)
                {
                    GUI.FocusControl(null);
                    e.Use();
                    return;
                }

                // Öncelik: açık ray çizimini iptal et. Ray modu kapalıysa
                // sağ üstteki ☰ düğmesiyle aynı menü davranışını uygula.
                if (dm) SetDm(false);
                else OpenGameMenu();

                PlayUiSfx();
                e.Use();
                return;
            }
            if (textEntry) return;

            if (ch2 == '+' || ch2 == '=' || q == KeyCode.KeypadPlus)
            { ZoomAt(1.3, mapR.center.x, mapR.center.y); PlayUiSfx(); e.Use(); }
            else if (ch2 == '-' || q == KeyCode.KeypadMinus)
            { ZoomAt(1 / 1.3, mapR.center.x, mapR.center.y); PlayUiSfx(); e.Use(); }
            else if (ch2 == '0' || q == KeyCode.Alpha0 || q == KeyCode.Keypad0)
            { Fit(); PlayUiSfx(); e.Use(); }
            else if (q == KeyCode.R)
            { SetDm(!dm); PlayUiSfx(); e.Use(); }
            else if (q == KeyCode.Y)
            { ToggleDemandHeatmap(); PlayUiSfx(); e.Use(); }
            else if (q == KeyCode.Space)
            { SetPause(!g.paused); PlayUiSfx(); e.Use(); }
            else if (q == KeyCode.Alpha1 || q == KeyCode.Keypad1) { SetGameSpeed(1); PlayUiSfx(); e.Use(); }
            else if (q == KeyCode.Alpha2 || q == KeyCode.Keypad2) { SetGameSpeed(2); PlayUiSfx(); e.Use(); }
            else if (q == KeyCode.Alpha3 || q == KeyCode.Keypad3) { SetGameSpeed(4); PlayUiSfx(); e.Use(); }
            else if (q == KeyCode.Alpha4 || q == KeyCode.Keypad4) { SetGameSpeed(8); PlayUiSfx(); e.Use(); }
            else if (q == KeyCode.M) { ToggleMusic(); PlayUiSfx(); e.Use(); }
            else if (q == KeyCode.LeftArrow || q == KeyCode.A)
            { ox += 48f; e.Use(); }
            else if (q == KeyCode.RightArrow || q == KeyCode.D)
            { ox -= 48f; e.Use(); }
            else if (q == KeyCode.UpArrow || q == KeyCode.W)
            { oy += 48f; e.Use(); }
            else if (q == KeyCode.DownArrow || q == KeyCode.S)
            { oy -= 48f; e.Use(); }
        }

        void ToggleDemandHeatmap()
        {
            demandHeatmap = !demandHeatmap;
            demandHeatmapRefreshAt = -1f;
            if (!demandHeatmap) { edgePassengerDemand = null; demandHeatmapMax = 0; }
            g.Toast(demandHeatmap ? "Yolcu yoğunluğu haritası açıldı" : "Yolcu yoğunluğu haritası kapatıldı");
        }

        void SetPause(bool v)
        {
            g.paused = v;
            g.Toast(v ? "Oyun duraklatıldı" : "Oyun devam ediyor");
        }

        void OpenGameMenu()
        {
            if (g == null) return;
            inMenu = true;
            inSettings = false;
            inControls = false;
            openDropdown = "";
            pressing = false;
            hasMp = false;
            g.paused = true;
        }

        void SetDm(bool v)
        {
            dm = v; sel = -1; SetMapCursor(v ? 2 : 1);
            g.Toast(v ? "Ray modu: sırayla iki şehre dokun" : "Ray modu kapalı");
        }

        int tapUnlock = -1; float tapUnlockT;
        void Tap(Vector2 pos)
        {
            var D = g.D; int bi = -1; float bd = 18 * MapScale;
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
            PlayUiSfx();
            if (g.lv[ci] == 0)
            {
                if (tapUnlock != ci || Time.realtimeSinceStartup > tapUnlockT) { tapUnlock = ci; tapUnlockT = Time.realtimeSinceStartup + 3; g.Toast(D[ci].n + " kapalı · açmak için tekrar dokun: " + Game.Fmt(g.cost[ci])); return; }
                tapUnlock = -1; g.Unlock(ci); return;
            }
            if (!dm) { g.Toast(D[ci].n + ": " + (int)Math.Floor(g.w[ci]) + " yolcu bekliyor"); return; }
            if (sel < 0 || sel == ci)
            {
                sel = sel == ci ? -1 : ci;
                if (sel >= 0)
                {
                    // İlk tıklama: önizlemenin başlangıcı ve fare ucu aynı karede
                    // kesin olarak eşitlenir; sonraki MouseMove'lar ucu taşır.
                    mp = pos;
                    hasMp = true;
                }
                return;
            }
            if (g.Build(sel, ci))
            {
                if (music != null) music.PlayRailStart();
                // Prototipte olduğu gibi başarılı çizimden sonra hedef yeni başlangıçtır.
                sel = ci;
                mp = pos;
                hasMp = true;
            }
        }

        GUIStyle rayHintStyle;
        void DrawRayHint()
        {
            if (inMenu || !dm || sel < 0 || mapR.width < 120) return;
            if (rayHintStyle == null)
            {
                rayHintStyle = new GUIStyle(GUI.skin.box);
                rayHintStyle.alignment = TextAnchor.MiddleCenter;
                rayHintStyle.fontSize = 12;
                rayHintStyle.fontStyle = FontStyle.Bold;
                rayHintStyle.normal.textColor = Color.white;
                rayHintStyle.padding = new RectOffset(12, 12, 5, 5);
            }
            string message = g.D[sel].n + " → ikinci şehri seç";
            float width = Mathf.Min(mapR.width - 24, rayHintStyle.CalcSize(new GUIContent(message)).x + 24);
            GUI.Box(new Rect(mapR.x + 10, mapR.y + 10, width, 30), message, rayHintStyle);
        }

        // ---- OnGUI ----
        void OnGUI()
        {
            if (g == null) return;
            Layout(); InitStyles();

            // Unity'nin yerel "Made with Unity" ekranından sonra logo animasyonu.
            // Açılış sırasında oyun arayüzü çizilmez ve simülasyon kapalı kalır.
            if (introPlaying)
            {
                DrawIntroScreen();
                return;
            }

            // Ana menü kendi tam ekran arka planını çizer; oyun haritası ve HUD
            // menünün arkasında görünmez.
            if (inMenu)
            {
                DrawMenu();
                RunPending();
                return;
            }

            MapInput();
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
            DrawRayHint();
            RunPending();
        }
    }
}