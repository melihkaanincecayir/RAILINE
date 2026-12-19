using System.Collections.Generic;
using System.Linq;

namespace Railine
{
    /// <summary>Pure passenger locomotive progression rules; independent of Unity.</summary>
    public static class PassengerTierRules
    {
        public static int HighestOwnedTier(IEnumerable<int> ownedPassengerTiers)
        {
            if (ownedPassengerTiers == null) return -1;
            return ownedPassengerTiers.DefaultIfEmpty(-1).Max();
        }

        public static bool CanPurchase(int tier, IEnumerable<int> ownedPassengerTiers)
        {
            if (tier <= 0) return true;
            return tier <= HighestOwnedTier(ownedPassengerTiers) + 1;
        }

        public static int NextRequiredTier(int tier, IEnumerable<int> ownedPassengerTiers)
        {
            return HighestOwnedTier(ownedPassengerTiers) + 1;
        }
    }
}
