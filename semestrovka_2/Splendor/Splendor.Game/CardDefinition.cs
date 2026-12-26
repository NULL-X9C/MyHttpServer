namespace Splendor.Game;

public sealed record CardDefinition(
    int Id,
    int Tier,
    GemColor BonusColor,
    int Points,
    int[] Cost) // White..Black
{
    public int GetCost(GemColor color) => color == GemColor.Gold ? 0 : Cost[(int)color];
}
