using System.Net.Sockets;
using System.Security.Cryptography;
using Splendor.Protocol.Security;
using Splendor.Server.Configuration;
using Splendor.Server.Network;

Console.OutputEncoding = System.Text.Encoding.UTF8;
if (args.Contains("--help"))
{
    Console.WriteLine("""
        Splendor.Server [--port 8888] [--target-points 15] [--seed N]
            [--dev-ephemeral-cert | --cert-path certs/splendor-server.pfx]
            [--san-ip IP] [--san-dns NAME]
        --port и --target-points имеют приоритет над SPLENDOR_PORT и SPLENDOR_TARGET_POINTS.
        Цель партии от 1 до 100 очков. По умолчанию 15.
        Путь к PFX можно задать через SPLENDOR_CERT_PATH. Для пароля используйте
        SPLENDOR_CERT_PASSWORD или --cert-password. Для временного сертификата пароль не нужен.
        Для игры по локальной сети укажите адрес сервера в --san-ip при создании сертификата.
        """);
    return 0;
}

using var stopping = new CancellationTokenSource();
Console.CancelKeyPress += (_, e) =>
{
    e.Cancel = true;
    stopping.Cancel();
};

try
{
    var options = ServerOptions.Parse(args);
    using var certificate = ServerCertificate.Open(options);
    Console.WriteLine(options.UseDevEphemeralCert
        ? "Временный сертификат. При перезапуске отпечаток изменится."
        : $"Сертификат сервера {Path.GetFullPath(options.CertPath)}");
    Console.WriteLine($"SHA-256 {TlsCertificateHelper.GetSha256Fingerprint(certificate)}");
    Console.WriteLine($"Цель партии — {options.TargetPoints} очк.");
    var server = new GameServer(options, certificate);
    await server.RunAsync(stopping.Token);
    return 0;
}
catch (Exception ex) when (ex is ArgumentException or CryptographicException or IOException
                           or UnauthorizedAccessException or SocketException)
{
    Console.Error.WriteLine($"Сервер не запущен. {ex.Message}");
    return 1;
}
