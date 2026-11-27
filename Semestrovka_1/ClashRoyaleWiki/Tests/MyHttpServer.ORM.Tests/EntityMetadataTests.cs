using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace MyHttpServer.ORM.Tests;

[TestClass]
public class EntityMetadataTests
{
    [TestMethod]
    public void Get_SameType_ReturnsCachedInstance()
    {
        EntityMetadata first = EntityMetadata.Get(typeof(TestCardEntity));
        EntityMetadata second = EntityMetadata.Get(typeof(TestCardEntity));

        Assert.AreSame(first, second);
    }

    [TestMethod]
    public void Get_EntityWithComputedAndCollectionProps_IncludesOnlyScalarReadWriteProperties()
    {
        EntityMetadata metadata = EntityMetadata.Get(typeof(TestCardEntity));

        string[] allNames = metadata.AllProperties.Select(p => p.Name).ToArray();
        string[] writableNames = metadata.WritableProperties.Select(p => p.Name).ToArray();

        CollectionAssert.Contains(allNames, nameof(TestCardEntity.Id));
        CollectionAssert.Contains(allNames, nameof(TestCardEntity.Rarity));
        CollectionAssert.DoesNotContain(allNames, nameof(TestCardEntity.ComputedBadge));
        CollectionAssert.DoesNotContain(allNames, nameof(TestCardEntity.Tags));

        CollectionAssert.DoesNotContain(writableNames, nameof(TestCardEntity.Id));
        Assert.AreEqual(allNames.Length - 1, writableNames.Length);
    }

    [TestMethod]
    [DataRow(typeof(int), true)]
    [DataRow(typeof(int?), true)]
    [DataRow(typeof(string), true)]
    [DataRow(typeof(decimal), true)]
    [DataRow(typeof(DateTime), true)]
    [DataRow(typeof(Guid), true)]
    [DataRow(typeof(TestRarity), true)]
    [DataRow(typeof(TestRarity?), true)]
    [DataRow(typeof(List<string>), false)]
    [DataRow(typeof(object), false)]
    public void IsSupportedScalarType_ChecksWhitelistAndEnums(Type type, bool expected)
    {
        Assert.AreEqual(expected, EntityMetadata.IsSupportedScalarType(type));
    }
}