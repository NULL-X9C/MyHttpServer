using System.Text.Json;
using System.Text.Json.Serialization;
using Splendor.Game;

namespace Splendor.Protocol.Contracts;

public sealed record AuthRequestDto(string Nickname, string Email) : IProtocolPacket
{
    public static PacketType PacketCode => PacketType.AuthRequest;
}

public sealed record AuthResponseDto(bool Success, int PlayerId, string? ErrorMessage = null) : IProtocolPacket
{
    public static PacketType PacketCode => PacketType.AuthResponse;
}

public sealed record LobbyPlayerDto(int PlayerId, string Nickname, string Email, bool IsConnected);

public sealed record LobbyUpdateDto(IReadOnlyList<LobbyPlayerDto> Players, int MaxPlayers)
    : IProtocolPacket, IJsonOnDeserialized
{
    public static PacketType PacketCode => PacketType.LobbyUpdate;

    void IJsonOnDeserialized.OnDeserialized()
    {
        if (Players.Any(player => player is null))
        {
            throw new JsonException("Список игроков лобби содержит null.");
        }
    }
}

public sealed record ReservedCardDto(int? CardId, int Tier);

public sealed record PlayerStateDto(
    int PlayerId,
    string Nickname,
    string Email,
    bool IsConnected,
    int Points,
    int[] Gems,
    int[] Bonuses,
    IReadOnlyList<int> PurchasedCardIds,
    IReadOnlyList<ReservedCardDto> ReservedCards,
    IReadOnlyList<int> NobleIds) : IJsonOnDeserialized
{
    [JsonIgnore]
    public int PurchasedCardCount => PurchasedCardIds.Count;

    void IJsonOnDeserialized.OnDeserialized()
    {
        if (Gems.Length != GameCatalog.AllGemColorCount || Bonuses.Length != GameCatalog.StandardColorCount)
        {
            throw new JsonException("Некорректная длина массива жетонов или бонусов игрока.");
        }

        if (ReservedCards.Any(card => card is null))
        {
            throw new JsonException("Список забронированных карт содержит null.");
        }
    }

    public int GetTotalGems()
    {
        int sum = 0;
        foreach (int count in Gems)
        {
            sum += count;
        }

        return sum;
    }
}

public sealed record GameStateSyncDto(
    TurnPhase Phase,
    int CurrentPlayerId,
    int TurnNumber,
    int TargetPoints,
    bool IsFinalRound,
    int[] BankGems,
    int[] DeckCounts,
    int?[] Tier1Board,
    int?[] Tier2Board,
    int?[] Tier3Board,
    IReadOnlyList<int> NobleIds,
    IReadOnlyList<int> PendingNobleIds,
    IReadOnlyList<PlayerStateDto> Players) : IProtocolPacket, IJsonOnDeserialized
{
    public static PacketType PacketCode => PacketType.GameStateSync;

    void IJsonOnDeserialized.OnDeserialized()
    {
        if (!Enum.IsDefined(Phase))
        {
            throw new JsonException($"Неизвестная фаза хода: {(byte)Phase}.");
        }

        if (BankGems.Length != GameCatalog.AllGemColorCount || DeckCounts.Length != 3
            || Tier1Board.Length != GameCatalog.BoardSlotsPerTier
            || Tier2Board.Length != GameCatalog.BoardSlotsPerTier
            || Tier3Board.Length != GameCatalog.BoardSlotsPerTier)
        {
            throw new JsonException("Некорректная длина массива банка, колод или открытых карт.");
        }

        if (Players.Any(player => player is null))
        {
            throw new JsonException("Список игроков в снимке содержит null.");
        }
    }
}

public sealed record TakeGemsDto(IReadOnlyList<GemColor> Gems) : IProtocolPacket
{
    public static PacketType PacketCode => PacketType.TakeGems;
}

public sealed record DiscardGemsDto(IReadOnlyList<GemColor> Gems) : IProtocolPacket
{
    public static PacketType PacketCode => PacketType.DiscardGems;
}

public sealed record BuyCardDto(int CardId, bool FromReserved, int[]? Payment = null)
    : IProtocolPacket, IJsonOnDeserialized
{
    public static PacketType PacketCode => PacketType.BuyCard;

    void IJsonOnDeserialized.OnDeserialized()
    {
        if (Payment is not null && Payment.Length != GameCatalog.AllGemColorCount)
        {
            throw new JsonException($"Оплата должна содержать {GameCatalog.AllGemColorCount} значений.");
        }
    }
}

public sealed record ReserveCardDto(int? CardId = null, int? DeckTier = null) : IProtocolPacket
{
    public static PacketType PacketCode => PacketType.ReserveCard;
}

public sealed record ChooseNobleDto(int NobleId) : IProtocolPacket
{
    public static PacketType PacketCode => PacketType.ChooseNoble;
}

public sealed record AnimationEventDto(
    AnimationType Type,
    int PlayerId,
    IReadOnlyList<GemColor>? Gems = null,
    int? CardId = null,
    int? Tier = null,
    int? SlotIndex = null,
    int? NobleId = null) : IProtocolPacket
{
    public static PacketType PacketCode => PacketType.AnimationEvent;
}

public sealed record ErrorDto(string Message) : IProtocolPacket
{
    public static PacketType PacketCode => PacketType.Error;
}

public sealed record PlayerStandingDto(
    int Rank,
    int PlayerId,
    string Nickname,
    string Email,
    int Points,
    int PurchasedCardCount,
    int NobleCount);

public sealed record GameOverDto(
    int WinnerPlayerId,
    string WinnerNickname,
    IReadOnlyList<PlayerStandingDto> Standings,
    string? Reason = null) : IProtocolPacket, IJsonOnDeserialized
{
    public static PacketType PacketCode => PacketType.GameOver;

    void IJsonOnDeserialized.OnDeserialized()
    {
        if (Standings.Any(standing => standing is null))
        {
            throw new JsonException("Итоговая таблица содержит null.");
        }
    }
}