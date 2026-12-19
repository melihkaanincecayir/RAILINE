// OTOMATİK ÜRETİLDİ: RAILINE_prototip.html içindeki CT veri bloğundan.
using System.Collections.Generic;
namespace Railine
{
    public class CargoDef { public string n, col; public double rate; public string[] from, to; }
    public class FreightDef { public string n, col; public int cap, sp, cost; public double ox; }
    public class TouristDef { public string n, desc; public string[] stops; }
    public static class Data
    {
        public const string Key = "rayli-turkiye-v5"; public const string Title = "RAILINE"; public const string Unit = "il";
        public const double Lon0 = 25.6, Lat0 = 42.4, Kx = 86.5, Ky = 111, MapW = 1670, MapH = 733;
        public const string Cities = "Adana,35.32,37.0|Adıyaman,38.28,37.76|Afyonkarahisar,30.54,38.76|Ağrı,43.05,39.72|Aksaray,34.03,38.37|Amasya,35.83,40.65|Ankara,32.85,39.93|Antalya,30.71,36.9|Ardahan,42.7,41.11|Artvin,41.82,41.18|Aydın,27.84,37.85|Balıkesir,27.89,39.65|Bartın,32.34,41.64|Batman,41.13,37.88|Bayburt,40.23,40.26|Bilecik,29.98,40.15|Bingöl,40.5,38.88|Bitlis,42.12,38.4|Bolu,31.61,40.73|Burdur,30.29,37.72|Bursa,29.06,40.18|Çanakkale,26.41,40.15|Çankırı,33.62,40.6|Çorum,34.95,40.55|Denizli,29.09,37.78|Diyarbakır,40.22,37.91|Düzce,31.16,40.84|Edirne,26.56,41.68|Elazığ,39.22,38.67|Erzincan,39.49,39.75|Erzurum,41.27,39.9|Eskişehir,30.52,39.78|Gaziantep,37.38,37.07|Giresun,38.39,40.91|Gümüşhane,39.48,40.46|Hakkari,43.74,37.58|Hatay,36.16,36.4|Iğdır,44.04,39.92|Isparta,30.55,37.76|İstanbul,28.98,41.01|İzmir,27.14,38.42|Kahramanmaraş,36.94,37.58|Karabük,32.62,41.2|Karaman,33.22,37.18|Kars,43.09,40.6|Kastamonu,33.78,41.38|Kayseri,35.48,38.73|Kırıkkale,33.51,39.85|Kırklareli,27.22,41.74|Kırşehir,34.16,39.15|Kilis,37.12,36.72|Kocaeli,29.92,40.77|Konya,32.48,37.87|Kütahya,29.98,39.42|Malatya,38.31,38.35|Manisa,27.43,38.61|Mardin,40.74,37.31|Mersin,34.64,36.8|Muğla,28.36,37.22|Muş,41.49,38.74|Nevşehir,34.71,38.62|Niğde,34.68,37.97|Ordu,37.88,40.98|Osmaniye,36.25,37.07|Rize,40.52,41.02|Sakarya,30.4,40.76|Samsun,36.33,41.29|Siirt,41.94,37.93|Sinop,35.15,42.03|Sivas,37.02,39.75|Şanlıurfa,38.79,37.16|Şırnak,42.46,37.52|Tekirdağ,27.51,40.98|Tokat,36.55,40.31|Trabzon,39.72,41.0|Tunceli,39.55,39.11|Uşak,29.41,38.68|Van,43.38,38.49|Yalova,29.27,40.65|Yozgat,34.81,39.82|Zonguldak,31.8,41.45";
        public const string Pop = "2270,635,745,510,430,335,5800,2700,95,170,1130,1260,200,640,85,225,285,350,320,270,3220,570,195,530,1060,1810,410,410,590,240,740,910,2150,450,140,280,1660,205,440,15650,4480,1170,250,255,285,380,1440,280,365,245,145,2100,2300,580,810,1470,870,1920,1050,410,310,370,760,560,345,1100,1380,330,220,640,2150,570,1170,600,820,85,370,1130,290,420,590";
        public static readonly string[] Hubs = new string[] { "İstanbul", "Ankara", "İzmir", "Eskişehir", "Afyonkarahisar", "Konya", "Kayseri", "Sivas", "Malatya", "Adana", "Erzurum", "Diyarbakır" };
        public const string Outline = "26.33,41.71|26.60,41.88|26.98,41.98|27.50,41.93|28.02,41.98|28.00,41.82|28.10,41.60|28.35,41.42|28.65,41.30|29.07,41.23|29.15,41.22|29.60,41.19|30.20,41.16|30.75,41.12|31.15,41.13|31.45,41.30|31.80,41.52|32.05,41.62|32.38,41.78|32.80,41.92|33.05,41.95|33.76,42.03|34.40,42.03|34.95,42.12|35.15,42.09|35.30,42.00|35.28,41.86|35.60,41.70|35.95,41.76|36.15,41.58|36.35,41.40|36.70,41.40|37.00,41.28|37.30,41.18|37.50,41.09|37.90,41.04|38.40,40.99|38.90,40.98|39.40,41.05|39.75,41.05|40.20,41.08|40.55,41.07|40.95,41.20|41.20,41.32|41.42,41.46|41.55,41.54|41.80,41.54|42.05,41.50|42.45,41.47|42.72,41.58|42.88,41.57|43.20,41.33|43.45,41.12|43.62,40.78|43.65,40.48|43.90,40.25|44.25,40.04|44.60,39.93|44.82,39.66|44.55,39.46|44.40,39.40|44.25,39.15|44.10,38.95|44.30,38.55|44.42,38.25|44.55,37.95|44.62,37.62|44.80,37.18|44.50,37.03|44.15,37.10|43.75,37.22|43.30,37.28|42.90,37.37|42.35,37.10|41.70,37.07|41.20,37.07|40.70,37.10|40.10,36.88|39.50,36.70|38.90,36.70|38.20,36.90|37.90,36.82|37.60,36.65|37.15,36.62|36.70,36.80|36.60,36.45|36.45,36.22|36.20,36.15|36.00,35.95|35.92,35.82|35.95,36.05|35.88,36.40|36.15,36.62|36.22,36.82|36.12,36.95|35.85,36.88|35.62,36.70|35.38,36.56|35.00,36.72|34.64,36.78|34.30,36.55|33.95,36.35|33.40,36.17|32.83,36.03|32.30,36.25|32.00,36.52|31.45,36.76|31.00,36.80|30.72,36.84|30.55,36.60|30.40,36.28|29.95,36.20|29.64,36.18|29.35,36.25|29.10,36.58|28.80,36.72|28.27,36.80|27.80,36.72|27.38,36.67|27.60,36.93|27.30,37.02|27.22,37.40|27.17,37.80|26.88,38.15|26.35,38.20|26.28,38.38|26.55,38.45|26.40,38.68|26.78,38.72|26.88,39.06|26.70,39.28|26.85,39.52|26.35,39.48|26.05,39.48|26.15,39.78|26.18,40.00|26.17,40.04|26.30,40.30|26.70,40.50|26.40,40.62|26.20,40.65|26.03,40.78|26.15,40.90|26.38,41.00|26.60,41.30|26.52,41.55";
        public static readonly string[] Seas = new string[] { "26.70,40.40|27.10,40.58|27.50,40.93|27.95,40.94|28.25,40.97|28.55,40.98|28.85,40.95|29.02,40.97|29.15,40.88|29.30,40.78|29.62,40.74|29.95,40.76|29.62,40.70|29.40,40.71|29.22,40.70|29.12,40.45|28.85,40.36|28.40,40.38|27.97,40.32|27.75,40.40|27.60,40.38|27.10,40.35|26.80,40.35" };
        public static readonly string[] Straits = new string[] { "26.17,40.04|26.40,40.15|26.58,40.30|26.72,40.40", "29.02,40.97|29.07,41.10|29.13,41.22" };
        public static readonly string[] StartCities = new string[] { "Ankara", "Eskişehir" };
        public const double StartMoney = 420; public const string StartRef = "Ankara"; public const int MaxHubs = 20;
        public const string TutHub = "Ankara", TutCity = "Eskişehir", TutUnlock = "Kırıkkale";
        public static readonly string[] SeasonTour = new string[] { "Antalya", "Muğla", "Nevşehir", "Aydın", "Çanakkale" };
        public static readonly string[] SeasonEast = new string[] { "Erzurum", "Kars", "Ağrı", "Ardahan", "Erzincan", "Bayburt", "Van", "Hakkari", "Muş", "Bitlis", "Bingöl", "Tunceli", "Iğdır", "Gümüşhane", "Şırnak" };
        public static readonly string[] Ports = new string[] { "İzmir", "Mersin", "Hatay", "İstanbul", "Kocaeli", "Samsun" };
        public static readonly CargoDef[] Cargo = new CargoDef[]{
 new CargoDef{n="Kömür",col="#4b5563",rate=0.004,from=new string[]{"Zonguldak","Kütahya","Manisa","Kahramanmaraş","Bolu"},to=new string[]{"İzmir","Mersin","Hatay","Kocaeli","Ankara","Eskişehir","Adana"}},
 new CargoDef{n="Tahıl",col="#d4a017",rate=0.005,from=new string[]{"Konya","Şanlıurfa","Edirne","Diyarbakır","Eskişehir","Yozgat","Aksaray"},to=new string[]{"Mersin","İzmir","Hatay","İstanbul","Kocaeli","Samsun"}},
 new CargoDef{n="Konteyner",col="#2563eb",rate=0.008,from=new string[]{"Mersin","İzmir","Hatay","İstanbul","Kocaeli"},to=new string[]{"Ankara","Konya","Kayseri","Eskişehir","Gaziantep","Sivas","Malatya","Adana","Denizli","Bursa"}}};
        public static readonly FreightDef[] FreightTypes = new FreightDef[]{
 new FreightDef{n="Dizel Yük Lokomotifi",cap=400,sp=60,cost=3000,ox=0.9,col="#7c4a1e"},
 new FreightDef{n="Elektrikli Yük Treni",cap=900,sp=90,cost=15000,ox=1.5,col="#8b5cf6"},
 new FreightDef{n="Ağır Yük Treni",cap=1800,sp=110,cost=60000,ox=2.5,col="#0f766e"}};
        public static readonly string[] RegionNames = new string[] { "Marmara", "Ege", "Akdeniz", "İç Anadolu", "Karadeniz", "Doğu Anadolu", "Güneydoğu Anadolu" };
        public static readonly string[][] RegionCities = new string[][]{
 new string[]{"İstanbul","Kocaeli","Sakarya","Yalova","Bursa","Bilecik","Tekirdağ","Edirne","Kırklareli","Çanakkale","Balıkesir"},
 new string[]{"İzmir","Manisa","Aydın","Muğla","Denizli","Uşak","Afyonkarahisar","Kütahya"},
 new string[]{"Antalya","Isparta","Burdur","Mersin","Adana","Osmaniye","Hatay","Kahramanmaraş"},
 new string[]{"Ankara","Konya","Kayseri","Eskişehir","Sivas","Yozgat","Kırıkkale","Kırşehir","Nevşehir","Niğde","Aksaray","Karaman","Çankırı"},
 new string[]{"Samsun","Trabzon","Ordu","Giresun","Rize","Artvin","Sinop","Kastamonu","Bartın","Zonguldak","Karabük","Düzce","Bolu","Amasya","Tokat","Çorum","Gümüşhane","Bayburt"},
 new string[]{"Erzurum","Erzincan","Kars","Ağrı","Ardahan","Iğdır","Van","Bitlis","Muş","Bingöl","Tunceli","Elazığ","Malatya","Hakkari"},
 new string[]{"Gaziantep","Şanlıurfa","Diyarbakır","Mardin","Batman","Siirt","Şırnak","Adıyaman","Kilis"}};
        public static readonly string[][] LongTrips = new string[][] { new string[] { "İstanbul", "Kars" }, new string[] { "İstanbul", "Diyarbakır" }, new string[] { "İzmir", "Erzurum" }, new string[] { "Edirne", "Hakkari" }, new string[] { "Trabzon", "Mersin" } };
        public static readonly string[][] Corridors = new string[][] { new string[] { "İstanbul", "Ankara" }, new string[] { "Ankara", "Konya" }, new string[] { "Ankara", "Sivas" } };
        public static readonly TouristDef[] Tourist = new TouristDef[]{
 new TouristDef{n="Doğu Ekspresi",desc="Ankara’dan Kars’a Anadolu’yu boydan boya geçen efsanevi hat.",stops=new string[]{"Ankara","Kırıkkale","Yozgat","Sivas","Erzincan","Erzurum","Kars"}},
 new TouristDef{n="Boğaziçi Ekspresi",desc="İstanbul ile başkent arasında klasik yolculuk.",stops=new string[]{"İstanbul","Kocaeli","Sakarya","Bilecik","Eskişehir","Ankara"}},
 new TouristDef{n="Vangölü Ekspresi",desc="Doğu’nun göllerine uzanan manzaralı hat.",stops=new string[]{"Ankara","Kayseri","Malatya","Elazığ","Muş","Bitlis"}},
 new TouristDef{n="Güney Kurtalan Ekspresi",desc="Güneydoğu’nun tarihî şehirlerine yolculuk.",stops=new string[]{"Ankara","Kayseri","Malatya","Diyarbakır","Batman"}},
 new TouristDef{n="Ege Ekspresi",desc="İç Anadolu’dan Ege kıyısına.",stops=new string[]{"Eskişehir","Afyonkarahisar","Uşak","Manisa","İzmir"}},
 new TouristDef{n="Pamukkale Ekspresi",desc="Ege’nin termal ve antik şehirleri arasında kısa tur.",stops=new string[]{"İzmir","Aydın","Denizli"}}};
    }
}