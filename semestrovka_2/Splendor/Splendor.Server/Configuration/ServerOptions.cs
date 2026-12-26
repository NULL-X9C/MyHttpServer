using System.Net;
using Splendor.Game;

namespace Splendor.Server.Configuration;

public sealed class ServerOptions
{
    public const int DefaultPort = 8888;
    public const string DefaultCertPath = "certs/splendor-server.pfx";

    private const int MaxPort = 65535;
    private const int MaxTargetPoints = 100;

    public int Port { get; init; } = DefaultPort;

    public int TargetPoints { get; init; } = GameCatalog.DefaultTargetPoints;

    public string CertPath { get; init; } = DefaultCertPath;

    public string? CertPassword { get; init; }

    public bool UseDevEphemeralCert { get; init; }

    public int? RandomSeed { get; init; }

    public IReadOnlyList<string> AdditionalDnsNames { get; init; } = Array.Empty<string>();

    public IReadOnlyList<IPAddress> AdditionalIpAddresses { get; init; } = Array.Empty<IPAddress>();

    public static ServerOptions Parse(string[] args)
    {
        int? port = null;
        int? targetPoints = null;
        string? certPath = null;
        string? certPassword = null;
        bool useDevEphemeralCert = false;
        int? seed = null;
        var dnsNames = new List<string>();
        var ipAddresses = new List<IPAddress>();

        for (int i = 0; i < args.Length; i++)
        {
            string arg = args[i];

            switch (arg)
            {
                case "--port":
                    port = ParseInt(ReadValue(args, ref i), arg, 1, MaxPort);
                    break;

                case "--target-points":
                    targetPoints = ParseInt(ReadValue(args, ref i), arg, 1, MaxTargetPoints);
                    break;

                case "--cert-path":
                    certPath = ReadValue(args, ref i);
                    break;

                case "--cert-password":
                    certPassword = ReadValue(args, ref i);
                    break;

                case "--dev-ephemeral-cert":
                    useDevEphemeralCert = true;
                    break;

                case "--seed":
                    seed = ParseInt(ReadValue(args, ref i), arg, int.MinValue, int.MaxValue);
                    break;

                case "--san-dns":
                    dnsNames.Add(ReadValue(args, ref i));
                    break;

                case "--san-ip":
                    string ipText = ReadValue(args, ref i);

                    if (!IPAddress.TryParse(ipText, out IPAddress? ip))
                    {
                        throw new ArgumentException(
                            $"Некорректный IP-адрес для --san-ip: '{ipText}'.");
                    }

                    ipAddresses.Add(ip);
                    break;

                default:
                    throw new ArgumentException(
                        $"Неизвестный аргумент запуска: '{arg}'.");
            }
        }

        return new ServerOptions
        {
            Port = port ?? ReadEnvInt("SPLENDOR_PORT", DefaultPort, MaxPort),
            TargetPoints = targetPoints
                ?? ReadEnvInt("SPLENDOR_TARGET_POINTS", GameCatalog.DefaultTargetPoints, MaxTargetPoints),
            CertPath = certPath ?? Environment.GetEnvironmentVariable("SPLENDOR_CERT_PATH") ?? DefaultCertPath,
            CertPassword = certPassword ?? Environment.GetEnvironmentVariable("SPLENDOR_CERT_PASSWORD"),
            UseDevEphemeralCert = useDevEphemeralCert,
            RandomSeed = seed,
            AdditionalDnsNames = dnsNames.AsReadOnly(),
            AdditionalIpAddresses = ipAddresses.AsReadOnly()
        };
    }

    private static string ReadValue(string[] args, ref int index)
    {
        string optionName = args[index];
        if (index + 1 >= args.Length || args[index + 1].StartsWith("--", StringComparison.Ordinal))
        {
            throw new ArgumentException(
                $"Для аргумента {optionName} не указано значение.");
        }

        string value = args[++index];

        if (string.IsNullOrWhiteSpace(value))
        {
            throw new ArgumentException(
                $"Значение аргумента {optionName} не может быть пустым.");
        }

        return value;
    }

    private static int ParseInt(string raw, string name, int min, int max)
    {
        if (!int.TryParse(raw, out int parsed) || parsed < min || parsed > max)
        {
            throw new ArgumentException($"Для {name} укажите целое число от {min} до {max}.");
        }

        return parsed;
    }

    private static int ReadEnvInt(string name, int defaultValue, int max)
    {
        string? raw = Environment.GetEnvironmentVariable(name);
        return string.IsNullOrWhiteSpace(raw) ? defaultValue : ParseInt(raw, name, 1, max);
    }
}
