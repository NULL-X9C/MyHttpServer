using Splendor.Protocol.Contracts;

namespace Splendor.Protocol.Framing;

public readonly record struct RawFrame(PacketType Type, byte[] Payload);