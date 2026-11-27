namespace MyHttpServer.ORM.Tests;

internal enum TestRarity
{
    Common = 1,
    Rare = 2,
    Legendary = 4
}

internal class TestCardEntity
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public int Elixir { get; set; }
    public TestRarity Rarity { get; set; } = TestRarity.Common;
    public string? Note { get; set; }

    //  ORM должна игнорировать
    public string ComputedBadge => Rarity.ToString().ToLowerInvariant();

    //  ORM должна игнорировать
    public List<string> Tags { get; set; } = [];
}

internal class IdOnlyEntity
{
    public int Id { get; set; }
}

internal class AllTypesEntity
{
    public int Id { get; set; }
    public Guid ExternalId { get; set; }
    public bool IsActive { get; set; }
    public decimal HitSpeed { get; set; }
    public int? OptionalLevel { get; set; }
    public TestRarity Rarity { get; set; }
}