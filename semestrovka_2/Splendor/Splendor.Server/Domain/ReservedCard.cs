using Splendor.Game.State;
using Splendor.Protocol.Contracts;

namespace Splendor.Server.Domain;

/// <summary>
/// Скрывает от соперников карту, взятую из закрытой колоды.
/// </summary>
internal static class ReservedCard
{
    public static ReservedCardDto ToDto(this ReservedCardState card, bool isOwner)
    {
        int? visibleCardId = isOwner || !card.IsFromDeck ? card.CardId : null;
        return new ReservedCardDto(visibleCardId, card.Tier);
    }
}
