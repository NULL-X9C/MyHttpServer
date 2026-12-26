using System.Buffers.Binary;
using System.Net;
using System.Net.Sockets;
using System.Security.Authentication;
using System.Security.Cryptography.X509Certificates;
using Splendor.Game;
using Splendor.Protocol.Contracts;
using Splendor.Protocol.Framing;
using Splendor.Protocol.Security;
using Splendor.Protocol.Transport;

Console.OutputEncoding = System.Text.Encoding.UTF8;
Console.WriteLine("=== Проверка Splendor.Protocol (TLS + Certificate Pinning) ===\n");

int t1 = GameCatalog.AllCards.Count(c => c.Tier == 1);
int t2 = GameCatalog.AllCards.Count(c => c.Tier == 2);
int t3 = GameCatalog.AllCards.Count(c => c.Tier == 3);
Console.WriteLine(
    $"[1] Каталог: {GameCatalog.AllCards.Count} карт (Ур.1={t1}, Ур.2={t2}, Ур.3={t3}), {GameCatalog.AllNobles.Count} вельмож — OK");

string testCertPassword = Environment.GetEnvironmentVariable("SPLENDOR_CERT_PASSWORD")
                          ?? Guid.NewGuid().ToString("N");

byte[] serverPfx = TlsCertificateHelper.CreateSelfSignedServerPfx(testCertPassword);
using X509Certificate2 serverCert = TlsCertificateHelper.LoadPfxFromBytes(serverPfx, testCertPassword);
string pinnedSha256 = TlsCertificateHelper.GetSha256Fingerprint(serverCert);

var listener = new TcpListener(IPAddress.Loopback, 0);
listener.Start();
int port = ((IPEndPoint)listener.LocalEndpoint).Port;

var serverTask = Task.Run(async () =>
{
    using TcpClient serverSocket = await listener.AcceptTcpClientAsync();
    serverSocket.NoDelay = true;
    await using var serverConn = await ProtocolConnection.AcceptServerTlsAsync(serverSocket.GetStream(), serverCert);

    ProtocolMessage? authMsg = await serverConn.ReadMessageAsync();
    var auth = authMsg!.Value.Deserialize<AuthRequestDto>();

    await serverConn.SendAsync(new AuthResponseDto(true, 1));
    return auth;
});

using (var clientSocket = new TcpClient { NoDelay = true })
{
    await clientSocket.ConnectAsync(IPAddress.Loopback, port);
    await using var clientConn = await ProtocolConnection.ConnectClientTlsAsync(clientSocket.GetStream(), pinnedSha256);

    await clientConn.SendAsync(new AuthRequestDto("Player1", "p1@itis.ru"));

    ProtocolMessage? respMsg = await clientConn.ReadMessageAsync();
    var resp = respMsg!.Value.Deserialize<AuthResponseDto>();
    var receivedAuth = await serverTask;

    if (!clientConn.IsEncrypted || !resp.Success || resp.PlayerId != 1 || receivedAuth.Nickname != "Player1")
        throw new Exception("Ошибка проверки TLS + Pinning!");

    Console.WriteLine(
        $"[2] TCP + SslStream + Pinning ({clientConn.CipherInfo}): {receivedAuth.Nickname} -> PlayerId={resp.PlayerId} — OK");

    try
    {
        respMsg.Value.Deserialize<ErrorDto>();
        throw new Exception("ОШИБКА: несоответствие PacketType и DTO не поймано!");
    }
    catch (InvalidOperationException)
    {
        Console.WriteLine("[2b] Типобезопасность IProtocolPacket: чтение AuthResponse как ErrorDto отклонено — OK");
    }
}

byte[] oldCertPfx = TlsCertificateHelper.CreateSelfSignedServerPfx(testCertPassword, "OldSplendorServer");
using X509Certificate2 oldCert = TlsCertificateHelper.LoadPfxFromBytes(oldCertPfx, testCertPassword);
string oldPin = TlsCertificateHelper.GetSha256Fingerprint(oldCert);

var rotationServerTask = Task.Run(async () =>
{
    using TcpClient s = await listener.AcceptTcpClientAsync();
    await using var conn = await ProtocolConnection.AcceptServerTlsAsync(s.GetStream(), serverCert);
    await conn.SendAsync(new ErrorDto("rotation-ok"));
});

using (var clientSocket = new TcpClient { NoDelay = true })
{
    await clientSocket.ConnectAsync(IPAddress.Loopback, port);
    await using var clientConn = await ProtocolConnection.ConnectClientTlsAsync(
        clientSocket.GetStream(),
        [oldPin, pinnedSha256]);

    ProtocolMessage? msg = await clientConn.ReadMessageAsync();
    var dto = msg!.Value.Deserialize<ErrorDto>();
    if (dto.Message != "rotation-ok")
        throw new Exception("Ошибка проверки ротации пинов!");

    Console.WriteLine("[3] Ротация сертификата (список доверенных SHA-256 пинов) — OK");

    await rotationServerTask;
}

byte[] mitmPfx = TlsCertificateHelper.CreateSelfSignedServerPfx(testCertPassword, "FakeMitmServer");
using X509Certificate2 mitmCert = TlsCertificateHelper.LoadPfxFromBytes(mitmPfx, testCertPassword);

var mitmServerTask = Task.Run(async () =>
{
    using TcpClient s = await listener.AcceptTcpClientAsync();
    try
    {
        await using var conn = await ProtocolConnection.AcceptServerTlsAsync(s.GetStream(), mitmCert);
        // Держим сокет открытым, чтобы клиент успел прислать TLS Alert (bad_certificate)
        await conn.ReadMessageAsync();
    }
    catch
    {
        // Ожидаемо: клиент разорвёт рукопожатие из-за несовпадения SHA-256 пина
    }
});

using (var clientSocket = new TcpClient { NoDelay = true })
{
    await clientSocket.ConnectAsync(IPAddress.Loopback, port);
    try
    {
        await using var _ = await ProtocolConnection.ConnectClientTlsAsync(clientSocket.GetStream(), pinnedSha256);
        throw new Exception("ОШИБКА: поддельный сертификат MITM не был заблокирован!");
    }
    catch (AuthenticationException)
    {
        Console.WriteLine("[4] Защита от MITM (Certificate Pinning): поддельный сертификат отклонён — OK");
    }
}

await mitmServerTask;
listener.Stop();

using (var wire = new MemoryStream())
{
    await PacketFramer.WriteFrameAsync(wire, PacketType.TakeGems, "{\"gems\":[0,1,2]}"u8.ToArray());
    await PacketFramer.WriteFrameAsync(wire, PacketType.BuyCard, "{\"cardId\":17,\"fromReserved\":false}"u8.ToArray());

    wire.Position = 0;
    using var slowStream = new OneByteAtATimeStream(wire);

    RawFrame? f1 = await PacketFramer.ReadFrameAsync(slowStream);
    RawFrame? f2 = await PacketFramer.ReadFrameAsync(slowStream);
    RawFrame? eof = await PacketFramer.ReadFrameAsync(slowStream);

    if (f1?.Type != PacketType.TakeGems || f2?.Type != PacketType.BuyCard || eof is not null)
        throw new Exception("Ошибка склейки/фрагментации!");

    Console.WriteLine(
        $"[5] Склейка + чтение по 1 байту (ReadExactlyAsync): {f1.Value.Type} | {f2.Value.Type} | EOF=null — OK");
}

using (var dosStream = new MemoryStream(new byte[5]))
{
    byte[] badHeader = new byte[5];
    BinaryPrimitives.WriteInt32BigEndian(badHeader.AsSpan(0, 4), int.MaxValue);
    badHeader[4] = (byte)PacketType.TakeGems;
    dosStream.Write(badHeader);
    dosStream.Position = 0;

    try
    {
        await PacketFramer.ReadFrameAsync(dosStream);
        throw new Exception("ОШИБКА: DoS-пакет на 2 ГБ не был отброшен!");
    }
    catch (InvalidDataException)
    {
        Console.WriteLine("[6] Защита от DoS по памяти (MaxPayloadSize = 64 КБ): длина 2 ГБ отброшена — OK");
    }
}

Console.WriteLine("\nВсе проверки Splendor.Protocol (TLS + Pinning + Framing) успешно пройдены!");

file sealed class OneByteAtATimeStream(Stream inner) : Stream
{
    public override bool CanRead => true;
    public override bool CanSeek => false;
    public override bool CanWrite => false;
    public override long Length => throw new NotSupportedException();

    public override long Position
    {
        get => throw new NotSupportedException();
        set => throw new NotSupportedException();
    }

    public override void Flush() => throw new NotSupportedException();
    public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
    public override void SetLength(long value) => throw new NotSupportedException();
    public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
    public override int Read(byte[] buffer, int offset, int count) => inner.Read(buffer, offset, Math.Min(1, count));

    public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default) =>
        inner.ReadAsync(buffer.Slice(0, Math.Min(1, buffer.Length)), cancellationToken);
}