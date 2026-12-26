using System.Net;
using System.Net.Sockets;
using System.Security.Authentication;
using System.Security.Cryptography.X509Certificates;
using Splendor.Protocol.Transport;
using Splendor.Server.Configuration;
using Splendor.Server.Room;

namespace Splendor.Server.Network;

/// <summary>Принимает подключения</summary>
public sealed class GameServer(ServerOptions options, X509Certificate2 certificate)
{
    private readonly GameRoom _room = new(options);
    private readonly TcpListener _listener = TcpListener.Create(options.Port);
    public int Port => ((IPEndPoint)_listener.LocalEndpoint).Port;

    public async Task RunAsync(CancellationToken ct)
    {
        using var stopping = CancellationTokenSource.CreateLinkedTokenSource(ct);
        var sessions = new HashSet<Task>();
        _listener.Start();
        Console.WriteLine($"Сервер запущен на порту {Port}. Для остановки нажмите Ctrl+C.");
        try
        {
            while (!ct.IsCancellationRequested)
            {
                TcpClient socket = await _listener.AcceptTcpClientAsync(ct);
                // Коллекцией владеет только цикл приёма, завершённые задачи больше не нужны.
                sessions.RemoveWhere(task => task.IsCompleted);
                sessions.Add(ServeAsync(socket, stopping.Token));
            }
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested) { }
        finally
        {
            _listener.Stop();
            await stopping.CancelAsync();
            await Task.WhenAll(sessions);
        }
    }

    private async Task ServeAsync(TcpClient socket, CancellationToken ct)
    {
        using (socket)
        {
            try
            {
                socket.NoDelay = true;
                using var login = CancellationTokenSource.CreateLinkedTokenSource(ct);
                login.CancelAfter(TimeSpan.FromSeconds(15));
                await using var connection = await ProtocolConnection.AcceptServerTlsAsync(
                    socket.GetStream(), certificate, ct: login.Token);
                var session = new ClientSession(connection, _room, ct);
                await session.RunAsync(login.Token);
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested) { }
            catch (Exception ex) when (ex is AuthenticationException or SocketException or IOException
                                       or ObjectDisposedException or InvalidDataException or OperationCanceledException)
            {
                if (!ct.IsCancellationRequested)
                    Console.WriteLine($"Соединение завершено ({ex.GetType().Name}).");
            }
            catch (Exception ex)
            {
                // Сбой одной сессии не останавливает приём остальных клиентов.
                Console.Error.WriteLine($"Ошибка клиентской сессии: {ex}");
            }
        }
    }
}
