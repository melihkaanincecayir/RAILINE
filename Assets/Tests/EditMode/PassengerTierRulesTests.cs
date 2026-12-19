using System.Collections.Generic;
using NUnit.Framework;
using Railine;

public class PassengerTierRulesTests
{
    [Test] public void EmptyFleetOnlyAllowsSteam()
    {
        CollectionAssert.AreEqual(new[] { true, false }, new[] {
            PassengerTierRules.CanPurchase(0, new int[0]),
            PassengerTierRules.CanPurchase(1, new int[0]) });
    }

    [Test] public void NormalProgressionRequiresPreviousTier()
    {
        Assert.IsTrue(PassengerTierRules.CanPurchase(1, new[] { 0 }));
        Assert.IsFalse(PassengerTierRules.CanPurchase(2, new[] { 0 }));
        Assert.IsTrue(PassengerTierRules.CanPurchase(2, new[] { 0, 1 }));
        Assert.IsFalse(PassengerTierRules.CanPurchase(3, new[] { 0, 1 }));
    }

    [Test] public void OwningHigherTierUnlocksAllLowerTiers()
    {
        foreach (int tier in new[] { 1, 2, 3, 4 })
            Assert.IsTrue(PassengerTierRules.CanPurchase(tier, new[] { 4 }));
        foreach (int tier in new[] { 1, 2, 3, 4 })
            Assert.IsTrue(PassengerTierRules.CanPurchase(tier, new[] { 3 }));
        Assert.IsFalse(PassengerTierRules.CanPurchase(5, new[] { 3 }));
    }

    [Test] public void NextRequiredTierIsNextAfterHighestOwned()
    {
        Assert.AreEqual(1, PassengerTierRules.NextRequiredTier(3, new[] { 0 }));
    }
}
