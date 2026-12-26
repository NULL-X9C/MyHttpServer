namespace Splendor.Game.State;

public sealed class PlayerState
{
    private readonly int[] _gems = new int[GameCatalog.AllGemColorCount];
    private readonly List<int> _purchased = [];
    private readonly List<ReservedCardState> _reserved = [];
    private readonly List<int> _nobles = [];

    internal PlayerState(int playerId)
    {
        PlayerId = playerId;
        Gems = Array.AsReadOnly(_gems);
        PurchasedCardIds = _purchased.AsReadOnly();
        ReservedCards = _reserved.AsReadOnly();
        NobleIds = _nobles.AsReadOnly();
    }

    public int PlayerId { get; }
    public IReadOnlyList<int> Gems { get; }
    public IReadOnlyList<int> PurchasedCardIds { get; }
    public IReadOnlyList<ReservedCardState> ReservedCards { get; }
    public IReadOnlyList<int> NobleIds { get; }

    public int TotalGems => _gems.Sum();
    public int PurchasedCardCount => _purchased.Count;
    public int Points => _purchased.Sum(id => GameCatalog.GetCard(id).Points)
                         + _nobles.Sum(id => GameCatalog.GetNoble(id).Points);

    public int GetGemCount(GemColor color) => Enum.IsDefined(color)
        ? _gems[(int)color]
        : throw new ArgumentOutOfRangeException(nameof(color));

    public int GetBonusCount(GemColor color) => Enum.IsDefined(color)
        ? _purchased.Count(id => GameCatalog.GetCard(id).BonusColor == color)
        : throw new ArgumentOutOfRangeException(nameof(color));

    public int[] GetBonuses()
    {
        var bonuses = new int[GameCatalog.StandardColorCount];
        foreach (int id in _purchased)
            bonuses[(int)GameCatalog.GetCard(id).BonusColor]++;
        return bonuses;
    }

    internal void ChangeGems(int color, int delta) => _gems[color] += delta;
    internal void Reserve(ReservedCardState card) => _reserved.Add(card);
    internal void Purchase(int id)
    {
        _reserved.RemoveAll(card => card.CardId == id);
        _purchased.Add(id);
    }

    internal void ReceiveNoble(int id) => _nobles.Add(id);
}
