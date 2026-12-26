namespace Splendor.Game.State;
public sealed class GameState
{
    private readonly int[] _bank = new int[GameCatalog.AllGemColorCount];

    internal GameState(IReadOnlyList<int> playerIds, int targetPoints, Random random)
    {
        if (playerIds.Count != GameCatalog.PlayersCount ||
            playerIds.Distinct().Count() != playerIds.Count || playerIds.Any(id => id < 1))
            throw new ArgumentException("Нужны четыре разных положительных идентификатора.", nameof(playerIds));

        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(targetPoints);
        Players = Array.AsReadOnly(playerIds.Select(id => new PlayerState(id)).ToArray());
        TargetPoints = targetPoints;
        Array.Fill(_bank, GameCatalog.StandardBankGemCount);
        _bank[(int)GemColor.Gold] = GameCatalog.GoldBankGemCount;
        BankGems = Array.AsReadOnly(_bank);
        Board = new BoardState(random);
    }

    public BoardState Board { get; }
    public IReadOnlyList<PlayerState> Players { get; }
    public IReadOnlyList<int> BankGems { get; }
    public IReadOnlyList<int> PendingNobleIds { get; internal set; } = [];
    public int TargetPoints { get; }
    public TurnPhase Phase { get; internal set; } = TurnPhase.PlayerTurn;
    public bool IsFinalRound { get; internal set; }
    public int TurnNumber { get; internal set; } = 1;
    public int CurrentPlayerIndex => (TurnNumber - 1) % Players.Count;
    public PlayerState CurrentPlayer => Players[CurrentPlayerIndex];

    // Положительное число передаёт жетоны из банка игроку, отрицательное возвращает в банк.
    internal void Transfer(int color, int count)
    {
        _bank[color] -= count;
        CurrentPlayer.ChangeGems(color, count);
    }
}
