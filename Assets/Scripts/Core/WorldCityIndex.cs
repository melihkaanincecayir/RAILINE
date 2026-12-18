// Dünya şehir kimlikleri ve eski ülke kayıtlarının indeks dönüştürücüsü.
using System;
using System.Collections.Generic;
using System.Linq;

namespace Railine
{
    [Serializable]
    public sealed class WorldCityRef
    {
        public string id;
        public string countryId;
        public string cityName;
    }

    // Ülke dosyalarının sırası değişse bile şehir kimliği değişmez:
    // COUNTRY_ID|NORMALIZED_CITY_NAME
    public sealed class WorldCityIndex
    {
        readonly List<WorldCityRef> cities = new List<WorldCityRef>();
        readonly Dictionary<string, int> indexById =
            new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);

        public IReadOnlyList<WorldCityRef> Cities { get { return cities; } }
        public int Count { get { return cities.Count; } }

        public WorldCityIndex(IEnumerable<WorldCityRef> source)
        {
            if (source == null) throw new ArgumentNullException("source");
            foreach (var item in source
                .Where(x => x != null)
                .OrderBy(x => Normalize(x.countryId), StringComparer.Ordinal)
                .ThenBy(x => NormalizeName(x.cityName), StringComparer.Ordinal))
            {
                string country = Normalize(item.countryId);
                string name = NormalizeName(item.cityName);
                if (country.Length == 0 || name.Length == 0) continue;
                string id = MakeId(country, name);
                if (indexById.ContainsKey(id)) continue;
                indexById.Add(id, cities.Count);
                cities.Add(new WorldCityRef { id = id, countryId = country, cityName = item.cityName.Trim() });
            }
        }

        public int IndexOf(string countryId, string cityName)
        {
            int index;
            return indexById.TryGetValue(MakeId(countryId, cityName), out index) ? index : -1;
        }

        public string[] GetIds()
        {
            return cities.Select(x => x.id).ToArray();
        }

        public static string MakeId(string countryId, string cityName)
        {
            string country = Normalize(countryId);
            string name = NormalizeName(cityName);
            return country.Length == 0 || name.Length == 0 ? "" : country + "|" + name;
        }

        static string Normalize(string value)
        {
            return (value ?? "").Trim().ToUpperInvariant();
        }

        static string NormalizeName(string value)
        {
            return (value ?? "").Trim().ToUpperInvariant();
        }

        // Bir ülkenin yerel şehir indekslerini deterministik dünya indekslerine taşır.
        // Kaynak SaveData değiştirilmez; eşleşmeyen tek bir şehir bile varsa işlem iptal olur.
        public static SaveData RemapCountrySave(SaveData source, string[] sourceCityIds, WorldCityIndex world)
        {
            if (source == null) return null;
            if (sourceCityIds == null) throw new ArgumentNullException("sourceCityIds");
            if (world == null) throw new ArgumentNullException("world");
            if (source.lv == null || source.lv.Length > sourceCityIds.Length)
                throw new InvalidOperationException("Ülke kaydındaki şehir dizisi kaynak şehir listesiyle eşleşmiyor.");

            int[] map = new int[sourceCityIds.Length];
            for (int i = 0; i < sourceCityIds.Length; i++)
            {
                string id = sourceCityIds[i] ?? "";
                int target;
                if (id.Length == 0 || !world.indexById.TryGetValue(id, out target))
                    throw new InvalidOperationException("Dünya şehir kimliği bulunamadı: " + id);
                map[i] = target;
            }

            var result = new SaveData
            {
                countryId = "WORLD",
                m = source.m, d = source.d, gt = source.gt, ftons = source.ftons, tourists = source.tourists,
                tu = source.tu, mu = source.mu, st = source.st, ach = source.ach, q = source.q
            };
            result.lv = new int[world.Count];
            result.pl = new int[world.Count];
            for (int i = 0; i < result.pl.Length; i++) result.pl[i] = 1;
            for (int i = 0; i < source.lv.Length; i++) result.lv[map[i]] = source.lv[i];
            if (source.pl != null)
            {
                if (source.pl.Length > sourceCityIds.Length)
                    throw new InvalidOperationException("Peron dizisi kaynak şehir listesinden uzun.");
                for (int i = 0; i < source.pl.Length; i++) result.pl[map[i]] = source.pl[i];
            }
            if (source.hubs != null)
            {
                result.hubs = new int[source.hubs.Length];
                for (int i = 0; i < source.hubs.Length; i++)
                {
                    int local = source.hubs[i];
                    if (local < 0 || local >= map.Length)
                        throw new InvalidOperationException("Hub şehir indeksi geçersiz: " + local);
                    result.hubs[i] = map[local];
                }
            }
            if (source.E != null)
            {
                result.E = new SEdge[source.E.Length];
                for (int i = 0; i < source.E.Length; i++)
                {
                    var edge = source.E[i];
                    if (edge == null || edge.a < 0 || edge.b < 0 || edge.a >= map.Length || edge.b >= map.Length)
                        throw new InvalidOperationException("Ray uç noktası geçersiz; kayıt dönüştürülmedi.");
                    result.E[i] = new SEdge
                    {
                        a = map[edge.a], b = map[edge.b], kl = edge.kl, el = edge.el,
                        done = edge.done, seaCrossing = edge.seaCrossing, col = edge.col,
                        bs = edge.bs, be = edge.be, eb = edge.eb, ee = edge.ee,
                        pts = edge.pts != null ? (double[])edge.pts.Clone() : null
                    };
                }
            }
            if (source.tr != null)
            {
                result.tr = new STrain[source.tr.Length];
                for (int i = 0; i < source.tr.Length; i++)
                {
                    var train = source.tr[i];
                    if (train == null) continue;
                    int[] stops = train.P != null ? new int[train.P.Length] : new int[0];
                    for (int j = 0; j < stops.Length; j++)
                    {
                        int local = train.P[j];
                        if (local < 0 || local >= map.Length)
                            throw new InvalidOperationException("Tren durak indeksi geçersiz; kayıt dönüştürülmedi.");
                        stops[j] = map[local];
                    }
                    result.tr[i] = new STrain
                    {
                        ty = train.ty, name = train.name, P = stops,
                        st = train.st != null ? (bool[])train.st.Clone() : null,
                        sched = train.sched != null ? (int[])train.sched.Clone() : null,
                        kind = train.kind, price = train.price, cfg = train.cfg, exK = train.exK, exY = train.exY
                    };
                }
            }
            return result;
        }
    }
}
