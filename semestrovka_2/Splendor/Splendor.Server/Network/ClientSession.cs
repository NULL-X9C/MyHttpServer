using System.Net.Sockets;
using System.Text.Json;
using Splendor.Protocol.Contracts;
using Splendor.Protocol.Transport;
using Splendor.Server.Room;

namespace Splendor.Server.Network;

internal sealed class ClientSession(ProtocolConnection connection, GameRoom room, CancellationToken stopping)
{
    public bool IsConnected => !connection.IsClosed;

    public async Task RunAsync(CancellationToken loginToken)
    {
        var first = await connection.ReadMessageAsync(loginToken);
        if (first is null)
            return;
        if (first.Value.Type != PacketType.AuthRequest)
        {
            await SendAsync(new AuthResponseDto(false, 0, "Первым пакетом должен быть запрос входа."));
            return;
        }

        AuthRequestDto auth;
        try
        {
            auth = first.Value.Deserialize<AuthRequestDto>();
        }
        catch (Exception ex) when (ex is JsonException or InvalidDataException)
        {
            await SendAsync(new AuthResponseDto(false, 0, "Некорректный формат запроса входа."));
            return;
        }

        try
        {
            if (!await room.JoinAsync(this, auth, loginToken))
                return;

            // Ограничение на время входа не распространяется на ожидание хода.
            while (IsConnected && await connection.ReadMessageAsync(stopping) is { } request)
                await room.HandleAsync(this, request, stopping);
        }
        catch (ObjectDisposedException) when (!IsConnected)
        {
            // При завершении партии сервер закрывает и те сессии, которые ещё ждут команды.
        }
        finally
        {
            await room.LeaveAsync(this);
        }
    }

    public async Task<bool> SendAsync<T>(T message) where T : IProtocolPacket
    {
        if (!IsConnected)
            return false;

        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(stopping);
        timeout.CancelAfter(TimeSpan.FromSeconds(5));
        try
        {
            await connection.SendAsync(message, timeout.Token);
            return true;
        }
        catch (Exception ex) when (ex is IOException or SocketException or ObjectDisposedException or OperationCanceledException)
        {
            // Закрытие также пробуждает ReadMessageAsync и приводит к выходу из комнаты.
            connection.Dispose();
            return false;
        }
    }

    public void Close() => connection.Dispose();
}
