using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;

public class PassengerTierRulesTests
{
    static Type RulesType
    {
        get
        {
            foreach (Assembly assembly in AppDomain.CurrentDomain.GetAssemblies())
            {
                Type found = assembly.GetType("Railine.PassengerTierRules", false);
                if (found != null) return found;
            }
            Assert.Fail("Runtime type not found: Railine.PassengerTierRules");
            return null;
        }
    }

    static bool CanPurchase(int tier, int[] owned)
    {
        return (bool)RulesType.GetMethod("CanPurchase", BindingFlags.Public | BindingFlags.Static)
            .Invoke(null, new object[] { tier, owned });
    }

    static int NextRequiredTier(int tier, int[] owned)
    {
        return (int)RulesType.GetMethod("NextRequiredTier", BindingFlags.Public | BindingFlags.Static)
            .Invoke(null, new object[] { tier, owned });
    }

    [Serializable] class TestLocalizationFile { public TestLocalizationEntry[] entries; }
    [Serializable] class TestLocalizationEntry { public string key; public string value; }

    [Test]
    public void EmptyFleetOnlyAllowsSteam()
    {
        CollectionAssert.AreEqual(new[] { true, false }, new[] {
            CanPurchase(0, new int[0]), CanPurchase(1, new int[0]) });
    }

    [Test]
    public void NormalProgressionRequiresPreviousTier()
    {
        Assert.IsTrue(CanPurchase(1, new[] { 0 }));
        Assert.IsFalse(CanPurchase(2, new[] { 0 }));
        Assert.IsTrue(CanPurchase(2, new[] { 0, 1 }));
        Assert.IsFalse(CanPurchase(3, new[] { 0, 1 }));
    }

    [Test]
    public void OwningHigherTierUnlocksAllLowerTiers()
    {
        foreach (int tier in new[] { 1, 2, 3, 4 })
            Assert.IsTrue(CanPurchase(tier, new[] { 4 }));
        foreach (int tier in new[] { 1, 2, 3, 4 })
            Assert.IsTrue(CanPurchase(tier, new[] { 3 }));
        Assert.IsFalse(CanPurchase(5, new[] { 3 }));
    }

    [Test]
    public void NextRequiredTierIsNextAfterHighestOwned()
    {
        Assert.AreEqual(1, NextRequiredTier(3, new[] { 0 }));
    }

    [Test]
    public void EnglishAndTurkishLocalizationHaveMatchingKeys()
    {
        string localizationPath = Path.Combine(Application.dataPath, "Resources", "Localization");
        var english = JsonUtility.FromJson<TestLocalizationFile>(
            File.ReadAllText(Path.Combine(localizationPath, "en.json")));
        var turkish = JsonUtility.FromJson<TestLocalizationFile>(
            File.ReadAllText(Path.Combine(localizationPath, "tr.json")));

        Assert.IsNotNull(english);
        Assert.IsNotNull(turkish);
        CollectionAssert.AreEquivalent(
            Array.ConvertAll(english.entries, entry => entry.key),
            Array.ConvertAll(turkish.entries, entry => entry.key));
    }
}
