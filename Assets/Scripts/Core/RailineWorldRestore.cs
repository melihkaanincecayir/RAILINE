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
        /// Train restoration is intentionally handled by a later phase.
        /// </summary>
        public void RestoreWorldInfrastructure(RailineWorldSessionSave save)
        {
            RailineWorldRestorePlan plan = RailineWorldRestorePlan.Build(this, save);
            int count = D.Count;
            if (plan.SavedCityToRuntime == null || plan.SavedCityToRuntime.Length != save.cities.Count ||
                lv == null || lv.Length != count || plat == null || plat.Length != count ||
                w == null || w.Length != count || wq == null || wq.Length != count ||
                stk == null || stk.Length != count ||\n                wq.Any(row => row == null) || stk.Any(row => row == null))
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
                if (source.passengerDestinations.Length != save.cities.Count)
                    throw new InvalidOperationException("Yolcu hedef dizisi dünya şehir sayısıyla eşleşmiyor: " + source.cityId);

                var queue = new double[count];
                for (int destination = 0; destination < source.passengerDestinations.Length; destination++)
                {
                    int runtimeDestination = plan.SavedCityToRuntime[destination];
                    queue[runtimeDestination] = source.passengerDestinations[destination];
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
    }
}
