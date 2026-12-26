using System.Text.Json;
using Splendor.Protocol.Contracts;

namespace Splendor.Protocol.Transport;

public readonly record struct ProtocolMessage(PacketType Type, byte[] Payload)
{
    public T Deserialize<T>() where T : IProtocolPacket
    {
        if (Type != T.PacketCode)
        {
            throw new InvalidOperationException(
                $"Несоответствие типа пакета: получен {Type}, а запрошена десериализация {typeof(T).Name} (ожидался {T.PacketCode}).");
        }

        return JsonSerializer.Deserialize<T>(Payload, ProtocolJson.Options)
               ?? throw new InvalidDataException(
                   $"Не удалось десериализовать тело пакета {Type} в тип {typeof(T).Name}.");
    }
}

public static class ProtocolJson
{
    public static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = false,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        RespectNullableAnnotations = true,
        RespectRequiredConstructorParameters = true
    };
}