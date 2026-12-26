namespace Splendor.Game.Results;

public abstract record GameEvent;
public sealed record GemsChanged(GemColor[] Gems, bool Discarded) : GameEvent;
public sealed record CardReserved(int CardId, int? Slot, bool ReceivedGold) : GameEvent;
public sealed record CardBought(int CardId, int? Slot, int[] Payment) : GameEvent;
public sealed record NobleVisited(int NobleId) : GameEvent;

public sealed record GameActionResult(string? Error, IReadOnlyList<GameEvent> Events)
{
    public bool Success => Error is null;
    internal static GameActionResult Reject(string error) => new(error, []);
}
