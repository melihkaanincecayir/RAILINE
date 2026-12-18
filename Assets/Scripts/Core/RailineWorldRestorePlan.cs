// Dünya kaydını mevcut Game şehir indekslerine bağlayan, yan etkisiz geri yükleme planı.
using System;
using System.Collections.Generic;
using System.Linq;

namespace Railine
{
    public sealed class RailineWorldRestorePlan
    {
        public RailineWorldSessionSave Source { get; private set; }
        public int[] SavedCityToRuntime { get; private set; }
        public int[] RailFromRuntime { get; private set; }
        public int[] RailToRuntime { get; private set; }
        public List<RailineWorldTrainRestorePlan> Trains { get; private set; }

        RailineWorldRestorePlan()
        {
            Trains = new List<RailineWorldTrainRestorePlan>();
        }

        public static RailineWorldRestorePlan Build(Game game, RailineWorldSessionSave save)
        {
            if (game == null) throw new ArgumentNullException("game");
            RailineWorldSnapshot.Validate(save);
            var plan = new RailineWorldRestorePlan { Source = save };
            var runtimeById = new Dictionary<string, int>(StringComparer.Ordinal);
            for (int i = 0; i < game.D.Count; i++)
            {
                City city = game.D[i];
                if (city == null || string.IsNullOrWhiteSpace(city.countryId))
                    throw new InvalidOperationException("Çalışan haritada kimliği olmayan şehir var.");
                string name = (city.n ?? "").Trim();
                string suffix = " (" + city.countryId.Trim() + ")";
                if (name.EndsWith(suffix, StringComparison.OrdinalIgnoreCase))
                    name = name.Substring(0, name.Length - suffix.Length).Trim();
                string id = WorldCityId.Create(city.countryId, name);
                if (runtimeById.ContainsKey(id))
                    throw new InvalidOperationException("Çalışan haritada yinelenen şehir kimliği: " + id);
                runtimeById.Add(id, i);
            }

            plan.SavedCityToRuntime = new int[save.cities.Count];
            for (int i = 0; i < save.cities.Count; i++)
            {
                int runtimeIndex;
                if (!runtimeById.TryGetValue(save.cities[i].cityId, out runtimeIndex))
                    throw new InvalidOperationException("Kayıttaki şehir mevcut haritada bulunamadı: " + save.cities[i].cityId);
                plan.SavedCityToRuntime[i] = runtimeIndex;
            }

            plan.RailFromRuntime = new int[save.rails.Count];
            plan.RailToRuntime = new int[save.rails.Count];
            for (int i = 0; i < save.rails.Count; i++)
            {
                int from, to;
                if (!runtimeById.TryGetValue(save.rails[i].fromCityId, out from) ||
                    !runtimeById.TryGetValue(save.rails[i].toCityId, out to))
                    throw new InvalidOperationException("Ray uç noktası çalışan haritada bulunamadı: " + save.rails[i].railId);
                plan.RailFromRuntime[i] = from;
                plan.RailToRuntime[i] = to;
            }

            var savedCityIndex = new Dictionary<string, int>(StringComparer.Ordinal);
            for (int i = 0; i < save.cities.Count; i++) savedCityIndex.Add(save.cities[i].cityId, i);
            foreach (var train in save.trains)
            {
                var route = new int[train.routeCityIds.Count];
                for (int i = 0; i < route.Length; i++)
                    route[i] = runtimeById[train.routeCityIds[i]];
                var passengers = train.passengers ?? new List<RailineWorldPassengerSave>();
                var passengerDestinations = new int[passengers.Count];
                for (int i = 0; i < passengerDestinations.Length; i++)
                {
                    int savedIndex;
                    if (!savedCityIndex.TryGetValue(passengers[i].destinationCityId, out savedIndex))
                        throw new InvalidOperationException("Yolcu hedefi dünya kaydında bulunamadı: " + train.trainId);
                    passengerDestinations[i] = plan.SavedCityToRuntime[savedIndex];
                }
                int freightDestination = -1;
                if (train.freightOrder != null)
                {
                    int savedIndex;
                    if (!savedCityIndex.TryGetValue(train.freightOrder.destinationCityId, out savedIndex))
                        throw new InvalidOperationException("Yük hedefi dünya kaydında bulunamadı: " + train.trainId);
                    freightDestination = plan.SavedCityToRuntime[savedIndex];
                }
                plan.Trains.Add(new RailineWorldTrainRestorePlan
                {
                    TrainId = train.trainId,
                    RouteRuntimeIndices = route,
                    PassengerDestinationRuntimeIndices = passengerDestinations,
                    FreightDestinationRuntimeIndex = freightDestination
                });
            }
            return plan;
        }
    }

    public sealed class RailineWorldTrainRestorePlan
    {
        public string TrainId { get; internal set; }
        public int[] RouteRuntimeIndices { get; internal set; }
        public int[] PassengerDestinationRuntimeIndices { get; internal set; }
        public int FreightDestinationRuntimeIndex { get; internal set; }
    }
}
