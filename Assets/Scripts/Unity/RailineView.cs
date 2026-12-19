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

        // Domain Reload kapalıyken Play Mode'a her girişte bootstrap tekrar çalışabilsin.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetBootstrapState()
        {
            created = false;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (created) return;
            created = true;

            // Sahne kamerasını kullan; kamera yoksa runtime kamerası oluştur.
            // Devre dışı bırakılmış bir kamera yüzünden Game penceresinin boş kalmasını önle.
            var cameras = FindObjectsByType<Camera>(FindObjectsInactive.Include);
            Camera mainCamera = cameras.FirstOrDefault(c => c != null);
            if (mainCamera == null)
            {
                var cameraObject = new GameObject("RailineCamera");
                mainCamera = cameraObject.AddComponent<Camera>();
            }
            mainCamera.gameObject.SetActive(true);
            mainCamera.enabled = true;
            mainCamera.targetDisplay = 0;
            mainCamera.clearFlags = CameraClearFlags.SolidColor;
            mainCamera.backgroundColor = Color.black;

            // Boş sahnede tek bir AudioListener kullan.
            if (FindAnyObjectByType<AudioListener>() == null)
                mainCamera.gameObject.AddComponent<AudioListener>();

            // Domain Reload kapalıyken mevcut DontDestroy nesnesini çoğaltma.
            if (FindAnyObjectByType<RailineView>() != null) return;
            var go = new GameObject("RAILINE");
            DontDestroyOnLoad(go);
            go.AddComponent<RailineView>();
            go.AddComponent<LofiMusic>();
        }

        // ---- Durum ----
        Game g; SaveData saved; LofiMusic music; RailineProfile profile;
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
        bool saveInProgress;
        float saveRetryAt;
        float saveRetryDelay = 1f;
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
        void Awake()
        {
            profile = RailineProfileStore.LoadOrMigrate();
            Game.ImportCountryRuntimeStates(profile.countryRuntimeStates);
            menuLang = profile.language;
            Localization.Initialize(menuLang);
            dark = profile.darkMode == 1;
            Game.CurrencyCode = profile.currency;
            menuLogo = Resources.Load<Texture2D>("RAILINE_Logo_Menu");
            introPlaying = true;
            introStartedAt = -1f;
            menuRevealStartedAt = -1f;

            string initialCountry = profile.selectedCountry;
            saved = RailineProfileStore.GetCountry(profile, initialCountry);
            var ownedCountries = new HashSet<string>(profile.unlockedCountries ?? new string[0]);
            ownedCountries.Add(initialCountry);
            profile.unlockedCountries = ownedCountries.ToArray();
            RailineProfileStore.Save(profile);
            g = CreateCountryGameWithWorldSnapshot(saved, initialCountry);
            if (!g.RestoreCountryRuntimeState(initialCountry))
                g.CaptureCountryRuntimeState();
            ApplyTutorialCompletionPreference();
            g.money = profile.companyBalance;
            g.paused = true;
            music = GetComponent<LofiMusic>();
            ResetGameAudioCounters();
            Application.targetFrameRate = 60;
        }


        Game CreateCountryGameWithWorldSnapshot(SaveData countrySave, string countryId)
        {
            Game legacyGame = CreateCountryGame(countrySave, countryId);
            RailineWorldSessionSave snapshot = profile != null && profile.worldSave != null
                ? profile.worldSave.snapshot : null;
            if (snapshot == null) return legacyGame;

            try
            {
                // Validate and map everything before applying any part of the saved world.
                RailineWorldRestorePlan.Build(legacyGame, snapshot);
                legacyGame.RestoreWorldInfrastructure(snapshot);
                legacyGame.RestoreWorldTrains(snapshot);
                Debug.Log("RAILINE ortak dünya kaydı yüklendi: " +
                    snapshot.cities.Count + " şehir, " + snapshot.rails.Count +
                    " ray, " + snapshot.trains.Count + " tren.");
                return legacyGame;
            }
            catch (Exception ex)
            {
                Debug.LogWarning("RAILINE dünya kaydı güvenli biçimde yüklenemedi; ülkenin eski kaydı kullanılacak: " + ex.Message);
                // Discard the partially restored instance and recreate from the untouched
                // legacy country save. This prevents half-applied infrastructure/trains.
                return CreateCountryGame(countrySave, countryId);
            }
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
            "iVBORw0KGgoAAAANSUhEUgAAADAAAABCCAYAAAAR6FVNAAALoklEQVR4nO1afUxUVxb/3ffeMAMOyIg4glRQQAjaapkWRA0j2FYQ8aMKpQa6mG6tS9q6TUuj3eJkqiHN7tZtbbrZ2qT9A2tKh7SUJnb9WLdQU6OWtrFVtEn9qoAlW7F8VIb37j37x8wbZ5SqwIz4R3/JzTwe7717fveec+45515ghHA4HJJ+TUQmIkozm83+j0jXv3WHQBf+2LFj0ysrK/9hs9m+Li4uHrznnnsOlpeXOzs7Oyf5P3dHweFwSIwx7Nq169758+f/LyIiggD4mtlspjlz5pzcunVrnPcVNnbSDg1GREpWVtb38Ajtzs3N5c8++yzl5ORwAIMAaOHChSeIKBKARER3BomSkhIZAMrLyyvNZjMBUGtqakgH55xeeOEFAqDGxsZSbW3tnwHA4XAoYyh2AGQAWLly5T4AlJqaqmmaRkIIcrvdRET0a/+vNHXqVJUxxu12+1sAYLPZDKESaERG1tnZqQJAUlISZFmGEAIGgwFEBFO4CYmJiSAi6ezZswMA0NraGkyZAzAiAox5VFoIASLy/a3/cs71R2XvL41GyBthRASIrsqjCz1WuPP89DDxO4FrcbtV6vcZGGv8TuBWYLPZmMPhCElMFFICRMTsdrvS2tqqOp1OwRgjPZ4KFkIdZA02NzdrRBQDIBxAO2OM42qIPeoVOlQEGABYLJaUWbNm/TMrK2v55MmTY3t7e78uKiravn///vfcbrc++6MiESoCMgCcPn16aVtbGwYHB/X7WdHR0TunTZv2wMmTJ9fa7XZl0qRJlJGRwTo7O1lcXBx3Op1iOB2FVIV6e3sJAF+xYoWckJCAffv2iVOnTvGBgYHK/Pz8ngMHDmwY4jUJVzO8myIkBPTV2GQysbq6OmX16tUAgO7ubrmsrEzau3evdvbs2T+dPn36nVdffVXEx8f/MSIiQunp6dnpdDoPCSEAjxoGPYqVAWDu3Lm7AdCiRYs0PRMTQvgys9zcXAJAZWVlRESkqioNDAwQEdHRo0dJURQyGo2UnZ3dkZCQQGazmcxmM1mtVpo5c+aHGzZsiNbHAvDk4cFywcMi4HA4iHNOg4ODvmfOnz9PEyZMIAACnhEWAFRv0wwGA1mt1qMbN260eDM5n6u32+3KtZWOUK8DkKSrXTDG4FUPwDO6oqqqin3zzTfKsWPHlKefflpWVdX9yy+/3Hfw4MG/t7a2qt4xmUpEk5qbmzWn0yn815LbnmwzxqAonm7Ly8ulN9980/e/7du3o7u7O2znzp2io6NjZVVV1fnZs2fnx8TEzOvv7+/Ny8vb89BDD/1106ZNX9vtdqW5uVkbbv/DUqHNmzcTEflUiIjo3LlzFBsbSwCosbGROOc0MDBAbrebOOf00UcfEQAyGAwiKioqoOakKArFx8dffumll6oBj22MyQzoCAsLgyRJvhmRJAlGoxEAwDlnPT09PCMjA0uXLpU7Ojqovr5e6+joGP/uu+9uffnll//tcDi+HdN6jX9ufe09IQQKCwvl+vp6REZGAgArLy83PPzww2p7e3vYl19+uYWIVoTEiBljvjaSdwFAURRs2bIFkZGRcLvd0DQNixcvxqpVq2QA9NVXX91FROagEyAiqKoKAHC73b57wyVgMplgtVpBRDAYPHUxIQRSU1MlACwlJSUTwPSgEdBdJGMMSUlJICKkpqYCQIArHcl3dUiSBE3zOB7OOQHgQSFwbWFr+/bt+Oyzz1BZWQkAPiP1f360Ksa8F0Masb7aDTcy1D8eExMDu90+5DNCCGiaBiLyjeZoEECgpKREdrlccDqdem1QX/E4hgEighACsnw1+dLJWSwWTJw4EZcuXcKUKVNGLrkX/iokuVwuDoBfuHAhraura4ZXcA4Mb7eFMRYgvH6PiBAVFYWmpiZ88cUXyMzMBBFdR3Q46qULxRRFERUVFWuSk5P3Llu27ERBQcHx9PT0fdXV1bVhYWFwOp3CZrONymZ0odLS0pCTkxNwT4e/evnFTb8JpaSkRG5sbOQFBQV/27Nnz/NdXV3+5B64cOHCA4WFhfmNjY0ljLEfiYjl5OSMKk7Xq9pDqVhcXBwYY5g8eTIsFktA9XtIAi6Xi1dVVa1uaGh4vqurS01MTJTKy8tlWZbR0NDAT5w4Qbt3785etmzZfy9dupTPGDs/b968UW1YDOVWJUkCESEzMxMtLS2YYJmAyMjImxIAANx9992fAOCJiYnamdNnfEFZb28vPfroowRAVRSFli9f/j0RRc2ePbsBfsGcfyAXKqiqJ7J2OBwEgHJzc4mIZkpElGwymXIBSKWlpVLStCQMDAxAVVWYzWbU1dXhkUceUTRN0z799NPUsrKyvcnJyQnAVV8cbHDOb0n/AY8bNYaHh0cAgMFgYEQERVGgKAqEEJAkCXV1deCcKw0NDaKpqSk7NjZWfz8ksdS1HuxGkAC09ff3twAQH3/8MR8cHIQsywHZlKIo2Fm3E8uXL5euXLki2tvbCRhejBMqSIwxyszM/CAmJkY6fvy4qK6u9sU1ugEREYwmI+rr61FUVCRxztlo4ptgQnI4HNKOHTvesVqtnxiNRsMbb7zBN27cCFmWfbooSRKEEDAajXB94EJRURGEENfFOGMFBoDZ7XZTbGzsfnjSN622tpaIPOmg7mX0tLCvr49ycnLIZrPRWHshAFfDhObm5rvy8/MHvCT4W/96K+BlfxJdXV3kdDpJ07SQC39TAoAnkGOM4fDhw4vuv//+KwCEJEm8sbHxOhL+I347Rv9GBHyW6HK5+OrVq+Xs7Oz/rF27dkVaWpomhEBFRYU4dOgQFEXxbWDrhq1fjyUCXInL5eLr1q0zVFVV7cnPz18VHx+P3t5elJaW0qlTpyDLclBi+GCAbuTC7Xa7AgD5+fkro6OjOQA1IyOD2tvbr1On2wXd1l588UUCQHl5eUREs36ThMPhUGRZRk1NzXveQpQ7KyuLfv7554AP3m4CTzzxhAaArFZrMxEZbzRFzG63K0RkeOqpp5rGjx9PANS8vDzq6+u77SSEECSEoLlz52oAaMGCBbtvRc8YPCe0DGVlZbu9x8vUJUuW0JUrV0gIQfp5oVBCL13+8MMPNG7cOE2WZXrmmWd23JSAHwmJiAyFhYV7wsPDCcBgUVER9ff3E1HobUL//uuvv04AtOTkZNq2bVv+LREAfAsdIyJTQUHBAX0mHnzwQbp8+TIRhU6dhBDEOae+vj5KTU3lAMSCBQvaiCgcwzlQqK/WRDSuuLi4Zdy4cQRAnTdvXki90+DgIBERbd68mQCoMTExtH79+j8AV73liEisWbPmc2/5W01PTxdHjhwhIs9M6OFGsITfu2cvmUwmDkDY7fYT5PE+0rBmYAgSppkzZ/7FYrEQADUqKoq//fbbvs5VVR2xcXPOfbPZ0tJCEydOFAC0OXPm0K5du+71l2NEIK93AoCKiorq9PR0fRNCW7NmDZ05c8YnjKZpvlnRXeG1jXNOmqaRqqoBtvT++++TvpAmJCRQbW3t84qiICjHFbwkZEVR4HQ6i9PT0380GAwEQLNardorr7xCFy9eHNEMfPfdd/TYY48RPBt/lJSURM8999wmb9dBz6TCAODw4cOTFy5c+M6UKVP02eBxcXHak08+KZqamqitrY06Ozvp4sWL9NNPPwW0c+fO0aFDh2jHjh1UXFzMw8PDNQDCaDTSjBkzLpaWli725slBPSiig61bt84AeGr6VVVVBRkZGQdiYmL897e0iIgILTo6WrVYLAEtOjpajYqK0gBo8JQxiTFG06ZNEyUlJQ1HjhzR452QCO+D16gkwFMEqKioWLJ48eL9KSkpPfHx8QGbdUM1k8lE06dPp5SUlG8ff/zxD1977bUFesp6I3cZ9GDeW+EW8Owqoq2tLWXbtm1Turu777PZbPMvX74sJEligKfEGBYWhv7+/h6Xy/Xe+vXr3TU1NZ9zzvXcQy4pKYH+vWDLelMiGLnBSbfqaf4PJBPztPUJhOMAAAAASUVORK5CYII=";

        static Texture2D MakeOutlinedHandCursor()
        {
            byte[] png = Convert.FromBase64String(HandCursorPngBase64);
            // PNG decoder bazı dosyalarda RGB24 döndürebilir. Cursor.SetCursor ise
            // açıkça RGBA32, alpha kanallı, okunabilir ve mipmapsiz texture ister.
            var decoded = new Texture2D(2, 2, TextureFormat.RGBA32, false, true);
            if (!decoded.LoadImage(png, false))
            {
                Destroy(decoded);
                throw new InvalidOperationException("RAILINE el imleci görseli yüklenemedi.");
            }

            var pixels = decoded.GetPixels32();
            var texture = new Texture2D(decoded.width, decoded.height, TextureFormat.RGBA32, false, true);
            texture.SetPixels32(pixels);
            texture.Apply(false, false);
            Destroy(decoded);

            texture.name = "RAILINE_UserReferenceHandCursor";
            texture.hideFlags = HideFlags.HideAndDontSave;
            texture.filterMode = FilterMode.Point;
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
            texture.Apply(false, false);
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

        const string TutorialCompletedPref = "railine-tutorial-completed-v1";

        void MarkTutorialCompleted()
        {
            PlayerPrefs.SetInt(TutorialCompletedPref, 1);
            PlayerPrefs.Save();
        }

        void ApplyTutorialCompletionPreference()
        {
            if (g == null) return;
            var steps = g.TS();
            if (steps == null || steps.Length == 0) return;
            if (PlayerPrefs.GetInt(TutorialCompletedPref, 0) == 1)
            {
                if (g.tu < steps.Length) { g.tu = steps.Length; g.NeedSave = true; }
            }
            else if (g.tu >= steps.Length) MarkTutorialCompleted();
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
            g.Toast(Localization.Get(g.muted != 0 ? "status.music_off" : "status.music_on"));
        }

        Game CreateCountryGame(SaveData save, string countryId)
        {
            countryId = string.IsNullOrEmpty(countryId) ? "TR" : countryId.Trim().ToUpperInvariant();
            if (countryId == "TR") return new Game(save);
            if (Game.GetCountryCatalogData() == null || Game.GetCountryCitiesData(countryId) == null || Game.GetCountryBordersData() == null)
            {
                Debug.LogError("RAILINE ülke verisi bulunamadı: " + countryId);
                return new Game(null);
            }
            try
            {
                var catalog = Game.GetCountryCatalogData();
                var definition = CountryCatalog.Find(catalog, countryId);
                var cities = Game.GetCountryCitiesData(countryId);
                var borderCatalog = Game.GetCountryBordersData();
                var borders = borderCatalog != null && borderCatalog.countries != null
                    ? borderCatalog.countries.FirstOrDefault(x => x.countryId == countryId) : null;
                if (definition == null || cities == null || cities.cities == null || cities.cities.Length == 0)
                    throw new Exception("Ülke şehir verisi boş veya geçersiz: " + countryId);
                if (!string.Equals(cities.countryId, countryId, StringComparison.OrdinalIgnoreCase))
                    throw new Exception("Ülke şehir dosyasının countryId alanı eşleşmiyor: " + cities.countryId);
                if (borders == null || borders.polygons == null || borders.polygons.Length == 0)
                    throw new Exception("Seçilen ülkenin sınır verisi bulunamadı: " + countryId);
                var game = new Game(save, definition, cities, borders);
                if (game.CountryId != countryId || game.D.Count < cities.cities.Length || game.geo.Outlines == null || game.geo.Outlines.Length == 0)
                    throw new Exception("Ülke haritası oluşturulamadı: " + countryId);
                Debug.Log("RAILINE ülke haritası yüklendi: " + countryId + " / " + game.CountryName + " / " + game.D.Count + " şehir / " + game.geo.Outlines.Length + " sınır poligonu");
                return game;
            }
            catch (Exception ex)
            {
                Debug.LogError("RAILINE ülke yükleme hatası: " + ex.Message);
                return new Game(null);
            }
        }

        bool IsCountryUnlocked(string countryId)
        {
            if (string.IsNullOrEmpty(countryId) || (g != null && countryId == g.CountryId)) return true;
            var ids = PlayerPrefs.GetString("railine-unlocked-countries-v3", "")
                .Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries);
            return ids.Contains(countryId);
        }

        void OpenCountry(string countryId)
        {
            countryId = string.IsNullOrEmpty(countryId) ? "TR" : countryId.Trim().ToUpperInvariant();
            if (g == null) return;
            if (string.Equals(g.CountryId, countryId, StringComparison.OrdinalIgnoreCase))
            {
                inMenu = false;
                g.paused = false;
                return;
            }

            if (g.tu >= g.TS().Length) MarkTutorialCompleted();
            // Önce mevcut ülkenin yönetim verilerini ve ortak dünyayı güvenli biçimde kaydet.
            g.CaptureCountryRuntimeState();
            if (!SaveNow())
            {
                g.Toast(Localization.Get("status.save_failed"));
                return;
            }

            // Aynı Game örneğinin yalnızca aktif ülke bağlamını değiştir.
            // Dünya şehir indeksleri, raylar, trenler, yolcular, saat ve bakiye korunur.
            if (!g.SwitchCountryContext(countryId))
            {
                g.Toast("Ülke değiştirilemedi: ülke verileri geçersiz veya eksik.");
                return;
            }

            // Daha önce ziyaret edilmiş ülkenin yönetim verilerini geri yükle.
            // İlk ziyarette eski ülkenin istatistiklerini taşımak yerine temiz başlat.
            if (!g.RestoreCountryRuntimeState(countryId))
                g.InitializeCountryRuntimeState(countryId);

            profile.selectedCountry = countryId;
            saved = RailineProfileStore.GetCountry(profile, countryId);
            RailineProfileStore.Save(profile);
            ApplyTutorialCompletionPreference();
            g.paused = false;
            inMenu = false;
            outTri = null; seaTri = null; lastW = 0; tab = 1; scroll = Vector2.zero;
            EnsureMusic();
            if (music != null) music.Muted = g.muted != 0;
            ResetGameAudioCounters();
            g.Toast(Localization.Format("status.new_country", g.CountryName));
        }

        void UnlockCountryFromMap(string countryId)
        {
            if (IsCountryUnlocked(countryId)) { OpenCountry(countryId); return; }
            if (g == null) return;
            double countryUnlockPrice = CountryUnlockPricing.GetPrice(countryId);
            if (g.money < countryUnlockPrice)
            {
                g.Toast(Localization.Format("status.unlocked_country", Game.Fmt(countryUnlockPrice)));
                return;
            }
            g.money -= countryUnlockPrice;
            g.NeedSave = true;
            if (!SaveNow())
            {
                g.money += countryUnlockPrice;
                g.NeedSave = true;
                g.Toast(Localization.Get("status.save_failed"));
                return;
            }
            var ids = new HashSet<string>(PlayerPrefs.GetString("railine-unlocked-countries-v3", "")
                .Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries));
            ids.Add(countryId);
            worldUnlockedCountryIds.Add(countryId);
            PlayerPrefs.SetString("railine-unlocked-countries-v3", string.Join(",", ids.ToArray()));
            PlayerPrefs.Save();
            OpenCountry(countryId);
        }

        void StartNew(string countryId)
        {
            countryId = string.IsNullOrEmpty(countryId) ? "TR" : countryId.Trim().ToUpperInvariant();
            // Başlangıç ülkesi varsayılan para birimini belirler: Türkiye TL, diğer ülkeler EUR.
            Game.CurrencyCode = countryId == "TR" ? "TL" : "EUR";
            // Yeni kariyer, önceki kariyerin tüm ülke ilerlemesini sıfırlar.
            // Dil, tema ve para birimi gibi kullanıcı tercihleri korunur.
            if (profile == null) profile = new RailineProfile();
            RailineProfileStore.ResetCareer(profile, countryId);
            profile.language = menuLang;
            profile.darkMode = PlayerPrefs.GetInt("railine-dark", dark ? 1 : 0);
            profile.currency = Game.CurrencyCode;
            saved = null;
            // Her yeni kariyer eğitimle başlar. Önceki kariyerde eğitimin
            // tamamlanmış olması yeni kariyeri otomatik olarak atlatmamalı.
            PlayerPrefs.DeleteKey(TutorialCompletedPref);
            PlayerPrefs.Save();
            g = CreateCountryGame(null, countryId);
            g.tu = 0;
            ApplyTutorialCompletionPreference();
            profile.companyBalance = g.money;
            RailineProfileStore.Save(profile);
            outTri = null; seaTri = null; g.paused = false; inMenu = false; lastW = 0; tab = 1; scroll = Vector2.zero;
            EnsureMusic();
            if (music != null) music.Muted = false;
            ResetGameAudioCounters();
        }

        static string lastWorldSnapshotWarning = "";
        static float lastWorldSnapshotWarningAt = -99999f;

        void CaptureCurrentProfile(Game targetGame, out SaveData current)
        {
            if (profile == null) profile = RailineProfileStore.LoadOrMigrate();
            targetGame.CaptureCountryRuntimeState();
            profile.countryRuntimeStates = Game.ExportCountryRuntimeStates().ToList();
            current = targetGame.ToSave();
            RailineProfileStore.SetCountry(profile, targetGame.CountryId, current);

            // Dünya anlık görüntüsü yalnızca kurtarma kopyasıdır. Hatalı snapshot,
            // asıl ülke kaydının yazılmasını veya ülke geçişini hiçbir zaman engellememeli.
            try
            {
                RailineWorldSessionSave worldSnapshot = RailineWorldSnapshot.Capture(targetGame);
                RailineProfileStore.SetWorldSave(profile, new RailineWorldSave
                {
                    cityIds = worldSnapshot.cities.Select(city => city.cityId).ToArray(),
                    snapshot = worldSnapshot,
                    migrationComplete = false
                });
                lastWorldSnapshotWarning = "";
                lastWorldSnapshotWarningAt = -99999f;
            }
            catch (Exception ex)
            {
                // Eski snapshot'ı tutmak daha tehlikeli: açılışta güncel ülke kaydını
                // eski dünya durumuna geri alabilir. Başarısızlıkta snapshot'ı tamamen temizle.
                RailineProfileStore.ClearWorldSave(profile);
                string message = ex.GetType().Name + ": " + ex.Message;
                if (!string.Equals(message, lastWorldSnapshotWarning, StringComparison.Ordinal) ||
                    Time.unscaledTime - lastWorldSnapshotWarningAt >= 60f)
                {
                    Debug.LogWarning("RAILINE dünya kurtarma kaydı oluşturulamadı; ülke kaydı korunuyor. " + message);
                    lastWorldSnapshotWarning = message;
                    lastWorldSnapshotWarningAt = Time.unscaledTime;
                }
            }

            profile.selectedCountry = targetGame.CountryId;
            profile.companyBalance = targetGame.money;
            profile.language = menuLang;
            profile.darkMode = PlayerPrefs.GetInt("railine-dark", dark ? 1 : 0);
            profile.currency = Game.CurrencyCode;
            profile.unlockedCountries = PlayerPrefs.GetString("railine-unlocked-countries-v3", "")
                .Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries);
            if (!profile.unlockedCountries.Contains(targetGame.CountryId))
                profile.unlockedCountries = profile.unlockedCountries.Concat(new[] { targetGame.CountryId }).ToArray();
        }

        bool SaveNow()
        {
            Game targetGame = g;
            if (targetGame == null) return true;
            try
            {
                SaveData current;
                CaptureCurrentProfile(targetGame, out current);
                RailineProfileStore.Save(profile);
                saved = current;
                targetGame.NeedSave = false;
                saveRetryDelay = 1f;
                saveRetryAt = 0f;
                return true;
            }
            catch (Exception ex)
            {
                targetGame.NeedSave = true;
                saveRetryDelay = 1f;
                saveRetryAt = Time.unscaledTime + saveRetryDelay;
                Debug.LogWarning("RAILINE birleşik profil kaydı yazılamadı: " + ex.Message);
                return false;
            }
        }

        async void SaveNowAsync()
        {
            Game targetGame = g;
            if (targetGame == null || saveInProgress) return;

            saveInProgress = true;
            // Bu kayıt için o ana kadarki değişiklikler snapshot'a alındı.
            // Beklerken oluşan yeni NeedSave işareti Update tarafından korunur.
            targetGame.NeedSave = false;
            try
            {
                SaveData current;
                CaptureCurrentProfile(targetGame, out current);
                bool written = await RailineProfileStore.SaveAsync(profile);
                // Daha yeni bir senkron kayıt arka plan snapshot'ını geçersiz kılmış olabilir.
                if (written)
                {
                    if (g == targetGame) saved = current;
                    saveRetryDelay = 1f;
                    saveRetryAt = 0f;
                }
            }
            catch (Exception ex)
            {
                if (g == targetGame) targetGame.NeedSave = true;
                saveRetryAt = Time.unscaledTime + saveRetryDelay;
                saveRetryDelay = Mathf.Min(saveRetryDelay * 2f, 30f);
                Debug.LogWarning("RAILINE arka plan profili kaydedilemedi; yeniden deneme ertelendi: " + ex.Message);
            }
            finally
            {
                saveInProgress = false;
            }
        }

        void CycleCurrency()
        {
            Game.CurrencyCode = Game.CurrencyCode == "TL" ? "EUR" :
                                Game.CurrencyCode == "EUR" ? "USD" : "TL";
            SaveProfileSettings();
            if (g != null)
            {
                string label = Game.CurrencyCode == "TL" ? "Türk lirası" :
                               Game.CurrencyCode == "EUR" ? "Euro" : "ABD doları";
                g.Toast("Gösterim para birimi: " + label + " · 1 EUR/USD = 50 TL");
            }
        }

        void SetLanguage(string languageCode)
        {
            menuLang = languageCode;
            Localization.Initialize(menuLang);
            if (g != null) g.RefreshLocalizedProgress();
            PlayerPrefs.SetString("railine-menu-language-v1", menuLang);
            SaveProfileSettings();
        }

        void SaveProfileSettings()
        {
            try
            {
                if (profile == null) profile = RailineProfileStore.LoadOrMigrate();
                profile.language = menuLang;
                profile.darkMode = PlayerPrefs.GetInt("railine-dark", dark ? 1 : 0);
                profile.currency = Game.CurrencyCode;
                RailineProfileStore.Save(profile);
            }
            catch (Exception ex) { Debug.LogWarning("RAILINE profil ayarları kaydedilemedi: " + ex.Message); }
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
            if (!inMenu && !saveInProgress && Time.unscaledTime >= saveRetryAt && (g.NeedSave || sv > 15f)) { sv = 0; SaveNowAsync(); }
        }

        void SetGameSpeed(int speed)
        {
            if (g == null) return;
            g.speed = speed == 2 || speed == 4 || speed == 8 ? speed : 1;
            g.Toast(Localization.Format("status.speed", g.speed));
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
            // Dünya koordinatları bütün ülkeler için ortaktır. Haritayı (0,0)'a
            // sabitlemek yerine aktif ülkenin sınırlarının merkezine odaklan.
            // Böylece Almanya ile başlayan oyun Almanya'yı, Türkiye ile başlayan
            // oyun Türkiye'yi gösterir; başka ülkeye kaydırınca geometri değişmez.
            k = k0 = Math.Min(cw / (Data.MapW + 50), ch / (Data.MapH + 47));
            double minX = 0, maxX = Data.MapW, minY = 0, maxY = Data.MapH;
            if (g != null && g.geo != null && g.geo.Outlines != null && g.geo.Outlines.Length > 0)
            {
                minX = minY = double.PositiveInfinity;
                maxX = maxY = double.NegativeInfinity;
                foreach (var ring in g.geo.Outlines)
                {
                    if (ring == null) continue;
                    foreach (var point in ring)
                    {
                        minX = Math.Min(minX, point.X); maxX = Math.Max(maxX, point.X);
                        minY = Math.Min(minY, point.Y); maxY = Math.Max(maxY, point.Y);
                    }
                }
                if (double.IsInfinity(minX)) { minX = 0; maxX = Data.MapW; minY = 0; maxY = Data.MapH; }
            }
            double centerX = (minX + maxX) * .5;
            double centerY = (minY + maxY) * .5;
            ox = mapR.x + cw * .5 - centerX * k;
            oy = mapR.y + ch * .5 - centerY * k;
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
            // Zoom odağı imlecin bulunduğu coğrafi nokta olarak korunur.
            // En düşük zoom seviyesine gelince Fit() çağırmak kamerayı başlangıç
            // ülkesine geri ışınlıyordu; burada yalnızca ölçeği sınırla, konumu koru.
            double n = Math.Max(k0, Math.Min(k0 * 8, k * f));
            ox = x - (x - ox) * n / k;
            oy = y - (y - oy) * n / k;
            k = n;
        }

        // ---- Renk ----
        static readonly Dictionary<string, Color> cc = new Dictionary<string, Color>();
        public static Color C(string hex)
        {
            Color c; if (cc.TryGetValue(hex, out c)) return c;
            if (!ColorUtility.TryParseHtmlString(hex, out c)) c = Color.magenta; cc[hex] = c; return c;
        }
        static Color A(Color c, float a) { return new Color(c.r, c.g, c.b, a); }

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

            // Ülke kilidi düğmeleri kendi GUI tıklamalarını alabilsin; harita pan/tap bunları tüketmesin.
            if ((e.type == EventType.MouseDown || e.type == EventType.MouseUp ||
                 e.type == EventType.MouseDrag) && IsCountryBadgePointer(e.mousePosition))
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
            g.Toast(Localization.Get(demandHeatmap ? "status.heatmap_on" : "status.heatmap_off"));
        }

        void SetPause(bool v)
        {
            g.paused = v;
            g.Toast(Localization.Get(v ? "status.paused" : "status.resumed"));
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
            g.Toast(Localization.Get(v ? "status.rail_mode_on" : "status.rail_mode_off"));
        }

        int tapUnlock = -1; float tapUnlockT;
        void Tap(Vector2 pos)
        {
            var D = g.D; int bi = -1; float bd = 18 * MapScale;
            for (int i = 0; i < D.Count; i++)
            {
                if (!string.IsNullOrEmpty(D[i].countryId) && D[i].countryId != g.CountryId && !IsCountryUnlocked(D[i].countryId)) continue;
                float q = Mathf.Sqrt(Mathf.Pow(sx(D[i].X) - pos.x, 2) + Mathf.Pow(sy(D[i].Y) - pos.y, 2));
                if (q < bd) { bd = q; bi = i; }
            }

            // Near-city rail segments can lie inside the generous city hit circles.
            // Prefer the rail only when the pointer is clearly closer to its geometry
            // than to any city marker, leaving city-center clicks unchanged.
            if (!dm)
            {
                epc.Clear();
                int nearestEdge = -1;
                float nearestRailDistance = Mathf.Clamp(18f * MapScale, 14f, 30f);
                for (int edgeIndex = 0; edgeIndex < g.E.Count; edgeIndex++)
                {
                    var points = EPoly(edgeIndex).p;
                    for (int pointIndex = 1; pointIndex < points.Length; pointIndex++)
                    {
                        float ax = points[pointIndex - 1].x, ay = points[pointIndex - 1].y;
                        float dx = points[pointIndex].x - ax, dy = points[pointIndex].y - ay;
                        float t = Mathf.Clamp01(((pos.x - ax) * dx + (pos.y - ay) * dy) /
                                                (dx * dx + dy * dy + 1e-9f));
                        float distance = Mathf.Sqrt(Mathf.Pow(ax + t * dx - pos.x, 2) +
                                                    Mathf.Pow(ay + t * dy - pos.y, 2));
                        if (distance < nearestRailDistance)
                        {
                            nearestRailDistance = distance;
                            nearestEdge = edgeIndex;
                        }
                    }
                }

                if (nearestEdge >= 0 && (bi < 0 || nearestRailDistance + 8f < bd))
                {
                    g.selT = -1;
                    g.selE = nearestEdge;
                    tab = 2;
                    return;
                }
            }

            if (bi < 0)
            {
                // Boş alana değil, komşu ülke silüetine tıklandıysa o ülkeyi görünümün merkezine al.
                if (!dm && g.WorldMap != null)
                {
                    foreach (var ring in g.WorldMap)
                    {
                        if (ring == null || ring.points == null || ring.points.Length < 3) continue;
                        var polygon = ScreenPoly(ring.points);
                        if (!CursorInsidePolygon(pos, polygon)) continue;
                        float cx = sx(ring.points.Average(p => p.X)), cy = sy(ring.points.Average(p => p.Y));
                        ox += mapR.center.x - cx;
                        oy += mapR.center.y - cy;
                        g.Toast(ring.countryName + " haritası");
                        return;
                    }
                }
                if (dm) return;
                epc.Clear(); int be = -1;
                // Ray çizgileri ince görünse de seçimi kolaylaştırmak için ekran ölçeğine
                // uyumlu geniş bir tıklama alanı kullan.
                float bq = Mathf.Clamp(18f * MapScale, 14f, 30f);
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
            if (!string.IsNullOrEmpty(D[ci].countryId) && D[ci].countryId != g.CountryId && !IsCountryUnlocked(D[ci].countryId))
            {
                g.Toast(D[ci].countryId + " kilitli ülke. Önce haritadaki kilidi açmalısın.");
                return;
            }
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
            string message = Localization.TranslateLegacy(g.D[sel].n + " → ikinci şehri seç");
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
                // Menü açıkken Esc, alt ekranlarda Geri; ana menüde Devam Et gibi çalışır.
                var menuEvent = Event.current;
                if (menuEvent != null && menuEvent.type == EventType.KeyDown &&
                    menuEvent.keyCode == KeyCode.Escape)
                {
                    if (choosingCountry)
                    {
                        choosingCountry = false;
                        selectedCountryId = "";
                        countryScroll = Vector2.zero;
                    }
                    else if (inSettings || inControls)
                    {
                        inSettings = false;
                        inControls = false;
                        controlsScroll = Vector2.zero;
                    }
                    else if (saved != null || gameStarted)
                    {
                        inMenu = false;
                        inSettings = false;
                        inControls = false;
                        g.paused = false;
                        gameStarted = true;
                        lastW = 0;
                    }
                    PlayUiSfx();
                    menuEvent.Use();
                }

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
                GlBegin();
                try { DrawMapShapes(t); }
                finally { if (glMatrixPushed || glPrimitiveBegun) GlEnd(); }
                DrawMapLabels(t);
                DrawInternationalRailLabels();
            }
            DrawWorldCountryLocks();
            DrawMapMasks();
            DrawHud(); DrawMapOverlays();
            DrawPanel(panelR);
            DrawToast();
            DrawRayHint();
            RunPending();
        }
    }
}