using System.Buffers.Binary;
using Splendor.Protocol.Contracts;

namespace Splendor.Protocol.Framing;

public static class PacketFramer
{
    public const int HeaderSize = 5;
    public const int MaxPayloadSize = 64 * 1024; 

    public static byte[] BuildHeader(PacketType type, int payloadLength)
    {
        if (payloadLength < 0 || payloadLength > MaxPayloadSize)
        {
            throw new ArgumentOutOfRangeException(
                nameof(payloadLength),
                $"Длина Payload ({payloadLength}) вне допустимого диапазона 0..{MaxPayloadSize}.");
        }

        if (!Enum.IsDefined(type))
        {
            throw new ArgumentOutOfRangeException(nameof(type), $"Неизвестный PacketType: 0x{(byte)type:X2}.");
        }

        byte[] header = new byte[HeaderSize];
        BinaryPrimitives.WriteInt32BigEndian(header.AsSpan(0, 4), payloadLength);
        header[4] = (byte)type;
        return header;
    }

    public static async Task WriteFrameAsync(
        Stream stream,
        PacketType type,
        ReadOnlyMemory<byte> payload,
        CancellationToken ct = default)
    {
        byte[] header = BuildHeader(type, payload.Length);
        byte[] frameBuffer = new byte[HeaderSize + payload.Length];

        header.CopyTo(frameBuffer, 0);
        if (!payload.IsEmpty)
        {
            payload.CopyTo(frameBuffer.AsMemory(HeaderSize));
        }

        await stream.WriteAsync(frameBuffer, ct).ConfigureAwait(false);
        await stream.FlushAsync(ct).ConfigureAwait(false);
    }

    public static async Task<RawFrame?> ReadFrameAsync(Stream stream, CancellationToken ct = default)
    {
        byte[] header = new byte[HeaderSize];

        int firstRead = await stream.ReadAsync(header.AsMemory(), ct).ConfigureAwait(false);
        if (firstRead == 0)
        {
            return null;
        }

        if (firstRead < HeaderSize)
        {
            await stream.ReadExactlyAsync(header.AsMemory(firstRead), ct).ConfigureAwait(false);
        }

        int payloadLength = BinaryPrimitives.ReadInt32BigEndian(header.AsSpan(0, 4));
        if (payloadLength < 0 || payloadLength > MaxPayloadSize)
        {
            throw new InvalidDataException(
                $"Некорректная длина Payload в заголовке: {payloadLength} (лимит: {MaxPayloadSize}).");
        }

        var packetType = (PacketType)header[4];
        if (!Enum.IsDefined(packetType))
        {
            throw new InvalidDataException($"Неизвестный код пакета: 0x{header[4]:X2}.");
        }

        byte[] payload = payloadLength == 0 ? Array.Empty<byte>() : new byte[payloadLength];
        if (payloadLength > 0)
        {
            await stream.ReadExactlyAsync(payload.AsMemory(), ct).ConfigureAwait(false);
        }

        return new RawFrame(packetType, payload);
    }
}