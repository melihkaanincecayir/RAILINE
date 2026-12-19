using System;
using System.Collections.Generic;

namespace Railine
{
    /// <summary>
    /// Canonical identity for a city in the shared world. Never depends on a runtime
    /// list index, because the active-country view can change the order of Game.D.
    /// </summary>
    public static class WorldCityId
    {
        public static string Create(string countryId, string cityName)
        {
            string country = Normalize(countryId);
            string city = Normalize(cityName);
            if (country.Length == 0 || city.Length == 0)
                throw new ArgumentException("World city identity requires a country ID and city name.");
            return country + "|" + city;
        }

        /// <summary>
        /// Builds the canonical ID from a live City, removing the display-only
        /// country suffix used for non-active countries in Game.D.
        /// </summary>
        public static string FromRuntimeCity(City city)
        {
            if (city == null || string.IsNullOrWhiteSpace(city.countryId))
                throw new ArgumentException("A runtime city must have a country ID.", "city");

            string name = (city.n ?? string.Empty).Trim();
            string suffix = " (" + city.countryId.Trim() + ")";
            if (name.EndsWith(suffix, StringComparison.OrdinalIgnoreCase))
                name = name.Substring(0, name.Length - suffix.Length).Trim();
            return Create(city.countryId, name);
        }

        static string Normalize(string value)
        {
            return (value ?? string.Empty).Trim().ToUpperInvariant();
        }
    }

    /// <summary>
    /// Canonical, index-independent snapshot for the one shared simulation.
    /// Country-specific achievements, quests, events and statistics do not belong here.
    /// </summary>
    [Serializable]
    public sealed class RailineWorldSessionSave
    {
        public int formatVersion = 3;
        public double worldMinutes;
        public double companyBalance;
        public List<RailineWorldCitySave> cities = new List<RailineWorldCitySave>();
        public List<RailineWorldRailSave> rails = new List<RailineWorldRailSave>();
        public List<RailineWorldTrainSave> trains = new List<RailineWorldTrainSave>();
    }

    [Serializable]
    public sealed class RailineWorldCitySave
    {
        public string cityId;
        public int stationLevel;
        public int platforms;
        public bool isHub;
        public double waitingPassengers;
        // Legacy dense N×N row retained for loading format v2 saves.
        public double[] passengerDestinations = new double[0];
        // Sparse destination queue keyed by stable world city identity.
        public List<RailineWorldQueueEntry> passengerQueue = new List<RailineWorldQueueEntry>();
        public double[] freightStock = new double[0];
    }

    [Serializable]
    public sealed class RailineWorldQueueEntry
    {
        public string destinationCityId;
        public double amount;
    }

    [Serializable]
    public sealed class RailineWorldRailSave
    {
        public string railId;
        public string fromCityId;
        public string toCityId;
        public int railType;
        public string color;
        public bool electrified;
        public bool seaCrossing;
        public bool constructionComplete;
        public double constructionStart;
        public double constructionEnd;
        public double electrificationStart;
        public double electrificationEnd;
        public int lengthKm;
        public double revenue;
        public double[] geometry = new double[0];
    }

    /// <summary>
    /// Full operational train snapshot. Routes use stable city IDs, while all
    /// movement, dwell, schedule, passenger and freight state is retained.
    /// </summary>
    [Serializable]
    public sealed class RailineWorldTrainSave
    {
        public string trainId;
        public string ownerCountryId;
        public string name;
        public string kind;
        public int trainType;
        public List<string> routeCityIds = new List<string>();
        public List<bool> stopFlags = new List<bool>();
        public List<int> schedule = new List<int>();
        public int routePosition;
        public int direction = 1;
        public double routeProgress;
        public int state;
        public double dwell;
        public double revenue;
        public double operatingCost;
        public double age;
        public double departures;
        public double loadSum;
        public double price;
        public double load;
        public double nextDeparture;
        public bool hold;
        public double brokenUntil;
        public int freightOriginPosition;
        public int touristConfig;
        public int touristExtraSeats;
        public int touristExtraBeds;
        public double[] touristStock = new double[2];
        public List<RailineWorldPassengerSave> passengers = new List<RailineWorldPassengerSave>();
        public RailineWorldFreightOrderSave freightOrder;
    }

    [Serializable]
    public sealed class RailineWorldPassengerSave
    {
        public double amount;
        public int boardingStopPosition;
        public double boardingDistance;
        public int destinationCityPosition; // legacy index; kept for v2 compatibility
        public string destinationCityId;
        public int originalRoutePosition;
    }

    [Serializable]
    public sealed class RailineWorldFreightOrderSave
    {
        public int cargoType;
        public int destinationCityPosition; // legacy index; kept for v2 compatibility
        public string destinationCityId;
        public int tier;
        public double tons;
        public double expiresAt;
    }

    /// <summary>
    /// Country progress is stored independently from the world network and wallet.
    /// The legacy payload remains available until a verified one-time migration
    /// extracts the country-owned fields without losing old saves.
    /// </summary>
    [Serializable]
    public sealed class RailineCountryProgressSave
    {
        public string countryId;
        public SaveData legacyProgress;
    }
}
