// Ülkeye ait ilerleme ve yönetim verileri. Dünya ağı, trenler ve bakiye burada tutulmaz.
using System;
using System.Collections.Generic;
using System.Linq;

namespace Railine
{
    [Serializable]
    public sealed class RailineCountryRuntimeState
    {
        public string countryId;
        public Stats stats = new Stats();
        public string[] achievements = Array.Empty<string>();
        public Quest[] quests = Array.Empty<Quest>();
        public RailineCountryEventState[] events = Array.Empty<RailineCountryEventState>();
        public RailineCountryRequestState[] requests = Array.Empty<RailineCountryRequestState>();
        public double delivered, freightTons, tourists;
        public int tutorialProgress, nextRequestId, lastDailyDay = -1;
        public double[][] history = Array.Empty<double[]>();
    }

    [Serializable]
    public sealed class RailineCountryEventState
    {
        public string type, message, edgeCityAId, edgeCityBId, targetTrainId, countryId;
        public double until, actionCost;
        public string[] cityIds = Array.Empty<string>();
    }

    [Serializable]
    public sealed class RailineCountryRequestState
    {
        public int id, cargoType, tier;
        public string destinationCityId, ownerCountryId, cargoName;
        public double tons, expiresAt, cargoRate;
    }

    public partial class Game
    {
        int lastCountryDailyDay = -1;
        bool processingBackgroundCountryDaily;

        void ProcessDailyForKnownCountries(int dayIndex)
        {
            CaptureCountryRuntimeState();
            string visibleCountryId = CountryId;

            // Background daily processing temporarily switches through every known country.
            // SwitchCountryContext resets passenger form endpoints for a newly active country,
            // so preserve the player's in-progress passenger form across those internal switches.
            int passengerFrom = F.a;
            int passengerTo = F.b;
            int passengerEdit = F.edit;
            HashSet<int> passengerStops = F.on;

            var countryIds = countryRuntimeStates.Keys
                .Where(x => !string.IsNullOrEmpty(x))
                .OrderBy(x => x, StringComparer.OrdinalIgnoreCase)
                .ToList();

            processingBackgroundCountryDaily = true;
            try
            {
                foreach (string countryId in countryIds)
                {
                    RailineCountryRuntimeState state;
                    if (!countryRuntimeStates.TryGetValue(countryId, out state) || state == null) continue;
                    // Günlük ülke işlemleri o ülkenin gerçek tanımlarıyla yürütülmeli:
                    // kargo türleri, başlangıç şehirleri, turistik rotalar ve ülke etkinlikleri.
                    if (!SwitchCountryContext(countryId)) continue;
                    if (!RestoreCountryRuntimeState(countryId)) continue;
                    if (state.lastDailyDay >= dayIndex) continue;

                    // Missed historical days are not replayed with fabricated random outcomes.
                    Daily();
                    lastCountryDailyDay = dayIndex;
                    CaptureCountryRuntimeState();
                }
            }
            finally
            {
                processingBackgroundCountryDaily = false;
                // Görünen ülkenin tanımlarını ve yönetim verilerini geri getir.
                if (SwitchCountryContext(visibleCountryId))
                    RestoreCountryRuntimeState(visibleCountryId);

                // Restore the exact passenger editor state after the temporary country switches.
                F.a = passengerFrom;
                F.b = passengerTo;
                F.edit = passengerEdit;
                F.on = passengerStops;
            }
        }

        public static RailineCountryRuntimeState[] ExportCountryRuntimeStates()
        {
            return countryRuntimeStates.Values
                .Where(x => x != null)
                .OrderBy(x => x.countryId, StringComparer.OrdinalIgnoreCase)
                .ToArray();
        }

        public static void ImportCountryRuntimeStates(IEnumerable<RailineCountryRuntimeState> states)
        {
            countryRuntimeStates.Clear();
            if (states == null) return;
            foreach (var state in states)
            {
                if (state == null || string.IsNullOrEmpty(state.countryId)) continue;
                countryRuntimeStates[state.countryId] = state;
            }
        }

        // Ortak simülasyon için tüm ülkelerin olaylarını tek listede birleştirir.
        // Aktif ülkenin olayları her Step'te güncellenir; diğer ülkeler son günlük
        // işlem/kayıtlarından beri önbellekte tutulur.
        List<Ev> GetWorldActiveEvents(double worldMinute)
        {
            CaptureCountryEventStateOnly();
            var trainById = trains.Where(t => t != null && !string.IsNullOrEmpty(t.trainId))
                .GroupBy(t => t.trainId, StringComparer.OrdinalIgnoreCase)
                .ToDictionary(g => g.Key, g => g.First(), StringComparer.OrdinalIgnoreCase);

            var result = new List<Ev>();
            foreach (var state in countryRuntimeStates.Values)
            {
                if (state == null || state.events == null) continue;
                foreach (var saved in state.events)
                {
                    if (saved == null || saved.until <= worldMinute) continue;
                    var cities = new List<int>();
                    foreach (string cityId in saved.cityIds ?? Array.Empty<string>())
                    {
                        int city;
                        if (string.IsNullOrEmpty(cityId) || !TryGetWorldCityIndex(cityId, out city))
                            continue;
                        cities.Add(city);
                    }

                    Train target = null;
                    if (!string.IsNullOrEmpty(saved.targetTrainId))
                        trainById.TryGetValue(saved.targetTrainId, out target);

                    string owner = string.IsNullOrEmpty(saved.countryId) ? state.countryId : saved.countryId;
                    result.Add(new Ev
                    {
                        t = saved.type,
                        msg = saved.message,
                        countryId = owner,
                        k = RestoreEventEdgeKey(saved.edgeCityAId, saved.edgeCityBId),
                        targetTrain = target,
                        until = saved.until,
                        actionCost = saved.actionCost,
                        c = cities.Count == 0 ? null : cities.ToArray()
                    });
                }
            }
            return result;
        }

        void CaptureCountryEventStateOnly()
        {
            RailineCountryRuntimeState state;
            if (!countryRuntimeStates.TryGetValue(CountryId, out state) || state == null)
            {
                state = new RailineCountryRuntimeState { countryId = CountryId };
                countryRuntimeStates[CountryId] = state;
            }
            state.events = EV.Where(ev => ev != null).Select(ev => new RailineCountryEventState
            {
                type = ev.t,
                message = ev.msg,
                countryId = string.IsNullOrEmpty(ev.countryId) ? CountryId : ev.countryId,
                edgeCityAId = EventEdgeCityId(ev.k, 0),
                edgeCityBId = EventEdgeCityId(ev.k, 1),
                targetTrainId = ev.targetTrain == null ? null : ev.targetTrain.trainId,
                until = ev.until,
                actionCost = ev.actionCost,
                cityIds = (ev.c ?? Array.Empty<int>())
                    .Where(i => i >= 0 && i < D.Count)
                    .Select(i => WorldCityId.FromRuntimeCity(D[i]))
                    .ToArray()
            }).ToArray();
        }

        // Geliri şirketin ortak bakiyesine eklemeden, faaliyetin gerçekleştiği ülkenin istatistiğine yazar.
        // Aktif ülke bellekteki ST üzerinden; diğer ülkeler kayıtlı CountryRuntimeState üzerinden güncellenir.
        void AddCountryRevenue(string countryId, double amount)
        {
            if (amount <= 0) return;
            if (string.IsNullOrWhiteSpace(countryId)) countryId = CountryId;
            if (string.Equals(countryId, CountryId, StringComparison.OrdinalIgnoreCase))
            {
                ST.earn += amount;
                hist.Add(new[] { Now, amount });
                return;
            }

            RailineCountryRuntimeState state;
            if (!countryRuntimeStates.TryGetValue(countryId, out state) || state == null)
            {
                state = new RailineCountryRuntimeState { countryId = countryId, stats = new Stats() };
                countryRuntimeStates[countryId] = state;
            }
            if (state.stats == null) state.stats = new Stats();
            state.stats.earn += amount;

            // Keep the revenue chart with the country where the delivery occurred,
            // even when that country is not the currently visible management context.
            state.history = (state.history ?? Array.Empty<double[]>())
                .Where(point => point != null && point.Length >= 2 && Now - point[0] < 8)
                .Concat(new[] { new[] { Now, amount } })
                .ToArray();
        }

        void AddCountryTransportTotals(string countryId, double passengers, double freightTons, double touristPassengers)
        {
            if (string.IsNullOrWhiteSpace(countryId)) countryId = CountryId;
            if (string.Equals(countryId, CountryId, StringComparison.OrdinalIgnoreCase))
            {
                delivered += passengers;
                ftons += freightTons;
                tourists += touristPassengers;
                return;
            }

            RailineCountryRuntimeState state;
            if (!countryRuntimeStates.TryGetValue(countryId, out state) || state == null)
            {
                state = new RailineCountryRuntimeState { countryId = countryId, stats = new Stats() };
                countryRuntimeStates[countryId] = state;
            }
            state.delivered += passengers;
            state.freightTons += freightTons;
            state.tourists += touristPassengers;
        }

        // Aktif ülkenin yönetim verilerini kararlı kimliklerle belleğe al.
        // Dünya simülasyonuna ait para, şehirler, raylar ve trenler özellikle dışarıda bırakılır.
        public RailineCountryRuntimeState CaptureCountryRuntimeState()
        {
            var state = new RailineCountryRuntimeState
            {
                countryId = CountryId,
                stats = CloneStats(ST),
                achievements = AU.OrderBy(x => x, StringComparer.Ordinal).ToArray(),
                quests = QS.Select(CloneQuest).ToArray(),
                delivered = delivered,
                freightTons = ftons,
                tourists = tourists,
                tutorialProgress = tu,
                nextRequestId = rid,
                lastDailyDay = lastCountryDailyDay,
                history = hist.Select(x => x == null ? Array.Empty<double>() : (double[])x.Clone()).ToArray()
            };

            state.events = EV.Select(ev => new RailineCountryEventState
            {
                type = ev.t,
                message = ev.msg,
                countryId = ev.countryId,
                edgeCityAId = EventEdgeCityId(ev.k, 0),
                edgeCityBId = EventEdgeCityId(ev.k, 1),
                targetTrainId = ev.targetTrain == null ? null : ev.targetTrain.trainId,
                until = ev.until,
                actionCost = ev.actionCost,
                cityIds = (ev.c ?? Array.Empty<int>())
                    .Where(i => i >= 0 && i < D.Count)
                    .Select(i => WorldCityId.FromRuntimeCity(D[i]))
                    .ToArray()
            }).ToArray();

            state.requests = REQ.Select(req => new RailineCountryRequestState
            {
                id = req.id,
                cargoType = req.ci,
                tier = req.tier,
                ownerCountryId = req.ownerCountryId,
                cargoName = req.cargoName,
                cargoRate = req.cargoRate,
                destinationCityId = req.to >= 0 && req.to < D.Count
                    ? WorldCityId.FromRuntimeCity(D[req.to]) : null,
                tons = req.tons,
                expiresAt = req.exp
            }).ToArray();

            countryRuntimeStates[CountryId] = state;
            return state;
        }

        // İlk kez açılan ülkeye temiz bir yönetim profili verir; dünya ekonomisine
        // veya ortak simülasyon verilerine dokunmaz.
        public void InitializeCountryRuntimeState(string countryId)
        {
            if (string.IsNullOrWhiteSpace(countryId)) throw new ArgumentException("Ülke kimliği boş olamaz.", nameof(countryId));
            ST = new Stats();
            AU = new HashSet<string>(StringComparer.Ordinal);
            QS = new List<Quest>();
            EV = new List<Ev>();
            REQ = new List<Req>();
            delivered = 0;
            ftons = 0;
            tourists = 0;
            tu = 0;
            rid = 0;
            lastCountryDailyDay = -1;
            hist = new List<double[]>();
            CaptureCountryRuntimeState();
        }

        // Bir ülkenin yönetim verilerini mevcut dünya oturumuna uygula.
        // Şehir ve tren referansları her seferinde kararlı kimliklerden çözülür.
        public bool RestoreCountryRuntimeState(string countryId)
        {
            RailineCountryRuntimeState state;
            if (string.IsNullOrEmpty(countryId) ||
                !countryRuntimeStates.TryGetValue(countryId, out state) ||
                state == null) return false;


            var trainById = trains.Where(t => t != null && !string.IsNullOrEmpty(t.trainId))
                .GroupBy(t => t.trainId, StringComparer.OrdinalIgnoreCase)
                .ToDictionary(g => g.Key, g => g.First(), StringComparer.OrdinalIgnoreCase);

            var restoredEvents = new List<Ev>();
            foreach (var saved in state.events ?? Array.Empty<RailineCountryEventState>())
            {
                var cities = new List<int>();
                foreach (string cityId in saved.cityIds ?? Array.Empty<string>())
                {
                    int city;
                    if (!TryGetWorldCityIndex(cityId, out city)) return false;
                    cities.Add(city);
                }

                Train target = null;
                if (!string.IsNullOrEmpty(saved.targetTrainId))
                    trainById.TryGetValue(saved.targetTrainId, out target);

                restoredEvents.Add(new Ev
                {
                    t = saved.type, msg = saved.message, countryId = saved.countryId,
                    k = RestoreEventEdgeKey(saved.edgeCityAId, saved.edgeCityBId),
                    targetTrain = target, until = saved.until, actionCost = saved.actionCost,
                    c = cities.Count == 0 ? null : cities.ToArray()
                });
            }

            var restoredRequests = new List<Req>();
            foreach (var saved in state.requests ?? Array.Empty<RailineCountryRequestState>())
            {
                int destination;
                if (string.IsNullOrEmpty(saved.destinationCityId) ||
                    !TryGetWorldCityIndex(saved.destinationCityId, out destination)) return false;
                if (saved.cargoType < 0 || saved.cargoType >= CG.Length) return false;
                restoredRequests.Add(new Req
                {
                    id = saved.id, ci = saved.cargoType, to = destination,
                    tier = saved.tier, tons = saved.tons, exp = saved.expiresAt,
                    ownerCountryId = saved.ownerCountryId,
                    cargoName = saved.cargoName,
                    cargoRate = saved.cargoRate
                });
            }

            ST = CloneStats(state.stats);
            AU = new HashSet<string>(state.achievements ?? Array.Empty<string>(), StringComparer.Ordinal);
            QS = (state.quests ?? Array.Empty<Quest>()).Select(CloneQuest).ToList();
            EV = restoredEvents;
            REQ = restoredRequests;
            delivered = state.delivered;
            ftons = state.freightTons;
            tourists = state.tourists;
            tu = state.tutorialProgress;
            rid = state.nextRequestId;
            lastCountryDailyDay = state.lastDailyDay;
            hist = (state.history ?? Array.Empty<double[]>())
                .Select(x => x == null ? Array.Empty<double>() : (double[])x.Clone()).ToList();
            CountryId = state.countryId;
            var countryRing = WorldMap.FirstOrDefault(x => string.Equals(x.countryId, state.countryId, StringComparison.OrdinalIgnoreCase));
            if (countryRing != null && !string.IsNullOrEmpty(countryRing.countryName)) CountryName = countryRing.countryName;
            NeedSave = true;
            return true;
        }

        string EventEdgeCityId(string edgeKey, int endpoint)
        {
            if (string.IsNullOrEmpty(edgeKey)) return null;
            var parts = edgeKey.Split('_');
            int index;
            if (parts.Length != 2 || !int.TryParse(parts[endpoint], out index) || index < 0 || index >= D.Count)
                return null;
            return WorldCityId.FromRuntimeCity(D[index]);
        }

        string RestoreEventEdgeKey(string cityAId, string cityBId)
        {
            if (string.IsNullOrEmpty(cityAId) || string.IsNullOrEmpty(cityBId)) return null;
            int a, b;
            if (!TryGetWorldCityIndex(cityAId, out a) || !TryGetWorldCityIndex(cityBId, out b))
                return null;
            return Ek(a, b);
        }

        static Quest CloneQuest(Quest q)
        {
            return q == null ? null : new Quest { k = q.k, t = q.t, b = q.b, r = q.r, u = q.u, d = q.d };
        }

        static Stats CloneStats(Stats s)
        {
            if (s == null) return new Stats();
            return new Stats
            {
                earn = s.earn, rails = s.rails, km = s.km, elec = s.elec,
                yhtKm = s.yhtKm, magKm = s.magKm, trainsBought = s.trainsBought,
                unl = s.unl, up = s.up, plats = s.plats, orders = s.orders,
                ontime = s.ontime, port = s.port, events = s.events, hubs = s.hubs,
                bay = s.bay, celeb = s.celeb, qdone = s.qdone, maxMoney = s.maxMoney,
                cargo = s.cargo == null ? new double[3] : (double[])s.cargo.Clone()
            };
        }
    }
}
