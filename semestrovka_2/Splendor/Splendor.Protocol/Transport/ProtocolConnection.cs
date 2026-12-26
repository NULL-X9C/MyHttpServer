using System.Net.Security;
using System.Security.Authentication;
using System.Security.Cryptography.X509Certificates;
using System.Text.Json;
using Splendor.Protocol.Contracts;
using Splendor.Protocol.Framing;
using Splendor.Protocol.Security;

namespace Splendor.Protocol.Transport;

public sealed class ProtocolConnection : IAsyncDisposable, IDisposable
{
    private readonly SslStream _sslStream;
    private readonly SemaphoreSlim _writeLock = new(1, 1);
    private readonly CancellationTokenSource _lifetimeCts = new();

    private int _disposed;
    private int _reading;

    private ProtocolConnection(SslStream sslStream)
    {
        if (!sslStream.IsAuthenticated || !sslStream.IsEncrypted)
        {
            throw new InvalidOperationException(
                "ProtocolConnection может быть создан только поверх аутентифицированного и зашифрованного SslStream.");
        }

        _sslStream = sslStream;
        IsEncrypted = true;
        CipherInfo = $"{sslStream.SslProtocol} / {sslStream.NegotiatedCipherSuite}";
    }

    public bool IsEncrypted { get; }

    public bool IsClosed => Volatile.Read(ref _disposed) != 0;

    public string CipherInfo { get; }

    public static Task<ProtocolConnection> ConnectClientTlsAsync(
        Stream networkStream,
        string expectedServerCertSha256,
        string targetHost = "localhost",
        bool allowHostNameMismatch = false,
        bool leaveInnerStreamOpen = false,
        CancellationToken ct = default)
    {
        return ConnectClientTlsAsync(
            networkStream,
            [expectedServerCertSha256],
            targetHost,
            allowHostNameMismatch,
            leaveInnerStreamOpen,
            ct);
    }

    public static async Task<ProtocolConnection> ConnectClientTlsAsync(
        Stream networkStream,
        IEnumerable<string> expectedServerCertSha256List,
        string targetHost = "localhost",
        bool allowHostNameMismatch = false,
        bool leaveInnerStreamOpen = false,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(networkStream);
        ArgumentNullException.ThrowIfNull(expectedServerCertSha256List);
        ArgumentException.ThrowIfNullOrWhiteSpace(targetHost);

        RemoteCertificateValidationCallback validator = TlsCertificateHelper.CreatePinningValidator(
            expectedServerCertSha256List,
            allowHostNameMismatch);

        var sslStream = new SslStream(
            networkStream,
            leaveInnerStreamOpen,
            validator);

        try
        {
            var options = new SslClientAuthenticationOptions
            {
                TargetHost = targetHost,
                EnabledSslProtocols = SslProtocols.Tls12 | SslProtocols.Tls13,
                CertificateRevocationCheckMode = X509RevocationMode.NoCheck
            };

            await sslStream.AuthenticateAsClientAsync(options, ct).ConfigureAwait(false);
            return new ProtocolConnection(sslStream);
        }
        catch
        {
            await sslStream.DisposeAsync().ConfigureAwait(false);
            throw;
        }
    }

    public static async Task<ProtocolConnection> AcceptServerTlsAsync(
        Stream networkStream,
        X509Certificate2 serverCertificate,
        bool leaveInnerStreamOpen = false,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(networkStream);
        ArgumentNullException.ThrowIfNull(serverCertificate);

        var sslStream = new SslStream(networkStream, leaveInnerStreamOpen);

        try
        {
            var options = new SslServerAuthenticationOptions
            {
                ServerCertificate = serverCertificate,
                ClientCertificateRequired = false,
                EnabledSslProtocols = SslProtocols.Tls12 | SslProtocols.Tls13,
                CertificateRevocationCheckMode = X509RevocationMode.NoCheck
            };

            await sslStream.AuthenticateAsServerAsync(options, ct).ConfigureAwait(false);
            return new ProtocolConnection(sslStream);
        }
        catch
        {
            await sslStream.DisposeAsync().ConfigureAwait(false);
            throw;
        }
    }

    public async Task SendAsync<T>(T packet, CancellationToken ct = default) where T : IProtocolPacket
    {
        ArgumentNullException.ThrowIfNull(packet);
        ObjectDisposedException.ThrowIf(IsClosed, this);

        byte[] payloadBytes = JsonSerializer.SerializeToUtf8Bytes(packet, ProtocolJson.Options);

        using var linkedCts = CancellationTokenSource.CreateLinkedTokenSource(ct, _lifetimeCts.Token);
        bool lockAcquired = false;

        try
        {
            await _writeLock.WaitAsync(linkedCts.Token).ConfigureAwait(false);
            lockAcquired = true;

            ObjectDisposedException.ThrowIf(IsClosed, this);

            try
            {
                await PacketFramer.WriteFrameAsync(
                    _sslStream,
                    T.PacketCode,
                    payloadBytes,
                    linkedCts.Token).ConfigureAwait(false);
            }
            catch
            {
                AbortConnection();
                throw;
            }
        }
        catch (OperationCanceledException) when (IsClosed && !ct.IsCancellationRequested)
        {
            throw new ObjectDisposedException(nameof(ProtocolConnection));
        }
        finally
        {
            if (lockAcquired)
            {
                _writeLock.Release();
            }
        }
    }

    public async Task<ProtocolMessage?> ReadMessageAsync(CancellationToken ct = default)
    {
        ObjectDisposedException.ThrowIf(IsClosed, this);

        if (Interlocked.CompareExchange(ref _reading, 1, 0) != 0)
        {
            throw new InvalidOperationException(
                "Параллельное чтение из ProtocolConnection запрещено: SslStream допускает только один активный ReadMessageAsync.");
        }

        using var linkedCts = CancellationTokenSource.CreateLinkedTokenSource(ct, _lifetimeCts.Token);

        try
        {
            ObjectDisposedException.ThrowIf(IsClosed, this);

            RawFrame? frame = await PacketFramer.ReadFrameAsync(_sslStream, linkedCts.Token).ConfigureAwait(false);
            return frame is null ? null : new ProtocolMessage(frame.Value.Type, frame.Value.Payload);
        }
        catch (OperationCanceledException) when (IsClosed && !ct.IsCancellationRequested)
        {
            throw new ObjectDisposedException(nameof(ProtocolConnection));
        }
        catch
        {
            AbortConnection();
            throw;
        }
        finally
        {
            Volatile.Write(ref _reading, 0);
        }
    }

    private void AbortConnection() => Dispose();

    private void CancelLifetimeSafely()
    {
        try
        {
            _lifetimeCts.Cancel();
        }
        catch (AggregateException)
        {
            // Ошибка в обработчике отмены не должна помешать закрытию TLS-потока.
        }
    }

    public void Dispose()
    {
        if (Interlocked.Exchange(ref _disposed, 1) != 0)
        {
            return;
        }

        CancelLifetimeSafely();
        _sslStream.Dispose();
    }

    public async ValueTask DisposeAsync()
    {
        if (Interlocked.Exchange(ref _disposed, 1) != 0)
        {
            return;
        }

        CancelLifetimeSafely();
        await _sslStream.DisposeAsync().ConfigureAwait(false);
    }
}
