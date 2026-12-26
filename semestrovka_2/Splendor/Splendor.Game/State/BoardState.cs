namespace Splendor.Game.State;

public sealed class BoardState
{
    private readonly Stack<int>[] _decks = new Stack<int>[3];
    private readonly int?[][] _rows = new int?[3][];
    private readonly List<int> _nobles;

    internal BoardState(Random random)
    {
        for (int i = 0; i < _decks.Length; i++)
        {
            int[] ids = GameCatalog.AllCards.Where(c => c.Tier == i + 1).Select(c => c.Id).ToArray();
            random.Shuffle(ids);
            _decks[i] = new Stack<int>(ids);
            _rows[i] = new int?[GameCatalog.BoardSlotsPerTier];
            for (int slot = 0; slot < _rows[i].Length; slot++)
                Refill(i + 1, slot);
        }

        int[] nobles = GameCatalog.AllNobles.Select(n => n.Id).ToArray();
        random.Shuffle(nobles);
        _nobles = nobles.Take(GameCatalog.BoardNoblesCount).ToList();
        NobleIds = _nobles.AsReadOnly();
    }

    public IReadOnlyList<int> NobleIds { get; }
    public IReadOnlyList<int?> GetRow(int tier) => Array.AsReadOnly(_rows[tier - 1]);
    public int DeckCount(int tier) => _decks[tier - 1].Count;

    internal int FindSlot(CardDefinition card) => Array.IndexOf(_rows[card.Tier - 1], (int?)card.Id);
    internal int Draw(int tier) => _decks[tier - 1].Pop();
    internal void Refill(int tier, int slot) =>
        _rows[tier - 1][slot] = _decks[tier - 1].TryPop(out int id) ? id : null;

    internal void RemoveNoble(int id) => _nobles.Remove(id);
}
