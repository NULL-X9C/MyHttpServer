namespace Splendor.Protocol.Contracts;

public interface IProtocolPacket
{
    static abstract PacketType PacketCode { get; }
}