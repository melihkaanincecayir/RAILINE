// RAILINE çekirdek oyun mantığı (HTML prototipinin C# karşılığı). Unity'ye bağımlı değildir.
using System;
using System.Collections.Generic;
using System.Linq;

namespace Railine
{
    public sealed class WorldMapRing
    {
        public string countryId;
        public string countryName;
        public P2[] points;
    }
    public sealed class WorldMapCity
    {
        public string countryId;
        public string countryName;
        public string cityName;
        public P2 point;
        public double population;
        public bool hub;
    }

    public partial class Game
    {
        // ---- Sabitler ----
        // Prototipin özgün 1x zaman katsayısı: 0.4.
        // Önceki 0.1 ayarına göre oyun saati dört kat hızlanır.
        public const double SC = .4;
        public static readonly double FM = (2.0 / 3) / SC;
        public static readonly double FARE = .01232 * FM; // Additional 10% fare increase over the previous economy adjustment.
        public static readonly double GMS = SC * 60;

        public static readonly TInfo[] TT = new TInfo[]
        {
            new TInfo{n="Buharlı",cap=20,sp=50,cost=300,ox=.3,col="#ff6b4a"},
            new TInfo{n="Dizel",cap=45,sp=80,cost=2500,ox=.55,col="#ffb020"},
            new TInfo{n="Elektrikli",cap=90,sp=120,cost=12000,ox=.7,col="#3b82f6"},
            new TInfo{n="Hızlı Tren",cap=160,sp=250,cost=60000,ox=1,col="#10b981"},
            new TInfo{n="Maglev",cap=300,sp=400,cost=250000,ox=1.8,col="#c77dff"}
        };
        public static readonly TInfo[] FR;
        public static readonly TInfo[] TLOCO = new TInfo[]
        {
            new TInfo{n="Buharlı",sp=50,ox=.45,col="#e11d48",cost=.8},
            new TInfo{n="Dizel",sp=80,ox=.7,col="#e11d48",cost=1},
            new TInfo{n="Elektrikli",sp=120,ox=.8,col="#be185d",cost=1.8}
        };
        public class CfgDef { public string n; public int S, Z, c; }
        public static readonly CfgDef[] TCFG = new CfgDef[]
        {
            new CfgDef{n="Koltuklu",S=30,Z=0,c=800},
            new CfgDef{n="Yataklı",S=0,Z=20,c=1500},
            new CfgDef{n="Yataklı + Koltuklu",S=30,Z=20,c=2200}
        };
        public static readonly string[] RCn = { "Otomatik", "Gri", "Beyaz", "Sarı", "Turuncu", "Yeşil", "Mavi" };
        public static readonly string[] RCc = { null, "#8b97a4", "#ffffff", "#f5c518", "#ff8a1f", "#22c55e", "#3b82f6" };
        public static readonly int[] RQT = { 0, 0, 1, 2, 3 };
        public static readonly string[] RQN = { "Normal hat", "Elektrikli (elektrifikasyonlu) hat", "Hızlı tren hattı", "Maglev hattı" };
        public static readonly string[] BTN = { "normal hat", "hızlı tren hattı", "maglev hattı" };
        public static readonly string[] KN = { "Anahat", "Yüksek hızlı", "Maglev" };
        public static readonly string[] KC = { "#8b97a4", "#e5484d", "#a855f7" };
        public static readonly string[] RND = { "grev", "sinyal", "heyelan", "ariza", "elektrik", "sicak", "festival" };
        public static readonly string[] MON = "Ocak,Şubat,Mart,Nisan,Mayıs,Haziran,Temmuz,Ağustos,Eylül,Ekim,Kasım,Aralık".Split(',');
        public static readonly int[] DEF = { 360, 480, 600, 720, 840, 960, 1080, 1200, 1320 };

        static Game()
        {
            FR = Data.FreightTypes.Select(f => new TInfo { n = f.n, cap = f.cap, sp = f.sp, cost = f.cost, ox = f.ox, col = f.col }).ToArray();
        }

        // Ülke JSON dosyaları bir kez ayrıştırılır; ülke değişimlerinde yeniden parse edilmez.
        static CountryCatalogFile cachedCountryCatalog;
        static CountryBordersFile cachedCountryBorders;
        static readonly Dictionary<string, CountryCityFile> cachedCountryCities =
            new Dictionary<string, CountryCityFile>(StringComparer.OrdinalIgnoreCase);

        public static CountryCatalogFile GetCountryCatalogData()
        {
            if (cachedCountryCatalog != null) return cachedCountryCatalog;
            var asset = UnityEngine.Resources.Load<UnityEngine.TextAsset>("Data/Countries");
            if (asset == null) return null;
            cachedCountryCatalog = UnityEngine.JsonUtility.FromJson<CountryCatalogFile>(asset.text);
            return cachedCountryCatalog;
        }

        public static CountryBordersFile GetCountryBordersData()
        {
            if (cachedCountryBorders != null) return cachedCountryBorders;
            var asset = UnityEngine.Resources.Load<UnityEngine.TextAsset>("Data/CountryBorders");
            if (asset == null) return null;
            cachedCountryBorders = UnityEngine.JsonUtility.FromJson<CountryBordersFile>(asset.text);
            return cachedCountryBorders;
        }

        public static CountryCityFile GetCountryCitiesData(string countryId, string cityDataPath = null)
        {
            if (string.IsNullOrEmpty(countryId)) return null;
            string resourcePath = string.IsNullOrEmpty(cityDataPath)
                ? "Data/Countries/" + countryId.Trim().ToUpperInvariant()
                : "Data/" + cityDataPath.Replace("\\", "/").Replace(".json", "");
            CountryCityFile cached;
            if (cachedCountryCities.TryGetValue(resourcePath, out cached)) return cached;
            var asset = UnityEngine.Resources.Load<UnityEngine.TextAsset>(resourcePath);
            if (asset == null) return null;
            cached = UnityEngine.JsonUtility.FromJson<CountryCityFile>(asset.text);
            if (cached != null) cachedCountryCities[resourcePath] = cached;
            return cached;
        }

        static bool worldMapDataReady;
        static readonly List<WorldMapRing> cachedWorldMapRings = new List<WorldMapRing>();
        static readonly List<WorldMapCity> cachedWorldMapCities = new List<WorldMapCity>();
        static readonly Dictionary<string, List<WorldMapCity>> cachedWorldCitiesByCountry =
            new Dictionary<string, List<WorldMapCity>>(StringComparer.OrdinalIgnoreCase);

        static void EnsureWorldMapDataCache(Func<double, double, P2> project)
        {
            if (worldMapDataReady) return;
            var catalog = GetCountryCatalogData();
            var borders = GetCountryBordersData();
            if (catalog == null || catalog.countries == null || borders == null || borders.countries == null)
                throw new InvalidOperationException("Dünya haritası ülke verileri yüklenemedi.");

            cachedWorldMapRings.Clear();
            cachedWorldMapCities.Clear();
            cachedWorldCitiesByCountry.Clear();
            var borderByCountry = new Dictionary<string, CountryBorderDefinition>(StringComparer.OrdinalIgnoreCase);
            foreach (var border in borders.countries)
                if (border != null && !string.IsNullOrEmpty(border.countryId))
                    borderByCountry[border.countryId] = border;

            foreach (var definition in catalog.countries)
            {
                if (definition == null || string.IsNullOrEmpty(definition.id)) continue;
                CountryBorderDefinition border;
                if (borderByCountry.TryGetValue(definition.id, out border) && border.polygons != null)
                {
                    foreach (var polygon in border.polygons)
                    {
                        if (polygon == null || polygon.points == null || polygon.points.Length < 8) continue;
                        var points = new P2[polygon.points.Length / 2];
                        for (int i = 0; i < points.Length; i++)
                            points[i] = project(polygon.points[i * 2], polygon.points[i * 2 + 1]);
                        cachedWorldMapRings.Add(new WorldMapRing
                        {
                            countryId = definition.id, countryName = definition.name, points = points
                        });
                    }
                }

                if (!definition.playable || string.IsNullOrEmpty(definition.cityDataPath)) continue;
                var cityFile = GetCountryCitiesData(definition.id, definition.cityDataPath);
                if (cityFile == null || cityFile.cities == null) continue;
                List<WorldMapCity> countryCities = new List<WorldMapCity>(cityFile.cities.Length);
                foreach (var city in cityFile.cities)
                {
                    P2 point = project(city.longitude, city.latitude);
                    var worldCity = new WorldMapCity
                    {
                        countryId = definition.id,
                        countryName = definition.name,
                        cityName = city.name,
                        point = point,
                        population = city.population,
                        hub = city.hub || CountryRailHubs.Contains(definition.id, city.name)
                    };
                    countryCities.Add(worldCity);
                    cachedWorldMapCities.Add(worldCity);
                }
                cachedWorldCitiesByCountry[definition.id] = countryCities;
            }
            worldMapDataReady = true;
        }

        // ---- Durum ----
        public List<City> D = new List<City>();
        public double[] POP;
        public int[] S0;
        public City AK;
        public double[] cost;
        public List<Edge> E = new List<Edge>();
        public SortedDictionary<int, int>[] eid;
        public SortedDictionary<int, List<int>>[] eidT;
        public int[] lv, plat;
        public double[] w;
        public double[][] wq, stk;
        public double[][] ND;
        public double[] WTs; public double[][] WTw;
        public List<Train> trains = new List<Train>();
        public Stats ST = new Stats();
        static readonly Dictionary<string, RailineCountryRuntimeState> countryRuntimeStates =
            new Dictionary<string, RailineCountryRuntimeState>(StringComparer.OrdinalIgnoreCase);
        public HashSet<string> AU = new HashSet<string>();
        public List<Quest> QS = new List<Quest>();
        public List<Ev> EV = new List<Ev>();
        public List<Req> REQ = new List<Req>();
        public List<double[]> hist = new List<double[]>();
        public List<Floater> fl = new List<Floater>();
        public double money, delivered, gT, ftons, tourists;
        public int tu, muted;
        public bool paused = true;
        public int speed = 1, bt, rcIdx;
        public double Now;                  // gerçek zaman (sn), görünüm tarafından her karede yazılır
        public string ToastText = ""; public double ToastUntil;
        public string cfm; double cfmUntil;
        public bool NeedSave;
        public PForm F = new PForm(); public TForm TF = new TForm(); public FForm FF = new FForm(); public RForm RB = new RForm();
        public HashSet<int> PORT, TOUR, EAST;
        public CargoDef[] CG; public int[][] CGfi, CGti;
        public Geo geo;
        public TouristDef[] TouristRoutes = Data.Tourist;
        public string CountryId = "TR";
        public string CountryName = "Türkiye";
        public P2[][] CountryOutline = new P2[0][];
        public List<WorldMapRing> WorldMap = new List<WorldMapRing>();
        public List<WorldMapCity> WorldMapCities = new List<WorldMapCity>();
        public Random rng = new Random();
        int rid, lastDay = -1, ckc; double costAcc;

        // D, bir dünya oturumu boyunca tek kez kurulur ve ülke değişimlerinde
        // yeniden sıralanmaz. Tüm kalıcı referanslar bu sabit indeks tablosundan çözülür.
        readonly Dictionary<string, int> worldCityIndexById =
            new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);

        void BuildWorldCityIndex()
        {
            worldCityIndexById.Clear();
            for (int i = 0; i < D.Count; i++)
            {
                string cityId = WorldCityId.FromRuntimeCity(D[i]);
                if (worldCityIndexById.ContainsKey(cityId))
                    throw new InvalidOperationException("Dünya şehir kimliği yineleniyor: " + cityId);
                worldCityIndexById.Add(cityId, i);
            }
        }

        public bool TryGetWorldCityIndex(string cityId, out int index)
        {
            index = -1;
            return !string.IsNullOrWhiteSpace(cityId) &&
                   worldCityIndexById.TryGetValue(cityId, out index);
        }

        public int GetWorldCityIndex(string cityId)
        {
            int index;
            if (!TryGetWorldCityIndex(cityId, out index))
                throw new KeyNotFoundException("Dünya şehri bulunamadı: " + cityId);
            return index;
        }

        // Aktif ülkenin yönetim bağlamını değiştirir; dünya şehirleri, raylar,
        // trenler, yolcu kuyrukları, saat ve ortak bakiye aynı Game örneğinde kalır.
        public bool SwitchCountryContext(string countryId, bool resetUiState = true)
        {
            if (string.IsNullOrWhiteSpace(countryId)) return false;
            countryId = countryId.Trim().ToUpperInvariant();
            if (string.Equals(CountryId, countryId, StringComparison.OrdinalIgnoreCase)) return true;

            var catalog = GetCountryCatalogData();
            var definition = CountryCatalog.Find(catalog, countryId);
            if (definition == null || !definition.playable) return false;

            CountryCityFile cityFile = GetCountryCitiesData(countryId, definition.cityDataPath);
            if (cityFile == null || cityFile.cities == null || cityFile.cities.Length == 0) return false;
            if (!string.Equals(cityFile.countryId, countryId, StringComparison.OrdinalIgnoreCase)) return false;

            var borderCatalog = GetCountryBordersData();
            var border = borderCatalog != null && borderCatalog.countries != null
                ? borderCatalog.countries.FirstOrDefault(x => x != null &&
                    string.Equals(x.countryId, countryId, StringComparison.OrdinalIgnoreCase))
                : null;
            if (border == null || border.polygons == null || border.polygons.Length == 0) return false;

            var starts = cityFile.cities.Where(x => x != null && x.startingCity)
                .Select(x => WorldCityId.Create(countryId, x.name))
                .Where(worldCityIndexById.ContainsKey)
                .Select(x => worldCityIndexById[x]).ToArray();
            int capital = -1;
            if (!string.IsNullOrWhiteSpace(definition.capital))
                TryGetWorldCityIndex(WorldCityId.Create(countryId, definition.capital), out capital);
            if (capital < 0)
            {
                var countryIndices = Enumerable.Range(0, D.Count)
                    .Where(i => string.Equals(D[i].countryId, countryId, StringComparison.OrdinalIgnoreCase)).ToArray();
                if (countryIndices.Length == 0) return false;
                capital = countryIndices.OrderByDescending(i => POP[i]).First();
            }

            // Türkiye keeps its original Ankara–Eskişehir start. In other countries,
            // begin with the capital and the geographically nearest available city.
            if (string.Equals(countryId, "TR", StringComparison.OrdinalIgnoreCase))
            {
                starts = Data.StartCities
                    .Select(name => WorldCityId.Create(countryId, name))
                    .Where(worldCityIndexById.ContainsKey)
                    .Select(id => worldCityIndexById[id]).ToArray();
                if (starts.Length == 0) starts = new[] { capital };
            }
            else
            {
                var countryIndices = Enumerable.Range(0, D.Count)
                    .Where(i => string.Equals(D[i].countryId, countryId, StringComparison.OrdinalIgnoreCase) && i != capital)
                    .ToArray();
                int nearest = countryIndices
                    .OrderBy(i =>
                    {
                        double meanLat = (D[i].Y + D[capital].Y) * 0.5 * Math.PI / 180.0;
                        double dx = (D[i].X - D[capital].X) * Math.Cos(meanLat);
                        double dy = D[i].Y - D[capital].Y;
                        return dx * dx + dy * dy;
                    })
                    .DefaultIfEmpty(-1).First();
                starts = nearest >= 0 ? new[] { capital, nearest } : new[] { capital };
            }

            Func<double, double, P2> project = (lon, lat) =>
                new P2((lon - Data.Lon0) * Data.Kx, (Data.Lat0 - lat) * Data.Ky);
            var outline = border.polygons
                .Where(p => p != null && p.points != null && p.points.Length >= 8)
                .Select(p => Enumerable.Range(0, p.points.Length / 2)
                    .Select(i => project(p.points[i * 2], p.points[i * 2 + 1])).ToArray())
                .ToArray();
            if (outline.Length == 0) return false;

            CargoDef[] cargo;
            TouristDef[] touristRoutes;
            HashSet<int> ports = new HashSet<int>();
            HashSet<int> tour = new HashSet<int>();
            HashSet<int> east = new HashSet<int>();
            if (countryId == "TR")
            {
                cargo = Data.Cargo;
                touristRoutes = Data.Tourist;
                ports = new HashSet<int>(Data.Ports.Select(Ix).Where(i => i >= 0));
                tour = new HashSet<int>(Data.SeasonTour.Select(Ix).Where(i => i >= 0));
                east = new HashSet<int>(Data.SeasonEast.Select(Ix).Where(i => i >= 0));
            }
            else
            {
                var defs = cityFile.cities;
                cargo = new[]
                {
                    new CargoDef { n = "Hammadde", col = "#b7793e", rate = .004,
                        from = defs.Take(Math.Max(1, defs.Length / 2)).Select(x => x.name).ToArray(),
                        to = defs.Skip(Math.Max(1, defs.Length / 2)).Select(x => x.name).DefaultIfEmpty(defs[defs.Length - 1].name).ToArray() },
                    new CargoDef { n = "Tarım Ürünleri", col = "#d4a017", rate = .005,
                        from = defs.OrderByDescending(x => x.population).Take(Math.Max(1, defs.Length / 3)).Select(x => x.name).ToArray(),
                        to = defs.Select(x => x.name).ToArray() },
                    new CargoDef { n = "Sanayi Yükü", col = "#2563eb", rate = .008,
                        from = defs.Select(x => x.name).ToArray(),
                        to = defs.OrderByDescending(x => x.population).Take(Math.Max(1, defs.Length / 2)).Select(x => x.name).ToArray() }
                };
                touristRoutes = defs.Length >= 2
                    ? new[] { new TouristDef { n = definition.name + " Keşif Ekspresi",
                        desc = definition.name + " şehirleri arasında turistik sefer.",
                        stops = defs.Take(Math.Min(5, defs.Length)).Select(x => x.name).ToArray() } }
                    : new TouristDef[0];
            }

            CountryId = countryId;
            CountryName = definition.name;
            S0 = starts;
            AK = D[S0[0]];
            CG = cargo;
            PORT = ports;
            TOUR = tour;
            EAST = east;
            TouristRoutes = touristRoutes;
            CGfi = CG.Select(x => x.from.Select(name =>
                TryGetWorldCityIndex(WorldCityId.Create(countryId, name), out var index) ? index : -1)
                .Where(index => index >= 0).ToArray()).ToArray();
            CGti = CG.Select(x => x.to.Select(name =>
                TryGetWorldCityIndex(WorldCityId.Create(countryId, name), out var index) ? index : -1)
                .Where(index => index >= 0).ToArray()).ToArray();

            CountryOutline = outline;
            WorldMap.Clear();
            foreach (var ring in cachedWorldMapRings)
                if (!string.Equals(ring.countryId, countryId, StringComparison.OrdinalIgnoreCase))
                    WorldMap.Add(ring);
            WorldMapCities.Clear();
            foreach (var city in cachedWorldMapCities)
                if (!string.Equals(city.countryId, countryId, StringComparison.OrdinalIgnoreCase))
                    WorldMapCities.Add(city);

            if (geo != null) geo.SetCountryOutlines(CountryOutline);

            if (resetUiState)
            {
                // Kullanıcı tarafından başlatılan ülke geçişlerinde form varsayılanlarını
                // yeni ülkenin başlangıç şehirlerine taşı. Arka plan geçişleri UI durumuna dokunmaz.
                F.a = -1; F.b = -1; F.edit = -1; F.on = null;
                TF.a = S0[0]; TF.b = S0[S0.Length - 1]; TF.edit = -1; TF.on = null;
                FF.home = S0[0]; FF.req = -1; FF.tr = -1;
                RB.a = S0[S0.Length - 1]; RB.b = S0[0];
                selE = -1; selT = -1;
            }
            return true;
        }

        public int Ix(string n) { return D.FindIndex(d => d.n == n); }
        public static double JsRound(double x) { return Math.Floor(x + 0.5); }
        public static double Nice(double x) { double m = Math.Pow(10, Math.Max(0, Math.Floor(Math.Log10(x)) - 1)); return JsRound(x / m) * m; }
        // Oyun ekonomisi dahili olarak TL bazında kalır. Seçim yalnızca gösterimi dönüştürür.
        public static string CurrencyCode = "TL";
        public static string Fmt(double n)
        {
            double shown = (CurrencyCode == "EUR" || CurrencyCode == "USD") ? n / 50.0 : n;
            string amount = Grp(Math.Floor(Math.Abs(shown)));
            if (shown < 0) amount = "-" + amount;
            string symbol = CurrencyCode == "EUR" ? "EUR " : CurrencyCode == "USD" ? "USD " : "TL ";
            return symbol + amount;
        }
        public static string Grp(double n)
        {
            bool neg = n < 0; string d = ((long)Math.Abs(n)).ToString(); var sb = new System.Text.StringBuilder();
            for (int i = 0; i < d.Length; i++) { if (i > 0 && (d.Length - i) % 3 == 0) sb.Append('.'); sb.Append(d[i]); }
            return (neg ? "-" : "") + sb;
        }
        public static string Pad(int n) { return n.ToString().PadLeft(2, '0'); }
        public static string FmtT(int m) { return Pad(m / 60) + ":" + Pad(m % 60); }
        public static string FmtDur(double m)
        {
            m = Math.Max(0, JsRound(m)); int mi = (int)m;
            bool en = Localization.CurrentLanguage == "en";
            if (mi < 60) return mi + (en ? " min" : " dk");
            int h = mi / 60;
            if (h < 24) return h + (en ? " hr" : " sa") + (mi % 60 != 0 ? " " + mi % 60 + (en ? " min" : " dk") : "");
            int days = h / 24;
            return days + (en ? (days == 1 ? " day" : " days") : " gün") +
                (h % 24 != 0 ? " " + h % 24 + (en ? " hr" : " sa") : "");
        }
        public static double Hy(City a, City b) { return Math.Sqrt((a.X - b.X) * (a.X - b.X) + (a.Y - b.Y) * (a.Y - b.Y)); }
        public static string Ek(int a, int b) { return Math.Min(a, b) + "_" + Math.Max(a, b); }

        public double Gm() { return gT * GMS + 360; }
        public DateTime Gdt() { return new DateTime(2000, 3, 1, 0, 0, 0, DateTimeKind.Utc).AddMinutes(Gm()); }
        public int Month0 { get { return Gdt().Month - 1; } }
        public string ClockStr()
        {
            var d = Gdt(); int mo = d.Month - 1;
            string ic = mo >= 11 || mo <= 1 ? "❄" : mo <= 4 ? "✿" : mo <= 7 ? "☀" : "❋";
            return ic + " " + Pad(d.Hour) + ":" + Pad(d.Minute) + " · " + d.Day + " " + Localization.TranslateLegacy(MON[mo]) + " " + d.Year;
        }

        public double Pf(int i) { return .35 + .5 * Math.Sqrt(POP[i] / 1000); }
        public int Cap(int i) { return (int)JsRound((D[i].h ? 1.5 : 1) * 60 * Math.Pow(lv[i], 2) * Pf(i)); }
        public double Spawn(int i) { return (D[i].h ? 1.5 : 1) * 1.2 * Math.Pow(lv[i], 1.5) * Pf(i); }
        public static double Upc(int l) { return Nice(120 * Math.Pow(2.1, l - 1)); }
        public int CapAt(int i, int l) { return (int)JsRound((D[i].h ? 1.5 : 1) * 60 * l * l * Pf(i)); }
        public double SpawnAt(int i, int l) { return (D[i].h ? 1.5 : 1) * 1.2 * Math.Pow(l, 1.5) * Pf(i); }
        public double Pcost(int i) { return Nice(300 * Math.Pow(1.8, plat[i] - 1)); }
        public int Owned(int ty) { return trains.Count(t => t.kind == 'p' && t.ty == ty); }
        public double Price(int ty) { return Nice(TT[ty].cost * Math.Pow(1.15, trains.Count(t => t.ty == ty && t.kind == 'p'))); }
        // JS'te owned() tüm trenleri sayıyordu (kind ayırt etmeden): birebir davranış için:
        public int OwnedJs(int ty) { return trains.Count(t => t.ty == ty); }
        public double PriceJs(int ty) { return Nice(TT[ty].cost * Math.Pow(1.15, OwnedJs(ty))); }
        bool CanPurchasePassengerTier(int ty)
        {
            return PassengerTierRules.CanPurchase(ty, trains.Where(t => t.kind == 'p').Select(t => t.ty));
        }
        public bool IsPassengerTierAvailable(int ty) { return CanPurchasePassengerTier(ty); }
        public int NextRequiredPassengerTier(int ty)
        {
            return PassengerTierRules.NextRequiredTier(ty, trains.Where(t => t.kind == 'p').Select(t => t.ty));
        }
        bool RequirePassengerTier(int ty)
        {
            if (CanPurchasePassengerTier(ty)) return true;
            int required = NextRequiredPassengerTier(ty);
            string tierName = required >= 0 && required < TT.Length ? TT[required].n : "";
            Toast(Localization.Format("game.tier_required", tierName));
            return false;
        }
        public TInfo TY(Train t) { return t.kind == 'f' ? FR[t.ty] : t.kind == 't' ? t.spec : TT[t.ty]; }

        // ---- Başlatma ----
        public Game(SaveData sv) : this(sv, null, null, null) { }

        public Game(SaveData sv, CountryDefinition country, CountryCityFile countryCities) : this(sv, country, countryCities, null) { }

        public Game(SaveData sv, CountryDefinition country, CountryCityFile countryCities, CountryBorderDefinition countryBorders)
        {
            Func<double, double, P2> mapProject = null;
            bool useCountry = country != null && countryCities != null && countryCities.cities != null && countryCities.cities.Length > 0 && country.id != "TR";
            CountryId = useCountry ? country.id : "TR";
            CountryName = useCountry ? country.name : "Türkiye";
            if (useCountry)
            {
                var defs = countryCities.cities;
                // Tüm ülkeler tek dünya koordinat sistemini kullanır. Ülke değiştirildiğinde
                // projeksiyon değişmediği için mevcut raylar ve şehir konumları aynı haritada kalır.
                mapProject = (lon, lat) => new P2((lon - Data.Lon0) * Data.Kx, (Data.Lat0 - lat) * Data.Ky);
                CountryOutline = countryBorders != null && countryBorders.polygons != null
                    ? countryBorders.polygons.Where(p => p != null && p.points != null && p.points.Length >= 8)
                        .Select(p => Enumerable.Range(0, p.points.Length / 2)
                            .Select(i => mapProject(p.points[i * 2], p.points[i * 2 + 1])).ToArray()).ToArray()
                    : new P2[0][];
                foreach (var city in defs)
                {
                    var point = mapProject(city.longitude, city.latitude);
                    D.Add(new City { n = city.name, countryId = CountryId, X = point.X, Y = point.Y, h = city.hub || CountryRailHubs.Contains(CountryId, city.name) });
                }
                POP = defs.Select(x => x.population >= 100000 ? x.population / 1000.0 : Math.Max(1, x.population)).ToArray();
                var starts = defs.Select((x, i) => new { x, i }).Where(x => x.x.startingCity).Select(x => x.i).ToArray();
                if (starts.Length == 0)
                {
                    int capital = defs.ToList().FindIndex(x => string.Equals(x.name, country.capital, StringComparison.OrdinalIgnoreCase));
                    starts = new[] { capital >= 0 ? capital : Array.IndexOf(POP, POP.Max()) };
                }
                S0 = starts;
                AK = D[S0[0]];
                CG = new[]
                {
                    new CargoDef { n = "Hammadde", col = "#b7793e", rate = .004, from = defs.Take(Math.Max(1, defs.Length / 2)).Select(x => x.name).ToArray(), to = defs.Skip(Math.Max(1, defs.Length / 2)).Select(x => x.name).DefaultIfEmpty(defs[defs.Length - 1].name).ToArray() },
                    new CargoDef { n = "Tarım Ürünleri", col = "#d4a017", rate = .005, from = defs.OrderByDescending(x => x.population).Take(Math.Max(1, defs.Length / 3)).Select(x => x.name).ToArray(), to = defs.Select(x => x.name).ToArray() },
                    new CargoDef { n = "Sanayi Yükü", col = "#2563eb", rate = .008, from = defs.Select(x => x.name).ToArray(), to = defs.OrderByDescending(x => x.population).Take(Math.Max(1, defs.Length / 2)).Select(x => x.name).ToArray() }
                };
                PORT = new HashSet<int>(); TOUR = new HashSet<int>(); EAST = new HashSet<int>();
                TouristRoutes = defs.Length >= 2 ? new[] { new TouristDef { n = country.name + " Keşif Ekspresi", desc = country.name + " şehirleri arasında turistik sefer.", stops = defs.Take(Math.Min(5, defs.Length)).Select(x => x.name).ToArray() } } : new TouristDef[0];
            }
            else
            {
                foreach (var s in Data.Cities.Split('|'))
                {
                    var a = s.Split(',');
                    double lon = double.Parse(a[1], System.Globalization.CultureInfo.InvariantCulture), lat = double.Parse(a[2], System.Globalization.CultureInfo.InvariantCulture);
                    double x = (lon - Data.Lon0) * Data.Kx;
                    double y = (Data.Lat0 - lat) * Data.Ky;
                    D.Add(new City { n = a[0], countryId = "TR", X = x, Y = y });
                }
                mapProject = (lon, lat) => new P2((lon - Data.Lon0) * Data.Kx, (Data.Lat0 - lat) * Data.Ky);
                POP = Data.Pop.Split(',').Select(x => double.Parse(x, System.Globalization.CultureInfo.InvariantCulture)).ToArray();
                var hubs = new HashSet<string>(Data.Hubs);
                foreach (var d in D) d.h = hubs.Contains(d.n) || CountryRailHubs.Contains("TR", d.n);
                S0 = Data.StartCities.Select(Ix).ToArray();
                AK = D[Ix(Data.StartRef)];
                CG = Data.Cargo;
                TouristRoutes = Data.Tourist;
                PORT = new HashSet<int>(Data.Ports.Select(Ix)); TOUR = new HashSet<int>(Data.SeasonTour.Select(Ix)); EAST = new HashSet<int>(Data.SeasonEast.Select(Ix));
            }
            // Ülke sınırları ve şehir koordinatları tüm oyun oturumu boyunca
            // bir kez projekte edilir. Yeni ülke açılışında yalnızca hazır referanslar
            // seçilir; 2.2 MB sınır JSON'u tekrar ayrıştırılmaz.
            try
            {
                EnsureWorldMapDataCache(mapProject);
                foreach (var ring in cachedWorldMapRings)
                    if (ring.countryId != CountryId) WorldMap.Add(ring);
                foreach (var city in cachedWorldMapCities)
                    if (city.countryId != CountryId) WorldMapCities.Add(city);

                var pop = POP.ToList();
                foreach (var definition in GetCountryCatalogData().countries
                    .Where(x => x != null && x.id != CountryId && x.playable && !string.IsNullOrEmpty(x.cityDataPath))
                    .OrderBy(x => x.id, StringComparer.Ordinal))
                {
                    List<WorldMapCity> cities;
                    if (!cachedWorldCitiesByCountry.TryGetValue(definition.id, out cities)) continue;
                    foreach (var city in cities)
                    {
                        D.Add(new City
                        {
                            n = city.cityName + " (" + definition.id + ")",
                            countryId = definition.id,
                            X = city.point.X,
                            Y = city.point.Y,
                            h = city.hub
                        });
                        pop.Add(city.population >= 100000 ? city.population / 1000.0 : Math.Max(1, city.population));
                    }
                }
                POP = pop.ToArray();
            }
            catch (Exception ex) { UnityEngine.Debug.LogWarning("RAILINE dünya harita verisi yüklenemedi: " + ex.Message); }

            var activeRings = WorldMap.Where(p => p.countryId == CountryId).Select(p => p.points).ToArray();
            if (activeRings.Length > 0) CountryOutline = activeRings;

            // Şehir dizisi bu noktadan sonra dünya oturumu boyunca sabittir.
            // Ülke değişimi D listesini veya tren/ray/yolcu indekslerini değiştiremez.
            BuildWorldCityIndex();
            int N = D.Count;
            cost = new double[N];
            for (int i = 0; i < N; i++) cost[i] = S0.Contains(i) ? 0 : Nice((D[i].h ? 400 : 120) * (1 + Hy(D[i], AK) / 400));
            eid = new SortedDictionary<int, int>[N]; eidT = new SortedDictionary<int, List<int>>[N];
            for (int i = 0; i < N; i++) { eid[i] = new SortedDictionary<int, int>(); eidT[i] = new SortedDictionary<int, List<int>>(); }
            lv = new int[N]; for (int i = 0; i < N; i++) lv[i] = S0.Contains(i) ? 1 : 0;
            w = new double[N]; wq = new double[N][]; stk = new double[N][];
            for (int i = 0; i < N; i++) { wq[i] = new double[N]; stk[i] = new double[3]; }
            plat = new int[N]; for (int i = 0; i < N; i++) plat[i] = D[i].h ? 2 : 1;
            money = Data.StartMoney;
            CGfi = CG.Select(c => c.from.Select(Ix).Where(i => i >= 0).ToArray()).ToArray();
            CGti = CG.Select(c => c.to.Select(Ix).Where(i => i >= 0).ToArray()).ToArray();
            geo = new Geo(this);
            F.a = -1; F.b = -1;
            TF.a = S0[0]; TF.b = S0[S0.Length - 1];
            FF.home = S0[0]; RB.a = S0[S0.Length - 1]; RB.b = S0[0];
            ApplySave(sv);
            CalcND();
            if (sv != null && sv.tr != null) foreach (var train in sv.tr) LoadTrain(train);
            BuildAch();
        }

        // ---- Ray/yol yardımcıları ----
        public static bool ClsOk(Edge e, int rq)
        {
            return rq < 0 || (rq == 0 ? e.kl == 0 : rq == 1 ? (e.kl == 0 && e.el) : rq == 2 ? e.kl == 1 : e.kl == 2);
        }
        public int EAt(int a, int b, int rq)
        {
            List<int> L;
            if (a < 0 || a >= D.Count || b < 0 || b >= D.Count ||
                !eidT[a].TryGetValue(b, out L)) return -1;

            // Route search considers every parallel rail. Runtime movement and
            // cumulative route distances must use the same shortest eligible rail.
            int best = -1;
            foreach (int i in L)
            {
                if (i < 0 || i >= E.Count) continue;
                Edge edge = E[i];
                if (!edge.done || !ClsOk(edge, rq)) continue;
                if (best < 0 || edge.km < E[best].km) best = i;
            }
            return best;
        }

        // Build cumulative route distances using the same rail class selected by PathF/EAt.
        // eid stores only the first parallel edge and is not sufficient for typed routes.
        public List<double> RouteDistances(List<int> route, int requirement)
        {
            if (route == null || route.Count == 0)
                throw new ArgumentException("Tren güzergâhı boş olamaz.", nameof(route));
            var distances = new List<double>(route.Count) { 0 };
            for (int i = 1; i < route.Count; i++)
            {
                int edgeIndex = EAt(route[i - 1], route[i], requirement);
                if (edgeIndex < 0)
                    throw new InvalidOperationException("Tren güzergâhında uygun tamamlanmış ray bulunamadı.");
                distances.Add(distances[i - 1] + E[edgeIndex].km);
            }
            return distances;
        }
        public int ReqT(Train t) { return t.kind == 'f' ? new[] { 0, 1, 0 }[t.ty] : t.kind == 't' ? (t.ty == 2 ? 1 : 0) : RQT[t.ty]; }

        public int AddE(int a, int b, int kl, string col, double bs, double be, int el, double eb, double ee, List<P2> pts, bool seaCrossing = false)
        {
            var pp = pts ?? new List<P2>();
            var e = new Edge
            {
                a = a,
                b = b,
                pts = pp,
                seaCrossing = seaCrossing,
                kl = kl,
                col = col,
                rev = 0,
                t0 = gT,
                bs = bs,
                be = be,
                done = be < 0,
                el = el != 0,
                eb = eb,
                ee = ee,
                km = (int)JsRound(Geo.PLen(new P2(D[a].X, D[a].Y), pp, new P2(D[b].X, D[b].Y)) * 1.15)
            };
            E.Add(e); int i = E.Count - 1;
            if (!eid[a].ContainsKey(b)) { eid[a][b] = i; eid[b][a] = i; }
            List<int> L;
            if (!eidT[a].TryGetValue(b, out L)) { L = new List<int>(); eidT[a][b] = L; eidT[b][a] = L; }
            L.Add(i);
            return i;
        }

        public void RebuildEid()
        {
            foreach (var o in eid) o.Clear(); foreach (var o in eidT) o.Clear();
            var T = E.ToList(); E.Clear();
            foreach (var e in T)
            {
                E.Add(e); int i = E.Count - 1;
                if (!eid[e.a].ContainsKey(e.b)) { eid[e.a][e.b] = i; eid[e.b][e.a] = i; }
                List<int> L;
                if (!eidT[e.a].TryGetValue(e.b, out L)) { L = new List<int>(); eidT[e.a][e.b] = L; eidT[e.b][e.a] = L; }
                L.Add(i);
            }
        }

        public List<int> PathF(int a, int b, int rq, string countryId = null)
        {
            if (a < 0 || a >= D.Count || b < 0 || b >= D.Count) return null;
            if (!string.IsNullOrEmpty(countryId) &&
                (!string.Equals(D[a].countryId, countryId, StringComparison.OrdinalIgnoreCase) ||
                 !string.Equals(D[b].countryId, countryId, StringComparison.OrdinalIgnoreCase))) return null;

            int N = D.Count; var d = new double[N]; var pv = new int[N]; var dn = new bool[N];
            for (int i = 0; i < N; i++) { d[i] = 1e9; pv[i] = -1; }
            d[a] = 0;
            for (; ; )
            {
                int u = -1;
                for (int i = 0; i < N; i++) if (!dn[i] && d[i] < 1e9 && (u < 0 || d[i] < d[u])) u = i;
                if (u < 0 || u == b) break;
                dn[u] = true;
                foreach (var kv in eidT[u])
                {
                    int j = kv.Key;
                    if (!string.IsNullOrEmpty(countryId) &&
                        !string.Equals(D[j].countryId, countryId, StringComparison.OrdinalIgnoreCase)) continue;
                    foreach (int ei in kv.Value)
                    {
                        var e = E[ei];
                        if (e.done && lv[e.a] > 0 && lv[e.b] > 0 && ClsOk(e, rq) && d[u] + e.km < d[j])
                        {
                            d[j] = d[u] + e.km;
                            pv[j] = u;
                        }
                    }
                }
            }
            if (a == b || pv[b] < 0) return null;
            var p = new List<int>(); p.Add(b);
            while (p[0] != a) p.Insert(0, pv[p[0]]);
            return p;
        }

        public void CalcND()
        {
            int N = D.Count;
            ND = new double[N][];
            for (int i = 0; i < N; i++) { ND[i] = new double[N]; for (int j = 0; j < N; j++) ND[i][j] = 1e9; ND[i][i] = 0; }
            foreach (var e in E) { if (!e.done) continue; double v = Math.Min(ND[e.a][e.b], e.km); ND[e.a][e.b] = v; ND[e.b][e.a] = v; }
            for (int m = 0; m < N; m++) for (int i = 0; i < N; i++)
                {
                    double dd = ND[i][m]; if (dd >= 1e9) continue;
                    for (int j = 0; j < N; j++) { double v = dd + ND[m][j]; if (v < ND[i][j]) ND[i][j] = v; }
                }
            WTs = new double[N]; WTw = new double[N][];
            for (int i = 0; i < N; i++)
            {
                var ws = new double[N]; double sm = 0;
                if (lv[i] > 0) for (int j = 0; j < N; j++) if (j != i && lv[j] > 0 && ND[i][j] < 1e8) { ws[j] = POP[j] / (1 + Hy(D[i], D[j]) / 200); sm += ws[j]; }
                WTw[i] = ws; WTs[i] = sm;
            }
        }

        public int Klen(int a, int b) { return (int)JsRound(geo.LandPath(a, b).Len * 1.15); }
        public double Rcost(int a, int b, int k) { return Nice(Klen(a, b) * .8 * new[] { 1, 18, 55 }[k]); }
        public double Bdur(int a, int b, int k) { return Math.Max(30, JsRound(Klen(a, b) / 10.0 * 60 * new[] { 1, 1.5, 2.2 }[k])); }
        public static double RailKm(Edge e) { return e.km; }
        public double EInv(Edge e) { return Rcost(e.a, e.b, e.kl) + (e.el || e.HasEE ? Nice(e.km * .5) : 0); }
        public string Rn(int i) { return D[E[i].a].n + " – " + D[E[i].b].n; }
        public bool OpenE(int r) { return lv[E[r].a] > 0 && lv[E[r].b] > 0 && E[r].done; }

        public void Toast(string t) { ToastText = Localization.TranslateLegacy(t); ToastUntil = Now + 2.2; }
        public bool Ask(string k, string m)
        {
            if (cfm == k) { cfm = null; return true; }
            cfm = k; Toast(m); cfmUntil = Now + 3; return false;
        }
        public void TickAsk() { if (cfm != null && Now > cfmUntil) cfm = null; }
        public void Struct() { CalcND(); NeedSave = true; }

        // ---- Oyuncu eylemleri ----
        public void Unlock(int i)
        {
            if (money < cost[i]) { Toast(Localization.Format("game.need_money", Fmt(cost[i]))); return; }
            money -= cost[i]; lv[i] = 1; ST.unl++; Toast(Localization.Format("game.city_connected", D[i].n));
            // Tutorial city-unlock lesson is complete after the first successful nearby-city purchase.
            if (tu == 4) Adv(4);
            Struct();
        }
        public void Upgrade(int i)
        {
            double c = Upc(lv[i]);
            if (lv[i] >= 8 || money < c) return;
            money -= c; lv[i]++; ST.up++; Struct();
        }
        public void PlatUp(int i)
        {
            if (plat[i] >= 6 || money < Pcost(i)) return;
            money -= Pcost(i); plat[i]++; ST.plats++; Toast(Localization.Format("game.platform_built", D[i].n, plat[i])); Struct();
        }
        public void HubT(int i)
        {
            var d = D[i];
            if (d.h) { d.h = false; Toast(Localization.Format("game.hub_disabled", d.n)); }
            else
            {
                if (D.Count(x => x.h) >= Data.MaxHubs) { Toast(Localization.Format("game.max_hubs", Data.MaxHubs)); return; }
                d.h = true; ST.hubs++; Toast(Localization.Format("game.hub_enabled", d.n));
            }
            Struct();
        }
        public void Elec(int i)
        {
            var e = E[i]; double c = Nice(e.km * .5);
            if (!e.done || e.kl != 0 || e.el || e.HasEE || money < c) return;
            money -= c; e.eb = Gm(); e.ee = Gm() + Math.Max(30, JsRound(e.km / 20.0 * 60));
            Toast(Rn(i) + ": elektrifikasyon başladı · " + FmtDur(e.ee - e.eb)); Struct();
        }

        // Ray inşası. false dönerse seçili şehir korunmaz (JS'teki build() == false durumu).
        bool AreBorderCountries(string countryA, string countryB)
        {
            if (string.IsNullOrEmpty(countryA) || string.IsNullOrEmpty(countryB) || countryA == countryB) return true;
            try
            {
                var asset = UnityEngine.Resources.Load<UnityEngine.TextAsset>("Data/Countries");
                if (asset == null) return false;
                var catalog = UnityEngine.JsonUtility.FromJson<CountryCatalogFile>(asset.text);
                var a = catalog != null && catalog.countries != null ? catalog.countries.FirstOrDefault(x => x.id == countryA) : null;
                var b = catalog != null && catalog.countries != null ? catalog.countries.FirstOrDefault(x => x.id == countryB) : null;
                return (a != null && a.neighbors != null && a.neighbors.Contains(countryB)) ||
                       (b != null && b.neighbors != null && b.neighbors.Contains(countryA));
            }
            catch { return false; }
        }

        // Deniz geçişi yalnızca coğrafi olarak makul ada/boğaz bağlantılarında yapılır.
        bool IsSeaCrossingPair(string countryA, string countryB)
        {
            if (string.IsNullOrEmpty(countryA) || string.IsNullOrEmpty(countryB) || countryA == countryB) return false;
            string key = string.CompareOrdinal(countryA, countryB) < 0 ? countryA + "-" + countryB : countryB + "-" + countryA;
            return key == "FR-GB" || key == "GB-IE" || key == "FR-IE" ||
                   key == "DK-SE" || key == "DK-NO" || key == "GB-NL";
        }

        double SeaCrossingDistanceKm(int a, int b)
        {
            double meanY = (D[a].Y + D[b].Y) * .5;
            double meanLat = 42.4 - meanY / 111.0;
            double dx = (D[a].X - D[b].X) * Math.Cos(meanLat * Math.PI / 180.0);
            double dy = D[a].Y - D[b].Y;
            return Math.Sqrt(dx * dx + dy * dy);
        }

        public bool Build(int a, int b)
        {
            if (a == b || lv[a] == 0 || lv[b] == 0) return true;
            string countryA = D[a].countryId, countryB = D[b].countryId;
            bool international = !string.IsNullOrEmpty(countryA) && !string.IsNullOrEmpty(countryB) && countryA != countryB;
            bool landBorder = !international || AreBorderCountries(countryA, countryB);
            bool seaCrossing = international && !landBorder && IsSeaCrossingPair(countryA, countryB);
            double seaDistanceKm = seaCrossing ? SeaCrossingDistanceKm(a, b) : 0;
            if (international && !landBorder && (!seaCrossing || seaDistanceKm > 750))
            {
                Toast(Localization.Get("game.no_country_connection"));
                return true;
            }
            int k = bt;
            List<int> L;
            if (eidT[a].TryGetValue(b, out L) && L.Any(i => E[i].kl == k)) { Toast(Localization.Format("game.track_exists", BTN[k])); return true; }
            var cp = PathF(a, b, new[] { 0, 2, 3 }[k]);
            if (cp != null && !Ask("b" + a + "_" + b + "_" + k, "Zaten " + string.Join(", ", cp.Skip(1).Take(cp.Count - 2).Select(c => D[c].n)) + " üzerinden " + BTN[k] + " ile bağlı. Yine de doğrudan hat çekmek için tekrar bas")) return false;
            double c2 = Rcost(a, b, k);
            if (international)
                c2 = Nice(c2 * (seaCrossing ? 4.0 : 1.25) + (seaCrossing ? 150000 + seaDistanceKm * 1200 : 0));
            if (money < c2)
            {
                Toast((seaCrossing ? "Köprü/tünel projesi için " : "Ray için ") + Fmt(c2) + " gerekli");
                return true;
            }
            money -= c2;
            double du = Bdur(a, b, k) * (seaCrossing ? 3.5 : 1.0); var lp = geo.LandPath(a, b);
            Edge ex = (eidT[a].TryGetValue(b, out L) && L.Count > 0) ? E[L[0]] : null;
            List<P2> pts;
            if (ex != null) { pts = new List<P2>(ex.pts); if (ex.a != a) pts.Reverse(); } else pts = lp.Pts;
            AddE(a, b, k, k == 0 ? RCc[rcIdx] : null, Gm(), Gm() + du, 0, -1, -1, new List<P2>(pts), seaCrossing);
            string routeKind = seaCrossing ? (seaDistanceKm < 80 ? "Deniz köprüsü" : "Deniz tüneli") : international ? "Uluslararası hat" : "";
            string extra = seaCrossing
                ? " · yaklaşık " + Math.Round(seaDistanceKm) + " km deniz geçişi · yüksek proje bedeli ve uzun inşaat süresi"
                : international ? " · %25 sınır geçiş bedeli dahil" : pts.Count > 0 ? " · ray kıyıdan/sınırdan dolaşıyor" : "";
            Toast((international ? routeKind + ": " : "") + D[a].n + " – " + D[b].n + " (" + BTN[k] + ") inşaatı başladı · " + FmtDur(du) + extra);
            Adv(1); Struct(); return true;
        }

        public bool Uses(Train t, Edge e)
        {
            if (!ClsOk(e, ReqT(t))) return false;
            for (int q = 1; q < t.P.Count; q++)
            {
                int c = t.P[q];
                if ((t.P[q - 1] == e.a && c == e.b) || (t.P[q - 1] == e.b && c == e.a)) return true;
            }
            return false;
        }

        public int selE = -1, selT = -1;
        public void DelE(int i)
        {
            var e = E[i]; int n = trains.Count(t => Uses(t, e)); double rf = e.done ? JsRound(EInv(e) / 2) : EInv(e);
            if (!Ask("e" + i, n > 0 ? "Bu rayı kullanan " + n + " tren de silinecek. Onaylamak için tekrar bas" : "Silmek için tekrar bas · iade " + Fmt(rf))) return;
            trains = trains.Where(t => !Uses(t, e)).ToList();
            E.RemoveAt(i); RebuildEid(); money += rf; selE = -1; selT = -1; F.edit = -1; F.on = null;
            Toast(Localization.Format("game.track_removed", Fmt(rf))); Struct();
        }
        public void DelT(int ti)
        {
            var t = trains[ti]; double rf = Nice(TT[t.ty].cost / 2);
            if (!Ask("t" + ti, "Silmek için tekrar bas · iade " + Fmt(rf))) return;
            trains.RemoveAt(ti); money += rf; selT = -1; F.edit = -1; F.on = null;
            Toast(Localization.Format("game.train_sold", t.name, Fmt(rf))); Struct();
        }
        public void EditT(int ti)
        {
            var t = trains[ti]; F.edit = ti; F.a = t.P[0]; F.b = t.P[t.P.Count - 1]; F.name = t.name; F.ty = t.ty; F.sched = new List<int>(t.sched);
            F.on = new HashSet<int>(); for (int q = 0; q < t.P.Count; q++) if (t.st[q]) F.on.Add(t.P[q]);
            selT = ti; selE = -1;
        }
        public string DefName() { return D[F.a].n + "–" + D[F.b].n + " Ekspresi"; }

        public void Buy()
        {
            if (!RequirePassengerTier(F.ty)) return;
            var P = PathF(F.a, F.b, RQT[F.ty], CountryId); double p = PriceJs(F.ty);
            if (P == null) { Toast("Bu tren için uygun hat yok: " + RQN[RQT[F.ty]]); return; }
            if (money < p) return;
            money -= p;
            string nm = (F.name ?? "").Trim(); if (nm == "") nm = DefName();
            var on = F.on ?? new HashSet<int>();
            var st = P.Select((c, i) => i == 0 || i == P.Count - 1 || on.Contains(c)).ToList();
            var sc = F.ty >= 3 ? F.sched.Where(x => x >= 360).ToList() : F.sched;
            trains.Add(MkT(F.ty, nm, P, st, sc, 'p', 0, null));
            F.name = ""; ST.trainsBought++; Toast(Localization.Format("game.train_departed", nm)); Adv(2); Struct();
        }

        public void BuyInternationalTrain(List<int> route, HashSet<int> selectedStops, int trainType,
            string trainName, List<int> schedule, string departureCountryId)
        {
            if (route == null || route.Count < 2 || trainType < 0 || trainType >= TT.Length ||
                route.Any(i => i < 0 || i >= D.Count))
            {
                Toast("Uluslararası tren güzergâhı veya tren tipi geçersiz");
                return;
            }
            if (string.IsNullOrWhiteSpace(departureCountryId) ||
                !string.Equals(D[route[0]].countryId, departureCountryId, StringComparison.OrdinalIgnoreCase) ||
                string.Equals(D[route[0]].countryId, D[route[route.Count - 1]].countryId, StringComparison.OrdinalIgnoreCase))
            {
                Toast("Kalkış ve varış farklı ülkelerde olmalı");
                return;
            }
            if (route.Any(i => lv[i] <= 0))
            {
                Toast("Güzergâhtaki tüm istasyonlar açık olmalı");
                return;
            }

            if (!RequirePassengerTier(trainType)) return;

            int requirement = RQT[trainType];
            for (int i = 1; i < route.Count; i++)
                if (EAt(route[i - 1], route[i], requirement) < 0)
                {
                    Toast("Uluslararası güzergâhta tamamlanmamış veya uygun olmayan ray var");
                    return;
                }

            double price = PriceJs(trainType);
            if (money < price)
            {
                Toast("Uluslararası tren için " + Fmt(price) + " gerekli");
                return;
            }

            var stops = selectedStops ?? new HashSet<int>();
            var stopFlags = route.Select((city, index) =>
                index == 0 || index == route.Count - 1 || stops.Contains(city)).ToList();
            var validSchedule = (schedule ?? new List<int>())
                .Where(mm => mm >= 0 && mm < 1440 && (trainType < 3 || mm >= 360))
                .Distinct().OrderBy(mm => mm).ToList();
            string name = (trainName ?? "").Trim();
            if (name.Length == 0) name = D[route[0]].n + " – " + D[route[route.Count - 1]].n + " Uluslararası Ekspresi";

            money -= price;
            var train = MkT(trainType, name, new List<int>(route), stopFlags, validSchedule, 'p', 0, null);
            train.ownerCountryId = departureCountryId;
            trains.Add(train);
            if (string.Equals(departureCountryId, CountryId, StringComparison.OrdinalIgnoreCase))
                ST.trainsBought++;
            else
            {
                RailineCountryRuntimeState ownerState;
                if (countryRuntimeStates.TryGetValue(departureCountryId, out ownerState) && ownerState != null)
                {
                    if (ownerState.stats == null) ownerState.stats = new Stats();
                    ownerState.stats.trainsBought++;
                }
            }
            Toast(name + " uluslararası seferlere başladı");
            Adv(2);
            Struct();
        }

        public void SaveT()
        {
            if (F.edit < 0 || F.edit >= trains.Count) return;
            var t = trains[F.edit]; var P = PathF(F.a, F.b, RQT[F.ty], CountryId);
            if (P == null) { Toast("Bu tren için uygun hat yok: " + RQN[RQT[F.ty]]); return; }
            int nt = F.ty;
            if (nt > t.ty && !RequirePassengerTier(nt)) return;
            double dif = nt != t.ty ? PriceJs(nt) - Nice(TT[t.ty].cost / 2) : 0;
            if (money < dif) { Toast(Localization.Format("game.change_cost", Fmt(dif))); return; }
            money -= dif; t.ty = nt; t.x = null; t.spec = null; t.need = 0; t.price = 0;
            string nm = (F.name ?? "").Trim(); if (nm != "") t.name = nm;
            t.P = P; var on = F.on ?? new HashSet<int>();
            t.st = P.Select((c, i) => i == 0 || i == P.Count - 1 || on.Contains(c)).ToList();
            t.K = RouteDistances(P, RQT[nt]);
            t.sched = (F.ty >= 3 ? F.sched.Where(x => x >= 360) : F.sched).OrderBy(x => x).ToList();
            t.idx = 0; t.dir = 1; t.p = 0; t.state = TState.Wait; t.dwell = .3; t.g = new List<Pax>(); t.hold = false;
            Arrive(t); F.edit = -1; F.name = ""; F.on = null; Toast(Localization.Format("game.train_updated", t.name)); Struct();
        }
        public void AddTime(int mm)
        {
            if (F.ty >= 3 && mm < 360) { Toast("Hızlı tren ve maglev 00:00–06:00 arası çalışmaz; saat 06:00 veya sonrası olmalı"); return; }
            if (!F.sched.Contains(mm)) { F.sched.Add(mm); F.sched.Sort(); }
        }

        // ---- Sürüş eğrisi için ortak ----
        public double NextDep(IList<int> sc, double? from = null)
        {
            double m = from ?? Gm(); double best = double.MaxValue;
            foreach (int x in sc) { double a = Math.Floor(m / 1440) * 1440 + x; if (a < m) a += 1440; if (a < best) best = a; }
            return best;
        }
    }
}