using System;
using System.Collections.Generic;

namespace Railine
{
    /// <summary>
    /// Pure conversion helpers for dense runtime passenger queues and sparse,
    /// stable-city-ID snapshot entries.
    /// </summary>
    public static class RailinePassengerQueueCodec
    {
        public static List<RailineWorldQueueEntry> EncodePassengerQueue(double[] dense, IList<string> cityIds)
        {
            if (dense == null) throw new ArgumentNullException("dense");
            if (cityIds == null) throw new ArgumentNullException("cityIds");
            if (dense.Length != cityIds.Count)
                throw new ArgumentException("Passenger queue and city ID counts must match.", "cityIds");

            var result = new List<RailineWorldQueueEntry>();
            for (int i = 0; i < dense.Length; i++)
            {
                double amount = dense[i];
                if (double.IsNaN(amount) || double.IsInfinity(amount) || amount < 0)
                    throw new ArgumentOutOfRangeException("dense", "Passenger amounts must be finite and non-negative.");
                if (string.IsNullOrWhiteSpace(cityIds[i]))
                    throw new ArgumentException("City IDs cannot be empty.", "cityIds");
                if (amount > 0)
                    result.Add(new RailineWorldQueueEntry { destinationCityId = cityIds[i], amount = amount });
            }
            return result;
        }

        public static double[] DecodePassengerQueue(IList<RailineWorldQueueEntry> sparse, IList<string> cityIds)
        {
            return DecodePassengerQueue(sparse, null, cityIds);
        }

        public static double[] DecodePassengerQueue(IList<RailineWorldQueueEntry> sparse, double[] legacyDense, IList<string> cityIds)
        {
            if (sparse == null) throw new ArgumentNullException("sparse");
            if (cityIds == null) throw new ArgumentNullException("cityIds");
            if (sparse.Count == 0 && legacyDense != null && legacyDense.Length > 0)
            {
                if (legacyDense.Length != cityIds.Count)
                    throw new ArgumentException("Legacy dense queue and city ID counts must match.", "legacyDense");
                var legacyCopy = (double[])legacyDense.Clone();
                for (int i = 0; i < legacyCopy.Length; i++)
                    if (double.IsNaN(legacyCopy[i]) || double.IsInfinity(legacyCopy[i]) || legacyCopy[i] < 0)
                        throw new ArgumentOutOfRangeException("legacyDense", "Passenger amounts must be finite and non-negative.");
                return legacyCopy;
            }

            var indexById = new Dictionary<string, int>(StringComparer.Ordinal);
            for (int i = 0; i < cityIds.Count; i++)
            {
                if (string.IsNullOrWhiteSpace(cityIds[i]) || indexById.ContainsKey(cityIds[i]))
                    throw new ArgumentException("City IDs must be non-empty and unique.", "cityIds");
                indexById.Add(cityIds[i], i);
            }

            var result = new double[cityIds.Count];
            foreach (RailineWorldQueueEntry entry in sparse)
            {
                if (entry == null || string.IsNullOrWhiteSpace(entry.destinationCityId))
                    throw new ArgumentException("Sparse passenger queue entry is invalid.", "sparse");
                int destination;
                if (!indexById.TryGetValue(entry.destinationCityId, out destination))
                    throw new KeyNotFoundException("Unknown passenger destination city ID: " + entry.destinationCityId);
                if (double.IsNaN(entry.amount) || double.IsInfinity(entry.amount) || entry.amount < 0)
                    throw new ArgumentOutOfRangeException("sparse", "Passenger amounts must be finite and non-negative.");
                if (result[destination] != 0)
                    throw new ArgumentException("Duplicate sparse passenger destination: " + entry.destinationCityId, "sparse");
                result[destination] = entry.amount;
            }
            return result;
        }
    }
}
