// Runtime Game durumunu indeks bağımsız dünya kaydına dönüştürür.
using System;
using System.Collections.Generic;
using System.Linq;

namespace Railine
{
    public static class RailineWorldSnapshot
    {
        static string CityName(City city)
        {
            string name = (city.n ?? "").Trim();
            string suffix = " (" + (city.countryId ?? "").Trim() + ")";
            if (suffix.Length > 2 && name.EndsWith(suffix, StringComparison.OrdinalIgnoreCase))
                name = name.Substring(0, name.Length - suffix.Length).Trim();
            return name;
        }

        static string RailId(string a, string b, int type, int duplicate)
        {
            if (string.CompareOrdinal(a, b) > 0) { string swap = a; a = b; b = swap; }
            return a + "~" + b + "~" + type + "~" + duplicate;
        }

        public static RailineWorldSessionSave Capture(Game game)
        {
            if (game == null) throw new ArgumentNullException("game");
            int count = game.D == null ? 0 : game.D.Count;
            if (game.lv == null || game.lv.Length != count ||
                game.plat == null || game.plat.Length != count ||
                game.w == null || game.w.Length != count)
                throw new InvalidOperationException("Dünya şehir dizileri aynı uzunlukta değil; kayıt alınmadı.");

            var save = new RailineWorldSessionSave
            {
                formatVersion = 3,
                worldMinutes = game.gT,
                companyBalance = game.money
            };
            var cityIds = new string[count];
            for (int i = 0; i < count; i++)
            {
                City city = game.D[i];
                if (city == null || string.IsNullOrWhiteSpace(city.countryId) || string.IsNullOrWhiteSpace(CityName(city)))
                    throw new InvalidOperationException("Şehir kimliği üretilemedi; kayıt alınmadı (index " + i + ").");
                string id = WorldCityId.Create(city.countryId, CityName(city));
                if (Array.IndexOf(cityIds, id, 0, i) >= 0)
                    throw new InvalidOperationException("Tekrarlanan dünya şehir kimliği: " + id);
                cityIds[i] = id;
                save.cities.Add(new RailineWorldCitySave
                {
                    cityId = id,
                    stationLevel = game.lv[i],
                    platforms = game.plat[i],
                    isHub = city.h,
                    waitingPassengers = game.w[i],
                    passengerDestinations = new double[0],
                    passengerQueue = CaptureSparseQueue(game, i, count, cityIds),
                    freightStock = game.stk != null && i < game.stk.Length && game.stk[i] != null
                        ? (double[])game.stk[i].Clone() : new double[0]
                });
            }

            var railOccurrences = new Dictionary<string, int>(StringComparer.Ordinal);
            foreach (Edge edge in game.E ?? new List<Edge>())
            {
                if (edge == null || edge.a < 0 || edge.b < 0 || edge.a >= count || edge.b >= count || edge.a == edge.b)
                    throw new InvalidOperationException("Ray uç noktası geçersiz; dünya kaydı alınmadı.");
                string a = cityIds[edge.a], b = cityIds[edge.b];
                string baseKey = string.CompareOrdinal(a, b) <= 0 ? a + "~" + b + "~" + edge.kl : b + "~" + a + "~" + edge.kl;
                int duplicate;
                railOccurrences.TryGetValue(baseKey, out duplicate);
                railOccurrences[baseKey] = duplicate + 1;
                save.rails.Add(new RailineWorldRailSave
                {
                    railId = RailId(a, b, edge.kl, duplicate),
                    fromCityId = a,
                    toCityId = b,
                    railType = edge.kl,
                    color = edge.col ?? "",
                    electrified = edge.el,
                    seaCrossing = edge.seaCrossing,
                    constructionComplete = edge.done,
                    constructionStart = edge.bs,
                    constructionEnd = edge.be,
                    electrificationStart = edge.eb,
                    electrificationEnd = edge.ee,
                    lengthKm = edge.km,
                    revenue = edge.rev,
                    geometry = edge.pts == null ? new double[0] : edge.pts.SelectMany(p => new[] { p.X, p.Y }).ToArray()
                });
            }

            var trainIds = new HashSet<string>(StringComparer.Ordinal);
            foreach (Train train in game.trains ?? new List<Train>())
            {
                if (train == null || string.IsNullOrWhiteSpace(train.trainId))
                    throw new InvalidOperationException("Kalıcı tren kimliği eksik; dünya kaydı alınmadı.");
                if (!trainIds.Add(train.trainId))
                    throw new InvalidOperationException("Tekrarlanan tren kimliği: " + train.trainId);
                if (train.P == null || train.st == null || train.P.Count == 0 || train.P.Count != train.st.Count)
                    throw new InvalidOperationException("Tren güzergâhı veya durak işaretleri bozuk: " + train.trainId);

                var item = new RailineWorldTrainSave
                {
                    trainId = train.trainId,
                    ownerCountryId = string.IsNullOrEmpty(train.ownerCountryId) ? game.CountryId : train.ownerCountryId,
                    name = train.name ?? "",
                    kind = train.kind.ToString(),
                    trainType = train.ty,
                    stopFlags = new List<bool>(train.st),
                    schedule = train.sched == null ? new List<int>() : new List<int>(train.sched),
                    routePosition = train.idx,
                    direction = train.dir,
                    routeProgress = train.p,
                    state = (int)train.state,
                    dwell = train.dwell,
                    revenue = train.rev,
                    operatingCost = train.cost,
                    age = train.age,
                    departures = train.dep,
                    loadSum = train.lsum,
                    price = train.price,
                    load = train.load,
                    nextDeparture = train.next,
                    hold = train.hold,
                    brokenUntil = train.broken,
                    freightOriginPosition = train.oi,
                    touristConfig = train.x == null ? 0 : train.x.cfg,
                    touristExtraSeats = train.x == null ? 0 : train.x.exK,
                    touristExtraBeds = train.x == null ? 0 : train.x.exY,
                    touristStock = train.ts == null ? new double[2] : (double[])train.ts.Clone()
                };
                foreach (int cityIndex in train.P)
                {
                    if (cityIndex < 0 || cityIndex >= count)
                        throw new InvalidOperationException("Tren güzergâhında geçersiz şehir indeksi: " + train.trainId);
                    item.routeCityIds.Add(cityIds[cityIndex]);
                }
                foreach (Pax passenger in train.g ?? new List<Pax>())
                {
                    if (passenger == null || passenger.bs < 0 || passenger.bs >= train.P.Count ||
                        passenger.j < 0 || passenger.j >= count ||
                        passenger.i < 0 || passenger.i >= train.P.Count)
                        throw new InvalidOperationException("Tren yolcu kaydı geçersiz: " + train.trainId);
                    item.passengers.Add(new RailineWorldPassengerSave
                    {
                        amount = passenger.m,
                        boardingStopPosition = passenger.bs,
                        boardingDistance = passenger.k,
                        destinationCityPosition = passenger.j,
                        destinationCityId = cityIds[passenger.j],
                        originalRoutePosition = passenger.i
                    });
                }
                if (train.req != null)
                    item.freightOrder = new RailineWorldFreightOrderSave
                    {
                        cargoType = train.req.ci,
                        destinationCityPosition = train.req.to,
                        destinationCityId = train.req.to >= 0 && train.req.to < count ? cityIds[train.req.to] : null,
                        tier = train.req.tier,
                        tons = train.req.tons,
                        expiresAt = train.req.exp
                    };
                save.trains.Add(item);
            }

            Validate(save);
            return save;
        }

        static List<RailineWorldQueueEntry> CaptureSparseQueue(Game game, int sourceIndex, int cityCount, string[] cityIds)
        {
            var result = new List<RailineWorldQueueEntry>();
            if (game.wq == null || sourceIndex >= game.wq.Length || game.wq[sourceIndex] == null) return result;
            double[] row = game.wq[sourceIndex];
            if (row.Length != cityCount)
                throw new InvalidOperationException("Yolcu kuyruğu şehir sayısıyla eşleşmiyor (index " + sourceIndex + ").");
            for (int destination = 0; destination < row.Length; destination++)
            {
                double amount = row[destination];
                if (double.IsNaN(amount) || double.IsInfinity(amount))
                    throw new InvalidOperationException("Yolcu kuyruğunda sonlu olmayan miktar var (index " + sourceIndex + ").");
                if (amount > 0)
                    result.Add(new RailineWorldQueueEntry { destinationCityId = cityIds[destination], amount = amount });
            }
            return result;
        }

        public static void Validate(RailineWorldSessionSave save)
        {
            if (save == null) throw new ArgumentNullException("save");
            if (save.formatVersion != 2 && save.formatVersion != 3) throw new InvalidOperationException("Desteklenmeyen dünya kayıt sürümü.");
            if (save.cities == null || save.rails == null || save.trains == null)
                throw new InvalidOperationException("Dünya kaydının şehir, ray veya tren listesi eksik.");
            var cityIds = new HashSet<string>(StringComparer.Ordinal);
            foreach (var city in save.cities)
                if (city == null || string.IsNullOrWhiteSpace(city.cityId) || !cityIds.Add(city.cityId))
                    throw new InvalidOperationException("Dünya kaydında boş veya yinelenen şehir kimliği var.");
            var cityCount = cityIds.Count;
            foreach (var city in save.cities)
            {
                if (city.stationLevel < 0 || city.platforms < 0 ||
                    double.IsNaN(city.waitingPassengers) || double.IsInfinity(city.waitingPassengers) ||
                    city.waitingPassengers < 0 || city.passengerDestinations == null ||
                    (city.passengerDestinations.Length > 0 && city.passengerDestinations.Length != cityCount) ||
                    city.passengerDestinations.Any(v => double.IsNaN(v) || double.IsInfinity(v) || v < 0) ||
                    (city.passengerQueue != null && city.passengerQueue.Any(entry => entry == null ||
                        string.IsNullOrWhiteSpace(entry.destinationCityId) || !cityIds.Contains(entry.destinationCityId) ||
                        double.IsNaN(entry.amount) || double.IsInfinity(entry.amount) || entry.amount < 0)) ||
                    city.freightStock == null || city.freightStock.Length != 3 ||
                    city.freightStock.Any(v => double.IsNaN(v) || double.IsInfinity(v) || v < 0))
                    throw new InvalidOperationException("Dünya kaydında şehir yolcu/yük verisi geçersiz: " + city.cityId);
            }
            var railIds = new HashSet<string>(StringComparer.Ordinal);
            foreach (var rail in save.rails)
                if (rail == null || string.IsNullOrWhiteSpace(rail.railId) || !railIds.Add(rail.railId) ||
                    !cityIds.Contains(rail.fromCityId) || !cityIds.Contains(rail.toCityId) ||
                    rail.fromCityId == rail.toCityId || rail.geometry == null || rail.geometry.Length % 2 != 0 ||
                    rail.geometry.Any(v => double.IsNaN(v) || double.IsInfinity(v)) ||
                    rail.lengthKm < 0 || rail.railType < 0 || rail.railType > 2)
                    throw new InvalidOperationException("Dünya kaydında geçersiz veya yinelenen ray kaydı var.");
            var railPairs = new HashSet<string>(save.rails.Select(r =>
                string.CompareOrdinal(r.fromCityId, r.toCityId) <= 0
                    ? r.fromCityId + "~" + r.toCityId : r.toCityId + "~" + r.fromCityId), StringComparer.Ordinal);
            var trainIds = new HashSet<string>(StringComparer.Ordinal);
            foreach (var train in save.trains)
            {
                if (train == null || string.IsNullOrWhiteSpace(train.trainId) || !trainIds.Add(train.trainId))
                    throw new InvalidOperationException("Dünya kaydında boş veya yinelenen tren kimliği var.");
                if (train.routeCityIds == null || train.stopFlags == null ||
                    train.routeCityIds.Count == 0 || train.routeCityIds.Count != train.stopFlags.Count ||
                    train.routeCityIds.Any(id => !cityIds.Contains(id)))
                    throw new InvalidOperationException("Dünya kaydında geçersiz tren güzergâhı var: " + train.trainId);
                if (train.routePosition < 0 || train.routePosition >= train.routeCityIds.Count ||
                    (train.direction != -1 && train.direction != 1) ||
                    double.IsNaN(train.routeProgress) || double.IsInfinity(train.routeProgress) ||
                    train.routeProgress < 0 || double.IsNaN(train.dwell) || double.IsInfinity(train.dwell) ||
                    train.touristStock == null || train.touristStock.Length != 2)
                    throw new InvalidOperationException("Dünya kaydında tren hareket durumu geçersiz: " + train.trainId);
                for (int routeIndex = 1; routeIndex < train.routeCityIds.Count; routeIndex++)
                    if (!railPairs.Contains(string.CompareOrdinal(train.routeCityIds[routeIndex - 1], train.routeCityIds[routeIndex]) <= 0
                        ? train.routeCityIds[routeIndex - 1] + "~" + train.routeCityIds[routeIndex]
                        : train.routeCityIds[routeIndex] + "~" + train.routeCityIds[routeIndex - 1]))
                        throw new InvalidOperationException("Tren güzergâhında bağlantısız iki şehir var: " + train.trainId);
                foreach (var passenger in train.passengers ?? new List<RailineWorldPassengerSave>())
                    if (passenger == null || passenger.boardingStopPosition < 0 ||
                        passenger.boardingStopPosition >= train.routeCityIds.Count ||
                        passenger.destinationCityPosition < 0 || passenger.destinationCityPosition >= cityIds.Count ||
                        string.IsNullOrWhiteSpace(passenger.destinationCityId) || !cityIds.Contains(passenger.destinationCityId) ||
                        passenger.originalRoutePosition < 0 || passenger.originalRoutePosition >= train.routeCityIds.Count)
                        throw new InvalidOperationException("Dünya kaydında yolcu referansı geçersiz: " + train.trainId);
                if (train.freightOrder != null &&
                    (train.freightOrder.destinationCityPosition < 0 || train.freightOrder.destinationCityPosition >= cityIds.Count ||
                     string.IsNullOrWhiteSpace(train.freightOrder.destinationCityId) || !cityIds.Contains(train.freightOrder.destinationCityId) ||
                     train.freightOrder.cargoType < 0 || train.freightOrder.cargoType > 2 ||
                     train.freightOrder.tons < 0 || double.IsNaN(train.freightOrder.tons) ||
                     double.IsInfinity(train.freightOrder.tons)))
                    throw new InvalidOperationException("Dünya kaydında yük siparişi hedefi veya miktarı geçersiz: " + train.trainId);
            }
        }
    }
}
