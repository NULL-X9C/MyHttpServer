using System.Net.Sockets;
using System.Security.Authentication;
using System.Text.Json;
using Splendor.Protocol.Contracts;
using Splendor.Protocol.Transport;

namespace Splendor.Client.Network;

public sealed class ClientSession
{
    private ProtocolConnection? _connection;
    public SessionState State { get; } = new();
    public string? ConnectionError { get; private set; }
    public bool Sending { get; private set; }

    public async Task RunAsync(ConnectionSettings settings, Action changed, CancellationToken ct)
    {
        using var socket = new TcpClient();
        socket.NoDelay = true;
        using var login = CancellationTokenSource.CreateLinkedTokenSource(ct);
        login.CancelAfter(TimeSpan.FromSeconds(15));
        try
        {
            string host = settings.Host.Trim();
            await socket.ConnectAsync(host, settings.Port, login.Token);
            await using var connection = await ProtocolConnection.ConnectClientTlsAsync(
                socket.GetStream(), settings.Fingerprint, targetHost: host, ct: login.Token);

            await connection.SendAsync(new AuthRequestDto(settings.Nickname.Trim(), settings.Email.Trim()), login.Token);
            _connection = connection;

            while (State.Result is null)
            {
                var token = State.PlayerId is null ? login.Token : ct;
                var message = await connection.ReadMessageAsync(token);
                token.ThrowIfCancellationRequested();
                if (message is null)
                {
                    ConnectionError = "Сервер закрыл соединение.";
                    return;
                }

                State.Apply(message.Value);
                if (message.Value.Type == PacketType.AnimationEvent)
                    continue; 

                Sending = false;
                if (State.PlayerId is null)
                {
                    ConnectionError = State.Error;
                    return;
                }

                changed();
            }
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            ConnectionError = "Сервер не ответил за 15 секунд. Проверьте адрес и порт.";
        }
        catch (AuthenticationException)
        {
            ConnectionError = "Не удалось установить TLS-соединение. Проверьте имя сервера и отпечаток сертификата.";
        }
        catch (Exception ex) when (ex is JsonException or InvalidDataException)
        {
            ConnectionError = "Сервер прислал некорректное сообщение. Проверьте версию протокола.";
        }
        catch (Exception ex) when (ex is SocketException or IOException or ObjectDisposedException or OperationCanceledException)
        {
            if (!ct.IsCancellationRequested)
                ConnectionError = State.PlayerId is null ? "Не удалось подключиться. Проверьте адрес и порт." : "Соединение потеряно.";
        }
        finally
        {
            _connection = null;
            Sending = false;
        }
    }

    public async Task SendAsync<T>(T action, CancellationToken ct) where T : IProtocolPacket
    {
        if (Sending || _connection is null || State.Result is not null || ct.IsCancellationRequested)
            return;

        Sending = true;
        try
        {
            await _connection.SendAsync(action, ct);
        }
        catch (Exception ex) when (ex is IOException or SocketException or ObjectDisposedException or OperationCanceledException)
        {
            // При сбое записи ProtocolConnection закрывает поток. Цикл чтения завершит сеанс.
        }
    }
}
