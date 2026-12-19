// RAILINE ilerleme sistemleri: başarımlar, günlük görevler, eğitim, kayıt.
using System;
using System.Collections.Generic;
using System.Linq;

namespace Railine
{
    public class Ach { public string id, cat, n, d; public Func<double[]> fn; public double r; }
    public class QDef { public Func<bool> av; public Func<int, double> t; public Func<double, double> r; public Func<double, string> n; }

    public partial class Game
    {
        public static readonly string[] CATS = { "Şehirler", "Hub", "Ağ", "Trenler", "Ekonomi", "Yük", "Turistik", "Zaman", "Ülkeye Özel" };
        public List<Ach> AC = new List<Ach>();
        public Dictionary<string, Func<double>> QV;
        public Dictionary<string, QDef> QD;
        bool acBuilt;

        int NUnl() { return lv.Count(x => x > 0); }
        List<int> HubIds() { return Enumerable.Range(0, D.Count).Where(i => D[i].h).ToList(); }
        int HubsOpen() { return HubIds().Count(i => lv[i] > 0); }
        bool Own(int ty) { return trains.Any(t => t.kind == 'p' && t.ty == ty); }
        double Big(IEnumerable<double> a) { double m = 0; foreach (var v in a) if (v > m) m = v; return m; }
        bool Tsv(string a, string b, char k)
        {
            int x = Ix(a), y = Ix(b);
            return trains.Any(t => (k != '\0' ? t.kind == k : t.kind != 'f') && t.P.Contains(x) && t.P.Contains(y) && t.st[t.P.IndexOf(x)] && t.st[t.P.IndexOf(y)]);
        }
        int MaxTracks() { double m = 0; foreach (var e in E) m = Math.Max(m, eidT[e.a][e.b].Count); return (int)m; }

        const double AchievementRewardScale = .15; // Başarım ödülleri: erken oyunda ekonomiyi şişirmesin.
        void A(string id, string cat, string n, string d, Func<double[]> fn, double r) { AC.Add(new Ach { id = id, cat = cat, n = Localization.TranslateLegacy(n), d = Localization.TranslateLegacy(d), fn = fn, r = Math.Max(10, Math.Round(r * AchievementRewardScale)) }); }
        public static string N0(double n) { return Grp(Math.Floor(n)); }

        public void BuildAch()
        {
            if (acBuilt) return; acBuilt = true;
            Func<double, double, double[]> V = (a, b) => new[] { a, b };
            foreach (var q in new object[][] { new object[] { 3, "İlk Adım", 300 }, new object[] { 10, "Genişleyen Ufuk", 800 }, new object[] { 25, "Bölgesel Ağ", 2500 }, new object[] { 40, "Ülke Ağı", 6000 }, new object[] { 60, "Neredeyse Hepsi", 15000 } })
            { int n = (int)q[0]; A("c" + n, "Şehirler", (string)q[1], n + " ili aç", () => V(NUnl(), n), (int)q[2]); }
            A("c81", "Şehirler", "Tüm İller Açık", D.Count + " ilin hepsini aç", () => V(NUnl(), D.Count), 100000);
            if (CountryId == "TR") for (int ri = 0; ri < Data.RegionNames.Length; ri++)
            {
                string rn = Data.RegionNames[ri]; var ids = Data.RegionCities[ri].Select(Ix).ToList();
                A("ro" + rn, "Şehirler", rn + " Bölgesi Açık", rn + " bölgesindeki " + ids.Count + " ilin hepsini aç", () => V(ids.Count(i => lv[i] > 0), ids.Count), ids.Count * 300);
                A("rc" + rn, "Ağ", rn + " Ağı", rn + " bölgesindeki tüm illeri birbirine bağla", () =>
                {
                    var o = ids.Where(i => lv[i] > 0).ToList();
                    return V(Big(o.Select(i => (double)o.Count(j => ND[i][j] < 1e8))), ids.Count);
                }, ids.Count * 500);
            }
            A("h3", "Hub", "Hub Başlangıcı", "3 hub şehrini aç", () => V(HubsOpen(), 3), 500);
            A("h6", "Hub", "Hub Ağı", "6 hub şehrini aç", () => V(HubsOpen(), 6), 2000);
            A("hall", "Hub", "Tüm Hub’lar Açık", "Tüm hub şehirlerini aç", () => V(HubsOpen(), HubIds().Count), 8000);
            A("hconn", "Hub", "Tüm Hub’ları Birleştir", "Tüm hub şehirlerini tek bir ağda birleştir", () => { var h = HubIds(); return V(h.Count > 0 ? h.Count(i => lv[i] > 0 && ND[h[0]][i] < 1e8) : 0, h.Count); }, 25000);
            A("hyht", "Hub", "Hızlı Omurga", "Hub’lar arasında 3 hızlı tren hattı tamamla", () => V(E.Count(e => e.done && e.kl == 1 && D[e.a].h && D[e.b].h), 3), 15000);
            A("hmag", "Hub", "Maglev Omurgası", "Hub’lar arasında 2 maglev hattı tamamla", () => V(E.Count(e => e.done && e.kl == 2 && D[e.a].h && D[e.b].h), 2), 40000);
            A("hown", "Hub", "Kendi Hub’ın", "Bir şehri hub yap", () => V(ST.hubs, 1), 500);
            A("hown5", "Hub", "Hub Mimarı", "5 kez bir şehri hub yap", () => V(ST.hubs, 5), 3000);
            foreach (var q in new object[][] { new object[] { 1, "İlk Ray", 300 }, new object[] { 5, "Ray Döşeyici", 1500 }, new object[] { 10, "Ray Ustası", 5000 }, new object[] { 25, "Hat Mühendisi", 20000 }, new object[] { 50, "Demiryolu Devi", 60000 } })
            { int n = (int)q[0]; A("rl" + n, "Ağ", (string)q[1], n + " ray tamamla", () => V(ST.rails, n), (int)q[2]); }
            foreach (var q in new object[][] { new object[] { 500, "Kilometre Avcısı", 1000 }, new object[] { 2000, "Uzun Yol", 4000 }, new object[] { 5000, "Ülkeyi Aşan Ray", 12000 }, new object[] { 10000, "Kıtalar Boyu", 40000 } })
            { int n = (int)q[0]; A("km" + n, "Ağ", (string)q[1], n + " km ray döşe", () => V(ST.km, n), (int)q[2]); }
            A("el1", "Ağ", "Elektrikli Çağ", "İlk hattı elektrifiye et", () => V(ST.elec > 0 ? 1 : 0, 1), 1500);
            A("el2", "Ağ", "Elektrik Ağı", "Toplam 1000 km hattı elektrifiye et", () => V(ST.elec, 1000), 10000);
            A("y1", "Ağ", "Hızlı Hat", "İlk hızlı tren hattını tamamla", () => V(ST.yhtKm > 0 ? 1 : 0, 1), 3000);
            A("y2", "Ağ", "Hızlı Tren Ağı", "Toplam 1000 km hızlı tren hattı döşe", () => V(ST.yhtKm, 1000), 15000);
            A("m1", "Ağ", "Geleceğin Rayı", "İlk maglev hattını tamamla", () => V(ST.magKm > 0 ? 1 : 0, 1), 8000);
            A("m2", "Ağ", "Maglev Ağı", "Toplam 500 km maglev hattı döşe", () => V(ST.magKm, 500), 30000);
            if (CountryId == "TR") foreach (var c in Data.Corridors) { string a = c[0], b = c[1]; A("co" + a + b, "Ağ", a + "–" + b + " Hızlı Koridoru", a + " ile " + b + " arasında kesintisiz hızlı tren hattı kur", () => V(PathF(Ix(a), Ix(b), 2) != null ? 1 : 0, 1), 8000); }
            A("d2", "Ağ", "Çift Hat", "Aynı iki şehir arasında 2 farklı hat türü kur", () => V(MaxTracks(), 2), 2000);
            A("d3", "Ağ", "Üçlü Koridor", "Aynı iki şehir arasında normal, hızlı ve maglev hat kur", () => V(MaxTracks(), 3), 10000);
            foreach (var q in new object[][] { new object[] { 1, "İlk Tren", 200 }, new object[] { 5, "Küçük Filo", 1200 }, new object[] { 10, "Filo", 4000 }, new object[] { 25, "Büyük Filo", 15000 }, new object[] { 50, "Demiryolu İmparatorluğu", 50000 } })
            { int n = (int)q[0]; A("tn" + n, "Trenler", (string)q[1], n + " tren işlet", () => V(trains.Count, n), (int)q[2]); }
            foreach (var q in new object[][] { new object[] { 1, "Dizel Çağı", "Bir dizel tren işlet", 1500 }, new object[] { 2, "Elektrikli Tren", "Bir elektrikli tren işlet", 4000 }, new object[] { 3, "Hızlı Tren Sahibi", "Bir hızlı tren işlet", 12000 }, new object[] { 4, "Maglev Sahibi", "Bir maglev tren işlet", 40000 } })
            { int ty = (int)q[0]; A("ty" + ty, "Trenler", (string)q[1], (string)q[2], () => V(Own(ty) ? 1 : 0, 1), (int)q[3]); }
            if (CountryId == "TR") foreach (var lt in Data.LongTrips) { string a = lt[0], b = lt[1]; A("lt" + a + b, "Trenler", a + "–" + b + " Tek Trenle", a + " ve " + b + " şehirlerini tek trenin durakları yap", () => V(Tsv(a, b, '\0') ? 1 : 0, 1), Nice(Hy(D[Ix(a)], D[Ix(b)]) * 20)); }
            A("tar", "Trenler", "Tarife Ustası", "Bir trene 3 farklı sefer saati ekle", () => V(Big(trains.Select(t => (double)t.sched.Count)), 3), 2000);
            A("kar", "Trenler", "Kârlı Sefer", "Tek bir trenle 10.000 ₺ net kâr yap", () => V(Big(trains.Select(t => t.rev - t.cost)), 10000), 3000);
            A("dol", "Trenler", "Dolu Dolu", "10 seferde ortalama %90 doluluğa ulaş", () => V(trains.Any(t => t.kind == 'p' && t.dep >= 10 && t.lsum / t.dep >= .9) ? 1 : 0, 1), 4000);
            A("fy", "Trenler", "Filo Yöneticisi", "Toplam 20 tren satın al", () => V(ST.trainsBought, 20), 5000);
            foreach (var q in new object[][] { new object[] { 10000, "İlk Birikim", 500 }, new object[] { 100000, "Yüz Bin", 3000 }, new object[] { 1000000, "Milyoner", 20000 }, new object[] { 10000000, "On Milyon", 150000 } })
            { int n = (int)q[0]; A("mm" + n, "Ekonomi", (string)q[1], Fmt(n) + " bakiyeye ulaş", () => V(ST.maxMoney, n), (int)q[2]); }
            foreach (var q in new object[][] { new object[] { 50000, "Gelir Akışı", 2000 }, new object[] { 500000, "Yarım Milyon Ciro", 15000 }, new object[] { 5000000, "Milyonluk Ciro", 100000 } })
            { int n = (int)q[0]; A("ea" + n, "Ekonomi", (string)q[1], "Toplam " + Fmt(n) + " gelir elde et", () => V(ST.earn, n), (int)q[2]); }
            foreach (var q in new object[][] { new object[] { 100, "İlk Yolcular", 300 }, new object[] { 1000, "Binlerce Yolcu", 2500 }, new object[] { 10000, "On Bin Yolcu", 15000 }, new object[] { 100000, "Yüz Bin Yolcu", 80000 } })
            { int n = (int)q[0]; A("px" + n, "Ekonomi", (string)q[1], N0(n) + " yolcu taşı", () => V(delivered, n), (int)q[2]); }
            A("bay", "Ekonomi", "Bayram Seferi", "Bayram sırasında 500 yolcu taşı", () => V(ST.bay, 500), 3000);
            foreach (var q in new object[][] { new object[] { 3, "Büyüyen İstasyon", 800 }, new object[] { 5, "Büyük İstasyon", 4000 }, new object[] { 8, "Mega İstasyon", 20000 } })
            { int n = (int)q[0]; string description = Localization.CurrentLanguage == "en" ? "Upgrade a city to level " + n : "Bir şehri " + n + ". seviyeye yükselt"; A("lv" + n, "Ekonomi", (string)q[1], description, () => V(Big(lv.Select(x => (double)x)), n), (int)q[2]); }
            A("pl4", "Ekonomi", "Çok Peronlu", "Bir istasyonda 4 peron", () => V(Big(plat.Select(x => (double)x)), 4), 2500);
            A("pl6", "Ekonomi", "Dev Terminal", "Bir istasyonda 6 peron", () => V(Big(plat.Select(x => (double)x)), 6), 10000);
            foreach (var q in new object[][] { new object[] { 100, "İlk Yük", 500 }, new object[] { 1000, "Bin Ton", 5000 }, new object[] { 10000, "On Bin Ton", 40000 } })
            { int n = (int)q[0]; A("ft" + n, "Yük", (string)q[1], N0(n) + " ton yük taşı", () => V(ftons, n), (int)q[2]); }
            foreach (var q in new object[][] { new object[] { 1, "İlk Sipariş", 800 }, new object[] { 10, "Güvenilir Taşıyıcı", 6000 }, new object[] { 25, "Lojistik Devi", 30000 } })
            { int n = (int)q[0]; string description = Localization.CurrentLanguage == "en" ? "Deliver " + n + " freight orders" : n + " yük siparişi teslim et"; A("fo" + n, "Yük", (string)q[1], description, () => V(ST.orders, n), (int)q[2]); }
            foreach (var q in new object[][] { new object[] { 5, "Zamanında Teslim", 3000 }, new object[] { 20, "Dakik Lojistik", 15000 } })
            { int n = (int)q[0]; A("fz" + n, "Yük", (string)q[1], n + " siparişi süresinde teslim et", () => V(ST.ontime, n), (int)q[2]); }
            foreach (var q in new object[][] { new object[] { 3, "Liman Bağlantısı", 2500 }, new object[] { 10, "Liman Kenti", 12000 } })
            { int n = (int)q[0]; A("fp" + n, "Yük", (string)q[1], "Limana " + n + " kez yük teslim et", () => V(ST.port, n), (int)q[2]); }
            A("f3", "Yük", "Üç Çeşit Yük", "Kömür, tahıl ve konteyner teslim et", () => V(ST.cargo.Count(x => x > 0), 3), 8000);
            A("fo1x", "Yük", "Yük Treni Sahibi", "Bir yük treni satın al", () => V(trains.Any(t => t.kind == 'f') ? 1 : 0, 1), 1000);
            A("fh", "Yük", "Ağır Yük", "Bir ağır yük treni satın al", () => V(trains.Any(t => t.kind == 'f' && t.ty == 2) ? 1 : 0, 1), 6000);
            A("t1", "Turistik", "İlk Turistik Tren", "Bir turistik tren kur", () => V(trains.Any(t => t.kind == 't') ? 1 : 0, 1), 1500);
            foreach (var q in new object[][] { new object[] { 100, "Turist Akını", 1500 }, new object[] { 1000, "Bin Turist", 8000 }, new object[] { 10000, "On Bin Turist", 50000 } })
            { int n = (int)q[0]; A("tu" + n, "Turistik", (string)q[1], N0(n) + " turist taşı", () => V(tourists, n), (int)q[2]); }
            A("de", "Turistik", "Doğu Ekspresi Seferde", "Ankara ve Kars duraklı bir turistik tren işlet", () => V(Tsv("Ankara", "Kars", 't') ? 1 : 0, 1), 10000);
            A("te", "Turistik", "Elektrikli Turistik", "Elektrikli lokomotifli bir turistik tren kur", () => V(trains.Any(t => t.kind == 't' && t.ty == 2) ? 1 : 0, 1), 5000);
            A("t3", "Turistik", "Üç Turistik Hat", "Aynı anda 3 turistik tren işlet", () => V(trains.Count(t => t.kind == 't'), 3), 6000);
            foreach (var q in new object[][] { new object[] { 7, "İlk Hafta", 500 }, new object[] { 30, "Bir Ay", 3000 }, new object[] { 100, "Yüz Gün", 15000 }, new object[] { 365, "Bir Yıl", 60000 } })
            { int n = (int)q[0]; string description = Localization.CurrentLanguage == "en" ? "Survive for " + n + " in-game days" : n + " oyun günü hayatta kal"; A("dy" + n, "Zaman", (string)q[1], description, () => V(Math.Floor(Gm() / 1440), n), (int)q[2]); }
            foreach (var q in new object[][] { new object[] { 3, "Zorlu Günler", 1000 }, new object[] { 10, "Krizlerden Geçen", 5000 }, new object[] { 25, "Demir İrade", 20000 } })
            { int n = (int)q[0]; A("ev" + n, "Zaman", (string)q[1], n + " olağandışı olay atlat", () => V(ST.events, n), (int)q[2]); }
            foreach (var q in new object[][] { new object[] { 1, "Açılış Kurdelesi", 2000 }, new object[] { 5, "Kurdele Kesen", 10000 } })
            { int n = (int)q[0]; A("ce" + n, "Zaman", (string)q[1], n + " hub hattı açılış kutlaması yap", () => V(ST.celeb, n), (int)q[2]); }
            foreach (var q in new object[][] { new object[] { 5, "Görev Avcısı", 1000 }, new object[] { 25, "Görev Ustası", 8000 }, new object[] { 100, "Görev Efsanesi", 40000 } })
            { int n = (int)q[0]; A("qd" + n, "Zaman", (string)q[1], n + " günlük görev tamamla", () => V(ST.qdone, n), (int)q[2]); }

            // Ülkeye özel başarımlar: her şirketin kendi şehir ağı ve ülke kimliği üzerinden hesaplanır.
            var nationalCities = Enumerable.Range(0, D.Count)
                .Where(i => string.IsNullOrEmpty(D[i].countryId) ? CountryId == "TR" : D[i].countryId == CountryId)
                .ToList();
            string capitalName = null;
            try
            {
                var countryCatalog = GetCountryCatalogData();
                var countryDefinition = CountryCatalog.Find(countryCatalog, CountryId);
                if (countryDefinition != null) capitalName = countryDefinition.capital;
            }
            catch { }
            int capitalIndex = -1;
            if (!string.IsNullOrEmpty(capitalName))
                capitalIndex = nationalCities.Where(i => D[i].n == capitalName).DefaultIfEmpty(-1).First();
            string nationalPrefix = "nat_" + CountryId + "_";
            A(nationalPrefix + "capital", "Ülkeye Özel", CountryName + " Başkenti",
                Localization.CurrentLanguage == "en" ? "Build a station in " + (capitalName ?? "the capital") : (capitalName ?? "Başkent") + " şehrinde istasyon aç",
                () => V(capitalIndex >= 0 && lv[capitalIndex] > 0 ? 1 : 0, 1), 3500);
            A(nationalPrefix + "cities", "Ülkeye Özel", CountryName + " Ağı",
                Localization.CurrentLanguage == "en" ? "Build stations in 10 cities in " + CountryName : CountryName + " içinde 10 şehirde istasyon aç",
                () => V(nationalCities.Count(i => lv[i] > 0), Math.Min(10, nationalCities.Count)), 6000);
            A(nationalPrefix + "rails", "Ülkeye Özel", CountryName + " Demir Omurgası",
                Localization.CurrentLanguage == "en" ? "Complete 500 km of track in " + CountryName : CountryName + " içinde 500 km ray tamamla",
                () => V(E.Where(x => x.done && nationalCities.Contains(x.a) && nationalCities.Contains(x.b)).Sum(x => (double)x.km), 500), 9000);
            A(nationalPrefix + "tour", "Ülkeye Özel", CountryName + " Turizm Rotası",
                Localization.CurrentLanguage == "en" ? "Operate a tourist train between cities in " + CountryName : CountryName + " şehirleri arasında turistik tren işlet",
                () => V(trains.Any(t => t.kind == 't' && t.P.Count >= 2 && t.P.All(nationalCities.Contains)) ? 1 : 0, 1), 5000);

            QV = new Dictionary<string, Func<double>>
            {
                {"pax",()=>delivered},{"earn",()=>ST.earn},{"ton",()=>ftons},{"tur",()=>tourists},{"rail",()=>ST.rails},{"km",()=>ST.km},
                {"unl",()=>ST.unl},{"tr",()=>ST.trainsBought},{"up",()=>ST.up},{"plats",()=>ST.plats},{"elec",()=>ST.elec},{"orders",()=>ST.orders}
            };
            QD = new Dictionary<string, QDef>
            {
                {"pax",new QDef{av=()=>true,t=L=>Nice(60+30*L),r=t=>Nice(t*2),n=t=>t+" yolcu taşı"}},
                {"earn",new QDef{av=()=>true,t=L=>Nice(500+400*L),r=t=>Nice(t*.25),n=t=>Fmt(t)+" gelir elde et"}},
                {"ton",new QDef{av=()=>trains.Any(t=>t.kind=='f'),t=L=>Nice(300+60*L),r=t=>Nice(t*1.2),n=t=>t+" ton yük taşı"}},
                {"tur",new QDef{av=()=>trains.Any(t=>t.kind=='t'),t=L=>Nice(50+10*L),r=t=>Nice(t*8),n=t=>t+" turist taşı"}},
                {"rail",new QDef{av=()=>true,t=L=>L>8?2:1,r=t=>300+t*400,n=t=>t+" yeni ray tamamla"}},
                {"km",new QDef{av=()=>true,t=L=>Nice(150+30*L),r=t=>Nice(t*1.5),n=t=>t+" km ray döşe"}},
                {"unl",new QDef{av=()=>NUnl()<D.Count,t=L=>L>10?2:1,r=t=>300+t*250,n=t=>t+" yeni il aç"}},
                {"tr",new QDef{av=()=>true,t=L=>1,r=t=>400,n=t=>"1 yeni tren satın al"}},
                {"up",new QDef{av=()=>true,t=L=>1,r=t=>300,n=t=>"bir şehri yükselt"}},
                {"plats",new QDef{av=()=>true,t=L=>1,r=t=>500,n=t=>"bir istasyona peron ekle"}},
                {"elec",new QDef{av=()=>E.Any(e=>e.done&&e.kl==0&&!e.el&&!e.HasEE),t=L=>Nice(100+20*L),r=t=>Nice(t*2.5),n=t=>t+" km hattı elektrifiye et"}},
                {"orders",new QDef{av=()=>trains.Any(t=>t.kind=='f'),t=L=>1,r=t=>800,n=t=>"bir yük siparişini teslim et"}}
            };
        }

        public void RefreshLocalizedProgress()
        {
            AC.Clear();
            acBuilt = false;
            BuildAch();
            if (EV != null)
                foreach (var ev in EV)
                    if (ev != null) ev.msg = Localization.TranslateLegacy(ev.msg);
            ToastText = Localization.TranslateLegacy(ToastText);
        }

        public void CheckAch()
        {
            BuildAch();
            ST.maxMoney = Math.Max(ST.maxMoney, money);
            var got = new List<string>(); double tot = 0;
            foreach (var a in AC)
            {
                if (AU.Contains(a.id)) continue;
                double[] v; try { v = a.fn(); } catch (Exception) { continue; }
                if (v[1] > 0 && v[0] >= v[1]) { AU.Add(a.id); money += a.r; tot += a.r; got.Add(a.n); }
            }
            foreach (var q in QS)
                if (!q.d && QV[q.k]() - q.b >= q.t) { q.d = true; ST.qdone++; money += q.r; tot += q.r; got.Add(Localization.TranslateLegacy("Görev: ") + Localization.TranslateLegacy(QD[q.k].n(q.t))); }
            if (got.Count > 0) { Toast("🏆 " + string.Join(", ", got.Take(2)) + (got.Count > 2 ? " +" + (got.Count - 2) : "") + " · +" + Fmt(tot)); NeedSave = true; }
        }

        public void GenQuests()
        {
            BuildAch(); double now = Gm(); QS = QS.Where(q => q.u > now).ToList();
            int L = Math.Max(2, NUnl()), g = 0;
            while (QS.Count < 3 && g++ < 40)
            {
                var ks = QD.Keys.Where(k => QD[k].av() && !QS.Any(q => q.k == k)).ToList();
                if (ks.Count == 0) break;
                string kk = ks[(int)(rng.NextDouble() * ks.Count)]; double tt = QD[kk].t(L);
                QS.Add(new Quest { k = kk, t = tt, b = QV[kk](), r = Math.Max(10, Math.Round(QD[kk].r(tt) * .20)), u = now + 3 * 1440, d = false });
            }
        }

        // Ülkeye göre başlangıç şehirleri değişebilir; eğitim metninde güvenli isim çözümleme.
        string TutorialCityName(int index)
        {
            if (D == null || D.Count == 0) return Localization.CurrentLanguage == "en" ? "the city" : "şehir";
            index = Math.Max(0, Math.Min(D.Count - 1, index));
            return D[index] != null && !string.IsNullOrEmpty(D[index].n) ? D[index].n : (Localization.CurrentLanguage == "en" ? "the city" : "şehir");
        }

        int TutorialStartCityIndex(bool last)
        {
            if (D == null || D.Count == 0) return 0;
            if (S0 == null || S0.Length == 0) return 0;
            int position = last ? S0.Length - 1 : 0;
            return Math.Max(0, Math.Min(D.Count - 1, S0[position]));
        }

        int TutorialNextCityIndex()
        {
            if (D == null || D.Count == 0) return 0;

            // Türkiye'nin eski eğitim akışındaki üçüncü hedef Kırklareli olarak korunur.
            if (string.Equals(CountryId, "TR", StringComparison.OrdinalIgnoreCase))
            {
                int legacyTarget = Ix("Kırklareli");
                if (legacyTarget >= 0 && (lv == null || legacyTarget >= lv.Length || lv[legacyTarget] == 0))
                    return legacyTarget;
            }

            // Diğer ülkelerde başlangıç şehirlerine coğrafi olarak en yakın kilitli
            // kilitli şehri seç. Veri listesindeki sıraya bağlı seçim uzak bir şehri
            // (ör. Gaziantep) eğitim hedefi yapabiliyordu.
            int best = -1;
            double bestDistance = double.MaxValue;
            var starts = S0 != null && S0.Length > 0
                ? S0.Where(i => i >= 0 && i < D.Count).Distinct().ToList()
                : new List<int> { TutorialStartCityIndex(false) };

            for (int i = 0; i < D.Count; i++)
            {
                if (lv != null && i < lv.Length && lv[i] > 0) continue;
                if (starts.Contains(i)) continue;

                double distance = double.MaxValue;
                foreach (int startIndex in starts)
                {
                    var a = D[startIndex];
                    var b = D[i];
                    if (a == null || b == null) continue;
                    double meanLat = (a.Y + b.Y) * 0.5 * Math.PI / 180.0;
                    double dx = (a.X - b.X) * Math.Cos(meanLat);
                    double dy = a.Y - b.Y;
                    double d = dx * dx + dy * dy;
                    if (d < distance) distance = d;
                }

                if (distance < bestDistance)
                {
                    bestDistance = distance;
                    best = i;
                }
            }

            return best >= 0 ? best : TutorialStartCityIndex(true);
        }

        string TutorialNextCityName()
        {
            if (D == null || D.Count == 0) return Localization.CurrentLanguage == "en" ? "another city" : "başka bir şehir";
            return TutorialCityName(TutorialNextCityIndex());
        }

        // ---- Eğitim ----
        public string[][] TS()
        {
            if (Localization.CurrentLanguage == "en")
            {
                return new[]
                {
                    new[] { "Welcome to RAILINE",
                        "Manage one railway company as it expands into new countries. Earn money from passenger, freight, and tourist services, then grow your stations, fleet, and rail network.\n\nREADING THE MAP\n• Small circles are cities; large squares are major interchange hubs. Open cities can be used, while locked cities must be purchased.\n• Drag with the left mouse button to pan. Use the wheel or + / − to zoom; Fit frames the selected country.\n\nTHE TOP BAR\n• Your balance is shared across the entire company and every country.\n• Net income per second shows the difference between income and expenses. Time and speed controls manage the simulation.\n\nScroll this card and use Previous/Next to review the guide.",
                        "Start", null },
                    new[] { "Build your first railway line",
                        "Connect your first two cities. Follow the cities marked with pink rings during the tutorial.\n\n1. Press Draw Rail at the top of the map to enable track drawing.\n2. Choose the Standard track type and a rail color.\n3. Select " + TutorialCityName(TutorialStartCityIndex(false)) + ", then " + TutorialCityName(TutorialStartCityIndex(true)) + ". Construction starts after the second selection.\n4. Check the displayed cost and estimated construction time. The line completes as game time advances.\n\nCancel with the Cancel button or Esc. Press R to toggle rail drawing mode.",
                        null, TutorialCityName(TutorialStartCityIndex(false)) },
                    new[] { "Track types and construction",
                        "Infrastructure must match the train type.\n\n• Standard track: steam and diesel trains can use it. Electric trains require electrification on a completed standard line.\n• High-speed track: dedicated infrastructure for high-speed trains.\n• Maglev track: separate, more expensive infrastructure for maglev trains.\n\nThe progress line on the map shows construction progress. Use the Rail Network section to review, remove, or electrify your lines. Check the track type before starting construction.",
                        null, null },
                    new[] { "Passenger demand and company income",
                        "Passengers accumulate in open cities and want to travel to specific destinations. Trains carry them when a suitable route is available.\n\n• Use the Passenger Demand section to review waiting passengers and destinations. Passengers can transfer at suitable hubs when there is no direct route.\n• Make sure train stops and track connections are correct. Incompatible or unfinished tracks cannot be used.\n• Trains, track construction, electrification, and station upgrades cost money; transport services generate income.\n• Review your performance in the Performance section and adjust routes with low demand or poor profitability.\n\nYour company has one shared balance. Switching countries does not reset it; all income and expenses affect the same company budget.",
                        "Continue", null },
                    new[] { "Unlock and upgrade cities",
                        "As your network grows, unlock more cities. Select a locked city on the map to see its purchase price. Select it again within three seconds to unlock it if you have enough money. During the tutorial, try this with " + TutorialNextCityName() + ". Unlock just one nearby city to continue. The next lesson will guide you through creating your first train and choosing an intermediate stop.\n\nManage open cities in the Cities section:\n• Hub: turn a city into a major interchange or disable its hub status.\n• Platforms: increase the number of trains that can be served at once.\n• Upgrade: improve a city's level, passenger capacity, and generation.\n\nAll upgrades cost money. Check the displayed price and your company balance before purchasing.",
                        null, TutorialNextCityName() },
                    new[] { "Run your first passenger train",
                        "After unlocking one nearby city, build your first passenger service. Open the Passenger Trains section in the side panel.\n\n1. Choose the departure city in From and the destination city in To. These two cities define the ends of the route.\n2. Look at the Intermediate Stops list below the route. Click the city rows you want the train to stop at. A check mark and highlighted row mean the stop is selected; click again to remove it.\n3. Try selecting your third open city as an intermediate stop. The departure and destination are selected automatically, so you only choose the cities between them.\n4. Select a train type. Electric trains need electrification; high-speed and maglev trains need their matching tracks.\n5. Optionally enter a train name and departure times, then press the purchase button. The train will follow the selected stops in order.\n\nIf a city does not appear in the list, make sure its station is open and it is reachable through completed, compatible tracks.",
                        null, null },
                    new[] { "Time, freight, and tourist services",
                        "Game time moves faster than real time. Pause stops the simulation; 1× / 2× / 4× / 8× changes its speed. Unless scheduled otherwise, passenger trains depart every two hours between 06:00 and 22:00. High-speed and maglev trains do not start between 00:00 and 06:00; freight trains operate during that period.\n\nFREIGHT\n• Select a contract in Freight & Logistics. Standard contracts allow 3 days, urgent contracts 1 day, and long-distance contracts 5 days.\n• Choose an origin city and an idle freight train, then press Dispatch. The producer city needs stock and a valid route to the destination.\n\nTOURIST SERVICES\n• In the Tourist Routes section, choose a locomotive, carriage layout, origin and destination, intermediate stops, and departure times.\n• Select an existing route to edit or remove it.\n\nSeasons, holidays, and random incidents can affect passenger demand and operating conditions.",
                        null, null },
                    new[] { "Countries: expand into new markets",
                        "RAILINE is not limited to one country. Open the Countries section to review where your company operates. Locked countries are marked on the map; purchase a country's unlock to enter it.\n\n• Country unlock prices depend on population and are paid from your shared company balance. Grow your existing network if you need more funds.\n• Select an unlocked country in the Countries section to open its map. Your current country's progress is saved when you switch.\n• Each country has its own cities, stations, tracks, and trains. Switching countries loads that country's network without deleting the others.\n• You do not create a new company or balance when switching. You manage the same railway company everywhere.\n\nExpand your company's geographic reach by unlocking additional countries.",
                        null, null },
                    new[] { "International railway connections",
                        "Once you operate in multiple countries, you can build international railway connections. Connect cities across neighboring land borders or supported sea crossings.\n\n• International lines appear in turquoise and carry an INT marker on the map.\n• Land-border crossings add a fee to the normal construction cost. Sea crossings cost more and have distance limits; review the displayed price before building.\n• Both countries must be unlocked and the selected cities must be available.\n• Check track type and train compatibility for international routes as well.\n\nUse the International Trains section to review trains and connection options across your countries from one place.",
                        null, null },
                    new[] { "One company: global management",
                        "Every country belongs to the same company. Switching countries does not change ownership, company balance, or your overall goal. Each country's operational network is saved separately, while the company budget is shared.\n\nUse Performance and Goals to monitor your progress. The company overview combines unlocked countries, stations, completed tracks, train fleet, earned income, and achievements across your country saves.\n\nContinue building cities, tracks, and train services in each country while tracking the growth of the whole company. Income earned in one country can fund investments in another.",
                        "Continue", null },
                    new[] { "Incidents, achievements, and quests",
                        "As your railway grows, you will face new goals and unexpected situations.\n\n• Review incidents such as breakdowns, signalling failures, landslides, power outages, and severe weather in the Incident Center. Consider the available responses and their costs.\n• Incident types can vary by country and local conditions.\n• Track achievements, progress, and rewards in Goals. Achievements support both country progress and the company's overall growth.\n• Check Performance regularly to compare country performance with the company's total results.\n\nYou know the core systems now. Build a sustainable network in your current country, unlock new markets, and grow into an international railway company!",
                        "Finish", null }
                };
            }

            var steps = new[]
            {
                new[]
                {
                    "RAILINE'e hoş geldin",
                    "RAILINE'de tek bir demiryolu şirketini yönetir, zamanla farklı ülkelere açılarak uluslararası bir ağ kurarsın. Amacın yolcu, yük ve turistik taşımacılıktan gelir elde etmek; istasyonlarını, tren filonu ve demiryolu ağını büyütmektir.\n\n" +
                    "HARİTAYI OKU\n" +
                    "• Küçük daireler şehirleri, büyük kareler ana aktarma merkezlerini (Hub) gösterir. Açık şehirler kullanılabilir; kilitli şehirleri ücretini ödeyerek açarsın.\n" +
                    "• Haritayı sol tuşla sürükleyerek gez. Fare tekerleğiyle yakınlaş/uzaklaş; + / − düğmeleri zoom yapar, “Sığdır” seçili ülkeyi ekrana getirir.\n\n" +
                    "ÜST BİLGİLER\n" +
                    "• Bakiye şirketinin ortak kasasıdır. Bir ülkede kazandığın para diğer ülkelerde de kullanılabilir.\n" +
                    "• Net kazanç/sn, gelir ve giderlerin saniyelik farkını gösterir. Oyun zamanı ve hız kontrolleri simülasyonu yönetmeni sağlar.\n\n" +
                    "Eğitim kartındaki metni kaydırabilir; Önceki/Sonraki düğmeleriyle adımları tekrar inceleyebilirsin.",
                    "Başla", null
                },
                new[]
                {
                    "İlk demiryolu hattını çiz",
                    "Şimdi ilk iki şehri birbirine bağlayacaksın. Eğitim sırasında pembe halkayla işaretlenen şehirleri takip et.\n\n" +
                    "1. Haritanın üstündeki “Ray çiz: Kapalı” düğmesine bas. Düğme “Açık” olur.\n" +
                    "2. “Normal” hat türünü ve istediğin ray rengini seç.\n" +
                    "3. Önce " + TutorialCityName(TutorialStartCityIndex(false)) + " şehrine, ardından " + TutorialCityName(TutorialStartCityIndex(true)) + " şehrine tıkla. İkinci seçimden sonra inşaat başlar.\n" +
                    "4. Çizginin yanında gösterilen maliyet ve tahmini süreyi kontrol et. İnşaat, oyun zamanı ilerledikçe tamamlanır.\n\n" +
                    "Ray çizimini “İptal” düğmesi veya Esc ile iptal edebilirsin. R tuşu ray çizme modunu açıp kapatır.",
                    null, TutorialCityName(TutorialStartCityIndex(false))
                },
                new[]
                {
                    "Hat türleri ve inşaat",
                    "Trenlerin kullanabileceği altyapı, tren tipiyle uyumlu olmalıdır.\n\n" +
                    "• Normal hat: Buharlı ve dizel trenler kullanabilir. Elektrikli tren için tamamlanmış normal hatta ayrıca elektrifikasyon satın alıp tamamlamalısın.\n" +
                    "• Hızlı tren hattı: Yalnızca hızlı trenler için özel altyapıdır.\n" +
                    "• Maglev hattı: Maglev trenleri için ayrı ve daha maliyetli altyapıdır.\n\n" +
                    "İnşaat sırasında haritadaki ilerleme çizgisi yapım oranını gösterir. “Ray Ağı” bölümünden hatlarını inceleyebilir, silebilir veya elektrifikasyon işlemlerini yönetebilirsin. Hat türü seçimini inşaata başlamadan önce kontrol et.",
                    null, null
                },
                new[]
                {
                    "Yolcu talebi ve şirket geliri",
                    "Açık şehirlerde yolcular zamanla birikir. Yolcuların gitmek istedikleri şehirler vardır; trenler uygun güzergâhlarda bu yolcuları taşır.\n\n" +
                    "• “Yolcu Talebi” sekmesinde bekleyen yolcu sayılarını ve hedeflerini incele. Doğrudan bağlantı yoksa yolcular uygun Hub merkezlerinde aktarma yapabilir.\n" +
                    "• Trenlerin durakları ve hat bağlantıları doğru olmalı. Uyumsuz veya tamamlanmamış raylarda sefer yapılamaz.\n" +
                    "• Tren satın alma, hat inşaatı, elektrifikasyon ve istasyon geliştirmeleri gider oluşturur; taşımacılık gelir üretir.\n" +
                    "• “Performans” sekmesinden performansını incele. Az yolcu taşıyan veya zarar eden güzergâhları yeniden düzenle.\n\n" +
                    "Unutma: Şirketin tek bir kasası vardır. Ülkeler arasında geçiş yaptığında bakiye sıfırlanmaz; kazanç ve harcamaların ortak şirket bütçesine yansır.",
                    "Devam", null
                },
                new[]
                {
                    "Şehirleri aç ve geliştir",
                    "Ağın büyüdükçe yeni şehirleri açman gerekir. Haritadaki kilitli bir şehre ilk kez tıkladığında açılış bedeli görünür. Aynı şehre üç saniye içinde tekrar tıklarsan ve yeterli paran varsa şehir açılır. Eğitimde pembe halkayla işaretlenen " + TutorialNextCityName() + " şehrinde deneyebilirsin. Yalnızca yakındaki bir şehri açman yeterli. Bu şehri açtıktan sonra sonraki adıma geçebilir, ilk trenini kurup ara durak seçmeyi öğrenebilirsin.\n\n" +
                    "Bir şehir seçtiğinde açılan şehir panelinden geliştirmelerini yönetebilirsin:\n" +
                    "• Hub: Şehri ana aktarma merkezi yapar veya Hub özelliğini kapatır.\n" +
                    "• Peron: İstasyonda aynı anda hizmet verebilecek tren sayısını artırır.\n" +
                    "• Yükselt: Şehir seviyesini artırarak yolcu kapasitesini ve üretimini geliştirir.\n\n" +
                    "Tüm geliştirmeler ücretlidir. Satın almadan önce gösterilen maliyeti ve şirket bakiyeni kontrol et.",
                    null, TutorialNextCityName()
                },
                new[]
                {
                    "İlk yolcu trenini işlet",
                    "Yakındaki bir şehri açtın. Şimdi ilk yolcu seferini oluşturalım. Sağdaki panelden “Yolcu Trenleri” sekmesini aç.\n\n" +
                    "1. “Nereden” alanından kalkış şehrini, “Nereye” alanından varış şehrini seç. Bu iki şehir güzergâhın başlangıç ve bitiş noktalarıdır.\n" +
                    "2. Hemen altındaki “Ara duraklar” listesine bak. Trenin uğramasını istediğin şehir satırına tıkla. Satırın işaretlenmesi ve ✓ simgesi, durağın seçildiği anlamına gelir. Tekrar tıklarsan seçim kaldırılır.\n" +
                    "3. Şimdi üçüncü açtığın şehri ara durak olarak seçmeyi dene. Kalkış ve varış şehirleri zaten otomatik belirlendiği için yalnızca arada uğramasını istediğin şehirleri seçmelisin.\n" +
                    "4. Tren tipini seç. Elektrikli tren için elektrifikasyon; hızlı tren için hızlı hat; Maglev için Maglev hattı gerekir.\n" +
                    "5. İstersen tren adı ve sefer saatleri belirle, ardından satın alma düğmesine bas. Tren seçtiğin duraklara sırayla uğrar.\n\n" +
                    "Bir şehir listede görünmüyorsa istasyonunun açık ve tamamlanmış, uyumlu raylarla güzergâha bağlı olduğundan emin ol.",
                    null, null
                },
                new[]
                {
                    "Zaman, yük ve turistik seferler",
                    "Oyun zamanı gerçek zamandan hızlı akar. Duraklat düğmesi simülasyonu durdurur; 1× / 2× / 4× / 8× seçenekleri akış hızını değiştirir. Yolcu trenleri saat tanımlanmadıysa varsayılan olarak 06:00–22:00 arasında iki saatte bir kalkar. Hızlı tren ve Maglev 00:00–06:00 arasında sefere başlamaz; yük trenleri bu zaman aralığında çalışır.\n\n" +
                    "YÜK TAŞIMACILIĞI\n" +
                    "• “Yük & Lojistik” sekmesinde sözleşme seç. Standart sözleşmeler 3 gün, acil sözleşmeler 1 gün, uzun mesafe sözleşmeleri 5 gün içinde teslim edilmelidir.\n" +
                    "• Çıkış şehrini seç, uygun ve boşta olan yük trenini belirle, ardından “Gönder” düğmesine bas. Üretici şehirde stok ve varış noktasına uygun bağlantı bulunmalıdır.\n\n" +
                    "TURİSTİK SEFERLER\n" +
                    "• “Turistik Hatlar” sekmesinde lokomotif, vagon düzeni, kalkış-varış şehirleri, ara duraklar ve saatleri seçerek yeni bir turistik hat oluştur.\n" +
                    "• “Turistik Hatlar” sekmesindeki mevcut hatlar listesinden kurduğun hatları seçebilir, düzenleyebilir veya kaldırabilirsin.\n\n" +
                    "Mevsimler, bayramlar ve rastgele olaylar yolcu yoğunluğunu ve işletme koşullarını etkileyebilir.",
                    null, null
                },
                new[]
                {
                    "Ülkeler: yeni pazarlara açıl",
                    "RAILINE artık tek ülkelik bir oyun değil. “Ülkeler” bölümünden şirketinin faaliyet göstereceği ülkeleri görebilirsin. Kilitli ülkeler harita üzerinde işaretlenir; yeni ülke açmak için ülkenin kilidini satın alman gerekir.\n\n" +
                    "• Ülke açma bedeli nüfusa göre üç kademelidir: 10 milyonun altındaki ülkeler 50.000 ₺, 10–50 milyon nüfuslu ülkeler 150.000 ₺, 50 milyonun üzerindeki ülkeler 250.000 ₺. Satın alma ortak şirket bakiyenden yapılır. Yeterli paran yoksa önce mevcut ağında gelirini artır.\n" +
                    "• Kilidini açtığın ülkeyi “Ülkeler” sekmesinden seçerek o ülkenin haritasına geçebilirsin. Ülke değiştirirken mevcut ülkedeki ilerlemen kaydedilir.\n" +
                    "• Her ülkenin şehirleri, istasyonları, rayları ve trenleri kendi ülke kaydında tutulur. Bir ülkeye geçtiğinde o ülkenin ağı yüklenir; diğer ülkelerde kurduğun altyapı kaybolmaz.\n" +
                    "• Ülkeler arasında geçiş yapmak yeni şirket veya yeni bakiye oluşturmaz. Tüm ülkelerde aynı demiryolu şirketini yönetirsin; para kasası ortaktır.\n\n" +
                    "Ülkeler haritasında kilitli ve açık ülkeleri ayırt edebilir, yeni ülke satın alarak şirketinin coğrafi kapsamını genişletebilirsin.",
                    null, null
                },
                new[]
                {
                    "Uluslararası demiryolu bağlantıları",
                    "Birden fazla ülkede faaliyet gösterdiğinde uluslararası demiryolu bağlantıları kurabilirsin. Komşu kara ülkeleri arasında veya oyunun desteklediği deniz geçişlerinde iki ülkenin şehirlerini birbirine bağlamayı deneyebilirsin.\n\n" +
                    "• Uluslararası hatlar haritada turkuaz renkle ve “INT” etiketiyle gösterilir.\n" +
                    "• Kara sınırı geçişlerinde normal inşaat maliyetine ek ücret uygulanır. Deniz geçişleri daha pahalıdır ve mesafe sınırına tabidir; inşaata başlamadan önce gösterilen maliyeti incele.\n" +
                    "• Bağlantı kurabilmek için ilgili ülkelerin açık olması ve seçilen şehirlerin kullanılabilir durumda bulunması gerekir.\n" +
                    "• Hat türü ve tren uyumluluğunu uluslararası güzergâh için de kontrol et.\n\n" +
                    "“Uluslararası Trenler” sekmesinden ülkelerdeki trenlerini ve bağlantı seçeneklerini takip edebilirsin. Bu ekran şirketinin farklı ülkelerdeki operasyonlarını tek yerden görmene yardımcı olur.",
                    null, null
                },
                new[]
                {
                    "Tek şirket: küresel yönetim",
                    "Tüm ülkeler aynı şirketin parçasıdır. Ülke değiştirmen şirketin kasasını, sahipliğini veya genel hedefini değiştirmez. Her ülkenin operasyonel ağı ayrı kaydedilir; şirket bütçesi ise ortaktır.\n\n" +
                    "“Performans” ve “Hedefler” bölümlerinde şirketinin durumunu takip et. Genel bakışta açık ülkeler, toplam istasyonlar, tamamlanmış raylar, tren filosu, kazanılan gelir ve tamamlanan başarımlar ülke kayıtları bir araya getirilerek gösterilir.\n\n" +
                    "Ülkelerin kendi haritalarında şehir açma, hat inşa etme, tren çalıştırma ve geliştirme işlemlerini sürdürürken şirketinin genel büyümesini de takip edebilirsin. Bir ülkede elde ettiğin kazanç başka bir ülkedeki yeni yatırımını finanse edebilir.",
                    "Devam", null
                },
                new[]
                {
                    "Olaylar, başarımlar ve görevler",
                    "İşletmen büyüdükçe yeni hedefler ve beklenmedik durumlarla karşılaşırsın.\n\n" +
                    "• “Olay Merkezi” bölümünde arıza, sinyal, heyelan, elektrik ve hava koşulları gibi olayları incele. Sunulan müdahaleleri ve maliyetlerini değerlendirerek karar ver.\n" +
                    "• Olayların içeriği bulunduğun ülkeye göre değişebilir; ülkenin koşullarına uygun olaylarla karşılaşabilirsin.\n" +
                    "• “Hedefler” bölümünden başarımları, ilerlemeyi ve ödülleri takip et. Başarımlar ülke ilerlemenle birlikte şirketinin genel gelişimini de destekler.\n" +
                    "• “Performans” bölümünü düzenli kontrol ederek ülke bazındaki performansını ve şirketinin toplam durumunu karşılaştır.\n\n" +
                    "Artık temel sistemleri biliyorsun. Önce bulunduğun ülkede sürdürülebilir bir gelir ağı kur, ardından yeni ülkeler aç ve uluslararası bir demiryolu şirketine dönüş!",
                    "Bitir", null
                }
            };
            // Başlık, açıklama ve eylem metinlerini aynı sözlük üzerinden çevir.
            // Şehir adları gibi dinamik içerikler eşleşen sabit ifadeler dışında korunur.
            foreach (var step in steps)
                for (int i = 0; i < step.Length; i++)
                    if (!string.IsNullOrEmpty(step[i])) step[i] = Localization.TranslateLegacy(step[i]);
            return steps;
        }
        public void Adv(int n) { if (tu == n) { tu++; NeedSave = true; } }

        // ---- Kayıt ----
        void ApplySave(SaveData sv)
        {
            if (sv == null || sv.lv == null || sv.lv.Length > D.Count) return;
            money = sv.m; delivered = sv.d;
            lv = new int[D.Count]; Array.Copy(sv.lv, lv, sv.lv.Length);
            tu = sv.tu; muted = sv.mu; gT = sv.gt; ftons = sv.ftons; tourists = sv.tourists;
            if (sv.st != null) { ST = sv.st; if (ST.cargo == null || ST.cargo.Length < 3) ST.cargo = new double[3]; }
            if (sv.ach != null) AU = new HashSet<string>(sv.ach);
            if (sv.q != null) QS = sv.q.ToList();
            if (sv.pl != null && sv.pl.Length <= D.Count)
                Array.Copy(sv.pl, plat, sv.pl.Length);
            if (sv.hubs != null)
            {
                var h = new HashSet<int>(sv.hubs);
                for (int i = 0; i < sv.lv.Length; i++) D[i].h = h.Contains(i);
            }
            if (sv.E != null)
            {
                E.Clear(); foreach (var o in eid) o.Clear(); foreach (var o in eidT) o.Clear();
                foreach (var s in sv.E)
                {
                    List<P2> pts = null;
                    if (s.pts != null && s.pts.Length > 0) { pts = new List<P2>(); for (int q = 0; q + 1 < s.pts.Length; q += 2) pts.Add(new P2(s.pts[q], s.pts[q + 1])); }
                    AddE(s.a, s.b, s.kl, string.IsNullOrEmpty(s.col) ? null : s.col, s.bs, s.done != 0 ? -1 : s.be, s.el, s.eb, s.ee, pts, s.seaCrossing);
                }
            }
        }

        public SaveData ToSave()
        {
            return new SaveData
            {
                m = money,
                countryId = CountryId,
                d = delivered,
                gt = gT,
                ftons = ftons,
                tourists = tourists,
                lv = lv,
                tu = tu,
                mu = muted,
                st = ST,
                ach = AU.ToArray(),
                q = QS.ToArray(),
                hubs = Enumerable.Range(0, D.Count).Where(i => D[i].h).ToArray(),
                pl = plat,
                E = E.Select(e => new SEdge
                {
                    a = e.a,
                    b = e.b,
                    kl = e.kl,
                    seaCrossing = e.seaCrossing,
                    col = e.col ?? "",
                    bs = e.bs,
                    be = e.be,
                    done = e.done ? 1 : 0,
                    el = e.el ? 1 : 0,
                    eb = e.eb,
                    ee = e.ee,
                    pts = e.pts.SelectMany(p => new[] { p.X, p.Y }).ToArray()
                }).ToArray(),
                tr = trains.Select(t => new STrain
                {
                    trainId = t.trainId,
                    ownerCountryId = t.ownerCountryId,
                    ty = t.ty,
                    name = t.name,
                    kind = t.kind.ToString(),
                    price = t.price,
                    P = (t.kind == 'f' ? (t.state == TState.Idle ? t.P : new List<int> { t.P[t.P.Count - 1] }) : t.P).ToArray(),
                    st = (t.kind == 'f' ? new List<bool> { true } : t.st).ToArray(),
                    sched = (t.kind == 'f' ? new List<int>() : t.sched).ToArray(),
                    cfg = t.x != null ? t.x.cfg : 0,
                    exK = t.x != null ? t.x.exK : 0,
                    exY = t.x != null ? t.x.exY : 0
                }).ToArray()
            };
        }
    }
}