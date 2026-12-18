// RAILINE simülasyon: tren hareketi, yolcu/yük/turist akışı, olaylar, step().
using System;
using System.Collections.Generic;
using System.Linq;

namespace Railine
{
    public partial class Game
    {
        // Step() saniyede 60 kez çağrılır. Bu tamponlar olay ve peron durumlarını
        // her adımda yeniden LINQ ile taramak yerine tekrar kullanır.
        bool[] stepOpeningCities, stepFestivalCities, stepPowerOutCities, stepBayCities;
        int[] stepWaitingAtPlatform;
        readonly HashSet<string> stepBlockedEdges = new HashSet<string>();

        void EnsureStepBuffers()
        {
            int count = D.Count;
            if (stepOpeningCities != null && stepOpeningCities.Length == count) return;
            stepOpeningCities = new bool[count];
            stepFestivalCities = new bool[count];
            stepPowerOutCities = new bool[count];
            stepBayCities = new bool[count];
            stepWaitingAtPlatform = new int[count];
        }

        // ---- Turistik tren yardımcıları ----
        public static TInfo TSpec(int ty, TX x)
        {
            var c = TCFG[x.cfg]; int S = c.S + (x.exK != 0 ? 30 : 0), Z = c.Z + (x.exY != 0 ? 20 : 0); var L = TLOCO[ty];
            return new TInfo { n = L.n + " Turistik Ekspres", S = S, Z = Z, cap = S + Z, sp = L.sp, ox = L.ox + .01 * (S + Z), col = L.col, fm = (S * 3.0 + Z * 5.0) / (S + Z) };
        }
        public static double TCost(double km, int ty, TX x)
        {
            return Nice((3000 + km * 8) * TLOCO[ty].cost + TCFG[x.cfg].c + (x.exK != 0 ? 800 : 0) + (x.exY != 0 ? 1500 : 0));
        }
        public double TKm(List<int> P) { double s = 0; for (int i = 1; i < P.Count; i++) s += E[eid[P[i - 1]][P[i]]].km; return s; }
        public TX TXNow() { return new TX { cfg = TF.cfg, exK = TF.exK, exY = TF.exY }; }

        public Train MkT(int ty, string name, List<int> P, List<bool> st, List<int> sched, char kind, double ri, TX x)
        {
            if (kind == 't' && x == null) { x = new TX { cfg = 2 }; ty = ty + 1; }
            var K = new List<double> { 0 };
            for (int i = 1; i < P.Count; i++) K.Add(K[i - 1] + E[eid[P[i - 1]][P[i]]].km);
            var t = new Train
            {
                trainId = Guid.NewGuid().ToString("N"),
                ownerCountryId = CountryId,
                ty = ty,
                name = name,
                P = P,
                st = st,
                K = K,
                idx = 0,
                dir = 1,
                p = 0,
                state = TState.Wait,
                dwell = .3,
                kind = kind,
                price = kind == 't' ? ri : 0,
                sched = (sched ?? new List<int>()).OrderBy(v => v).ToList()
            };
            if (kind == 't') { t.x = x; t.spec = TSpec(ty, x); t.need = Math.Ceiling(.6 * t.spec.cap); }
            Arrive(t);
            return t;
        }

        void LoadTrain(STrain s)
        {
            var P = s.P.ToList(); var st = s.st.ToList(); var sc = s.sched == null ? new List<int>() : s.sched.ToList();
            char k = string.IsNullOrEmpty(s.kind) ? 'p' : s.kind[0];
            TX x = k == 't' ? new TX { cfg = s.cfg, exK = s.exK, exY = s.exY } : null;
            var train = MkT(s.ty, s.name, P, st, sc, k, s.price, x);
            if (!string.IsNullOrEmpty(s.trainId)) train.trainId = s.trainId;
            if (!string.IsNullOrEmpty(s.ownerCountryId)) train.ownerCountryId = s.ownerCountryId;
            trains.Add(train);
        }

        void Floater_(int c, string s) { fl.Add(new Floater { X = D[c].X, Y = D[c].Y, s = s, t = Now }); }

        // ---- Varış / biniş ----
        public void Board(Train t)
        {
            int i = t.idx, c = t.P[i], n = t.P.Count - 1, N = D.Count; double cp = TT[t.ty].cap;
            double occupied = 0;
            for (int q = 0; q < t.g.Count; q++) occupied += t.g[q].m;
            double free = cp - occupied;
            var T = new List<int>();
            for (int j = i + t.dir; j >= 0 && j <= n; j += t.dir) if (t.st[j]) T.Add(j);
            if (free > 0 && T.Count > 0)
            {
                int j0 = (int)Math.Floor(rng.NextDouble() * N);
                for (int q = 0; q < N && free > 0; q++)
                {
                    int j = (q + j0) % N; double m = Math.Min(Math.Floor(wq[c][j]), free);
                    if (m < 1) continue;
                    int bs = -1; double bd = ND[c][j] - 1;
                    foreach (int s in T) { double d = ND[t.P[s]][j]; if (d < bd) { bd = d; bs = s; } }
                    if (bs < 0) continue;
                    wq[c][j] -= m; w[c] -= m; free -= m;
                    t.g.Add(new Pax { m = m, bs = bs, k = t.K[i], j = j, i = i });
                }
            }
            if (T.Count > 0) { t.dep++; t.lsum += (cp - free) / cp; }
        }

        public void Arrive(Train t)
        {
            if (t.kind == 'f') { FArrive(t); return; }
            if (t.kind == 't') { TArrive(t); return; }
            int i = t.idx, c = t.P[i], n = t.P.Count - 1; double earn = 0;
            bool bay = false;
            for (int q = 0; q < EV.Count; q++)
                if (EV[q].t == "bayram") { bay = true; break; }
            var keep = new List<Pax>();
            var countryRevenue = new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase);
            foreach (var g in t.g)
            {
                if (g.bs != i) { keep.Add(g); continue; }
                double e = JsRound(g.m * Math.Abs(t.K[i] - g.k) * FARE); earn += e; t.rev += e;
                string deliveryCountry = string.IsNullOrEmpty(D[g.j].countryId) ? CountryId : D[g.j].countryId;
                double countryEarn;
                countryRevenue.TryGetValue(deliveryCountry, out countryEarn);
                countryRevenue[deliveryCountry] = countryEarn + e;
                for (int q = Math.Min(g.i, i); q < Math.Max(g.i, i); q++)
                {
                    int ei = EAt(t.P[q], t.P[q + 1], ReqT(t));
                    if (ei >= 0) E[ei].rev += g.m * E[ei].km * FARE;
                }
                if (g.j == c)
                {
                    string passengerCountry = string.IsNullOrEmpty(D[c].countryId) ? CountryId : D[c].countryId;
                    AddCountryTransportTotals(passengerCountry, g.m, 0, 0);
                    if (bay && string.Equals(passengerCountry, CountryId, StringComparison.OrdinalIgnoreCase)) ST.bay += g.m;
                }
                else { wq[c][g.j] += g.m; w[c] += g.m; }
            }
            t.g = keep;
            if (earn > 0)
            {
                money += earn;
                foreach (var revenue in countryRevenue) AddCountryRevenue(revenue.Key, revenue.Value);
                hist.Add(new[] { Now, earn }); Floater_(c, "+" + Fmt(earn));
            }
            if (i == 0) t.dir = 1; else if (i == n) t.dir = -1;
            if (i == 0 || i == n) { t.next = NextDep(t.sched.Count > 0 ? t.sched : (IList<int>)DEF); t.hold = true; }
            else Board(t);
        }

        void TArrive(Train t)
        {
            int i = t.idx, n = t.P.Count - 1; bool term = i == 0 || i == n;
            if (term)
            {
                if (t.load > 0)
                {
                    double e = JsRound(t.load * t.K[n] * FARE * t.spec.fm); int c = t.P[i];
                    money += e;
                    string revenueCountry = string.IsNullOrEmpty(D[c].countryId) ? CountryId : D[c].countryId;
                    AddCountryRevenue(revenueCountry, e);
                    AddCountryTransportTotals(revenueCountry, 0, 0, t.load);
                    t.rev += e; hist.Add(new[] { Now, e }); Floater_(c, "+" + Fmt(e)); t.load = 0;
                }
                t.dir = i == 0 ? 1 : -1;
            }
            t.next = term && t.sched.Count > 0 ? Math.Max(Gm() + 180, NextDep(t.sched, Gm() + 180)) : Gm() + 180;
            t.hold = true;
        }

        void FArrive(Train t)
        {
            int c = t.P[t.idx];
            if (t.req == null || t.idx < t.P.Count - 1) { if (t.req == null) t.state = TState.Idle; return; }
            double km = t.K[t.idx] - t.K[t.oi];
            CargoDef cg = t.req.ci >= 0 && t.req.ci < CG.Length ? CG[t.req.ci] : null;
            double cargoRate = t.req.cargoRate > 0 ? t.req.cargoRate : (cg == null ? 1 : cg.rate);
            double e = JsRound(t.load * km * cargoRate * FM); bool on = Gm() <= t.req.exp;
            // Acil ve uzun mesafe sözleşmeleri, zamanında teslim edildiğinde daha yüksek ödül verir.
            double rewardFactor = t.req.tier == 1 ? (on ? 1.90 : .75)
                               : t.req.tier == 2 ? (on ? 1.75 : 1.20)
                               : (on ? 1.40 : 1.00);
            e = JsRound(e * rewardFactor);
            money += e;
            string deliveryCountry = string.IsNullOrEmpty(D[c].countryId) ? CountryId : D[c].countryId;
            AddCountryRevenue(deliveryCountry, e);
            AddCountryTransportTotals(deliveryCountry, 0, t.load, 0);
            t.rev += e;
            if (string.Equals(deliveryCountry, CountryId, StringComparison.OrdinalIgnoreCase))
            {
                ST.orders++;
                if (ST.cargo == null || ST.cargo.Length < 3) ST.cargo = new double[3];
                if (t.req.ci >= 0 && t.req.ci < ST.cargo.Length) ST.cargo[t.req.ci] += t.load;
                if (PORT.Contains(c)) ST.port++;
                if (on) ST.ontime++;
            }
            else
            {
                RailineCountryRuntimeState deliveryState;
                if (!countryRuntimeStates.TryGetValue(deliveryCountry, out deliveryState) || deliveryState == null)
                {
                    deliveryState = new RailineCountryRuntimeState { countryId = deliveryCountry, stats = new Stats() };
                    countryRuntimeStates[deliveryCountry] = deliveryState;
                }
                if (deliveryState.stats == null) deliveryState.stats = new Stats();
                deliveryState.stats.orders++;
                if (deliveryState.stats.cargo == null || deliveryState.stats.cargo.Length < 3) deliveryState.stats.cargo = new double[3];
                if (t.req.ci >= 0 && t.req.ci < deliveryState.stats.cargo.Length) deliveryState.stats.cargo[t.req.ci] += t.load;
                if (on) deliveryState.stats.ontime++;
            }
            hist.Add(new[] { Now, e }); Floater_(c, "+" + Fmt(e));
            string rewardNote = t.req.tier == 1 ? (on ? " (acil sözleşme bonusu +%90)" : " (gecikme indirimi)")
                               : t.req.tier == 2 ? (on ? " (uzun mesafe bonusu +%75)" : " (gecikme indirimi)")
                               : (on ? " (süresinde +%40)" : "");
            Toast((string.IsNullOrEmpty(t.req.cargoName) ? (cg == null ? "Yük" : cg.n) : t.req.cargoName) + " teslim: " + t.load + " t → " + D[c].n + " · " + Fmt(e) + rewardNote);
            t.req = null; t.P = new List<int> { c }; t.K = new List<double> { 0 }; t.st = new List<bool> { true };
            t.idx = 0; t.dir = 1; t.p = 0; t.state = TState.Idle; t.hold = false; t.load = 0;
        }

        // ---- Turistik tren eylemleri ----
        public List<int> TPath()
        {
            var P = PathF(TF.a, TF.b, TF.ty == 2 ? 1 : 0);
            if (P == null) Toast(TF.ty == 2 && PathF(TF.a, TF.b, 0) != null ? "Elektrikli turistik tren yalnızca elektrifikasyonlu hatta gider" : "Bu iki şehir arasında uygun hat yok (hat tamamlanmış olmalı)");
            return P;
        }
        List<bool> TStops(List<int> P) { var on = TF.on ?? new HashSet<int>(); return P.Select((c, i) => i == 0 || i == P.Count - 1 || on.Contains(c)).ToList(); }
        public void TCreate()
        {
            var P = TPath(); if (P == null) return;
            var x = TXNow(); double pr = TCost(TKm(P), TF.ty, x);
            if (money < pr) { Toast("Turistik tren için " + Fmt(pr) + " gerekli"); return; }
            money -= pr;
            string nm = (TF.name ?? "").Trim(); if (nm == "") nm = D[TF.a].n + "–" + D[TF.b].n + " Turistik Ekspresi";
            trains.Add(MkT(TF.ty, nm, P, TStops(P), TF.sched, 't', pr, x));
            TF.name = ""; TF.tpl = -1; TF.sched = new List<int>(); ST.trainsBought++; Toast(nm + " seferlere başladı!"); Struct();
        }
        public void TEdit(int ti)
        {
            var t = trains[ti]; if (t == null || t.kind != 't') return;
            TF.edit = ti; TF.a = t.P[0]; TF.b = t.P[t.P.Count - 1]; TF.name = t.name; TF.ty = t.ty;
            TF.cfg = t.x.cfg; TF.exK = t.x.exK; TF.exY = t.x.exY; TF.sched = new List<int>(t.sched); TF.tpl = -1;
            TF.on = new HashSet<int>(); for (int q = 0; q < t.P.Count; q++) if (t.st[q]) TF.on.Add(t.P[q]);
            selT = ti; selE = -1;
        }
        public void TSave()
        {
            if (TF.edit < 0 || TF.edit >= trains.Count) return; var t = trains[TF.edit];
            var P = TPath(); if (P == null) return;
            var x = TXNow(); double pr = TCost(TKm(P), TF.ty, x), dif = pr - t.price;
            if (money < dif) { Toast("Bu değişiklik için " + Fmt(dif) + " gerekli"); return; }
            money -= dif; t.price = pr; t.ty = TF.ty; t.x = x; t.spec = TSpec(TF.ty, x); t.need = Math.Ceiling(.6 * t.spec.cap);
            string nm = (TF.name ?? "").Trim(); if (nm != "") t.name = nm;
            t.P = P; t.st = TStops(P);
            t.K = new List<double> { 0 }; for (int i = 1; i < P.Count; i++) t.K.Add(t.K[i - 1] + E[eid[P[i - 1]][P[i]]].km);
            t.sched = TF.sched.OrderBy(v => v).ToList();
            t.idx = 0; t.dir = 1; t.p = 0; t.state = TState.Wait; t.dwell = .3; t.load = 0; t.hold = false;
            Arrive(t); TF.edit = -1; TF.name = ""; TF.on = null; TF.sched = new List<int>(); Toast(t.name + " güncellendi"); Struct();
        }
        public void TourDel(int ti)
        {
            var t = trains[ti]; if (t == null || t.kind != 't') return;
            double rf = Nice(t.price / 2);
            if (!Ask("k" + ti, "Kaldırmak için tekrar bas · iade " + Fmt(rf))) return;
            trains.RemoveAt(ti); money += rf; selT = -1; F.edit = -1; if (TF.edit >= 0) { TF.edit = -1; TF.on = null; }
            Struct();
        }
        public void TfSet(string k, int v)
        {
            if (k == "tpl")
            {
                TF.tpl = v;
                if (v >= 0)
                {
                    var ids = TouristRoutes[v].stops.Select(Ix).ToArray();
                    TF.a = ids[0]; TF.b = ids[ids.Length - 1]; TF.name = TouristRoutes[v].n;
                    TF.on = new HashSet<int>(); for (int q = 1; q < ids.Length - 1; q++) TF.on.Add(ids[q]);
                }
            }
            else
            {
                switch (k) { case "a": TF.a = v; TF.on = null; break; case "b": TF.b = v; TF.on = null; break; case "ty": TF.ty = v; break; case "cfg": TF.cfg = v; break; case "exK": TF.exK = v; break; case "exY": TF.exY = v; break; }
            }
        }
        public void TAddTime(int mm) { if (!TF.sched.Contains(mm)) { TF.sched.Add(mm); TF.sched.Sort(); } }

        // ---- Yük ----
        public double FPrice(int ty) { return Nice(FR[ty].cost * Math.Pow(1.15, trains.Count(t => t.kind == 'f' && t.ty == ty))); }
        public void FBuy()
        {
            double p = FPrice(FF.ty);
            if (money < p || lv[FF.home] == 0) return;
            money -= p;
            string nm = (FF.name ?? "").Trim(); if (nm == "") nm = "Yük Treni " + (trains.Count(t => t.kind == 'f') + 1);
            trains.Add(MkT(FF.ty, nm, new List<int> { FF.home }, new List<bool> { true }, new List<int>(), 'f', 0, null));
            FF.name = ""; ST.trainsBought++; Toast("Yük treni alındı"); Struct();
        }
        public void FDel(int ti)
        {
            var t = trains[ti]; if (t == null || t.kind != 'f') return;
            double rf = Nice(FR[t.ty].cost / 2);
            if (!Ask("f" + ti, "Silmek için tekrar bas · iade " + Fmt(rf))) return;
            trains.RemoveAt(ti); money += rf; selT = -1; F.edit = -1; Struct();
        }
        public void Dispatch()
        {
            Train t = (FF.tr >= 0 && FF.tr < trains.Count) ? trains[FF.tr] : null; var rq = REQ.FirstOrDefault(r => r.id == FF.req);
            if (t == null || t.kind != 'f' || t.state != TState.Idle || rq == null) { Toast("Talep ve boşta bir yük treni seç"); return; }
            int o = FF.orig, cur = t.P[0];
            if (!(o >= 0) || stk[o][rq.ci] < 50) { Toast("Çıkış şehrinde yeterli yük yok"); return; }
            int fq = new[] { 0, 1, 0 }[t.ty];
            var p1 = cur == o ? new List<int> { o } : PathF(cur, o, fq); var p2 = PathF(o, rq.to, fq);
            if (p1 == null || p2 == null) { Toast("Bu yük treni için uygun hat yok" + (fq == 1 ? " (elektrikli yük treni yalnızca elektrifikasyonlu hatta gider)" : "")); return; }
            var P = new List<int>(p1); P.AddRange(p2.Skip(1));
            var K = new List<double> { 0 }; for (int i = 1; i < P.Count; i++) K.Add(K[i - 1] + E[eid[P[i - 1]][P[i]]].km);
            double ld = Math.Min(FR[t.ty].cap, Math.Min(Math.Floor(stk[o][rq.ci]), rq.tons));
            stk[o][rq.ci] -= ld;
            int l1 = p1.Count;
            t.P = P; t.K = K; t.st = P.Select((c, i) => i == 0 || i == l1 - 1 || i == P.Count - 1).ToList();
            t.idx = 0; t.dir = 1; t.p = 0; t.state = TState.Wait; t.dwell = 0; t.hold = true; t.req = rq; t.oi = l1 - 1; t.load = ld;
            double m = Gm(), tod = m % 1440; t.next = tod < 360 ? m : Math.Floor(m / 1440) * 1440 + 1440;
            REQ = REQ.Where(r => r != rq).ToList(); FF.req = -1;
            Toast(CG[rq.ci].n + " yükü yola çıkıyor: " + D[o].n + " → " + D[rq.to].n + (tod < 360 ? "" : " (00:00’da kalkar)")); Struct();
        }
        public void GenReq()
        {
            REQ = REQ.Where(r => r.exp > Gm() && lv[r.to] > 0).ToList(); int g = 0, ad = 0;
            while (REQ.Count < 5 && ad < 2 && g++ < 30)
            {
                int ci = (int)(rng.NextDouble() * CG.Length);
                var producers = CGfi[ci].Where(p => lv[p] > 0 &&
                    (string.IsNullOrEmpty(D[p].countryId) ? CountryId == "TR" : D[p].countryId == CountryId)).ToList();
                var candidates = CGti[ci]
                    .Where(j => lv[j] > 0 &&
                        (string.IsNullOrEmpty(D[j].countryId) ? CountryId == "TR" : D[j].countryId == CountryId) &&
                        !REQ.Any(r => r.ci == ci && r.to == j))
                    .Select(j => new
                    {
                        city = j,
                        distance = producers.Where(p => p != j && ND[p][j] < 1e8)
                            .Select(p => ND[p][j]).DefaultIfEmpty(1e9).Min()
                    })
                    .Where(x => x.distance < 1e8).ToList();
                if (candidates.Count == 0) continue;

                // Özel sözleşmelerin oranı sınırlı tutulur; normal talepler de gelmeye devam eder.
                double roll = rng.NextDouble();
                int tier = roll < .22 ? 1 : roll < .40 ? 2 : 0;
                int jj;
                if (tier == 2)
                {
                    // Uzun mesafe işi en az 300 km uzaktaki erişilebilir hedeflerden seçilir.
                    var far = candidates.Where(x => x.distance >= 300).OrderByDescending(x => x.distance).ToList();
                    if (far.Count == 0)
                    {
                        // Ağ henüz yeterince geniş değilse kısa bir hatta uzun mesafe etiketi verme.
                        tier = 0;
                        jj = candidates[(int)(rng.NextDouble() * candidates.Count)].city;
                    }
                    else
                    {
                        int pool = Math.Max(1, (far.Count + 2) / 3);
                        jj = far[(int)(rng.NextDouble() * pool)].city;
                    }
                }
                else jj = candidates[(int)(rng.NextDouble() * candidates.Count)].city;

                double duration = tier == 1 ? 1440 : tier == 2 ? 5 * 1440 : 3 * 1440;
                REQ.Add(new Req
                {
                    id = ++rid, ci = ci, to = jj, tier = tier,
                    ownerCountryId = CountryId,
                    cargoName = CG[ci].n,
                    cargoRate = CG[ci].rate,
                    tons = 100 * (2 + (int)(rng.NextDouble() * 7)),
                    exp = Gm() + duration
                });
                ad++;
            }
        }

        // ---- Olaylar ----
        public void AddEv(string t, string msg, double mins, string k = null, int[] c = null, Train targetTrain = null, double actionCost = 0)
        {
            if (RND.Contains(t) || t == "kar") ST.events++;
            msg = Localization.TranslateLegacy(msg);
            EV.Add(new Ev { t = t, msg = msg, until = Gm() + mins, k = k, c = c, countryId = CountryId, targetTrain = targetTrain, actionCost = actionCost });
            if (!processingBackgroundCountryDaily) Toast(msg);
        }
        bool Has(string t) { return EV.Any(e => e.t == t); }

        // Aktif olumsuz olayları para harcayarak anında çözme maliyeti.
        public double EventActionCost(Ev ev)
        {
            if (ev == null || ev.until <= Gm() || !EV.Contains(ev)) return 0;
            if (ev.actionCost > 0) return ev.actionCost;
            switch (ev.t)
            {
                case "grev": return Nice(1300 + trains.Count * 180);
                case "sinyal":
                case "heyelan":
                    var edge = E.FirstOrDefault(x => x.done && Ek(x.a, x.b) == ev.k);
                    if (edge == null) return 0;
                    return Nice((ev.t == "heyelan" ? 650 : 350) + edge.km * (ev.t == "heyelan" ? 14 : 6));
                case "ariza":
                    var brokenTrain = ev.targetTrain;
                    return brokenTrain == null || !trains.Contains(brokenTrain) || brokenTrain.broken <= Gm()
                        ? 0 : Nice(700 + TY(brokenTrain).cost * .025);
                case "elektrik": return Nice(550 + (ev.c == null ? 1 : ev.c.Length) * 350);
                case "sicak": return Nice(800 + trains.Count * 90);
                case "kar": return Nice(450 + trains.Count * 100);
                default: return 0; // Festival, bayram ve açılış kutlamaları olumlu olaylardır.
            }
        }

        public void ResolveEvent(Ev ev)
        {
            double cost = EventActionCost(ev);
            if (cost <= 0) { Toast(Localization.Get("event.no_action")); return; }
            if (money < cost) { Toast(Localization.Format("event.need_money", Fmt(cost))); return; }

            if (ev.t == "ariza")
            {
                if (ev.targetTrain != null && trains.Contains(ev.targetTrain))
                    ev.targetTrain.broken = Gm();
            }

            money -= cost;
            EV.Remove(ev); // İlgili kesinti/engel bir sonraki simülasyon adımında kalkar.
            NeedSave = true;
            Toast(Localization.Format("event.resolved", Fmt(cost)));
        }

        void DoneEdge(Edge e)
        {
            ST.rails++; ST.km += e.km; if (e.kl == 1) ST.yhtKm += e.km; if (e.kl == 2) ST.magKm += e.km;
            CalcND(); Toast(Localization.Format("event.rail_completed", D[e.a].n, D[e.b].n));
            if (D[e.a].h && D[e.b].h)
            {
                double bn = Nice(e.km * .25); money += bn; ST.celeb++;
                AddEv("acilis", "Yeni hat açılışı: " + D[e.a].n + " – " + D[e.b].n + " kutlanıyor! +" + Fmt(bn), 1440, null, new[] { e.a, e.b });
            }
            NeedSave = true;
        }

        T Pick<T>(IList<T> a) { return a[(int)(rng.NextDouble() * a.Count)]; }
        public void RandEv()
        {
            var U = Enumerable.Range(0, D.Count).Where(i => lv[i] > 0 &&
                (string.IsNullOrEmpty(D[i].countryId) ? CountryId == "TR" : D[i].countryId == CountryId)).ToList();
            var countryCities = new HashSet<int>(U);
            var dn = E.Where(e => e.done && (countryCities.Contains(e.a) || countryCities.Contains(e.b))).ToList();
            var countryTrains = trains.Where(t => t != null && t.P != null && t.P.Any(countryCities.Contains)).ToList();
            double strikeWeight = 1.0, signalWeight = 2.0, terrainWeight = 1.5, repairWeight = 2.0, powerWeight = 1.5, climateWeight = 1.0, festivalWeight = 1.5;
            if (new[] { "NO", "SE", "FI", "IS", "CA", "RU", "CH", "AT" }.Contains(CountryId)) { climateWeight = 2.0; terrainWeight = 1.8; }
            if (new[] { "ES", "IT", "GR", "TR", "PT", "EG", "SA", "AE", "IN", "AU" }.Contains(CountryId)) { climateWeight = 1.8; powerWeight = 2.0; }
            if (new[] { "DE", "FR", "NL", "BE", "JP", "KR", "GB" }.Contains(CountryId)) { signalWeight = 2.4; repairWeight = 2.2; festivalWeight = 1.8; }
            var W = new[] {
                new { k = "grev", v = strikeWeight }, new { k = "sinyal", v = signalWeight },
                new { k = "heyelan", v = terrainWeight }, new { k = "ariza", v = repairWeight },
                new { k = "elektrik", v = powerWeight }, new { k = "sicak", v = climateWeight },
                new { k = "festival", v = festivalWeight }
            };
            double totalWeight = W.Sum(x => x.v);
            double r = rng.NextDouble() * totalWeight; string t = "grev";
            foreach (var kv in W) { r -= kv.v; if (r <= 0) { t = kv.k; break; } }

            string countryLabel = string.IsNullOrEmpty(CountryName) ? CountryId : CountryName;
            bool major = rng.NextDouble() < .28;
            if (t == "grev")
            {
                double duration = major ? (5 + rng.Next(0, 6)) * 1440 : 720;
                double cost = major ? Nice(6500 + trains.Count * 900) : 0;
                string msg = major ? countryLabel + " genelinde ulusal demiryolu grevi: seferler ciddi ölçüde aksıyor (uzun süreli kriz)"
                                   : countryLabel + " demiryollarında personel grevi: seferler yarım gün durdu";
                AddEv("grev", msg, duration, null, null, null, cost);
            }
            else if (t == "sinyal" && dn.Count > 0)
            {
                var edge = Pick(dn);
                double duration = major ? (3 + rng.Next(0, 5)) * 1440 : 480;
                double cost = major ? Nice(5000 + edge.km * 22) : 0;
                string msg = major ? "Merkezi sinyalizasyon sistemi çöktü: " + D[edge.a].n + " – " + D[edge.b].n + " koridoru uzun süre kapalı"
                                   : countryLabel + " sinyalizasyon arızası: " + D[edge.a].n + " – " + D[edge.b].n + " hattı 8 saat kapalı";
                AddEv("sinyal", msg, duration, Ek(edge.a, edge.b), null, null, cost);
            }
            else if (t == "heyelan" && dn.Count > 0)
            {
                var edge = Pick(dn);
                double duration = major ? (7 + rng.Next(0, 8)) * 1440 : 2160;
                double cost = major ? Nice(9000 + edge.km * 35) : 0;
                string msg = major ? "Büyük heyelan ve zemin çökmesi: " + D[edge.a].n + " – " + D[edge.b].n + " demiryolu koridoru ağır hasarlı"
                                   : "Şiddetli yağış ve zemin kayması: " + D[edge.a].n + " – " + D[edge.b].n + " hattı 1,5 gün kapalı";
                AddEv("heyelan", msg, duration, Ek(edge.a, edge.b), null, null, cost);
            }
            else if (t == "ariza" && countryTrains.Count > 0)
            {
                var tr = Pick(countryTrains);
                double duration = major ? (3 + rng.Next(0, 5)) * 1440 : 480;
                double cost = major ? Nice(4500 + TY(tr).cost * .12) : 0;
                tr.broken = Gm() + duration;
                string msg = major ? tr.name + " treninde ağır motor / aktarma sistemi arızası: uzun süre hizmet dışı"
                                   : countryLabel + " seferinde " + tr.name + " teknik arıza nedeniyle 8 saat durdu";
                AddEv("ariza", msg, duration, null, null, tr, cost);
            }
            else if (t == "elektrik" && U.Count > 0)
            {
                int city = Pick(U);
                double duration = major ? (4 + rng.Next(0, 6)) * 1440 : 720;
                double cost = major ? Nice(6000 + trains.Count * 450) : 0;
                string msg = major ? D[city].n + " bölgesinde trafo merkezi hasarı: istasyon ve çevresindeki demiryolu elektriksiz kaldı"
                                   : D[city].n + " istasyonunda bölgesel elektrik kesintisi (12 saat)";
                AddEv("elektrik", msg, duration, null, new[] { city }, null, cost);
            }
            else if (t == "sicak")
            {
                double duration = major ? (4 + rng.Next(0, 7)) * 1440 : 1440;
                double cost = major ? Nice(7000 + trains.Count * 600) : 0;
                string climate = new[] { "NO", "SE", "FI", "IS", "CA", "RU" }.Contains(CountryId) ? "Aşırı soğuk ve buzlanma" : "Aşırı sıcak ve ray genleşmesi";
                string msg = major ? climate + ": " + countryLabel + " genelinde hız kısıtlaması ve uzun süreli operasyon krizi"
                                   : "Sıcak hava dalgası: " + countryLabel + " genelinde trenler yavaşladı (1 gün)";
                AddEv("sicak", msg, duration, null, null, null, cost);
            }
            else if (t == "festival" && U.Count > 0)
            {
                int city = Pick(U);
                string festival = CountryId == "DE" ? "Bölgesel halk festivali" : CountryId == "JP" ? "Matsuri" : CountryId == "IN" ? "Renk festivali" : CountryId == "BR" ? "Karnaval" : "Kültür ve şehir festivali";
                AddEv("festival", D[city].n + " şehrinde " + festival + ": yolcu talebi 2,5 kat arttı (2 gün)", 2880, null, new[] { city });
            }
        }

        void Daily()
        {
            var d = Gdt(); int mo = d.Month - 1, dy = d.Day;
            EV = EV.Where(e => e.until > Gm()).ToList();
            if (CountryId == "TR" && mo == 3 && dy == 10) AddEv("bayram", "Ramazan Bayramı: yolcu yoğunluğu 2 kat!", 4 * 1440);
            if (CountryId == "TR" && mo == 5 && dy == 17) AddEv("bayram", "Kurban Bayramı: yolcu yoğunluğu 2 kat!", 4 * 1440);
            if (CountryId == "DE" && mo == 9 && dy == 1) AddEv("bayram", "Oktoberfest dönemi: şehirler arası yolcu talebi 2 kat!", 4 * 1440);
            if (CountryId == "JP" && mo == 3 && dy == 20) AddEv("bayram", "Sakura sezonu: turistik yolcu talebi 2 kat!", 4 * 1440);
            if (CountryId == "IN" && mo == 9 && dy == 1) AddEv("bayram", "Diwali dönemi: yolcu yoğunluğu 2 kat!", 4 * 1440);
            if ((mo >= 11 || mo <= 1) && !Has("kar") && rng.NextDouble() < (new[] { "NO", "SE", "FI", "IS", "CA", "RU", "CH", "AT", "DE", "PL" }.Contains(CountryId) ? .12 : .035))
                AddEv("kar", CountryName + " demiryollarında kış fırtınası ve buzlanma: trenler yavaşladı", 2 * 1440);
            if (rng.NextDouble() < .1 && EV.Count(e => RND.Contains(e.t)) < 2) RandEv();
            if (!processingBackgroundCountryDaily)
            {
                if (mo == 5 && dy == 1) Toast(CountryName + " yaz sezonu başladı: turistik hatlarda yolcu artışı!");
                if (mo == 11 && dy == 1) Toast(CountryName + " kış sezonuna giriyor: hava koşullarını takip et.");
            }
            GenReq(); GenQuests();
        }

        bool CityBelongsToCountry(int cityIndex, string countryId)
        {
            if (cityIndex < 0 || cityIndex >= D.Count) return false;
            if (string.IsNullOrEmpty(countryId)) return true;
            string cityCountry = D[cityIndex].countryId;
            if (string.IsNullOrEmpty(cityCountry)) cityCountry = "TR";
            return string.Equals(cityCountry, countryId, StringComparison.OrdinalIgnoreCase);
        }

        bool TrainAffectedByCountryEvent(Train train, List<Ev> events, string eventType)
        {
            if (train == null || train.P == null || train.idx < 0 || train.idx >= train.P.Count) return false;
            int current = train.P[train.idx];
            int nextPosition = train.idx + train.dir;
            int next = nextPosition >= 0 && nextPosition < train.P.Count ? train.P[nextPosition] : current;
            foreach (var ev in events)
            {
                if (ev.t != eventType) continue;
                if (string.IsNullOrEmpty(ev.countryId)) return true;
                if (CityBelongsToCountry(current, ev.countryId) || CityBelongsToCountry(next, ev.countryId)) return true;
            }
            return false;
        }

        bool EdgeAffectedByCountryEvent(int cityA, int cityB, List<Ev> events, string eventType)
        {
            foreach (var ev in events)
            {
                if (ev.t != eventType) continue;
                if (string.IsNullOrEmpty(ev.countryId)) return true;
                if (CityBelongsToCountry(cityA, ev.countryId) || CityBelongsToCountry(cityB, ev.countryId)) return true;
            }
            return false;
        }

        // ---- Ana adım ----
        public void Step(double dt)
        {
            gT += dt; double m = Gm(); int mo = Gdt().Month - 1, dI = (int)Math.Floor(m / 1440);
            if (dI != lastDay)
            {
                lastDay = dI;
                ProcessDailyForKnownCountries(dI);
            }
            foreach (var e in E)
            {
                if (!e.done && m >= e.be) { e.done = true; e.t0 = gT; DoneEdge(e); }
                if (e.done && !e.el && e.HasEE && m >= e.ee)
                {
                    e.el = true; ST.elec += e.km; Toast("Elektrifikasyon tamamlandı: " + D[e.a].n + " – " + D[e.b].n); CalcND(); NeedSave = true;
                }
            }
            bool night = (m % 1440) < 360;
            EnsureStepBuffers();
            Array.Clear(stepOpeningCities, 0, stepOpeningCities.Length);
            Array.Clear(stepFestivalCities, 0, stepFestivalCities.Length);
            Array.Clear(stepPowerOutCities, 0, stepPowerOutCities.Length);
            Array.Clear(stepBayCities, 0, stepBayCities.Length);
            Array.Clear(stepWaitingAtPlatform, 0, stepWaitingAtPlatform.Length);
            stepBlockedEdges.Clear();

            var activeEvents = GetWorldActiveEvents(m);
            for (int eventIndex = 0; eventIndex < activeEvents.Count; eventIndex++)
            {
                var activeEvent = activeEvents[eventIndex];
                if (activeEvent.k != null) stepBlockedEdges.Add(activeEvent.k);
                if (activeEvent.t == "bayram")
                    for (int city = 0; city < D.Count; city++)
                        if (CityBelongsToCountry(city, activeEvent.countryId)) stepBayCities[city] = true;

                if (activeEvent.c == null) continue;
                if (activeEvent.t == "acilis")
                {
                    foreach (int city in activeEvent.c)
                        if (city >= 0 && city < stepOpeningCities.Length) stepOpeningCities[city] = true;
                }
                else if (activeEvent.t == "festival")
                {
                    foreach (int city in activeEvent.c)
                        if (city >= 0 && city < stepFestivalCities.Length) stepFestivalCities[city] = true;
                }
                else if (activeEvent.t == "elektrik")
                {
                    foreach (int city in activeEvent.c)
                        if (city >= 0 && city < stepPowerOutCities.Length) stepPowerOutCities[city] = true;
                }
            }
            // Mevcut peron doluluğunu bir kez hesapla. Kuyruk açılıp kapanırken
            // aynı sayaç güncellenir; her tren için tekrar tüm tren listesini taramayız.
            for (int trainIndex = 0; trainIndex < trains.Count; trainIndex++)
            {
                var waitingTrain = trains[trainIndex];
                if (waitingTrain.state != TState.Wait || waitingTrain.P == null ||
                    waitingTrain.idx < 0 || waitingTrain.idx >= waitingTrain.P.Count) continue;
                int city = waitingTrain.P[waitingTrain.idx];
                if (city >= 0 && city < stepWaitingAtPlatform.Length) stepWaitingAtPlatform[city]++;
            }
            for (int i = 0; i < D.Count; i++)
            {
                if (lv[i] == 0 || stepPowerOutCities[i]) continue;
                double room = Cap(i) - w[i];
                if (WTs[i] <= 0 || room <= 0) continue;
                double mu = 1;
                if (TOUR.Contains(i) && mo >= 5 && mo <= 8) mu = 2.2; else if (EAST.Contains(i) && (mo >= 11 || mo <= 1)) mu = .55;
                if (stepBayCities[i]) mu *= 2;
                if (stepOpeningCities[i]) mu *= 1.6;
                if (stepFestivalCities[i]) mu *= 2.5;
                double a = Math.Min(room, Spawn(i) * dt * mu), f = a / WTs[i];
                var ww = WTw[i];
                for (int j = 0; j < ww.Length; j++) if (ww[j] != 0) wq[i][j] += ww[j] * f;
                w[i] += a;
            }
            for (int ci = 0; ci < CG.Length; ci++) foreach (int i in CGfi[ci]) if (lv[i] > 0) stk[i][ci] = Math.Min(2000, stk[i][ci] + 8 * dt);

            for (int trainIndex = 0; trainIndex < trains.Count; trainIndex++)
            {
                var tr = trains[trainIndex];
                tr.age += dt;
                if (tr.kind == 't')
                {
                    bool trainInBayCountry = tr.idx >= 0 && tr.idx < tr.P.Count && stepBayCities[tr.P[tr.idx]];
                    double r = .4 * (mo >= 5 && mo <= 8 ? 1.6 : 1) * (trainInBayCountry ? 1.5 : 1);
                    tr.ts[0] = Math.Min(150, tr.ts[0] + r * dt); tr.ts[1] = Math.Min(150, tr.ts[1] + r * dt);
                }
                if (tr.state == TState.Idle || (tr.broken > 0 && m < tr.broken)) continue;
                int c = tr.P[tr.idx];
                if (tr.state == TState.Queue)
                {
                    if (stepPowerOutCities[c]) continue;
                    if (stepWaitingAtPlatform[c] < plat[c])
                    {
                        Arrive(tr);
                        if (tr.state == TState.Queue)
                        {
                            tr.state = TState.Wait;
                            tr.dwell = .8;
                            stepWaitingAtPlatform[c]++;
                        }
                        else if (tr.state == TState.Wait)
                            stepWaitingAtPlatform[c]++;
                    }
                    continue;
                }
                if (tr.state == TState.Wait)
                {
                    if (tr.hold)
                    {
                        if (tr.kind == 't')
                        {
                            bool term = tr.idx == 0 || tr.idx == tr.P.Count - 1; int ei = tr.idx == 0 ? 0 : 1;
                            bool nbT = night && term && tr.sched.Count == 0;
                            if (m >= tr.next && !nbT && (!term || tr.sched.Count > 0 || tr.ts[ei] >= tr.need))
                            {
                                if (term) { double q = Math.Min(tr.spec.cap, Math.Floor(tr.ts[ei])); tr.ts[ei] -= q; tr.load = q; }
                                tr.hold = false; tr.state = TState.Run;
                                if (stepWaitingAtPlatform[c] > 0) stepWaitingAtPlatform[c]--;
                            }
                        }
                        else
                        {
                            bool nbP = night && tr.kind == 'p' && tr.ty >= 3;
                            if (m >= tr.next && !nbP)
                            {
                                tr.hold = false;
                                if (tr.kind == 'p') Board(tr);
                                tr.state = TState.Run;
                                if (stepWaitingAtPlatform[c] > 0) stepWaitingAtPlatform[c]--;
                            }
                        }
                        continue;
                    }
                    tr.dwell -= dt;
                    if (tr.dwell <= 0)
                    {
                        tr.state = TState.Run;
                        if (stepWaitingAtPlatform[c] > 0) stepWaitingAtPlatform[c]--;
                    }
                    continue;
                }
                if (TrainAffectedByCountryEvent(tr, activeEvents, "grev")) continue;
                int nIdx = tr.idx + tr.dir; if (nIdx < 0 || nIdx >= tr.P.Count) continue;
                int nx = tr.P[nIdx];
                if (stepBlockedEdges.Contains(Ek(c, nx))) continue;
                int eIdx = EAt(c, nx, ReqT(tr)); if (eIdx < 0) continue;
                var ed = E[eIdx];
                bool snowOnSegment = EdgeAffectedByCountryEvent(c, nx, activeEvents, "kar");
                bool heatOnSegment = EdgeAffectedByCountryEvent(c, nx, activeEvents, "sicak");
                double sl = (snowOnSegment && (EAST.Contains(c) || EAST.Contains(nx)) ? .45 : 1) * (heatOnSegment ? .75 : 1);
                var ty = TY(tr);
                double dk = ty.sp * SC * sl * dt, cc = dk * ty.ox;
                tr.cost += cc; money -= cc; costAcc += cc; tr.p += dk / ed.km;
                if (tr.p >= 1) { tr.idx += tr.dir; tr.p = 0; if (tr.st[tr.idx]) tr.state = TState.Queue; }
            }
            if (costAcc > 0) { hist.Add(new[] { Now, -costAcc }); costAcc = 0; }
        }

        // Her ~0.25 sn'de görünüm tarafından çağrılır
        public void Housekeeping()
        {
            for (int i = hist.Count - 1; i >= 0; i--)
                if (Now - hist[i][0] >= 8) hist.RemoveAt(i);

            double gameMinute = Gm();
            for (int i = EV.Count - 1; i >= 0; i--)
                if (EV[i].until <= gameMinute) EV.RemoveAt(i);

            if (++ckc % 4 == 0) CheckAch();

            for (int i = fl.Count - 1; i >= 0; i--)
                if (Now - fl[i].t >= 1.4) fl.RemoveAt(i);
        }

        public double NetPerSec()
        {
            double total = 0;
            for (int i = 0; i < hist.Count; i++) total += hist[i][1];
            return total / 8;
        }
        public string BpText(Edge e) { return "🚧 %" + (int)Math.Floor(Math.Max(0, Math.Min(1, (Gm() - e.bs) / (e.be - e.bs))) * 100) + " · kalan " + FmtDur(e.be - Gm()); }
        public string EpText(Edge e) { return "%" + (int)Math.Floor(Math.Max(0, Math.Min(1, (Gm() - e.eb) / (e.ee - e.eb))) * 100) + " · kalan " + FmtDur(e.ee - Gm()); }
    }
}