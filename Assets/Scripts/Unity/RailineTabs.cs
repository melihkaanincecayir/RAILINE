// RAILINE yan panel sekmeleri: şehirler, raylar, trenler, yük, olaylar ve raporlar.
using System;
using System.Collections.Generic;
using System.Linq;
using System.IO;
using System.Globalization;
using UnityEngine;

namespace Railine
{
    public partial class RailineView
    {
        int internationalFromCountryIndex = -1;
        int internationalToCountryIndex = -1;
        int internationalFromCity = -1;
        int internationalToCity = -1;
        int internationalTrainType;
        string internationalTrainName = "";
        string internationalRouteKey = "";
        HashSet<int> internationalStops = new HashSet<int>();
        List<int> internationalTrainSchedule = new List<int>();

        // Tek şirketin tüm açık ülkelerdeki kayıtlarını salt okunur biçimde toplar.
        List<Tuple<string, string, SaveData>> GetCompanyCountrySaves()
        {
            var result = new List<Tuple<string, string, SaveData>>();
            var catalog = GetCountryCatalog();
            if (catalog == null || catalog.countries == null) return result;
            foreach (var country in catalog.countries)
            {
                if (country == null || !country.playable || !IsCountryUnlocked(country.id)) continue;
                SaveData data = null;
                if (g != null && string.Equals(g.CountryId, country.id, StringComparison.OrdinalIgnoreCase))
                    data = g.ToSave();
                else
                {
                    try { data = RailineProfileStore.GetCountry(profile, country.id); }
                    catch (Exception ex) { Debug.LogWarning("Şirket ülke özeti okunamadı (" + country.id + "): " + ex.Message); }
                }
                if (data != null) result.Add(Tuple.Create(country.id, country.name, data));
            }
            return result;
        }

        void DrawCompanyOverview()
        {
            var countries = GetCompanyCountrySaves();
            int trains = countries.Sum(x => x.Item3.tr == null ? 0 : x.Item3.tr.Length);
            int stations = countries.Sum(x => x.Item3.lv == null ? 0 : x.Item3.lv.Count(v => v > 0));
            int rails = countries.Sum(x => x.Item3.E == null ? 0 : x.Item3.E.Count(e => e != null && e.done != 0));
            double earned = countries.Sum(x => x.Item3.st == null ? 0 : x.Item3.st.earn);
            var achievements = new HashSet<string>(countries.Where(x => x.Item3.ach != null).SelectMany(x => x.Item3.ach));
            GUILayout.Label(Localization.TranslateLegacy("TEK ŞİRKET · GENEL DURUM"), sBold);
            GUILayout.BeginVertical(sBox);
            GUILayout.Label(Localization.TranslateLegacy("Ortak bakiye: " + Game.Fmt(g.money)), sBold);
            GUILayout.Label(Localization.TranslateLegacy("Açık ülke: " + countries.Count + " · Açık istasyon: " + stations + " · Tamamlanan hat: " + rails), sSmall);
            GUILayout.Label(Localization.TranslateLegacy("Toplam tren filosu: " + trains + " · Şirket genelinde kazanılan: " + Game.Fmt(earned)), sSmall);
            GUILayout.Label(Localization.TranslateLegacy("Tamamlanan başarımlar: " + achievements.Count), sSmall);
            GUILayout.EndVertical();
            foreach (var country in countries)
            {
                var data = country.Item3;
                int countryTrains = data.tr == null ? 0 : data.tr.Length;
                int countryStations = data.lv == null ? 0 : data.lv.Count(v => v > 0);
                int countryRails = data.E == null ? 0 : data.E.Count(e => e != null && e.done != 0);
                GUILayout.Label(Localization.TranslateLegacy(country.Item2 + " · " + countryStations + " istasyon · " + countryRails + " hat · " + countryTrains + " tren"), sSmall);
            }
            GUILayout.Space(6);
        }

        // ---- Sekme: Uluslararası trenler ----
        void TabInternational()
        {
            var catalog = GetCountryCatalog();
            if (catalog == null || catalog.countries == null)
            {
                GUILayout.Label(Localization.TranslateLegacy("Ülke kataloğu yüklenemedi."), sSmall);
                return;
            }

            var countryOptions = Enumerable.Range(0, catalog.countries.Length)
                .Where(i => catalog.countries[i] != null && catalog.countries[i].playable && IsCountryUnlocked(catalog.countries[i].id))
                .ToList();

            GUILayout.Label(Localization.TranslateLegacy("Uluslararası tren oluştur. Ray bağlantılarını haritadaki Ray çiz aracıyla kurabilirsin."), sSmall);
            GUILayout.Label(Localization.TranslateLegacy("Kalkış ve varış istasyonları seçtiğin ülkelerden alınır. Ara duraklar, aradaki açık ülkelerde bulunan ve tamamlanmış ray ağına bağlı şehirlerden seçilebilir."), sSmall);
            if (countryOptions.Count < 2)
            {
                GUILayout.Label(Localization.TranslateLegacy("Uluslararası tren kurmak için en az iki ülke açmalısın."), sItem);
                return;
            }

            if (!countryOptions.Contains(internationalFromCountryIndex))
                internationalFromCountryIndex = countryOptions.FirstOrDefault(i => catalog.countries[i].id == g.CountryId);
            if (!countryOptions.Contains(internationalFromCountryIndex))
                internationalFromCountryIndex = countryOptions[0];
            if (!countryOptions.Contains(internationalToCountryIndex) || internationalToCountryIndex == internationalFromCountryIndex)
                internationalToCountryIndex = countryOptions.First(i => i != internationalFromCountryIndex);

            ListSel(Localization.TranslateLegacy("Kalkış ülkesi"), internationalFromCountryIndex, countryOptions,
                i => catalog.countries[i].name, v => { internationalFromCountryIndex = v; internationalFromCity = -1; internationalRouteKey = ""; internationalStops.Clear(); });
            ListSel(Localization.TranslateLegacy("Varış ülkesi"), internationalToCountryIndex, countryOptions.Where(i => i != internationalFromCountryIndex).ToList(),
                i => catalog.countries[i].name, v => { internationalToCountryIndex = v; internationalToCity = -1; internationalRouteKey = ""; internationalStops.Clear(); });

            string fromId = catalog.countries[internationalFromCountryIndex].id;
            string toId = catalog.countries[internationalToCountryIndex].id;
            var fromCities = Enumerable.Range(0, g.D.Count)
                .Where(i => string.Equals(g.D[i].countryId, fromId, StringComparison.OrdinalIgnoreCase) && g.lv[i] > 0)
                .OrderBy(i => TrKey(g.D[i].n), StringComparer.Ordinal).ToList();
            var toCities = Enumerable.Range(0, g.D.Count)
                .Where(i => string.Equals(g.D[i].countryId, toId, StringComparison.OrdinalIgnoreCase) && g.lv[i] > 0)
                .OrderBy(i => TrKey(g.D[i].n), StringComparer.Ordinal).ToList();

            GUILayout.Space(6);
            GUILayout.Label(Localization.TranslateLegacy("İstasyon seçimi"), sBold);
            if (fromCities.Count == 0 || toCities.Count == 0)
            {
                GUILayout.Label(Localization.TranslateLegacy(fromCities.Count == 0
                    ? catalog.countries[internationalFromCountryIndex].name + " içinde henüz açılmış istasyon yok."
                    : catalog.countries[internationalToCountryIndex].name + " içinde henüz açılmış istasyon yok."), sSmall);
                GUILayout.Label(Localization.TranslateLegacy("Kalkış ve varış ülkelerinde en az birer açık istasyon bulunmalı."), sSmall);
                return;
            }

            if (!fromCities.Contains(internationalFromCity)) internationalFromCity = fromCities[0];
            if (!toCities.Contains(internationalToCity)) internationalToCity = toCities[0];
            CitySel(Localization.TranslateLegacy("Kalkış istasyonu"), internationalFromCity, fromCities,
                v => { internationalFromCity = v; internationalRouteKey = ""; internationalStops.Clear(); });
            CitySel(Localization.TranslateLegacy("Varış istasyonu"), internationalToCity, toCities,
                v => { internationalToCity = v; internationalRouteKey = ""; internationalStops.Clear(); });

            IntSel(Localization.TranslateLegacy("Tren tipi"), internationalTrainType, 0, Game.TT.Length - 1,
                t => Game.TT[t].n + " · " + Game.TT[t].cap + " yolcu · " + Game.TT[t].sp + " km/sa · " + Game.Fmt(g.PriceJs(t))
                    + (Game.RQT[t] > 0 ? " · " + Game.RQN[Game.RQT[t]] : ""),
                v => { internationalTrainType = v; internationalRouteKey = ""; internationalStops.Clear(); }, true,
                t => g.IsPassengerTierAvailable(t),
                t => Localization.Format("game.tier_required_short", Game.TT[g.NextRequiredPassengerTier(t)].n));

            var route = g.PathF(internationalFromCity, internationalToCity, Game.RQT[internationalTrainType]);
            if (route == null)
            {
                GUILayout.Space(5);
                GUILayout.Label(Localization.TranslateLegacy("Bu iki istasyon arasında seçilen tren tipine uygun tamamlanmış ray bağlantısı bulunamadı."), sSmall);
                GUILayout.Label(Localization.TranslateLegacy("Yeni ray inşa etmek için bu sekmeyi değil, haritadaki Ray çiz aracını kullan."), sSmall);
                return;
            }

            string routeKey = fromId + "|" + toId + "|" + internationalFromCity + "|" + internationalToCity + "|" + internationalTrainType
                + "|" + string.Join(",", route);
            if (internationalRouteKey != routeKey)
            {
                internationalRouteKey = routeKey;
                // Ara duraklar varsayılan olarak kapalıdır. Tren ülkeler arası
                // güzergâhı durmadan geçer; oyuncu isterse şehirleri tek tek seçer.
                internationalStops = new HashSet<int>();
            }

            double km = g.RouteDistances(route, Game.RQT[internationalTrainType]).Last();
            GUILayout.Space(6);
            GUILayout.Label(Localization.TranslateLegacy("ULUSLARARASI GÜZERGÂH · " + Math.Round(km) + " km"), sBold);
            GUILayout.Label(Localization.TranslateLegacy(catalog.countries[internationalFromCountryIndex].name + " · " + g.D[internationalFromCity].n
                + "  →  " + catalog.countries[internationalToCountryIndex].name + " · " + g.D[internationalToCity].n), sSmall);
            GUILayout.Label(Localization.TranslateLegacy("Ara durak eklemek veya çıkarmak için şehir satırına tıkla. Güzergâh yalnızca tamamlanmış rayların geçtiği şehirlerden oluşur."), sSmall);

            for (int i = 0; i < route.Count; i++)
            {
                int city = route[i];
                if (i == 0)
                    GUILayout.Label(Localization.TranslateLegacy("●  KALKIŞ · " + g.D[city].n + " (" + g.D[city].countryId + ")"), sBold);
                else if (i == route.Count - 1)
                    GUILayout.Label(Localization.TranslateLegacy("◆  VARIŞ · " + g.D[city].n + " (" + g.D[city].countryId + ")"), sBold);
                else
                {
                    bool selected = internationalStops.Contains(city);
                    if (StopToggle(selected, city))
                    {
                        if (selected) internationalStops.Remove(city);
                        else internationalStops.Add(city);
                    }
                }
            }

            GUILayout.Space(5);
            internationalTrainName = TrainNameField("railine-international-train-name", internationalTrainName, 28);
            SchedEditor(internationalTrainSchedule,
                mm =>
                {
                    if (internationalTrainType >= 3 && mm < 360)
                    {
                        g.Toast("Hızlı tren ve maglev 00:00–06:00 arasında çalışmaz");
                        return;
                    }
                    if (!internationalTrainSchedule.Contains(mm))
                    {
                        internationalTrainSchedule.Add(mm);
                        internationalTrainSchedule.Sort();
                    }
                },
                mm => internationalTrainSchedule.Remove(mm),
                Localization.TranslateLegacy("(boş: her 2 saatte bir, 06:00–22:00 arası kalkar)"));

            double price = g.PriceJs(internationalTrainType);
            GUILayout.Label(Localization.TranslateLegacy("Tahmini tren maliyeti: " + Game.Fmt(price) + " · " + Math.Max(0, route.Count - 2) + " ara şehir"), sSmall);
            if (BuyBtn(Localization.TranslateLegacy("Uluslararası yolcu trenini oluştur · " + Game.Fmt(price)), price, false))
            {
                var selectedRoute = new List<int>(route);
                var selectedStops = new HashSet<int>(internationalStops);
                int selectedType = internationalTrainType;
                string selectedName = internationalTrainName;
                var selectedSchedule = new List<int>(internationalTrainSchedule);
                Do(() => g.BuyInternationalTrain(selectedRoute, selectedStops, selectedType, selectedName, selectedSchedule, fromId));
            }

            // Tüm açık ülkelerdeki trenleri salt okunur biçimde listeler.
            GUILayout.Space(14);
            GUILayout.Label(Localization.TranslateLegacy("Tüm ülkelerdeki trenler"), sBold);
            GUILayout.Label(Localization.TranslateLegacy("Uluslararası trenler ve diğer ülkelerdeki filon burada görüntülenir."), sSmall);
            int totalInternational = 0;
            foreach (int countryIndex in countryOptions)
            {
                var country = catalog.countries[countryIndex];
                SaveData countrySave = null;
                try
                {
                    if (country.id == g.CountryId) countrySave = g.ToSave();
                    else countrySave = RailineProfileStore.GetCountry(profile, country.id);
                }
                catch (Exception ex) { Debug.LogWarning("Uluslararası tren listesi okunamadı (" + country.id + "): " + ex.Message); }

                var savedTrains = countrySave != null && countrySave.tr != null ? countrySave.tr : new STrain[0];
                if (savedTrains.Length == 0) continue;
                GUILayout.BeginVertical(sBox);
                GUILayout.Label(Localization.TranslateLegacy(country.name + " · " + savedTrains.Length + " tren"), sBold);
                foreach (var train in savedTrains)
                {
                    if (train == null) continue;
                    var stops = train.P == null ? new List<string>() : train.P
                        .Where(index => index >= 0 && index < g.D.Count)
                        .Select(index => g.D[index].n).ToList();
                    string routeText = stops.Count > 0 ? string.Join(" → ", stops) : "Güzergâh bilgisi yok";
                    string type = train.kind == "f" ? "Yük" : train.kind == "t" ? "Turistik" : "Yolcu";
                    GUILayout.Label(Localization.TranslateLegacy((string.IsNullOrEmpty(train.name) ? type + " treni" : train.name) + " · " + type), sBold);
                    GUILayout.Label(Localization.TranslateLegacy(routeText), sSmall);
                    totalInternational++;
                }
                GUILayout.EndVertical();
            }
            if (totalInternational == 0)
                GUILayout.Label(Localization.TranslateLegacy("Açılmış ülkelerde henüz kayıtlı tren bulunmuyor."), sItem);
        }

        // ---- Sekme: Ülkeler ----
        void TabCountries()
        {
            var catalog = GetCountryCatalog();
            if (catalog == null || catalog.countries == null)
            {
                GUILayout.Label(Localization.TranslateLegacy("Ülke kataloğu yüklenemedi."), sSmall);
                return;
            }

            var owned = catalog.countries
                .Where(c => c != null && c.playable && IsCountryUnlocked(c.id))
                .OrderBy(c => c.id == g.CountryId ? 0 : 1)
                .ThenBy(c => LocalizedCountryName(c), CountryNameComparer())
                .ToList();

            GUILayout.Label(Localization.TranslateLegacy("Açtığın ülkeler · " + owned.Count), sBold);
            GUILayout.Label(Localization.TranslateLegacy("Bir ülke seçtiğinde o ülkenin kendi haritası, istasyonları, trenleri, rayları ve şirket kayıtları açılır."), sSmall);
            foreach (var country in owned)
            {
                bool active = country.id == g.CountryId;
                GUILayout.BeginVertical(active ? sBox : sItem);
                GUILayout.BeginHorizontal();
                GUILayout.Label(Localization.TranslateLegacy((active ? "●  " : "○  ") + country.name), sBold);
                GUILayout.FlexibleSpace();
                if (active) GUILayout.Label(Localization.TranslateLegacy("AKTİF"), sSmall);
                GUILayout.EndHorizontal();
                GUILayout.Label(Localization.TranslateLegacy((country.capital ?? "") + " · " + (country.id ?? "")), sSmall);
                if (!active && Btn(Localization.TranslateLegacy("Bu ülkeye geç  →"), sBtn, true, GUILayout.ExpandWidth(true)))
                {
                    string id = country.id;
                    Do(() => OpenCountry(id));
                }
                GUILayout.EndVertical();
            }
            GUILayout.Space(8);
            GUILayout.Label(Localization.TranslateLegacy("Yeni ülkeler haritada ülke işaretine tıklayıp açıldığında bu listeye eklenir."), sSmall);
        }

        // ---- Sekme: Şehirler ----
        void TabCities()
        {
            // İstasyonlar sekmesi yalnızca aktif ülkenin şehirlerini listeler.
            // Açık istasyonlar ve Hub'lar listenin başında tutulur.
            var L = Enumerable.Range(0, g.D.Count)
                .Where(i => string.IsNullOrEmpty(g.D[i].countryId) || g.D[i].countryId == g.CountryId)
                .OrderByDescending(i => g.lv[i] > 0 ? 1 : 0)
                .ThenByDescending(i => g.D[i].h ? 1 : 0)
                .ThenBy(i => TrKey(g.D[i].n), StringComparer.Ordinal).ToList();
            foreach (int i in L)
            {
                var d = g.D[i]; int ii = i;
                GUILayout.BeginVertical(sItem);
                if (g.lv[i] > 0)
                {
                    GUILayout.Label(Localization.TranslateLegacy(d.n + (d.h ? " ★ Hub" : "")), sBold);
                    string platformText = Localization.CurrentLanguage == "en" ? " platforms" : " peron";
                    GUILayout.Label(Localization.TranslateLegacy(Pop(i) + " nüfus · Sev. " + g.lv[i] + " · kapasite " + g.Cap(i) + " · " + g.Spawn(i).ToString("0.0") + " yolcu/sn") + " · " + g.plat[i] + platformText, sSmall);
                    if (g.lv[i] < 8) GUILayout.Label(Localization.TranslateLegacy("Seviye " + g.lv[i] + " → " + (g.lv[i] + 1) + ": kapasite " + g.Cap(i) + " → " + g.CapAt(i, g.lv[i] + 1) + " · " + g.Spawn(i).ToString("0.0") + " → " + g.SpawnAt(i, g.lv[i] + 1).ToString("0.0") + " yolcu/sn"), sSmall);
                    GUILayout.BeginHorizontal();
                    if (Btn(Localization.TranslateLegacy(d.h ? "★ Hub" : "☆ Hub"), d.h ? sGhostOn : sGhost)) Do(() => g.HubT(ii));
                    if (g.plat[i] < 6 && BuyBtn(Localization.TranslateLegacy("Peron: " + Game.Fmt(g.Pcost(i))), g.Pcost(i))) Do(() => g.PlatUp(ii));
                    if (g.lv[i] < 8) { if (BuyBtn(Localization.TranslateLegacy("Yükselt: " + Game.Fmt(Game.Upc(g.lv[i]))), Game.Upc(g.lv[i]))) Do(() => g.Upgrade(ii)); } else GUILayout.Label(Localization.TranslateLegacy("Maks"), sSmall);
                    GUILayout.EndHorizontal();
                }
                else
                {
                    GUILayout.Label(Localization.TranslateLegacy(d.n + (d.h ? " ★ Hub" : "")), sBold); GUILayout.Label(Localization.TranslateLegacy("Kilitli · bağlanabilir"), sSmall);
                    if (BuyBtn(Localization.TranslateLegacy(Game.Fmt(g.cost[i])), g.cost[i])) Do(() => g.Unlock(ii));
                }
                GUILayout.EndVertical();
            }
        }

        // ---- Sekme: Raylar ----
        void TabRails()
        {
            var U = UnlockedSorted(); int k = g.bt;
            GUILayout.Label(Localization.TranslateLegacy("Yeni ray döşe (haritada “Ray çiz” ile de yapabilirsin)"), sSmall);
            if (!dm) GUILayout.Label(Localization.TranslateLegacy("Hat türü ve renk seçenekleri için haritanın üstündeki “Ray çiz” modunu aç. Mod kapalıyken hat normal türde döşenir."), sSmall);
            if (U.Count > 0)
            {
                if (!U.Contains(g.RB.a)) g.RB.a = U[0]; if (!U.Contains(g.RB.b)) g.RB.b = U[U.Count - 1];
                CitySel(Localization.TranslateLegacy("Nereden"), g.RB.a, U, v => g.RB.a = v); CitySel(Localization.TranslateLegacy("Nereye"), g.RB.b, U, v => g.RB.b = v);
                int kk = dm ? k : 0; List<int> lst;
                bool exists = g.eidT[g.RB.a].TryGetValue(g.RB.b, out lst) && lst.Any(i => g.E[i].kl == kk);
                bool ok = g.RB.a != g.RB.b && !exists; double c = g.Rcost(g.RB.a, g.RB.b, kk);
                var cp = g.RB.a != g.RB.b ? g.PathF(g.RB.a, g.RB.b, new[] { 0, 2, 3 }[kk]) : null;
                string txt = ok ? (cp != null ? "Yine de doğrudan bağla · " : "Bağla · ") + Game.Fmt(c) + " · " + Game.FmtDur(g.Bdur(g.RB.a, g.RB.b, kk)) : (g.RB.a == g.RB.b ? "Aynı şehir seçildi" : "Bu iki şehir arasında zaten " + Game.BTN[kk] + " var");
                if (BuyBtn(Localization.TranslateLegacy(txt), c, !ok)) { int a = g.RB.a, b = g.RB.b; int sv = g.bt; Do(() => { g.bt = kk; g.Build(a, b); g.bt = sv; }); }
            }
            GUILayout.Space(6);
            GUILayout.Label(Localization.TranslateLegacy("Normal hatta buharlı ve dizel çalışır. Elektrikli tren için hat elektrifiye edilmeli. Hızlı tren ve maglev kendi özel hatlarını ister."), sSmall);
            var order = Enumerable.Range(0, g.E.Count).OrderByDescending(i => g.E[i].km).ToList();
            foreach (int i in order)
            {
                var e = g.E[i]; int ii = i; double ec = Game.Nice(e.km * .5);
                GUILayout.BeginVertical(g.selE == i ? sBox : sItem);
                GUILayout.BeginHorizontal(); Swatch(KCol(e));
                if (GUILayout.Button(g.Rn(i), sBold)) Do(() => { g.selE = ii; g.selT = -1; });
                GUILayout.EndHorizontal();
                GUILayout.Label(Localization.TranslateLegacy(e.km + " km · " + new[] { "Normal hat", "Hızlı tren hattı", "Maglev hattı" }[e.kl] + (e.done ? "" : " · 🚧 inşaatta")), sSmall);
                GUILayout.BeginHorizontal();
                if (!e.done) GUILayout.Label(Localization.TranslateLegacy(g.BpText(e)), sSmall);
                else if (e.kl == 0)
                {
                    if (e.el) GUILayout.Label(Localization.TranslateLegacy("Elektrikli ⚡"), sSmall);
                    else if (e.HasEE) GUILayout.Label(Localization.TranslateLegacy("Elektrifikasyon ⚡ " + g.EpText(e)), sSmall);
                    else if (BuyBtn(Localization.TranslateLegacy("Elektrifikasyon: " + Game.Fmt(ec)), ec)) Do(() => g.Elec(ii));
                }
                if (Btn(Localization.TranslateLegacy(g.cfm == "e" + i ? "Emin misin?" : "Sil"), sDanger)) Do(() => g.DelE(ii));
                GUILayout.EndHorizontal();
                if (g.selE == i && e.kl == 0)
                {
                    GUILayout.BeginHorizontal(); GUILayout.Label(Localization.TranslateLegacy("Renk:"), sSmall);
                    for (int q = 0; q < Game.RCc.Length; q++) { int qq = q; var col = Game.RCc[q] == null ? Color.gray : C(Game.RCc[q]); if (GUILayout.Button(new GUIContent(" ", Game.RCn[q]), Mk(col, col, 12, FontStyle.Normal, TextAnchor.MiddleCenter, 2), GUILayout.Width(22))) Do(() => { g.E[ii].col = Game.RCc[qq]; g.Struct(); }); }
                    GUILayout.EndHorizontal();
                }
                GUILayout.EndVertical();
            }
        }

        bool IsActiveCountryRoute(List<int> route)
        {
            return route != null && route.Count > 0 && route.All(city =>
                city >= 0 && city < g.D.Count &&
                (string.IsNullOrEmpty(g.D[city].countryId) ||
                 string.Equals(g.D[city].countryId, g.CountryId, StringComparison.OrdinalIgnoreCase)));
        }

        // ---- Sekme: Trenler ----
        void TabTrains()
        {
            var U = UnlockedSorted(); var F = g.F;
            if (U.Count == 0) return;

            // Passenger endpoints are intentionally empty until the player selects them.
            // Never inject a country's first/last city as an implicit route default.
            bool validFrom = F.a >= 0 && F.a < g.D.Count &&
                (string.IsNullOrEmpty(g.D[F.a].countryId) || string.Equals(g.D[F.a].countryId, g.CountryId, StringComparison.OrdinalIgnoreCase));
            bool validTo = F.b >= 0 && F.b < g.D.Count &&
                (string.IsNullOrEmpty(g.D[F.b].countryId) || string.Equals(g.D[F.b].countryId, g.CountryId, StringComparison.OrdinalIgnoreCase));
            if (!validFrom) F.a = -1;
            if (!validTo) F.b = -1;

            var ed = F.edit >= 0 && F.edit < g.trains.Count && IsActiveCountryRoute(g.trains[F.edit].P)
                ? g.trains[F.edit] : null;
            if (F.edit >= 0 && ed == null) F.edit = -1;
            if (ed != null) GUILayout.Label(Localization.TranslateLegacy("Düzenleniyor: " + ed.name), sBold);
            CitySel(Localization.TranslateLegacy("Nereden"), F.a, U, v => { F.a = v; F.on = null; }); CitySel(Localization.TranslateLegacy("Nereye"), F.b, U, v => { F.b = v; F.on = null; });
            int rq = Game.RQT[F.ty];
            bool endpointsSelected = validFrom && validTo;
            var P = endpointsSelected ? g.PathF(F.a, F.b, rq, g.CountryId) : null;
            var Pa = endpointsSelected ? (P ?? g.PathF(F.a, F.b, -1, g.CountryId)) : null;
            if (F.on == null && P != null) { F.on = new HashSet<int>(); foreach (int c in P) if (g.D[c].h) F.on.Add(c); }
            if (!endpointsSelected)
                GUILayout.Label(Localization.TranslateLegacy("Önce kalkış ve varış şehirlerini seç."), sSmall);
            else if (P != null)
            {
                double km = g.RouteDistances(P, rq).Last();
                GUILayout.Label(Localization.TranslateLegacy("GÜZERGÂH DURAKLARI  ·  " + Math.Round(km) + " km"), sBold);
                GUILayout.Label(Localization.TranslateLegacy("Ara durak eklemek veya çıkarmak için şehir satırına tıkla."), sSmall);
                for (int i = 0; i < P.Count; i++)
                {
                    int c = P[i];
                    if (i > 0 && i < P.Count - 1)
                    {
                        bool on = F.on != null && F.on.Contains(c);
                        if (StopToggle(on, c) && F.on != null)
                        {
                            if (on) F.on.Remove(c); else F.on.Add(c);
                        }
                    }
                    else GUILayout.Label(Localization.TranslateLegacy((i == 0 ? "●  KALKIŞ  ·  " : "◆  VARIŞ  ·  ") + g.D[c].n), sBold);
                }
            }
            else GUILayout.Label(Localization.TranslateLegacy(Pa != null ? "Bu tren tipi için " + Game.RQN[rq] + " gerekli (Raylar sekmesinden inşa et / elektrifiye et)." : "Bu iki şehir arasında açık bir hat yok."), sSmall);
            SchedEditor(F.sched, g.AddTime, x => F.sched.Remove(x), Localization.TranslateLegacy("(boş: her 2 saatte bir, 06:00–22:00 arası kalkar)" + (F.ty >= 3 ? " · hızlı tren ve maglev 00:00–06:00 arası çalışmaz" : "")));
            F.name = TrainNameField("railine-passenger-train-name", F.name, 24);
            IntSel(Localization.TranslateLegacy("Tren tipi"), F.ty, 0, Game.TT.Length - 1, t => Game.TT[t].n + " · " + Game.TT[t].cap + " yolcu · " + Game.TT[t].sp + " km/sa · " + Game.Fmt(g.PriceJs(t)) + (Game.RQT[t] > 0 ? " · " + Game.RQN[Game.RQT[t]] : ""), v => F.ty = v, true,
                t => g.IsPassengerTierAvailable(t),
                t => Localization.Format("game.tier_required_short", Game.TT[g.NextRequiredPassengerTier(t)].n));
            double p = g.PriceJs(F.ty), dif = ed != null && F.ty != ed.ty ? p - Game.Nice(Game.TT[ed.ty].cost / 2) : 0;
            if (ed != null)
            {
                if (BuyBtn(Localization.TranslateLegacy(dif != 0 ? "Kaydet · " + (dif > 0 ? Game.Fmt(dif) : "iade " + Game.Fmt(-dif)) : "Değişiklikleri kaydet"), Math.Max(0, dif), P == null)) Do(() => g.SaveT());
                if (Btn(Localization.TranslateLegacy("Vazgeç"), sGhost)) Do(() => { F.edit = -1; F.name = ""; F.on = null; });
            }
            else if (BuyBtn(Localization.TranslateLegacy(P != null ? "Hattı kur · " + Game.Fmt(p) : (Pa != null ? Game.RQN[rq] + " gerekli · Raylar sekmesi" : "Hat yok")), p, P == null)) Do(() => g.Buy());
            var localPassengerTrains = g.trains.Select((train, index) => new { train, index })
                .Where(x => x.train.kind == 'p' && IsActiveCountryRoute(x.train.P)).ToList();
            GUILayout.Label(Localization.TranslateLegacy("Trenlerim (" + localPassengerTrains.Count + ")"), sBold);
            foreach (var entry in localPassengerTrains)
            {
                var t = entry.train; int tti = entry.index;
                GUILayout.BeginVertical(g.selT == tti ? sBox : sItem);
                GUILayout.BeginHorizontal(); Swatch(C(Game.TT[t.ty].col));
                if (GUILayout.Button(t.name, sBold)) Do(() => { g.selT = tti; g.selE = -1; }); GUILayout.EndHorizontal();
                GUILayout.Label(Localization.TranslateLegacy(Game.TT[t.ty].n + " · " + g.D[t.P[0]].n + " – " + g.D[t.P[t.P.Count - 1]].n + " · " + t.st.Count(b => b) + " durak" + (t.sched.Count > 0 ? " · ⏰ " + string.Join(", ", t.sched.Select(Game.FmtT)) : "") + (t.age > 8 ? " · kâr " + Game.Fmt(t.rev - t.cost) : "")), sSmall);
                GUILayout.BeginHorizontal();
                if (Btn(Localization.TranslateLegacy("Düzenle"), sGhost)) Do(() => g.EditT(tti));
                if (Btn(Localization.TranslateLegacy(g.cfm == "t" + tti ? "Emin misin?" : "Sil"), sDanger)) Do(() => g.DelT(tti));
                GUILayout.EndHorizontal(); GUILayout.EndVertical();
            }
        }

        // ---- Sekme: Turistik ----
        void TabTour()
        {
            var U = UnlockedSorted(); var TF = g.TF; if (U.Count == 0) return;
            if (!U.Contains(TF.a)) TF.a = U[0]; if (!U.Contains(TF.b)) TF.b = U[U.Count - 1];
            var P = g.PathF(TF.a, TF.b, TF.ty == 2 ? 1 : 0);
            if (TF.on == null && P != null) { TF.on = new HashSet<int>(); foreach (int c in P) if (g.D[c].h) TF.on.Add(c); }
            var x = g.TXNow(); var sp = Game.TSpec(TF.ty, x); double km = P != null ? g.TKm(P) : 0, pr = Game.TCost(km, TF.ty, x);
            var ed = TF.edit >= 0 && TF.edit < g.trains.Count ? g.trains[TF.edit] : null; double dif = ed != null ? pr - ed.price : 0;
            GUILayout.BeginVertical(sItem);
            GUILayout.Label(Localization.TranslateLegacy(ed == null ? "YENİ TURİSTİK HAT OLUŞTUR" : "TURİSTİK HATTI DÜZENLE"), sBold);
            GUILayout.Label(Localization.TranslateLegacy("Önce lokomotifi ve vagon düzenini seç; sonra kalkış/varış şehirlerini, ara durakları ve sefer saatlerini ayarla. Turistik trenler normal veya elektrikli hatta çalışır; hızlı tren ve Maglev hattını kullanamaz. Yaz aylarında turist talebi artar. Toplam turist: " + Math.Round(g.tourists)), sSmall);
            if (ed != null) GUILayout.Label(Localization.TranslateLegacy("Düzenleniyor: " + ed.name), sBold);
            IntSel(Localization.TranslateLegacy("Hazır şablon (isteğe bağlı)"), TF.tpl, -1, g.TouristRoutes.Length - 1, v => v < 0 ? "— Özel hat —" : g.TouristRoutes[v].n, v => g.TfSet("tpl", v));
            if (TF.tpl >= 0) { var miss = g.TouristRoutes[TF.tpl].stops.Select(g.Ix).Where(i => g.lv[i] == 0).Select(i => g.D[i].n).ToList(); if (miss.Count > 0) GUILayout.Label(Localization.TranslateLegacy("Şablondaki açılmamış şehirler: " + string.Join(", ", miss)), sSmall); }
            string[] rqs = { "normal veya elektrikli hat", "normal veya elektrikli hat", "yalnızca elektrifikasyonlu hat" };
            IntSel(Localization.TranslateLegacy("Tren tipi (lokomotif)"), TF.ty, 0, 2, t => Game.TLOCO[t].n + " · " + Game.TLOCO[t].sp + " km/sa · " + rqs[t], v => g.TfSet("ty", v));
            IntSel(Localization.TranslateLegacy("Vagon düzeni"), TF.cfg, 0, 2, c => Game.TCFG[c].n + " (" + (Game.TCFG[c].S + Game.TCFG[c].Z) + " yolcu)", v => g.TfSet("cfg", v));
            if (FormOptionToggle(TF.exK != 0, "+1 koltuklu vagon", "+30 yolcu")) TF.exK = TF.exK != 0 ? 0 : 1;
            if (FormOptionToggle(TF.exY != 0, "+1 yataklı vagon", "+20 yolcu")) TF.exY = TF.exY != 0 ? 0 : 1;
            GUILayout.Label(Localization.TranslateLegacy("Toplam kapasite: " + sp.cap + " yolcu (" + sp.S + " koltuklu · " + sp.Z + " yataklı) · " + sp.sp + " km/sa"), sSmall);
            CitySel(Localization.TranslateLegacy("Nereden"), TF.a, U, v => g.TfSet("a", v)); CitySel(Localization.TranslateLegacy("Nereye"), TF.b, U, v => g.TfSet("b", v));
            if (P != null)
            {
                GUILayout.Label(Localization.TranslateLegacy("GÜZERGÂH DURAKLARI  ·  " + Math.Round(km) + " km"), sBold);
                GUILayout.Label(Localization.TranslateLegacy("Ara durak eklemek veya çıkarmak için şehir satırına tıkla."), sSmall);
                for (int i = 0; i < P.Count; i++)
                {
                    int c = P[i];
                    if (i > 0 && i < P.Count - 1)
                    {
                        bool on = TF.on != null && TF.on.Contains(c);
                        if (StopToggle(on, c) && TF.on != null)
                        {
                            if (on) TF.on.Remove(c); else TF.on.Add(c);
                        }
                    }
                    else GUILayout.Label(Localization.TranslateLegacy((i == 0 ? "●  KALKIŞ  ·  " : "◆  VARIŞ  ·  ") + g.D[c].n), sBold);
                }
            }
            else GUILayout.Label(Localization.TranslateLegacy("Bu tren tipi için " + (TF.ty == 2 ? "elektrifikasyonlu" : "normal veya elektrikli") + " hatta bu iki şehir arasında yol yok (hat tamamlanmış olmalı)."), sSmall);
            SchedEditor(TF.sched, g.TAddTime, v => TF.sched.Remove(v), Localization.TranslateLegacy("(boş: 06:00–24:00 arası turist birikince kalkar)"));
            TF.name = TrainNameField("railine-tourist-train-name", TF.name, 28);
            if (ed != null)
            {
                if (BuyBtn(Localization.TranslateLegacy("Değişiklikleri kaydet" + (dif != 0 ? (dif > 0 ? " · " + Game.Fmt(dif) : " · iade " + Game.Fmt(-dif)) : "")), Math.Max(0, dif), P == null)) Do(() => g.TSave());
                if (Btn(Localization.TranslateLegacy("Vazgeç"), sGhost)) Do(() => { TF.edit = -1; TF.name = ""; TF.on = null; TF.sched = new List<int>(); });
            }
            else if (BuyBtn(Localization.TranslateLegacy("Yeni turistik hattı oluştur · " + Game.Fmt(pr)), pr, P == null)) Do(() => g.TCreate());
            GUILayout.EndVertical();

            var tl = g.trains.Select((t, i) => new { t, i }).Where(q => q.t.kind == 't').ToList();
            GUILayout.Space(10);
            GUILayout.BeginVertical(sItem);
            if (Btn(Localization.TranslateLegacy("MEVCUT HATLAR  (" + tl.Count + ")   " + (touristExistingExpanded ? "▾" : "▸")),
                touristExistingExpanded ? sSectionDropOn : sSectionDrop, true, GUILayout.Height(40)))
                Do(() => touristExistingExpanded = !touristExistingExpanded);

            if (touristExistingExpanded)
            {
                if (tl.Count == 0) GUILayout.Label(Localization.TranslateLegacy("Henüz turistik hat oluşturmadın. Yeni turistik hat oluşturma formunu yukarıdan doldur."), sSmall);
                foreach (var q in tl)
                {
                    var t = q.t; int ti = q.i;
                    GUILayout.BeginVertical(g.selT == ti ? sBox : sItem);
                    GUILayout.BeginHorizontal(); Swatch(C(t.spec.col)); if (GUILayout.Button(t.name, sBold)) Do(() => { g.selT = ti; g.selE = -1; }); GUILayout.EndHorizontal();
                    GUILayout.Label(Localization.TranslateLegacy(t.spec.n + " · " + Game.TCFG[t.x.cfg].n + (t.x.exK != 0 ? " +koltuklu" : "") + (t.x.exY != 0 ? " +yataklı" : "") + " · " + g.D[t.P[0]].n + " → " + g.D[t.P[t.P.Count - 1]].n + " · " + t.st.Count(b => b) + " durak" + (t.sched.Count > 0 ? " · ⏰ " + string.Join(", ", t.sched.Select(Game.FmtT)) : "")), sSmall);
                    GUILayout.Label(Localization.TranslateLegacy("Seferde · " + t.spec.cap + " yolcu · gelir " + Game.Fmt(t.rev) + " · gider " + Game.Fmt(t.cost) + " · bekleyen turist " + Math.Floor(t.ts[0]) + " / " + Math.Floor(t.ts[1])), sSmall);
                    GUILayout.BeginHorizontal();
                    if (Btn(Localization.TranslateLegacy("Düzenle"), sGhost)) Do(() => g.TEdit(ti));
                    if (Btn(Localization.TranslateLegacy(g.cfm == "k" + ti ? "Emin misin?" : "Kaldır"), sDanger)) Do(() => g.TourDel(ti));
                    GUILayout.EndHorizontal(); GUILayout.EndVertical();
                }
            }
            GUILayout.EndVertical();
        }

        // ---- Sekme: Yük ----
        void TabFreight()
        {
            var FF = g.FF; var U = UnlockedSorted(); if (U.Count == 0) return;
            var fr = g.trains.Select((t, i) => new { t, i }).Where(q => q.t.kind == 'f').ToList();
            var idle = fr.Where(q => q.t.state == TState.Idle && q.t.broken <= g.Gm()).ToList();
            // Otomatik seçim yapma: oyuncu hangi yük trenini göndereceğini açıkça belirlesin.
            if (!idle.Any(q => q.i == FF.tr)) FF.tr = -1;
            var sel2 = g.REQ.FirstOrDefault(r => r.id == FF.req);
            var prods = sel2 != null ? g.CGfi[sel2.ci].Where(i => g.lv[i] > 0 && i != sel2.to && g.ND[i][sel2.to] < 1e8).ToList() : new List<int>();
            if (sel2 != null && !prods.Contains(FF.orig)) FF.orig = prods.Count > 0 ? prods[0] : -1;
            if (!U.Contains(FF.home)) FF.home = U[0];
            GUILayout.Label(Localization.TranslateLegacy("Yük trenleri 00:00–06:00 arasında kalkar. Boşta bir tren, üretici şehir ve sözleşme seçerek gönder. Taşınan yük: " + Math.Round(g.ftons) + " t"), sSmall);
            GUILayout.Label(Localization.TranslateLegacy("Standart: 3 gün · Acil: 1 gün ve zamanında +%90 · Uzun mesafe: 5 gün ve zamanında +%75. Geciken özel sözleşmelerin ödülü azalır."), sSmall);
            if (g.REQ.Count == 0) GUILayout.Label(Localization.TranslateLegacy("Şu an yük talebi yok. Üretici şehirleri ağa bağladıkça yeni talepler oluşur."), sSmall);
            foreach (var r in g.REQ)
            {
                int rid = r.id;
                var cg = g.CG[r.ci];
                bool selectedContract = FF.req == rid;
                string contractName = r.tier == 1 ? "⚡ ACİL" : r.tier == 2 ? "↗ UZUN MESAFE" : "STANDART";
                string routeName = cg.n + "  ·  " + r.tons + " t  →  " + g.D[r.to].n + (g.PORT.Contains(r.to) ? "  ⚓" : "");
                string deadline = r.tier == 1 ? "1 gün içinde teslim  ·  zamanında +%90"
                                : r.tier == 2 ? "5 gün içinde teslim  ·  zamanında +%75"
                                : "3 gün içinde teslim  ·  zamanında +%40";
                string remaining = Localization.TranslateLegacy("Kalan süre: ") + Math.Max(0, (r.exp - g.Gm()) / 1440).ToString("0.0") + (Localization.CurrentLanguage == "en" ? " days" : " gün");

                // Başlığın tamamı buton alanıdır; yalnızca yazıya değil kartın her yerine tıklanabilir.
                Rect contractRect = GUILayoutUtility.GetRect(1f, 78f,
                    GUILayout.MinWidth(0f), GUILayout.ExpandWidth(true),
                    GUILayout.MaxWidth(Mathf.Max(140f, panelR.width - 24f)));
                if (GUI.Button(contractRect, GUIContent.none,
                    selectedContract ? sContractButtonOn : sContractButton))
                    Do(() => FF.req = rid);

                Color stripe = r.tier == 1 ? C("#e5ad36")
                             : r.tier == 2 ? C("#9b8be8")
                             : C("#4388d8");
                GUI.color = stripe;
                GUI.DrawTexture(new Rect(contractRect.x + 5f, contractRect.y + 9f, 4f, contractRect.height - 18f), Texture2D.whiteTexture);
                GUI.color = Color.white;

                GUI.Label(new Rect(contractRect.x + 16f, contractRect.y + 7f,
                    contractRect.width - 116f, 20f), Localization.TranslateLegacy(contractName), sContractMeta);
                if (selectedContract)
                    GUI.Label(new Rect(contractRect.xMax - 98f, contractRect.y + 5f, 88f, 23f),
                        Localization.TranslateLegacy("✓ SEÇİLDİ"), sFreightBadgeSelected);

                GUI.Label(new Rect(contractRect.x + 16f, contractRect.y + 28f,
                    contractRect.width - 28f, 22f), Localization.TranslateLegacy(routeName), sContractTitle);
                GUI.Label(new Rect(contractRect.x + 16f, contractRect.y + 51f,
                    contractRect.width - 28f, 18f), Localization.TranslateLegacy(deadline + "  ·  " + remaining), sContractMeta);
            }
            GUILayout.Space(8);
            GUILayout.Label(Localization.TranslateLegacy("YÜK TRENİ SEÇİMİ"), sBold);
            GUILayout.Label(Localization.TranslateLegacy("Gönderim için boşta olan trenlerden birini seç. Seçimin mavi kart ve ✓ işaretiyle gösterilir."), sSmall);
            if (fr.Count == 0)
            {
                GUILayout.BeginVertical(sFreightCard);
                GUILayout.Label(Localization.TranslateLegacy("Henüz yük trenin yok."), sBold);
                GUILayout.Label(Localization.TranslateLegacy("Aşağıdaki satın alma bölümünden ilk yük trenini alabilirsin."), sSmall);
                GUILayout.EndVertical();
            }
            else
            {
                GUILayout.BeginHorizontal();
                GUILayout.Label(Localization.TranslateLegacy("Filodaki yük treni: " + fr.Count), sSmall);
                GUILayout.FlexibleSpace();
                GUILayout.Label(Localization.TranslateLegacy("Boşta: " + idle.Count), sSmall);
                GUILayout.EndHorizontal();

                foreach (var q in fr)
                {
                    var train = q.t;
                    int trainIndex = q.i;
                    bool broken = train.broken > g.Gm();
                    bool available = train.state == TState.Idle && !broken;
                    bool selected = FF.tr == trainIndex && available;
                    string status = selected ? "✓ SEÇİLDİ"
                                  : broken ? "ARIZALI"
                                  : train.state == TState.Idle ? "BOŞTA"
                                  : train.state == TState.Queue ? "PERONDA"
                                  : train.hold ? "KALKIŞ BEKLİYOR"
                                  : "SEFERDE";
                    GUIStyle badge = selected ? sFreightBadgeSelected
                                    : available ? sFreightBadgeIdle
                                    : sFreightBadgeBusy;

                    GUILayout.BeginVertical(selected ? sFreightCardOn : sFreightCard);
                    GUILayout.BeginHorizontal();
                    Swatch(C(Game.FR[train.ty].col), 18f);
                    GUILayout.BeginVertical();
                    GUILayout.Label(Localization.TranslateLegacy(train.name), sBold);
                    string location = train.P.Count > 0 ? g.D[train.P[0]].n : "Konum bilinmiyor";
                    string detail = Game.FR[train.ty].n + " · " + Game.FR[train.ty].cap + " t · " + location;
                    if (train.state != TState.Idle && train.P.Count > 1)
                        detail += " → " + g.D[train.P[train.P.Count - 1]].n;
                    GUILayout.Label(Localization.TranslateLegacy(detail), sSmall);
                    GUILayout.EndVertical();
                    GUILayout.FlexibleSpace();
                    GUILayout.Label(Localization.TranslateLegacy(status), badge, GUILayout.MinWidth(74f));
                    GUILayout.EndHorizontal();

                    if (available)
                    {
                        string buttonText = selected ? "✓  BU TREN SEÇİLDİ" : "＋  BU TRENİ SEÇ";
                        if (Btn(Localization.TranslateLegacy(buttonText), selected ? sFreightPickOn : sFreightPick,
                            true, GUILayout.ExpandWidth(true), GUILayout.Height(34f)))
                            Do(() => FF.tr = trainIndex);
                    }
                    else
                    {
                        string reason = broken ? "Tamir edilene kadar gönderilemez."
                                      : train.state == TState.Queue ? "Peron kuyruğunda; seferini tamamlaması gerekiyor."
                                      : train.hold ? "Planlanan kalkış saatini bekliyor."
                                      : "Bu tren şu anda yük taşıyor.";
                        GUILayout.Label(Localization.TranslateLegacy(reason), sSmall);
                    }
                    GUILayout.EndVertical();
                }
            }

            if (sel2 != null)
            {
                Func<int, int> st = o => (int)Math.Floor(g.stk[o][sel2.ci]);
                var t0 = FF.tr >= 0 && FF.tr < g.trains.Count &&
                         g.trains[FF.tr].kind == 'f' && g.trains[FF.tr].state == TState.Idle &&
                         g.trains[FF.tr].broken <= g.Gm() ? g.trains[FF.tr] : null;
                double ld = FF.orig >= 0 && t0 != null ? Math.Min(Game.FR[t0.ty].cap, Math.Min(st(FF.orig), sel2.tons)) : 0;
                double baseEstimate = FF.orig >= 0 && t0 != null ? Game.Nice(Math.Max(1, ld * g.ND[FF.orig][sel2.to] * g.CG[sel2.ci].rate * Game.FM)) : 0;
                double est = Game.Nice(baseEstimate * (sel2.tier == 1 ? 1.90 : sel2.tier == 2 ? 1.75 : 1.40));
                if (prods.Count > 0) CitySel(Localization.TranslateLegacy("Çıkış şehri"), FF.orig, prods, v => FF.orig = v);
                else GUILayout.Label(Localization.TranslateLegacy("Bağlı üretici şehir yok; bu sözleşmeye çıkış noktası bulunamadı."), sSmall);

                if (t0 != null)
                {
                    GUILayout.Label(Localization.TranslateLegacy("SEÇİLİ TREN  ·  " + t0.name), sBold);
                    GUILayout.Label(Localization.TranslateLegacy(Game.FR[t0.ty].n + " · Kapasite " + Game.FR[t0.ty].cap + " ton · Yük " + ld + " ton"), sSmall);
                }
                else if (idle.Count > 0)
                    GUILayout.Label(Localization.TranslateLegacy("Gönderimden önce yukarıdaki kartlardan bir yük treni seç."), sSmall);
                else if (fr.Count > 0)
                    GUILayout.Label(Localization.TranslateLegacy("Şu anda boşta yük treni yok. Seferdeki trenlerden biri boşaldığında seçebilirsin."), sSmall);
                else
                    GUILayout.Label(Localization.TranslateLegacy("Gönderim yapabilmek için önce yük treni satın almalısın."), sSmall);

                string dispatchText = t0 == null ? "Önce yük treni seç"
                                    : FF.orig < 0 ? "Çıkış şehri seç"
                                    : ld <= 0 ? "Yeterli yük stoku yok"
                                    : "Gönder  ·  " + ld + " t  ·  zamanında " + Game.Fmt(est);
                bool canDispatch = t0 != null && FF.orig >= 0 && ld > 0;
                if (Btn(Localization.TranslateLegacy(dispatchText), canDispatch ? sBtn : sGhost, canDispatch,
                    GUILayout.ExpandWidth(true), GUILayout.Height(40f)))
                    Do(() => g.Dispatch());
            }
            GUILayout.Space(8); GUILayout.Label(Localization.TranslateLegacy("Yük treni satın al"), sBold);
            CitySel(Localization.TranslateLegacy("Üs şehri"), FF.home, U, v => FF.home = v);
            IntSel(Localization.TranslateLegacy("Tür"), FF.ty, 0, Game.FR.Length - 1,
                i => Game.FR[i].n + " · " + Game.FR[i].cap + " t · " + Game.FR[i].sp + " km/sa · " + Game.Fmt(g.FPrice(i)),
                v => FF.ty = v);
            GUILayout.Label(Localization.TranslateLegacy(FF.ty == 1 ? "Yalnızca elektrifikasyonlu hatlarda çalışır." : "Normal veya elektrikli hatlarda çalışır."), sSmall);
            FF.name = TrainNameField("railine-freight-train-name", FF.name, 24);
            if (BuyBtn(Localization.TranslateLegacy("Yük treni al · " + Game.Fmt(g.FPrice(FF.ty))), g.FPrice(FF.ty), false,
                GUILayout.MinWidth(0f), GUILayout.ExpandWidth(true),
                GUILayout.MaxWidth(Mathf.Max(140f, panelR.width - 24f)), GUILayout.Height(40f)))
                Do(() => g.FBuy());
            GUILayout.Label(Localization.TranslateLegacy("Yük trenlerim (" + fr.Count + ")"), sBold);
            foreach (var q in fr)
            {
                var t = q.t; int ti = q.i;
                bool broken = t.broken > g.Gm();
                bool available = t.state == TState.Idle && !broken;
                GUILayout.BeginVertical(sFreightCard);
                GUILayout.BeginHorizontal();
                Swatch(C(Game.FR[t.ty].col));
                GUILayout.Label(Localization.TranslateLegacy(t.name), sBold);
                GUILayout.FlexibleSpace();
                GUILayout.Label(Localization.TranslateLegacy(broken ? "ARIZALI" : available ? "BOŞTA" : t.hold ? "BEKLİYOR" : "SEFERDE"),
                    broken || !available ? sFreightBadgeBusy : sFreightBadgeIdle, GUILayout.MinWidth(72f));
                GUILayout.EndHorizontal();
                GUILayout.Label(Localization.TranslateLegacy(Game.FR[t.ty].n + " · " + Game.FR[t.ty].cap + " t"), sSmall);
                if (Btn(Localization.TranslateLegacy(g.cfm == "f" + ti ? "Emin misin? · Sil" : "Yük trenini kaldır · " + Game.Fmt(Game.Nice(Game.FR[t.ty].cost / 2))), sDanger))
                    Do(() => g.FDel(ti));
                GUILayout.EndVertical();
            }
        }

        // ---- Sekme: Olay Merkezi ----
        void TabEvents()
        {
            GUILayout.Label(Localization.TranslateLegacy("Ağını etkileyen olayları buradan takip et. Olumsuz olaylarda bakım veya operasyon ekibi göndererek kesintiyi hemen kaldırabilirsin."), sSmall);
            if (g.EV.Count == 0)
            {
                GUILayout.BeginVertical(sItem);
                GUILayout.Label(Localization.TranslateLegacy("Şu anda aktif olay yok."), sBold);
                GUILayout.Label(Localization.TranslateLegacy("Yeni bir olay oluştuğunda burada müdahale seçenekleriyle görünecek."), sSmall);
                GUILayout.EndVertical();
                return;
            }

            foreach (var ev in g.EV.OrderBy(e => e.until).ToList())
            {
                double cost = g.EventActionCost(ev);
                bool actionable = cost > 0;
                GUILayout.BeginVertical(sItem);
                GUILayout.Label(Localization.TranslateLegacy(ev.msg), sBold);
                GUILayout.Label(Localization.TranslateLegacy("Kalan süre: " + Game.FmtDur(ev.until - g.Gm())), sSmall);
                if (actionable)
                {
                    string action = ev.t == "ariza" ? "Teknik ekip gönder"
                                  : ev.t == "heyelan" ? "Hat temizleme ekibi gönder"
                                  : ev.t == "sinyal" ? "Sinyal bakım ekibi gönder"
                                  : ev.t == "elektrik" ? "Jeneratör / enerji ekibi gönder"
                                  : ev.t == "grev" ? "Uzlaşma sağla"
                                  : ev.t == "kar" ? "Kar temizleme ekibi gönder"
                                  : "Acil müdahale ekibi gönder";
                    if (BuyBtn(Localization.TranslateLegacy(action + " · " + Game.Fmt(cost)), cost))
                    {
                        Ev selectedEvent = ev;
                        Do(() => g.ResolveEvent(selectedEvent));
                    }
                    GUILayout.Label(Localization.TranslateLegacy("Ödeme yapıldığında bu olayın etkisi hemen kaldırılır."), sSmall);
                }
                else if (ev.t == "acilis" || ev.t == "festival" || ev.t == "bayram")
                    GUILayout.Label(Localization.TranslateLegacy("Olumlu olay · ağındaki yolcu talebini veya gelirini destekliyor."), sSmall);
                else
                    GUILayout.Label(Localization.TranslateLegacy("Bu olay için müdahale seçeneği bulunmuyor."), sSmall);
                GUILayout.EndVertical();
            }
        }

        // ---- Sekme: Talep ----
        void TabDemand()
        {
            GUILayout.Label(Localization.TranslateLegacy("Bekleyen yolcular ve gitmek istedikleri şehirler. Doğrudan hat yoksa hub’larda aktarma yaparlar."), sSmall);
            var L = Enumerable.Range(0, g.D.Count).Where(i => g.lv[i] > 0 && (g.w[i] >= 1 || g.eid[i].Count == 0)).OrderByDescending(i => g.w[i] / g.Cap(i)).ToList();
            if (L.Count == 0) GUILayout.Label(Localization.TranslateLegacy("Henüz bekleyen yolcu yok."), sSmall);
            foreach (int i in L)
            {
                float f = Mathf.Min(1, (float)(g.w[i] / g.Cap(i)));
                int q = g.trains.Count(t => t.state == TState.Queue && t.P[t.idx] == i);
                var top = Enumerable.Range(0, g.D.Count).Select(j => new { j, v = g.wq[i][j] }).Where(x => x.v >= 1).OrderByDescending(x => x.v).Take(3).Select(x => g.D[x.j].n + " " + Math.Floor(x.v));
                GUILayout.BeginVertical(sItem);
                GUILayout.Label(Localization.TranslateLegacy(g.D[i].n + (g.D[i].h ? " ★" : "")), sBold);
                GUILayout.Label(Localization.TranslateLegacy(Math.Floor(g.w[i]) + " / " + g.Cap(i) + " bekliyor · +" + g.Spawn(i).ToString("0.0") + "/sn" + (g.eid[i].Count > 0 ? "" : " · rayı yok!") + (f >= 1 ? " · DOLU" : "") + (q > 0 ? " · ⏳ " + q + " tren peron bekliyor" : "")), sSmall);
                string ts = string.Join(" · ", top); if (ts != "") GUILayout.Label(Localization.TranslateLegacy("→ " + ts), sSmall);
                Bar(f, f > .8f ? C("#e5484d") : (dark ? C("#4f74ff") : C("#2b59ff"))); GUILayout.EndVertical();
            }
        }

        // ---- Sekme: Rapor ----
        void TabReport()
        {
            DrawCompanyOverview();
            var T = g.trains.Select((t, i) => new { t, i, r = t.age > 8 ? (double?)((t.rev - t.cost) / t.age * 60) : null }).OrderByDescending(x => x.r ?? -1e18).ToList();
            var Eg = g.E.Select((e, i) => new { e, i, r = g.gT - e.t0 > 8 ? (double?)(e.rev / (g.gT - e.t0) * 60) : null }).OrderByDescending(x => x.r ?? -1e18).ToList();
            double tot = T.Sum(x => x.r ?? 0);
            Func<IEnumerable<double?>, double> av = a => { var v = a.Where(x => x != null).Select(x => x.Value).ToList(); return v.Count > 1 ? v.Average() : 0; };
            double at = av(T.Select(x => x.r)), ae = av(Eg.Select(x => x.r));
            GUILayout.Label(Localization.TranslateLegacy("Net kâr toplamı: " + Game.Fmt(tot) + "/dk · veriler bu oturuma ait. Kırmızı: zarar eden ya da ortalamanın çok altındaki hat; düzenle veya sil."), sSmall);
            GUILayout.Label(Localization.TranslateLegacy("Trenler"), sBold);
            if (T.Count == 0) GUILayout.Label(Localization.TranslateLegacy("Tren yok."), sSmall);
            foreach (var x in T)
            {
                var t = x.t; GUILayout.BeginVertical(g.selT == x.i ? sBox : sItem); int ti = x.i;
                GUILayout.BeginHorizontal(); Swatch(C(g.TY(t).col)); if (GUILayout.Button(t.name, sBold)) Do(() => { g.selT = ti; g.selE = -1; });
                bool bad = x.r != null && (x.r < 0 || x.r < at * .35); GUI.color = x.r == null ? Color.gray : bad ? C("#e5484d") : C("#c98400");
                GUILayout.Label(Localization.TranslateLegacy(x.r == null ? "…" : Game.Fmt(x.r.Value) + "/dk"), sBold, GUILayout.Width(110)); GUI.color = Color.white; GUILayout.EndHorizontal();
                GUILayout.Label(Localization.TranslateLegacy(g.TY(t).n + " · doluluk %" + (t.dep > 0 ? Math.Round(t.lsum / t.dep * 100) : 0) + " · gelir " + Game.Fmt(t.rev) + " · gider " + Game.Fmt(t.cost) + " · kâr " + Game.Fmt(t.rev - t.cost)), sSmall); GUILayout.EndVertical();
            }
            GUILayout.Label(Localization.TranslateLegacy("Raylar"), sBold);
            foreach (var x in Eg)
            {
                var e = x.e; int ei = x.i; GUILayout.BeginVertical(g.selE == x.i ? sBox : sItem);
                GUILayout.BeginHorizontal(); Swatch(C(Game.KC[e.kl])); if (GUILayout.Button(g.Rn(x.i), sBold)) Do(() => { g.selE = ei; g.selT = -1; });
                bool bad = x.r != null && (x.r < 0 || x.r < ae * .35); GUI.color = x.r == null ? Color.gray : bad ? C("#e5484d") : C("#c98400");
                GUILayout.Label(Localization.TranslateLegacy(x.r == null ? "…" : Game.Fmt(x.r.Value) + "/dk"), sBold, GUILayout.Width(110)); GUI.color = Color.white; GUILayout.EndHorizontal();
                GUILayout.Label(Localization.TranslateLegacy(e.km + " km · " + Game.KN[e.kl] + " · toplam " + Game.Fmt(e.rev)), sSmall); GUILayout.EndVertical();
            }
        }

        // ---- Sekme: Başarımlar ----
        void TabAch()
        {
            DrawCompanyOverview();
            int done = g.AC.Count(a => g.AU.Contains(a.id));
            GUILayout.Label(Localization.TranslateLegacy("Başarımlar: " + done + " / " + g.AC.Count + " · görev tamamlama: " + g.ST.qdone + " · Başarım ve görevler tamamlanınca ödül otomatik verilir."), sBold);
            Bar((float)done / g.AC.Count, dark ? C("#4f74ff") : C("#2b59ff"));
            GUILayout.Label(Localization.TranslateLegacy("Günlük görevler (her biri 3 oyun günü sürer)"), sBold);
            if (g.QS.Count == 0) GUILayout.Label(Localization.TranslateLegacy("Şu an görev yok, yarın yenileri gelecek."), sSmall);
            foreach (var q in g.QS) Row("📋", g.QD[q.k].n(q.t), q.d ? "" : "Kalan süre: " + Game.FmtDur(q.u - g.Gm()), g.QV[q.k]() - q.b, q.t, q.r, q.d);
            foreach (var cat in Game.CATS)
            {
                var L = g.AC.Where(a => a.cat == cat).Select(a => { double[] v; try { v = a.fn(); } catch (Exception) { v = new double[] { 0, 1 }; } return new { a, v, ok = g.AU.Contains(a.id) }; })
                    .OrderBy(x => x.ok ? 1 : 0).ThenByDescending(x => x.v[0] / x.v[1]).ToList();
                GUILayout.Label(Localization.TranslateLegacy(cat + " · " + L.Count(x => x.ok) + " / " + L.Count), sBold);
                foreach (var x in L) Row(x.ok ? "🏆" : "🔒", x.a.n, x.a.d, x.v[0], x.v[1], x.a.r, x.ok);
            }
        }
        void Row(string ic, string n, string d, double cur, double tg, double r, bool ok)
        {
            GUILayout.BeginVertical(sItem);
            GUILayout.BeginHorizontal(); GUILayout.Label(Localization.TranslateLegacy(ic + " " + n), sBold);
            GUI.color = ok ? C("#16a34a") : C("#c98400"); GUILayout.Label(Localization.TranslateLegacy(ok ? "✓" : "+" + Game.Fmt(r)), sBold, GUILayout.Width(100)); GUI.color = Color.white; GUILayout.EndHorizontal();
            if (d != "") GUILayout.Label(Localization.TranslateLegacy(d), sSmall);
            GUILayout.Label(Localization.TranslateLegacy(ok ? "Tamamlandı" : Game.N0(Math.Min(cur, tg)) + " / " + Game.N0(tg)), sSmall);
            Bar(ok ? 1 : (float)(tg > 0 ? cur / tg : 0), ok ? C("#16a34a") : (dark ? C("#4f74ff") : C("#2b59ff")));
            GUILayout.EndVertical();
        }

        // ---- Ana menü ----
        
        bool gameStarted; bool newConfirm;
        bool choosingCountry;
        string selectedCountryId = "";
        CountryCatalogFile countryCatalog;
        Vector2 countryScroll;

        StringComparer CountryNameComparer()
        {
            string language = Localization.CurrentLanguage == "tr" ? "tr-TR" : "en";
            return StringComparer.Create(CultureInfo.GetCultureInfo(language), true);
        }

        string LocalizedCountryName(CountryDefinition country)
        {
            return country == null ? "" : Localization.TranslateLegacy(country.name ?? "");
        }

        CountryCatalogFile GetCountryCatalog()
        {
            if (countryCatalog != null) return countryCatalog;
            TextAsset asset = Resources.Load<TextAsset>("Data/Countries");
            if (asset == null) return null;
            try { countryCatalog = CountryCatalog.Load(asset); }
            catch (Exception ex) { Debug.LogError("RAILINE ülke kataloğu yüklenemedi: " + ex.Message); }
            return countryCatalog;
        }

        void DrawCountrySelection()
        {
            var catalog = GetCountryCatalog();
            float w = Mathf.Min(820f, Screen.width - 36f), h = Mathf.Min(680f, Screen.height - 36f);
            Rect panel = new Rect((Screen.width - w) * .5f, (Screen.height - h) * .5f, w, h);
            GUI.Box(new Rect(panel.x + 6f, panel.y + 10f, panel.width - 12f, panel.height), GUIContent.none,
                CardS(new Color(0f, 0f, 0f, .32f), Color.clear, 20, 0, 0f));
            GUI.Box(panel, GUIContent.none, CardS(C("#0b1b2d"), C("#35516c"), 20, 0, 1f));

            float x = panel.x + 28f, contentW = panel.width - 56f;
            GUI.Label(new Rect(x, panel.y + 22f, contentW, 34f),
                L("menu.choose_country"), sSetTitle);
            GUI.Label(new Rect(x, panel.y + 58f, contentW, 24f),
                L("menu.country_subtitle"),
                LabelS(13, C("#b8c8d9"), FontStyle.Normal, TextAnchor.UpperLeft, false));

            Rect listRect = new Rect(x, panel.y + 94f, contentW, h - 172f);
            GUI.Box(listRect, GUIContent.none, CardS(new Color(.02f, .06f, .11f, .65f), C("#203951"), 12, 0, 1f));
            if (catalog == null || catalog.countries == null)
            {
                GUI.Label(new Rect(x + 14f, listRect.y + 16f, contentW - 28f, 30f),
                    L("menu.country_data_error"), sSmall);
            }
            else
            {
                var available = catalog.countries.Where(c => c != null && c.playable && c.selectableAtStart).OrderBy(c => LocalizedCountryName(c), CountryNameComparer()).ToArray();
                float rowH = 74f, gap = 7f;
                Rect view = new Rect(0, 0, listRect.width - 18f, available.Length * (rowH + gap));
                countryScroll = GUI.BeginScrollView(listRect, countryScroll, view);
                for (int i = 0; i < available.Length; i++)
                {
                    var country = available[i];
                    bool picked = selectedCountryId == country.id;
                    Rect r = new Rect(8f, 8f + i * (rowH + gap), view.width - 16f, rowH);
                    GUI.Box(r, GUIContent.none, CardS(picked ? C("#183b68") : new Color(1f, 1f, 1f, .035f),
                        picked ? C("#5c91ff") : new Color(1f, 1f, 1f, .10f), 10, 0, picked ? 1.4f : .7f));
                    GUI.Label(new Rect(r.x + 14f, r.y + 7f, r.width - 110f, 26f),
                        Localization.TranslateLegacy(country.name), LabelS(14, C("#f0f5fc"), FontStyle.Bold, TextAnchor.MiddleLeft, false));
                    GUI.Label(new Rect(r.x + 14f, r.y + 35f, r.width - 110f, 26f),
                        (L("menu.capital") + ": ") + country.capital,
                        LabelS(12, C("#b8c8d9"), FontStyle.Normal, TextAnchor.MiddleLeft, false));
                    string stateLabel = picked ? "✓ " + L("menu.selected") : country.id;
                    GUI.Label(new Rect(r.xMax - 104f, r.y + 20f, 92f, 30f), stateLabel,
                        LabelS(11, picked ? C("#8db5ff") : C("#b8c8d9"), FontStyle.Bold, TextAnchor.MiddleRight, false));
                    if (GUI.Button(r, GUIContent.none, GUIStyle.none)) selectedCountryId = country.id;
                }
                GUI.EndScrollView();
            }

            float by = panel.yMax - 58f, bw = (contentW - 12f) * .5f;
            if (MBtn(new Rect(x, by, bw, 40f), L("menu.back"), false))
                Do(() => { choosingCountry = false; newConfirm = false; });
            bool canStart = !string.IsNullOrEmpty(selectedCountryId) && catalog != null && CountryCatalog.Find(catalog, selectedCountryId) != null;
            if (MBtn(new Rect(x + bw + 12f, by, bw, 40f), L("menu.select_country"), true, canStart))
                Do(() =>
                {
                    PlayerPrefs.SetString("railine-selected-country-v1", selectedCountryId);
                    choosingCountry = false;
                    newConfirm = false;
                    StartNew(selectedCountryId);
                    gameStarted = true;
                });
        }
        Texture2D menuBg;
        Texture2D MenuBg()
        {
            if (menuBg != null) return menuBg;
            int n = 128; menuBg = new Texture2D(n, n, TextureFormat.RGBA32, false); menuBg.wrapMode = TextureWrapMode.Clamp; menuBg.filterMode = FilterMode.Bilinear; menuBg.hideFlags = HideFlags.HideAndDontSave;
            Color c0 = C("#203d60"), c1 = C("#101f33"), c2 = C("#08121d"); var px = new Color[n * n];
            for (int y = 0; y < n; y++) for (int x = 0; x < n; x++)
                {
                    float u = (x + .5f) / n, vc = 1f - (y + .5f) / n;
                    float d = Mathf.Sqrt(Mathf.Pow((u - .5f) / 2.06f, 2) + Mathf.Pow((vc - .2f) / .825f, 2));
                    px[y * n + x] = d < .48f ? Color.Lerp(c0, c1, d / .48f) : Color.Lerp(c1, c2, Mathf.Clamp01((d - .48f) / .52f));
                }
            menuBg.SetPixels(px); menuBg.Apply(); return menuBg;
        }
        readonly Dictionary<string, float> hov = new Dictionary<string, float>();
        // Menü düğmesi: üzerine gelince 0.15 sn'de 2px yukarı kalkar ve parlar
        bool MBtn(Rect r, string txt, bool primary, bool enabled = true)
        {
            txt = Localization.TranslateLegacy(txt);
            float a; hov.TryGetValue(txt, out a);
            bool over = enabled && r.Contains(Event.current.mousePosition);
            if (Event.current.type == EventType.Repaint) a = Mathf.MoveTowards(a, over ? 1f : 0f, Time.unscaledDeltaTime / .15f);
            hov[txt] = a; float q = Mathf.Round(a * 5f) / 5f;
            var rr = new Rect(r.x, r.y - 2f * a, r.width, r.height);
            Color fill = primary ? Color.Lerp(C("#3868ed"), C("#4777ff"), q) : Color.Lerp(new Color(1, 1, 1, .043f), new Color(1, 1, 1, .094f), q);
            Color bor = primary ? C("#6387ff") : Color.Lerp(new Color(1, 1, 1, .14f), new Color(.545f, .682f, 1f, .53f), q);
            if (primary && enabled) GUI.Box(new Rect(rr.x + 3, rr.y + 7, rr.width - 6, rr.height), GUIContent.none, CardS(new Color(.14f, .33f, .85f, .28f), Color.clear, 12, 0, 0f));
            var st = RB(fill, bor, C("#eaf1fa"), 15, FontStyle.Bold, 12, 1f, 10, 10);
            if (primary) { st.normal.textColor = Color.white; st.hover.textColor = Color.white; st.active.textColor = Color.white; }
            bool prev = GUI.enabled; GUI.enabled = prev && enabled; bool res = GUI.Button(rr, txt, st); GUI.enabled = prev;
            if (res) PlayUiSfx();
            return res;
        }
        // ---- Açılış ve ana menü görselleri ----
        void MenuStroke(Vector2 a, Vector2 b, Color color, float thickness)
        {
            Vector2 delta = b - a;
            float length = delta.magnitude;
            if (length < .5f) return;
            Matrix4x4 previous = GUI.matrix;
            GUIUtility.RotateAroundPivot(Mathf.Atan2(delta.y, delta.x) * Mathf.Rad2Deg, a);
            GUI.color = color;
            GUI.DrawTexture(new Rect(a.x, a.y - thickness * .5f, length, thickness), Texture2D.whiteTexture);
            GUI.matrix = previous;
            GUI.color = Color.white;
        }

    }
}
