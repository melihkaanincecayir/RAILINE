// RAILINE çok ülkeli harita veri modelleri ve coğrafi projeksiyon yardımcıları.
using System;
using System.Collections.Generic;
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
        readonly double minLon, maxLon, minLat, maxLat, meanLat;
        readonly double width, height, padding, xScale, yScale, scale, offsetX, offsetY;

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
            meanLat = (minLat + maxLat) * .5;
            width = targetWidth;
            height = targetHeight;
            padding = Math.Max(0, mapPadding);

            // Equirectangular yaklaşım: boylam mesafesi enlemle daralır.
            xScale = 111.32 * Math.Cos(meanLat * Math.PI / 180.0);
            yScale = 111.32;

            double worldWidth = Math.Max(1, (maxLon - minLon) * xScale);
            double worldHeight = Math.Max(1, (maxLat - minLat) * yScale);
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
            double x = (longitude - minLon) * xScale * scale + offsetX;
            double y = (maxLat - latitude) * yScale * scale + offsetY;
            return new Vector2((float)x, (float)y);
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