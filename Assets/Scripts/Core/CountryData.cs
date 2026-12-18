// RAILINE çok ülkeli harita veri modelleri ve coğrafi projeksiyon yardımcıları.
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Railine
{
    [Serializable]
    public class CountryCatalogFile
    {
        public int schemaVersion;
        public string description;
        public CountryDefinition[] countries;
    }

    [Serializable]
    public class CountryDefinition
    {
        public string id;
        public string name;
        public string capital;
        public double capitalLongitude;
        public double capitalLatitude;
        public string[] neighbors;
        public string cityDataPath;
        public bool playable;
        public double population;
    }

    [Serializable]
    public class CountryBordersFile { public int schemaVersion; public string source; public CountryBorderDefinition[] countries; }
    [Serializable]
    public class WorldBordersFile { public int schemaVersion; public string source; public WorldCountryDefinition[] countries; }
    [Serializable]
    public class WorldCountryDefinition { public string countryId; public string name; public CountryBorderPolygon[] polygons; }
    [Serializable]
    public class CountryBorderDefinition { public string countryId; public CountryBorderPolygon[] polygons; }
    [Serializable]
    public class CountryBorderPolygon { public double[] points; }

    [Serializable]
    public class RailwayHubCatalogFile { public int schemaVersion; public string description; public RailwayHubCountry[] countries; }
    [Serializable]
    public class RailwayHubCountry { public string countryId; public string[] cities; }

    public static class CountryBorderFilter
    {
        // Keep the main landmass and substantial islands; discard tiny offshore fragments.
        const double MinIslandAreaRatio = 0.08;

        public static CountryBorderDefinition WithoutTinyIslands(CountryBorderDefinition source)
        {
            if (source == null || source.polygons == null || source.polygons.Length <= 1) return source;
            var valid = source.polygons
                .Where(p => p != null && p.points != null && p.points.Length >= 8)
                .Select(p => new { Polygon = p, Area = Area(p.points) })
                .OrderByDescending(x => x.Area)
                .ToList();
            if (valid.Count <= 1 || valid[0].Area <= 0) return source;
            var kept = valid.Where((x, i) => i == 0 || x.Area >= valid[0].Area * MinIslandAreaRatio)
                .Select(x => x.Polygon).ToArray();
            return new CountryBorderDefinition { countryId = source.countryId, polygons = kept };
        }

        static double Area(double[] points)
        {
            double area = 0;
            int count = points.Length / 2;
            for (int i = 0; i < count; i++)
            {
                int j = (i + 1) % count;
                area += points[i * 2] * points[j * 2 + 1] - points[j * 2] * points[i * 2 + 1];
            }
            return Math.Abs(area) * 0.5;
        }
    }

    public static class CountryRailHubs
    {
        static bool loaded;
        static readonly HashSet<string> keys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        static void EnsureLoaded()
        {
            if (loaded) return;
            loaded = true;
            var asset = Resources.Load<TextAsset>("Data/RailwayHubs");
            if (asset == null) return;
            try
            {
                var data = JsonUtility.FromJson<RailwayHubCatalogFile>(asset.text);
                if (data == null || data.countries == null) return;
                foreach (var country in data.countries)
                    if (country != null && !string.IsNullOrEmpty(country.countryId) && country.cities != null)
                        foreach (var city in country.cities)
                            if (!string.IsNullOrWhiteSpace(city))
                                keys.Add(country.countryId + "|" + city.Trim());
            }
            catch (Exception ex) { Debug.LogWarning("RAILINE hub kataloğu yüklenemedi: " + ex.Message); }
        }

        public static bool Contains(string countryId, string cityName)
        {
            if (string.IsNullOrEmpty(countryId) || string.IsNullOrEmpty(cityName)) return false;
            EnsureLoaded();
            return keys.Contains(countryId + "|" + cityName.Trim());
        }
    }

    [Serializable]
    public class CountryCityFile
    {
        public string countryId;
        public string countryName;
        public CountryCityDefinition[] cities;
    }

    [Serializable]
    public class CountryCityDefinition
    {
        public string name;
        public double longitude;
        public double latitude;
        public double population;
        public bool hub;
        public bool startingCity;
    }

    /// <summary>
    /// Ülke haritasını mevcut Türkiye projeksiyonuna bağımlı olmadan,
    /// seçilen ülkenin şehir koordinatlarından üretir.
    /// </summary>
    public sealed class CountryMapProjection
    {
        readonly double minLon, maxLon, minLat, maxLat;
        readonly double width, height, padding, scale, offsetX, offsetY;
        const double EarthRadiusKm = 6371.0088;

        static double MercatorY(double latitude)
        {
            double clamped = Math.Max(-85.0, Math.Min(85.0, latitude));
            double radians = clamped * Math.PI / 180.0;
            return EarthRadiusKm * Math.Log(Math.Tan(Math.PI * .25 + radians * .5));
        }

        public CountryMapProjection(IList<CountryCityDefinition> cities, CountryBorderDefinition borders, double targetWidth, double targetHeight, double mapPadding)
        {
            if (cities == null || cities.Count == 0) throw new ArgumentException("Harita için en az bir şehir gerekli.", nameof(cities));
            if (targetWidth <= 0 || targetHeight <= 0) throw new ArgumentOutOfRangeException("Harita boyutları pozitif olmalı.");

            minLon = maxLon = cities[0].longitude;
            minLat = maxLat = cities[0].latitude;
            double latSum = 0;
            for (int i = 0; i < cities.Count; i++)
            {
                var city = cities[i];
                minLon = Math.Min(minLon, city.longitude);
                maxLon = Math.Max(maxLon, city.longitude);
                minLat = Math.Min(minLat, city.latitude);
                maxLat = Math.Max(maxLat, city.latitude);
                latSum += city.latitude;
            }

            if (borders != null && borders.polygons != null)
                foreach (var polygon in borders.polygons)
                    if (polygon != null && polygon.points != null)
                        for (int i = 0; i + 1 < polygon.points.Length; i += 2)
                        {
                            minLon = Math.Min(minLon, polygon.points[i]); maxLon = Math.Max(maxLon, polygon.points[i]);
                            minLat = Math.Min(minLat, polygon.points[i + 1]); maxLat = Math.Max(maxLat, polygon.points[i + 1]);
                        }
            width = targetWidth;
            height = targetHeight;
            padding = Math.Max(0, mapPadding);

            // Bütün ülkeler aynı küresel Mercator projeksiyonunu kullanır.
            // Böylece Almanya haritasından Türkiye'ye kaydırıldığında kıyı ve ülke oranları bozulmaz.
            double worldWidth = Math.Max(1, (maxLon - minLon) * Math.PI / 180.0 * EarthRadiusKm);
            double worldHeight = Math.Max(1, MercatorY(maxLat) - MercatorY(minLat));
            double usableWidth = Math.Max(1, width - 2 * padding);
            double usableHeight = Math.Max(1, height - 2 * padding);
            scale = Math.Min(usableWidth / worldWidth, usableHeight / worldHeight);

            double renderedWidth = worldWidth * scale;
            double renderedHeight = worldHeight * scale;
            offsetX = (width - renderedWidth) * .5;
            offsetY = (height - renderedHeight) * .5;
        }

        public static Vector2 ProjectWorld(double longitude, double latitude, double targetWidth, double targetHeight)
        {
            double x = (longitude + 180.0) / 360.0 * targetWidth;
            double clampedLat = Math.Max(-60.0, Math.Min(85.0, latitude));
            double y = (85.0 - clampedLat) / 145.0 * targetHeight;
            return new Vector2((float)x, (float)y);
        }

        public Vector2 Project(double longitude, double latitude)
        {
            // Tek ve sabit dünya koordinat sistemi:
            // Türkiye'nin orijinal harita ölçeği tüm ülkeler için referans alınır.
            // Böylece aynı ülke, hangi başlangıç ülkesinden bakılırsa bakılsın
            // aynı boyutta ve aynı coğrafi konumda çizilir.
            double x = (longitude - 25.6) * 86.5;
            double y = (42.4 - latitude) * 111.0;
            return new Vector2((float)x, (float)y);
        }
    }


    /// <summary>Ülke açma bedelini ülke nüfusuna göre üç kademede belirler.</summary>
    public static class CountryUnlockPricing
    {
        const double SmallCountryLimit = 10000000;
        const double MediumCountryLimit = 50000000;
        const double SmallCountryPrice = 50000;
        const double MediumCountryPrice = 150000;
        const double LargeCountryPrice = 250000;

        static CountryCatalogFile catalog;

        static void EnsureLoaded()
        {
            if (catalog != null) return;
            var asset = Resources.Load<TextAsset>("Data/Countries");
            if (asset == null) return;
            try { catalog = CountryCatalog.Load(asset); }
            catch (Exception ex)
            {
                Debug.LogWarning("RAILINE ülke nüfus kataloğu yüklenemedi: " + ex.Message);
                catalog = null;
            }
        }

        public static double GetPrice(string countryId)
        {
            EnsureLoaded();
            if (catalog == null) return SmallCountryPrice;
            var country = CountryCatalog.Find(catalog, countryId);
            if (country == null || !country.playable || country.population <= 0)
                return SmallCountryPrice;

            if (country.population > MediumCountryLimit) return LargeCountryPrice;
            if (country.population > SmallCountryLimit) return MediumCountryPrice;
            return SmallCountryPrice;
        }
    }

    public static class CountryCatalog
    {
        public static CountryCatalogFile Load(TextAsset asset)
        {
            if (asset == null) throw new ArgumentNullException(nameof(asset));
            var catalog = JsonUtility.FromJson<CountryCatalogFile>(asset.text);
            if (catalog == null || catalog.countries == null)
                throw new FormatException("Countries.json geçerli bir ülke kataloğu değil.");
            return catalog;
        }

        public static CountryDefinition Find(CountryCatalogFile catalog, string countryId)
        {
            if (catalog == null || catalog.countries == null || string.IsNullOrEmpty(countryId)) return null;
            for (int i = 0; i < catalog.countries.Length; i++)
                if (string.Equals(catalog.countries[i].id, countryId, StringComparison.OrdinalIgnoreCase))
                    return catalog.countries[i];
            return null;
        }
    }
}