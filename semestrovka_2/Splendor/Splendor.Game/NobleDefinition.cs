namespace Splendor.Game;

public sealed record NobleDefinition(
    int Id,
    string Name,
    int Points,
    int[] RequiredBonuses) // требуемые бонусы по цветам White..Black
{
    public int GetRequirement(GemColor color) => color == GemColor.Gold ? 0 : RequiredBonuses[(int)color];
}
