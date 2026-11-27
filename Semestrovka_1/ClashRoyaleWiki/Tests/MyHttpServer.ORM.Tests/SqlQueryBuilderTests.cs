using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace MyHttpServer.ORM.Tests;

[TestClass]
public class SqlQueryBuilderTests
{
    [TestMethod]
    [DataRow("cards", "\"cards\"")]
    [DataRow("Card_Stats", "\"card_stats\"")]
    [DataRow("_internal_2", "\"_internal_2\"")]
    public void EscapeIdentifier_ValidIdentifier_ReturnsQuotedLowercase(string input, string expected)
    {
        string result = SqlQueryBuilder.EscapeIdentifier(input);

        Assert.AreEqual(expected, result);
    }

    [TestMethod]
    [DataRow("")]
    [DataRow("   ")]
    [DataRow("1invalid")]
    [DataRow("cards; DROP TABLE users;")]
    [DataRow("cards--comment")]
    [DataRow("card-forms")]
    public void EscapeIdentifier_InvalidOrSqlInjection_ThrowsArgumentException(string invalidIdentifier)
    {
        Assert.ThrowsExactly<ArgumentException>(() => SqlQueryBuilder.EscapeIdentifier(invalidIdentifier));
    }

    [TestMethod]
    public void BuildSelectAll_ValidTable_ReturnsSelectQueryWithoutParameters()
    {
        SqlQuery query = SqlQueryBuilder.BuildSelectAll("Cards");

        Assert.AreEqual("SELECT * FROM \"cards\";", query.Command);
        Assert.AreEqual(0, query.Parameters.Count);
    }

    [TestMethod]
    public void BuildSelectById_ValidId_ReturnsParameterizedQueryWithIdKey()
    {
        SqlQuery query = SqlQueryBuilder.BuildSelectById("cards", 42);

        Assert.AreEqual("SELECT * FROM \"cards\" WHERE \"id\" = @id;", query.Command);
        Assert.AreEqual(1, query.Parameters.Count);
        Assert.AreEqual(42, query.Parameters["@id"]);
    }

    [TestMethod]
    [DataRow(0)]
    [DataRow(-5)]
    public void BuildSelectById_NonPositiveId_ThrowsArgumentOutOfRangeException(int invalidId)
    {
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => SqlQueryBuilder.BuildSelectById("cards", invalidId));
    }

    [TestMethod]
    public void BuildInsert_ValidEntity_ExcludesIdAndComputedAndConvertsEnumToInt()
    {
        var entity = new TestCardEntity
        {
            Id = 999,
            Name = "Hog Rider",
            Elixir = 4,
            Rarity = TestRarity.Rare,
            Note = null
        };

        SqlQuery query = SqlQueryBuilder.BuildInsert("test_cards", entity);

        Assert.AreEqual(
            "insert into \"test_cards\" (\"name\", \"elixir\", \"rarity\", \"note\")values (@Name, @Elixir, @Rarity, @Note)",
            query.Command);
        Assert.AreEqual(4, query.Parameters.Count);
        Assert.IsFalse(query.Parameters.ContainsKey("@Id"));
        Assert.IsFalse(query.Parameters.ContainsKey("@ComputedBadge"));
        Assert.IsFalse(query.Parameters.ContainsKey("@Tags"));
        Assert.AreEqual("Hog Rider", query.Parameters["@Name"]);
        Assert.AreEqual(4, query.Parameters["@Elixir"]);
        Assert.AreEqual(2, query.Parameters["@Rarity"]);
        Assert.IsNull(query.Parameters["@Note"]);
    }

    [TestMethod]
    public void BuildInsert_EntityWithoutWritableProperties_ThrowsInvalidOperationException()
    {
        var entity = new IdOnlyEntity { Id = 1 };

        Assert.ThrowsExactly<InvalidOperationException>(() => SqlQueryBuilder.BuildInsert("cards", entity));
    }

    [TestMethod]
    public void BuildUpdate_ValidEntity_GeneratesSetClauseAndIdParameter()
    {
        var entity = new TestCardEntity
        {
            Name = "Valkyrie",
            Elixir = 4,
            Rarity = TestRarity.Legendary,
            Note = "Updated"
        };

        SqlQuery query = SqlQueryBuilder.BuildUpdate("cards", 7, entity);

        Assert.AreEqual(
            "UPDATE \"cards\" SET \"name\" = @Name, \"elixir\" = @Elixir, \"rarity\" = @Rarity, \"note\" = @Note WHERE \"id\" = @id",
            query.Command);
        Assert.AreEqual(5, query.Parameters.Count);
        Assert.AreEqual(7, query.Parameters["@id"]);
        Assert.AreEqual("Valkyrie", query.Parameters["@Name"]);
        Assert.AreEqual(4, query.Parameters["@Rarity"]);
    }

    [TestMethod]
    [DataRow(0)]
    [DataRow(-1)]
    public void BuildUpdate_NonPositiveId_ThrowsArgumentOutOfRangeException(int invalidId)
    {
        var entity = new TestCardEntity { Name = "Knight" };

        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => SqlQueryBuilder.BuildUpdate("cards", invalidId, entity));
    }

    [TestMethod]
    public void BuildDelete_ValidId_EscapesTableAndBindsId()
    {
        SqlQuery query = SqlQueryBuilder.BuildDelete("Card_Forms", 15);

        Assert.AreEqual("DELETE FROM \"card_forms\" WHERE \"id\" = @id", query.Command);
        Assert.AreEqual(1, query.Parameters.Count);
        Assert.AreEqual(15, query.Parameters["@id"]);
    }

    [TestMethod]
    [DataRow(0)]
    [DataRow(-10)]
    public void BuildDelete_NonPositiveId_ThrowsArgumentOutOfRangeException(int invalidId)
    {
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => SqlQueryBuilder.BuildDelete("cards", invalidId));
    }

    [TestMethod]
    public void OrmContext_NullConnectionString_ThrowsArgumentNullException()
    {
        Assert.ThrowsExactly<ArgumentNullException>(() => new OrmContext(null!));
    }
}