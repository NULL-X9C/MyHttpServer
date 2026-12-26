namespace Splendor.Protocol.Contracts;

public enum PacketType : byte
{
    AuthRequest = 0x01,

    AuthResponse = 0x02,

    LobbyUpdate = 0x03,

    GameStateSync = 0x04,

    TakeGems = 0x05,

    DiscardGems = 0x06,

    BuyCard = 0x07,

    ReserveCard = 0x08,

    ChooseNoble = 0x09,

    AnimationEvent = 0x0A,

    Error = 0x0B,

    GameOver = 0x0C
}