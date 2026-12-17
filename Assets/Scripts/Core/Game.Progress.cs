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

        const double AchievementRewardScale = .25; // Başarım ödülleri: erken oyunda ekonomiyi şişirmesin.
        void A(string id, string cat, string n, string d, Func<double[]> fn, double r) { AC.Add(new Ach { id = id, cat = cat, n = n, d = d, fn = fn, r = Math.Max(10, Math.Round(r * AchievementRewardScale)) }); }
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
            { int n = (int)q[0]; A("lv" + n, "Ekonomi", (string)q[1], "Bir şehri " + n + ". seviyeye yükselt", () => V(Big(lv.Select(x => (double)x)), n), (int)q[2]); }
            A("pl4", "Ekonomi", "Çok Peronlu", "Bir istasyonda 4 peron", () => V(Big(plat.Select(x => (double)x)), 4), 2500);
            A("pl6", "Ekonomi", "Dev Terminal", "Bir istasyonda 6 peron", () => V(Big(plat.Select(x => (double)x)), 6), 10000);
            foreach (var q in new object[][] { new object[] { 100, "İlk Yük", 500 }, new object[] { 1000, "Bin Ton", 5000 }, new object[] { 10000, "On Bin Ton", 40000 } })
            { int n = (int)q[0]; A("ft" + n, "Yük", (string)q[1], N0(n) + " ton yük taşı", () => V(ftons, n), (int)q[2]); }
            foreach (var q in new object[][] { new object[] { 1, "İlk Sipariş", 800 }, new object[] { 10, "Güvenilir Taşıyıcı", 6000 }, new object[] { 25, "Lojistik Devi", 30000 } })
            { int n = (int)q[0]; A("fo" + n, "Yük", (string)q[1], n + " yük siparişi teslim et", () => V(ST.orders, n), (int)q[2]); }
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
            { int n = (int)q[0]; A("dy" + n, "Zaman", (string)q[1], n + " oyun günü hayatta kal", () => V(Math.Floor(Gm() / 1440), n), (int)q[2]); }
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
            var countryCatalogAsset = UnityEngine.Resources.Load<UnityEngine.TextAsset>("Data/Countries");
            if (countryCatalogAsset != null)
            {
                try
                {
                    var countryCatalog = UnityEngine.JsonUtility.FromJson<CountryCatalogFile>(countryCatalogAsset.text);
                    var countryDefinition = CountryCatalog.Find(countryCatalog, CountryId);
                    if (countryDefinition != null) capitalName = countryDefinition.capital;
                }
                catch { }
            }
            int capitalIndex = -1;
            if (!string.IsNullOrEmpty(capitalName))
                capitalIndex = nationalCities.Where(i => D[i].n == capitalName).DefaultIfEmpty(-1).First();
            string nationalPrefix = "nat_" + CountryId + "_";
            A(nationalPrefix + "capital", "Ülkeye Özel", CountryName + " Başkenti",
                (capitalName ?? "Başkent") + " şehrinde istasyon aç",
                () => V(capitalIndex >= 0 && lv[capitalIndex] > 0 ? 1 : 0, 1), 3500);
            A(nationalPrefix + "cities", "Ülkeye Özel", CountryName + " Ağı",
                CountryName + " içinde 10 şehirde istasyon aç",
                () => V(nationalCities.Count(i => lv[i] > 0), Math.Min(10, nationalCities.Count)), 6000);
            A(nationalPrefix + "rails", "Ülkeye Özel", CountryName + " Demir Omurgası",
                CountryName + " içinde 500 km ray tamamla",
                () => V(E.Where(x => x.done && nationalCities.Contains(x.a) && nationalCities.Contains(x.b)).Sum(x => (double)x.km), 500), 9000);
            A(nationalPrefix + "tour", "Ülkeye Özel", CountryName + " Turizm Rotası",
                CountryName + " şehirleri arasında turistik tren işlet",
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
                if (!q.d && QV[q.k]() - q.b >= q.t) { q.d = true; ST.qdone++; money += q.r; tot += q.r; got.Add("Görev: " + QD[q.k].n(q.t)); }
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
                QS.Add(new Quest { k = kk, t = tt, b = QV[kk](), r = Math.Max(10, Math.Round(QD[kk].r(tt) * .35)), u = now + 3 * 1440, d = false });
            }
        }

        // ---- Eğitim ----
        public string[][] TS()
        {
            return new[]
            {
                new[]
                {
                    "RAILINE'e hoş geldin",
                    "Amacın, " + D.Count + " " + Data.Unit + " şehrini demiryolu ağıyla birbirine bağlayıp yolcu ve yük taşıyarak sürdürülebilir bir şirket kurmak.\n" +
                    "Eğitim boyunca turuncu, hareketli oklar ve yanıp sönen halkalar yapman gereken düğmeyi veya şehri gösterecek. Kartın içinden metni kaydırabilir, Önceki/Sonraki ile adımlar arasında dolaşabilirsin.\n\n" +
                    "HARİTAYI OKU\n" +
                    "• Küçük daireler şehirleri, büyük kareler ana merkezleri (Hub) gösterir. Açık şehirler kullanılabilir; kilitli şehirleri ücretini ödeyerek açarsın.\n" +
                    "• Haritayı sol tuşla basılı tutup sürükleyerek gez. Fare tekerleğiyle imlecin bulunduğu noktaya yakınlaş; üstteki + / − düğmeleriyle zoom yap, “Sığdır” ile tüm ülkeye dön.\n\n" +
                    "ÜST BİLGİLER\n" +
                    "• Bakiye: harcanabilir paran. Net kazanç/sn: gelir ve giderlerin saniyelik farkı. Taşınan yolcu ve tren sayısı filonun performansını gösterir.\n" +
                    "• Bağlı il, açtığın şehir sayısını; saat/tarih ise oyun zamanını gösterir. Oyun duraklatılabilir ve hızlandırılabilir.",
                    "Başla", null
                },
                new[]
                {
                    "İlk demiryolu hattını çiz",
                    "Şimdi ilk iki şehri birbirine bağlayacaksın. Eğitim sırasında haritada pembe halkayla işaretlenen şehir hedefini takip et.\n\n" +
                    "1. Haritanın üstündeki “Ray çiz: Kapalı” düğmesine bas. Düğme “Açık” olur; hat türü ve renk seçenekleri görünür.\n" +
                    "2. İlk deneme için “Normal” hat türünü ve istediğin ray rengini seç.\n" +
                    "3. Önce " + D[S0[0]].n + " şehrine bir kez tıkla. Bu, hattın başlangıç noktasıdır.\n" +
                    "4. Ardından " + D[S0[S0.Length - 1]].n + " şehrine tıkla. İmleci oynattığında geçici ray çizgisi fareyi takip eder; ikinci şehre tıklayınca hat inşaatı başlar.\n" +
                    "5. Haritada çizginin yanında maliyet ve tahmini süre gösterilir. Aynı türde hat zaten varsa yeniden çizilemez.\n\n" +
                    "Ray çizimini bitirmek veya vazgeçmek için “İptal” düğmesine basabilir ya da Esc tuşunu kullanabilirsin. R ray modunu açıp kapatır; Esc ray modu açıksa çizimi iptal eder, kapalıysa sağ üstteki ☰ oyun menüsünü açar.",
                    null, Data.TutHub
                },
                new[]
                {
                    "Hat türleri ve inşaat",
                    "Üç hat türü vardır; trenin kullanacağı hatla tren tipi uyumlu olmalıdır.\n\n" +
                    "• Normal hat: Buharlı ve dizel trenler burada çalışır. Elektrikli tren kullanmak için tamamlanmış normal hatta ayrıca elektrifikasyon satın alıp tamamlamalısın.\n" +
                    "• Hızlı tren hattı: Yalnızca hızlı trenler için özel altyapıdır. Normal hatta hızlı tren çalışmaz.\n" +
                    "• Maglev hattı: Maglev trenleri için ayrı ve daha pahalı altyapıdır.\n\n" +
                    "İnşaat anında tamamlanmaz. Haritadaki kesikli/ilerleyen çizgi yapım oranını gösterir. Oyun çalıştıkça ray tamamlanır; üstteki 1×, 2×, 4× ve 8× hız seçenekleriyle bekleme süresini yönetebilirsin. Hattı silmek veya elektrifikasyonunu tamamlamak için “Raylar” bölümünü kullan.",
                    null, null
                },
                new[]
                {
                    "İlk yolcu trenini işlet",
                    "Rayın tamamen bittiğinde sağdaki açılır bölümden “Trenler” sekmesini seç. İlk trenini şu sırayla kur:\n\n" +
                    "1. “Nereden” alanında kalkış şehrini, “Nereye” alanında varış şehrini seç. Bu iki şehir arasında tren tipinin kullanabileceği tamamlanmış hat bulunmalı.\n" +
                    "2. “Tren tipi” listesinden Buharlı veya Dizel gibi uygun bir tren seç. Elektrikli tren için elektrifikasyon; Hızlı Tren için hızlı hat; Maglev için Maglev hattı gerekir.\n" +
                    "3. Güzergâhta ara şehirler varsa durak kutularını işaretle. Kalkış ve varış şehirleri otomatik belirlenir. Hub şehirleri ilk durak önerilerinde öne çıkar.\n" +
                    "4. İstersen tren adı yaz ve sefer saatleri ekle. Saat eklemezsen tren varsayılan tarifeyi kullanır.\n" +
                    "5. Uygun hat ve yeterli bakiye varsa “Hattı kur” düğmesine bas. Tren satın alınır ve belirlediğin güzergâhta çalışmaya başlar.",
                    null, null
                },
                new[]
                {
                    "Yolcu talebi ve kazanç",
                    "Açık şehirlerde yolcular zamanla birikir. Yolcuların her birinin gitmek istediği bir şehir vardır; trenler güzergâhları bu isteklere göre yolcu taşır.\n\n" +
                    "• “Talep” sekmesinde bekleyen yolcu sayısını ve gitmek istedikleri şehirleri görebilirsin. Doğrudan hat yoksa yolcular uygun Hub merkezlerinde aktarma yapabilir.\n" +
                    "• Bir trenin kalkış-varış güzergâhı, durakları ve tren tipi doğru olmalı. Boş veya uyumsuz hat üzerinde tren sefer yapamaz.\n" +
                    "• Bakiye ve net kazanç göstergelerini takip et. Tren satın alma, hat inşaatı, elektrifikasyon ve istasyon geliştirmeleri para harcar; seferler gelir üretir.\n" +
                    "• “Rapor” sekmesinden hatların ve trenlerin gelir/gider durumunu kontrol et. Zarar eden veya az yolcu taşıyan güzergâhları yeniden düzenle.",
                    "Tamam", null
                },
                new[]
                {
                    "Ağını büyüt ve zamanı yönet",
                    "Ağın büyüdükçe yeni şehirleri açman gerekir. Haritadaki kilitli bir şehre ilk kez tıkladığında açılış bedeli görünür. Aynı şehre üç saniye içinde tekrar tıklarsan ve yeterli paran varsa şehir açılır. Eğitimde pembe halkayla işaretlenen " + D[Math.Min(D.Count - 1, S0[S0.Length - 1] + 1)].n + " şehrinde deneyebilirsin.\n\n" +
                    "“Şehirler” bölümünde açık şehirlerin kartlarında üç geliştirme bulunur:\n" +
                    "• Hub: Şehri ana aktarma merkezi yapar veya Hub özelliğini kapatır. Büyük kare simge Hub şehrini gösterir.\n" +
                    "• Peron: İstasyonda aynı anda hizmet verebilecek tren sayısını artırır.\n" +
                    "• Yükselt: Şehir seviyesini artırır; yolcu kapasitesi ve yolcu üretimi yükselir. Her geliştirme ücretlidir, satın almadan önce gösterilen tutarı kontrol et.\n\n" +
                    "ZAMAN VE SEFERLER\n" +
                    "Oyun saati gerçek zamandan hızlı akar. Üst sağdaki kontrolleri kullan:\n" +
                    "• Duraklat: Simülasyonu durdurur; haritayı inceleyebilir ve menülerde işlem yapabilirsin.\n" +
                    "• 1× / 2× / 4× / 8×: Oyun akış hızını değiştirir. İnşaat beklerken hızlandır; yeni hat çizerken veya tarifeyi ayarlarken yavaşlat.\n" +
                    "• Sefer saati eklemezsen yolcu trenleri varsayılan olarak 06:00–22:00 arasında iki saatte bir kalkar. Saat eklersen tren seçtiğin saatlerde hareket eder.\n" +
                    "• Hızlı tren ve Maglev 00:00–06:00 arasında sefere başlamaz. Gece yola çıkmış trenler son durağa kadar ilerleyebilir. Yük trenleri ise 00:00–06:00 aralığında çalışır.\n" +
                    "Gece haritası kararır; mevsimler, bayramlar ve olaylar yolcu yoğunluğunu değiştirebilir.",
                    null, Data.TutUnlock
                },
                new[]
                {
                    "Yük, turistik hatlar ve hedefler",
                    "Temel yolcu ağını kurduktan sonra diğer oyun sistemlerini kullanabilirsin.\n\n" +
                    "YÜK TAŞIMACILIĞI\n" +
                    "• “Yük & Lojistik” bölümündeki taleplerden birini seç. Standart sözleşmeler 3 gün, acil sözleşmeler 1 gün, uzun mesafe sözleşmeleri 5 gün içinde teslim edilmelidir.\n" +
                    "• Acil sözleşmeler zamanında teslimde +%90, uzun mesafe sözleşmeleri +%75 ödül verir; gecikme durumunda özel sözleşme geliri azalır. Üretici şehirde yeterli stok ve varış şehri için uygun bağlantı bulunmalı.\n" +
                    "• Çıkış şehrini seç. Boşta yük trenini belirleyip “Gönder” düğmesine bas. Yük trenleri 00:00–06:00 arasında kalkar.\n\n" +
                    "TURİSTİK SEFERLER\n" +
                    "• “Turistik” bölümünün üstündeki “Yeni turistik hat oluştur” alanı yeni hat kurmak içindir. Lokomotifi, vagon düzenini, kalkış-varış şehirlerini, ara durakları ve sefer saatlerini seçip oluştur düğmesine bas.\n" +
                    "• Alt taraftaki “Mevcut hatlar” bölümü daha önce oluşturduğun turistik trenleri listeler. Buradan bir hattı seçebilir, düzenleyebilir veya kaldırabilirsin. Turistik trenler hızlı tren/Maglev hattına giremez.\n\n" +
                    "BAŞARIMLAR VE GÖREVLER\n" +
                    "• “Olay Merkezi” bölümünde grev, arıza, sinyal, heyelan, elektrik ve hava olaylarına ücretli müdahaleyle hemen çözüm bulabilirsin. Müdahale maliyetini onaylamadan önce kontrol et.\n" +
                    "• “Hedefler” bölümünde başarımları, ilerlemeyi ve ödülleri gör. “Performans” bölümünü düzenli kontrol ederek ağını büyüt.",
                    "Bitir", null
                }
            };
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