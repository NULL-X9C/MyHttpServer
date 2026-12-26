using Splendor.Game.Engine;
using Splendor.Game.State;
using Splendor.Protocol.Contracts;
using Splendor.Server.Domain;

namespace Splendor.Server.Room;

/// <summary>Преобразование состояния в сетевые сообщения.</summary>
internal static class Snapshot
{
    public static GameStateSyncDto For(GameState state, IReadOnlyDictionary<int, Player> players, int viewerId)
    {
        var board = state.Board;
        return new GameStateSyncDto(state.Phase, state.CurrentPlayer.PlayerId, state.TurnNumber,
            state.TargetPoints, state.IsFinalRound, [.. state.BankGems],
            [board.DeckCount(1), board.DeckCount(2), board.DeckCount(3)],
            [.. board.GetRow(1)], [.. board.GetRow(2)], [.. board.GetRow(3)],
            [.. board.NobleIds], [.. state.PendingNobleIds],
            state.Players.Select(p =>
            {
                var member = players[p.PlayerId];
                return new PlayerStateDto(p.PlayerId, member.Nickname, member.Email, member.Session.IsConnected,
                    p.Points, [.. p.Gems], p.GetBonuses(), [.. p.PurchasedCardIds],
                    p.ReservedCards.Select(card => card.ToDto(p.PlayerId == viewerId)).ToArray(), [.. p.NobleIds]);
            }).ToArray());
    }

    public static GameOverDto? Results(GameEngine engine, IReadOnlyDictionary<int, Player> players)
    {
        if (engine.Standings is null)
            return null;

        var standings = engine.Standings.Select((p, i) => new PlayerStandingDto(i + 1, p.PlayerId,
            players[p.PlayerId].Nickname, players[p.PlayerId].Email, p.Points, p.PurchasedCardCount, p.NobleIds.Count))
            .ToArray();

        return new GameOverDto(standings[0].PlayerId, standings[0].Nickname, standings, engine.EndReason);
    }
}
