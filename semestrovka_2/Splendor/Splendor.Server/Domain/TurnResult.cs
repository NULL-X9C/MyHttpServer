using Splendor.Game;
using Splendor.Game.Results;
using Splendor.Protocol.Contracts;

namespace Splendor.Server.Domain;

/// <summary> Одна команда может вызвать два события, н-р покупку и визит вельможи</summary>
internal sealed record TurnResult(int ActorId, IReadOnlyList<GameEvent> Events)
{
    public IEnumerable<AnimationEventDto> AnimationsFor(int viewerId)
    {
        foreach (var action in Events)
        {
            yield return action switch
            {
                GemsChanged move => new(move.Discarded ? AnimationType.GemsDiscarded : AnimationType.GemsTaken,
                    ActorId, move.Gems),
                CardReserved reserve => new(AnimationType.CardReserved, ActorId,
                    Gems: reserve.ReceivedGold ? [GemColor.Gold] : [],
                    CardId: reserve.Slot.HasValue || ActorId == viewerId ? reserve.CardId : null,
                    Tier: GameCatalog.GetCard(reserve.CardId).Tier, SlotIndex: reserve.Slot),
                CardBought purchase => new(AnimationType.CardBought, ActorId,
                    Gems: purchase.Payment.SelectMany((n, i) => Enumerable.Repeat((GemColor)i, n)).ToArray(),
                    CardId: purchase.CardId, Tier: GameCatalog.GetCard(purchase.CardId).Tier, SlotIndex: purchase.Slot),
                NobleVisited visit => new(AnimationType.NobleVisited, ActorId, NobleId: visit.NobleId),
                _ => throw new InvalidOperationException("Неизвестное игровое событие.")
            };
        }
    }
}
