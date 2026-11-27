using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace MyHttpServer.ORM.Tests;

[TestClass]
public class EntityMapperTests
{
    [TestMethod]
    public void MapFromDictionary_CaseInsensitiveColumnsAndIntEnum_MapsCorrectly()
    {
        var row = new Dictionary<string, object?>
        {
            ["id"] = 10,
            ["NAME"] = "Lava Hound",
            ["elixircost_ignored"] = 999,
            ["elixir"] = 7,
            ["rarity"] = 4,
            ["note"] = DBNull.Value
        };

        TestCardEntity mapped = EntityMapper.MapFromDictionary<TestCardEntity>(row);

        Assert.AreEqual(10, mapped.Id);
        Assert.AreEqual("Lava Hound", mapped.Name);
        Assert.AreEqual(7, mapped.Elixir);
        Assert.AreEqual(TestRarity.Legendary, mapped.Rarity);
        Assert.IsNull(mapped.Note);
    }

    [TestMethod]
    public void MapFromDictionary_StringEnumGuidIntBoolAndDecimal_ConvertsAllTypes()
    {
        var expectedGuid = Guid.NewGuid();
        var row = new Dictionary<string, object?>
        {
            ["id"] = 3,
            ["externalid"] = expectedGuid.ToString(),
            ["isactive"] = 1,
            ["hitspeed"] = "1.6",
            ["optionallevel"] = DBNull.Value,
            ["rarity"] = "rare"
        };

        AllTypesEntity mapped = EntityMapper.MapFromDictionary<AllTypesEntity>(row);

        Assert.AreEqual(3, mapped.Id);
        Assert.AreEqual(expectedGuid, mapped.ExternalId);
        Assert.IsTrue(mapped.IsActive);
        Assert.AreEqual(1.6m, mapped.HitSpeed);
        Assert.IsNull(mapped.OptionalLevel);
        Assert.AreEqual(TestRarity.Rare, mapped.Rarity);
    }

    [TestMethod]
    public void MapFromDictionary_DbNullForNonNullableValueType_ThrowsInvalidOperationException()
    {
        var row = new Dictionary<string, object?>
        {
            ["id"] = 1,
            ["elixir"] = DBNull.Value
        };

        Assert.ThrowsExactly<InvalidOperationException>(() => EntityMapper.MapFromDictionary<TestCardEntity>(row));
    }

    [TestMethod]
    public void MapFromDictionary_NullDictionary_ThrowsArgumentNullException()
    {
        Assert.ThrowsExactly<ArgumentNullException>(() => EntityMapper.MapFromDictionary<TestCardEntity>(null!));
    }
}