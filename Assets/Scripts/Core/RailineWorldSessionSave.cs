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

        static string Normalize(string value)
        {
            return (value ?? string.Empty).Trim().ToUpperInvariant();
        }
    }

    /// <summary>
    /// Versioned, index-independent world snapshot contract.
    /// This model is deliberately separate from SaveData: country progression must
    /// not be moved into the shared network when runtime integration is enabled.
    /// </summary>
    [Serializable]
    public sealed class RailineWorldSessionSave
    {
        public int formatVersion = 1;
        public double worldMinutes;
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
    }

    [Serializable]
    public sealed class RailineWorldRailSave
    {
        public string railId;
        public string fromCityId;
        public string toCityId;
        public int railType;
        public bool electrified;
        public bool constructionComplete;
        public double constructionProgress;
    }

    /// <summary>
    /// Stable train identity and route contract. Runtime-specific train state is
    /// added by the simulation adapter only after it has been mapped losslessly.
    /// </summary>
    [Serializable]
    public sealed class RailineWorldTrainSave
    {
        public string trainId;
        public string ownerCountryId;
        public List<string> routeCityIds = new List<string>();
        public int routePosition;
        public double routeProgress;
    }

    /// <summary>
    /// Per-country progression remains independent of the shared world session.
    /// The existing SaveData is retained intact during the compatibility phase.
    /// </summary>
    [Serializable]
    public sealed class RailineCountryProgressSave
    {
        public string countryId;
        public SaveData legacyProgress;
    }
}
