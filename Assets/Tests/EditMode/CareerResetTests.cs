using System;
using System.Collections;
using System.Reflection;
using NUnit.Framework;

public class CareerResetTests
{
    [Test]
    public void ResetCareer_ClearsEveryCountrySave_AndKeepsUserPreferences()
    {
        Assembly gameAssembly = AppDomain.CurrentDomain.GetAssemblies()
            .FirstOrDefaultSafe(a => a.GetName().Name == "Assembly-CSharp");
        Assert.IsNotNull(gameAssembly, "Assembly-CSharp must be loaded by the Unity test runner.");

        Type profileType = gameAssembly.GetType("Railine.RailineProfile");
        Type storeType = gameAssembly.GetType("Railine.RailineProfileStore");
        Type countrySaveType = gameAssembly.GetType("Railine.RailineCountrySave");
        Assert.IsNotNull(profileType);
        Assert.IsNotNull(storeType);
        Assert.IsNotNull(countrySaveType);

        object profile = Activator.CreateInstance(profileType);
        FieldInfo countriesField = profileType.GetField("countries");
        Type listType = typeof(System.Collections.Generic.List<>).MakeGenericType(countrySaveType);
        IList countries = (IList)Activator.CreateInstance(listType);
        countries.Add(Activator.CreateInstance(countrySaveType));
        countries.Add(Activator.CreateInstance(countrySaveType));
        countriesField.SetValue(profile, countries);

        profileType.GetField("language").SetValue(profile, "en");
        profileType.GetField("currency").SetValue(profile, "USD");
        profileType.GetField("darkMode").SetValue(profile, 0);
        profileType.GetField("companyBalance").SetValue(profile, 98765d);

        MethodInfo reset = storeType.GetMethod("ResetCareer", BindingFlags.Public | BindingFlags.Static);
        Assert.IsNotNull(reset);
        reset.Invoke(null, new[] { profile, "de" });

        Assert.AreEqual(0, countries.Count);
        Assert.AreEqual("DE", profileType.GetField("selectedCountry").GetValue(profile));
        Assert.AreEqual(0d, profileType.GetField("companyBalance").GetValue(profile));
        CollectionAssert.AreEqual(new[] { "DE" },
            (string[])profileType.GetField("unlockedCountries").GetValue(profile));

        // A new career resets progress, not the player's interface preferences.
        Assert.AreEqual("en", profileType.GetField("language").GetValue(profile));
        Assert.AreEqual("USD", profileType.GetField("currency").GetValue(profile));
        Assert.AreEqual(0, profileType.GetField("darkMode").GetValue(profile));
    }
}

internal static class AssemblySearchExtensions
{
    public static T FirstOrDefaultSafe<T>(this IEnumerable source, Func<T, bool> predicate) where T : class
    {
        foreach (object item in source)
        {
            T value = item as T;
            if (value != null && predicate(value)) return value;
        }
        return null;
    }
}