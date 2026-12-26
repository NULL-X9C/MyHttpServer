namespace Splendor.Game.State;

public sealed record ReservedCardState(int CardId, bool IsFromDeck)
{
    public int Tier => GameCatalog.GetCard(CardId).Tier;
}
