using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NUnit.Framework;

public class RailinePassengerQueueCodecTests
{
    static Type FindRuntimeType(string fullName)
    {
        foreach (Assembly assembly in AppDomain.CurrentDomain.GetAssemblies())
        {
            Type found = assembly.GetType(fullName, false);
            if (found != null) return found;
        }
        Assert.Fail("Runtime type not found: " + fullName);
        return null;
    }

    static object Encode(double[] dense, IList<string> cityIds)
    {
        Type codec = FindRuntimeType("Railine.RailinePassengerQueueCodec");
        return codec.GetMethod("EncodePassengerQueue", BindingFlags.Public | BindingFlags.Static)
            .Invoke(null, new object[] { dense, cityIds });
    }

    static double[] Decode(object sparse, double[] legacyDense, IList<string> cityIds)
    {
        Type codec = FindRuntimeType("Railine.RailinePassengerQueueCodec");
        return (double[])codec.GetMethod("DecodePassengerQueue", new[] {
            typeof(IList<>).MakeGenericType(FindRuntimeType("Railine.RailineWorldQueueEntry")),
            typeof(double[]),
            typeof(IList<string>)
        }).Invoke(null, new object[] { sparse, legacyDense, cityIds });
    }

    static object NewSparseEntry(string cityId, double amount)
    {
        Type entryType = FindRuntimeType("Railine.RailineWorldQueueEntry");
        object entry = Activator.CreateInstance(entryType);
        entryType.GetField("destinationCityId").SetValue(entry, cityId);
        entryType.GetField("amount").SetValue(entry, amount);
        return entry;
    }

    static object NewSparseList()
    {
        Type entryType = FindRuntimeType("Railine.RailineWorldQueueEntry");
        return Activator.CreateInstance(typeof(List<>).MakeGenericType(entryType));
    }

    [Test]
    public void AllZeroQueueEncodesToEmptyList()
    {
        var ids = new List<string> { "TR|ANKARA", "TR|IZMIR", "TR|ISTANBUL" };
        var sparse = (ICollection)Encode(new[] { 0d, 0d, 0d }, ids);
        Assert.AreEqual(0, sparse.Count);
    }

    [Test]
    public void SparseQueueRoundTripsExactly()
    {
        var ids = new List<string> { "TR|ANKARA", "TR|IZMIR", "TR|ISTANBUL", "TR|BURSA" };
        double[] dense = { 0d, 12.5d, 0d, 3d };
        object sparse = Encode(dense, ids);
        CollectionAssert.AreEqual(dense, Decode(sparse, null, ids));
    }

    [Test]
    public void NaNAndNegativeAmountsAreRejected()
    {
        var ids = new List<string> { "TR|ANKARA" };
        Assert.Throws<TargetInvocationException>(() => Encode(new[] { double.NaN }, ids));
        Assert.Throws<TargetInvocationException>(() => Encode(new[] { -1d }, ids));
    }

    [Test]
    public void UnknownCityIdIsRejected()
    {
        var ids = new List<string> { "TR|ANKARA" };
        object sparse = NewSparseList();
        sparse.GetType().GetMethod("Add").Invoke(sparse, new[] { NewSparseEntry("TR|IZMIR", 4d) });
        Assert.Throws<TargetInvocationException>(() => Decode(sparse, null, ids));
    }

    [Test]
    public void LegacyDenseQueueIsReadWithoutChangingValues()
    {
        var ids = new List<string> { "TR|ANKARA", "TR|IZMIR", "TR|ISTANBUL" };
        double[] legacyDense = { 7d, 0d, 19.5d };
        CollectionAssert.AreEqual(legacyDense, Decode(NewSparseList(), legacyDense, ids));
    }

    [Test]
    public void LargeSparseQueueRoundTripsWithPrebuiltLookup()
    {
        const int cityCount = 1500;
        var ids = new List<string>(cityCount);
        var dense = new double[cityCount];
        for (int i = 0; i < cityCount; i++) ids.Add("TEST|CITY_" + i);
        dense[17] = 125.5d;
        dense[749] = 42d;
        dense[1499] = 9.25d;

        object sparse = Encode(dense, ids);
        var indexById = new Dictionary<string, int>(cityCount, StringComparer.Ordinal);
        for (int i = 0; i < ids.Count; i++) indexById.Add(ids[i], i);

        Type entryType = FindRuntimeType("Railine.RailineWorldQueueEntry");
        Type codec = FindRuntimeType("Railine.RailinePassengerQueueCodec");
        MethodInfo decode = codec.GetMethod("DecodePassengerQueue", new[] {
            typeof(IList<>).MakeGenericType(entryType),
            typeof(double[]),
            typeof(IReadOnlyDictionary<string, int>)
        });
        Assert.IsNotNull(decode);
        double[] restored = (double[])decode.Invoke(null, new object[] { sparse, null, indexById });
        CollectionAssert.AreEqual(dense, restored);
    }

}

public class RailineProfileSaveSafetyTests
{
    static Type FindRuntimeType(string fullName)
    {
        foreach (Assembly assembly in AppDomain.CurrentDomain.GetAssemblies())
        {
            Type found = assembly.GetType(fullName, false);
            if (found != null) return found;
        }
        Assert.Fail("Runtime type not found: " + fullName);
        return null;
    }

    [Test]
    public void ClearWorldSaveKeepsCountrySaveAndProfileValid()
    {
        Type profileType = FindRuntimeType("Railine.RailineProfile");
        Type storeType = FindRuntimeType("Railine.RailineProfileStore");
        Type saveDataType = FindRuntimeType("Railine.SaveData");
        object profile = Activator.CreateInstance(profileType);
        object countryData = Activator.CreateInstance(saveDataType);

        storeType.GetMethod("SetCountry").Invoke(null, new[] { profile, "TR", countryData });
        storeType.GetMethod("ClearWorldSave").Invoke(null, new[] { profile });

        object worldSave = profileType.GetField("worldSave").GetValue(profile);
        Assert.IsNotNull(worldSave);
        Assert.AreEqual(0, ((string[])worldSave.GetType().GetField("cityIds").GetValue(worldSave)).Length);
        Assert.IsNull(worldSave.GetType().GetField("snapshot").GetValue(worldSave));
        Assert.AreSame(countryData, storeType.GetMethod("GetCountry").Invoke(null, new[] { profile, "TR" }));
        Assert.AreEqual("TR", profileType.GetField("selectedCountry").GetValue(profile));
        Assert.AreEqual(3, profileType.GetField("schemaVersion").GetValue(profile));
    }
}
