using System;
using System.Reflection;
using NUnit.Framework;

public class TurkishSearchKeyTests
{
    static Type KeyType
    {
        get
        {
            foreach (Assembly assembly in AppDomain.CurrentDomain.GetAssemblies())
            {
                Type found = assembly.GetType("Railine.TurkishSearchKey", false);
                if (found != null) return found;
            }
            Assert.Fail("Runtime type not found: Railine.TurkishSearchKey");
            return null;
        }
    }

    static string Create(string text)
    {
        return (string)KeyType.GetMethod("Create", BindingFlags.Public | BindingFlags.Static)
            .Invoke(null, new object[] { text });
    }

    [TestCase("ISPARTA", "ısparta")]
    [TestCase("İZMİR", "izmir")]
    [TestCase("İstanbul", "istanbul")]
    public void TurkishCaseVariantsMatch(string source, string expected)
    {
        Assert.AreEqual(Create(expected), Create(source));
    }

    [Test]
    public void DottedAndDotlessIStayDistinct()
    {
        Assert.AreNotEqual(Create("Iğdır"), Create("iğdır"));
    }

    [Test]
    public void UsesTurkishAlphabetOrder()
    {
        Assert.Less(Create("Cizre"), Create("Çanakkale"));
        Assert.Less(Create("Çanakkale"), Create("Denizli"));
        Assert.Less(Create("Samsun"), Create("Şanlıurfa"));
        Assert.Less(Create("Şanlıurfa"), Create("Trabzon"));
        Assert.Less(Create("Ordu"), Create("Ödemiş"));
        Assert.Less(Create("Ödemiş"), Create("Pazar"));
        Assert.Less(Create("Uşak"), Create("Ünye"));
        Assert.Less(Create("Ünye"), Create("Van"));
        Assert.Less(Create("Hakkari"), Create("Iğdır"));
        Assert.Less(Create("Iğdır"), Create("İzmir"));
    }

    [Test]
    public void NullAndEmptyReturnEmpty()
    {
        Assert.AreEqual(string.Empty, Create(null));
        Assert.AreEqual(string.Empty, Create(""));
    }

    [Test]
    public void RepeatedCallsAreDeterministic()
    {
        Assert.AreEqual(Create("İstanbul"), Create("İstanbul"));
    }
}
