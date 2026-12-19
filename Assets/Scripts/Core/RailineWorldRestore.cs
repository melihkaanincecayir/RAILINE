// Ortak dünya snapshot'ını mevcut Game haritasına işlemsel olarak uygular.
using System;
using System.Collections.Generic;
using System.Linq;

namespace Railine
{
    public partial class Game
    {
        /// <summary>
        /// Restores city and rail infrastructure from a validated world snapshot.
        /// All replacement data is staged before the live Game state is changed.
        /// Train restoration is exposed separately so it can be validated before commit.
        /// </summary>
        public void RestoreWorldInfrastructure(RailineWorldSessionSave save)
        {
            RailineWorldRestorePlan plan = RailineWorldRestorePlan.Build(this, save);
            int count = D.Count;
            if (plan.SavedCityToRuntime == null || plan.SavedCityToRuntime.Length != save.cities.Count ||
                lv == null || lv.Length != count || plat == null || plat.Length != count ||
                w == null || w.Length != count || wq == null || wq.Length != count ||
                stk == null || stk.Length != count ||
                wq.Any(row => row == null) || stk.Any(row => row == null))
                throw new InvalidOperationException("Çalışan dünya dizileri geri yükleme için hazır değil.");

            var nextLv = (int[])lv.Clone();
            var nextPlatforms = (int[])plat.Clone();
            var nextWaiting = (double[])w.Clone();
            var nextQueues = new double[count][];
            var nextStock = new double[count][];
            var nextHub = D.Select(city => city.h).ToArray();

            for (int i = 0; i < count; i++)
            {
                nextQueues[i] = (double[])wq[i].Clone();
                nextStock[i] = (double[])stk[i].Clone();
                if (nextQueues[i].Length != count || nextStock[i].Length != 3)
                    throw new InvalidOperationException("Çalışan şehir yolcu/yük dizilerinin boyutu geçersiz.");
            }

            for (int savedIndex = 0; savedIndex < save.cities.Count; savedIndex++)
            {
                RailineWorldCitySave source = save.cities[savedIndex];
                int target = plan.SavedCityToRuntime[savedIndex];
                var queue = new double[count];
                if (source.passengerQueue != null && source.passengerQueue.Count > 0)
                {
                    // Sparse entries resolve stable destination IDs into current runtime indices.
                    foreach (RailineWorldQueueEntry entry in source.passengerQueue)
                    {
                        int savedDestination = -1;
                        for (int destination = 0; destination < save.cities.Count; destination++)
                            if (string.Equals(save.cities[destination].cityId, entry.destinationCityId, StringComparison.Ordinal))
                            {
                                savedDestination = destination;
                                break;
                            }
                        if (savedDestination < 0)
                            throw new InvalidOperationException("Yolcu hedefi dünya kaydında bulunamadı: " + entry.destinationCityId);
                        queue[plan.SavedCityToRuntime[savedDestination]] = entry.amount;
                    }
                }
                else if (source.passengerDestinations != null && source.passengerDestinations.Length > 0)
                {
                    // Backward compatibility for legacy dense format-v2 profiles.
                    if (source.passengerDestinations.Length != save.cities.Count)
                        throw new InvalidOperationException("Yolcu hedef dizisi dünya şehir sayısıyla eşleşmiyor: " + source.cityId);
                    for (int destination = 0; destination < source.passengerDestinations.Length; destination++)
                    {
                        int runtimeDestination = plan.SavedCityToRuntime[destination];
                        queue[runtimeDestination] = source.passengerDestinations[destination];
                    }
                }

                nextLv[target] = source.stationLevel;
                nextPlatforms[target] = source.platforms;
                nextWaiting[target] = source.waitingPassengers;
                nextQueues[target] = queue;
                nextStock[target] = (double[])source.freightStock.Clone();
                nextHub[target] = source.isHub;
            }

            var nextEdges = new List<Edge>(save.rails.Count);
            for (int i = 0; i < save.rails.Count; i++)
            {
                RailineWorldRailSave source = save.rails[i];
                var points = new List<P2>(source.geometry.Length / 2);
                for (int p = 0; p < source.geometry.Length; p += 2)
                    points.Add(new P2(source.geometry[p], source.geometry[p + 1]));

                nextEdges.Add(new Edge
                {
                    a = plan.RailFromRuntime[i],
                    b = plan.RailToRuntime[i],
                    kl = source.railType,
                    pts = points,
                    km = source.lengthKm,
                    col = string.IsNullOrEmpty(source.color) ? null : source.color,
                    rev = source.revenue,
                    t0 = save.worldMinutes,
                    bs = source.constructionStart,
                    be = source.constructionEnd,
                    done = source.constructionComplete,
                    el = source.electrified,
                    seaCrossing = source.seaCrossing,
                    eb = source.electrificationStart,
                    ee = source.electrificationEnd
                });
            }

            // Commit only after every city, queue, stock row and edge has been built.
            lv = nextLv;
            plat = nextPlatforms;
            w = nextWaiting;
            wq = nextQueues;
            stk = nextStock;
            for (int i = 0; i < count; i++) D[i].h = nextHub[i];
            E = nextEdges;
            gT = save.worldMinutes;
            money = save.companyBalance;
            RebuildEid();
            CalcND();
            NeedSave = true;
        }

        /// <summary>
        /// Rebuilds all trains without calling MkT/Arrive, avoiding boarding, income,
        /// passenger generation and other gameplay side effects during restoration.
        /// Infrastructure must already have been restored from the same snapshot.
        /// </summary>
        public void RestoreWorldTrains(RailineWorldSessionSave save)
        {
            RailineWorldRestorePlan plan = RailineWorldRestorePlan.Build(this, save);
            if (plan.Trains.Count != save.trains.Count)
                throw new InvalidOperationException("Tren geri yükleme planı eksik.");

            var stagedTrains = new List<Train>(save.trains.Count);
            for (int trainIndex = 0; trainIndex < save.trains.Count; trainIndex++)
            {
                RailineWorldTrainSave source = save.trains[trainIndex];
                RailineWorldTrainRestorePlan mapping = plan.Trains[trainIndex];
                char kind = string.IsNullOrEmpty(source.kind) ? '\0' : source.kind[0];
                if (kind != 'p' && kind != 'f' && kind != 't')
                    throw new InvalidOperationException("Bilinmeyen tren türü: " + source.trainId);
                if (source.trainType < 0 ||
                    (kind == 'p' && source.trainType >= TT.Length) ||
                    (kind == 'f' && source.trainType >= FR.Length) ||
                    (kind == 't' && source.trainType >= TLOCO.Length))
                    throw new InvalidOperationException("Tren modeli geçersiz: " + source.trainId);
                if (source.state < (int)TState.Wait || source.state > (int)TState.Run ||
                    double.IsNaN(source.routeProgress) || double.IsInfinity(source.routeProgress) ||
                    double.IsNaN(source.dwell) || double.IsInfinity(source.dwell) ||
                    double.IsNaN(source.revenue) || double.IsInfinity(source.revenue) ||
                    double.IsNaN(source.operatingCost) || double.IsInfinity(source.operatingCost) ||
                    double.IsNaN(source.age) || double.IsInfinity(source.age) ||
                    double.IsNaN(source.load) || double.IsInfinity(source.load) ||
                    source.load < 0)
                    throw new InvalidOperationException("Tren çalışma verisi geçersiz: " + source.trainId);

                var route = mapping.RouteRuntimeIndices.ToList();
                var cumulative = new List<double>(route.Count) { 0 };
                for (int leg = 1; leg < route.Count; leg++)
                {
                    int edgeIndex = EAt(route[leg - 1], route[leg], RouteRequirement(kind, source.trainType));
                    if (edgeIndex < 0)
                        throw new InvalidOperationException("Tren rotasının uygun tamamlanmış rayı bulunamadı: " + source.trainId);
                    cumulative.Add(cumulative[leg - 1] + E[edgeIndex].km);
                }

                TX touristConfig = kind == 't'
                    ? new TX { cfg = source.touristConfig, exK = source.touristExtraSeats, exY = source.touristExtraBeds }
                    : null;
                if (kind == 't' && (touristConfig.cfg < 0 || touristConfig.cfg >= TCFG.Length ||
                    touristConfig.exK < 0 || touristConfig.exK > 1 ||
                    touristConfig.exY < 0 || touristConfig.exY > 1))
                    throw new InvalidOperationException("Turistik tren konfigürasyonu geçersiz: " + source.trainId);

                var restored = new Train
                {
                    trainId = source.trainId,
                    ownerCountryId = string.IsNullOrWhiteSpace(source.ownerCountryId) ? CountryId : source.ownerCountryId,
                    name = source.name ?? "",
                    kind = kind,
                    ty = source.trainType,
                    P = route,
                    st = new List<bool>(source.stopFlags),
                    K = cumulative,
                    idx = source.routePosition,
                    dir = source.direction,
                    p = source.routeProgress,
                    state = (TState)source.state,
                    dwell = source.dwell,
                    rev = source.revenue,
                    cost = source.operatingCost,
                    age = source.age,
                    dep = source.departures,
                    lsum = source.loadSum,
                    price = source.price,
                    load = source.load,
                    next = source.nextDeparture,
                    hold = source.hold,
                    broken = source.brokenUntil,
                    oi = source.freightOriginPosition,
                    sched = source.schedule == null ? new List<int>() : new List<int>(source.schedule),
                    ts = (double[])source.touristStock.Clone(),
                    x = touristConfig,
                    g = new List<Pax>()
                };

                if (kind == 'p') restored.spec = TT[restored.ty];
                else if (kind == 'f') restored.spec = FR[restored.ty];
                else
                {
                    restored.spec = TSpec(restored.ty, touristConfig);
                    restored.need = Math.Ceiling(.6 * restored.spec.cap);
                }

                var passengers = source.passengers ?? new List<RailineWorldPassengerSave>();
                if (mapping.PassengerDestinationRuntimeIndices.Length != passengers.Count)
                    throw new InvalidOperationException("Yolcu eşleme sayısı uyuşmuyor: " + source.trainId);
                for (int passengerIndex = 0; passengerIndex < passengers.Count; passengerIndex++)
                {
                    RailineWorldPassengerSave passenger = passengers[passengerIndex];
                    restored.g.Add(new Pax
                    {
                        m = passenger.amount,
                        bs = passenger.boardingStopPosition,
                        k = passenger.boardingDistance,
                        j = mapping.PassengerDestinationRuntimeIndices[passengerIndex],
                        i = passenger.originalRoutePosition
                    });
                }

                if (source.freightOrder != null)
                {
                    if (kind != 'f' || mapping.FreightDestinationRuntimeIndex < 0)
                        throw new InvalidOperationException("Yük siparişi yük treniyle eşleşmiyor: " + source.trainId);
                    restored.req = new Req
                    {
                        id = 0,
                        ci = source.freightOrder.cargoType,
                        to = mapping.FreightDestinationRuntimeIndex,
                        tier = source.freightOrder.tier,
                        tons = source.freightOrder.tons,
                        exp = source.freightOrder.expiresAt
                    };
                }
                else if (kind == 'f' && restored.load > 0)
                    throw new InvalidOperationException("Siparişsiz yük treninde yük bulunuyor: " + source.trainId);

                if (kind == 'f' && (restored.oi < 0 || restored.oi >= restored.P.Count))
                    throw new InvalidOperationException("Yük çıkış konumu geçersiz: " + source.trainId);

                stagedTrains.Add(restored);
            }

            // Replace the train collection only after every train has been reconstructed.
            trains = stagedTrains;
            selT = -1;
            NeedSave = true;
        }

        static int RouteRequirement(char kind, int trainType)
        {
            if (kind == 'f') return new[] { 0, 1, 0 }[trainType];
            if (kind == 't') return trainType == 2 ? 1 : 0;
            return RQT[trainType];
        }
    }
}
