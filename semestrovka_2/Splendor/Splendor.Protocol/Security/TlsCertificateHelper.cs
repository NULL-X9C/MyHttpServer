using System.Net;
using System.Net.Security;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;

namespace Splendor.Protocol.Security;

public static class TlsCertificateHelper
{
    public static byte[] CreateSelfSignedServerPfx(
        string password,
        string commonName = "SplendorServer",
        int validDays = 365,
        IEnumerable<string>? additionalDnsNames = null,
        IEnumerable<IPAddress>? additionalIpAddresses = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(password);
        ArgumentException.ThrowIfNullOrWhiteSpace(commonName);

        if (validDays <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(validDays),
                "Срок действия сертификата должен быть больше 0 дней.");
        }

        using var rsa = RSA.Create(2048);

        var request = new CertificateRequest(
            $"CN={commonName}",
            rsa,
            HashAlgorithmName.SHA256,
            RSASignaturePadding.Pkcs1);

        request.CertificateExtensions.Add(
            new X509BasicConstraintsExtension(
                certificateAuthority: false,
                hasPathLengthConstraint: false,
                pathLengthConstraint: 0,
                critical: true));

        request.CertificateExtensions.Add(
            new X509KeyUsageExtension(
                X509KeyUsageFlags.DigitalSignature | X509KeyUsageFlags.KeyEncipherment,
                critical: true));

        request.CertificateExtensions.Add(
            new X509EnhancedKeyUsageExtension(
                new OidCollection { new("1.3.6.1.5.5.7.3.1") },
                critical: false));

        var dnsNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "localhost" };
        if (additionalDnsNames is not null)
        {
            foreach (string dns in additionalDnsNames)
            {
                if (!string.IsNullOrWhiteSpace(dns))
                {
                    dnsNames.Add(dns.Trim());
                }
            }
        }

        var ipAddresses = new HashSet<IPAddress> { IPAddress.Loopback, IPAddress.IPv6Loopback };
        if (additionalIpAddresses is not null)
        {
            foreach (IPAddress ip in additionalIpAddresses)
            {
                ipAddresses.Add(ip);
            }
        }

        var sanBuilder = new SubjectAlternativeNameBuilder();
        foreach (string dns in dnsNames)
        {
            sanBuilder.AddDnsName(dns);
        }

        foreach (IPAddress ip in ipAddresses)
        {
            sanBuilder.AddIpAddress(ip);
        }

        request.CertificateExtensions.Add(sanBuilder.Build());

        DateTimeOffset now = DateTimeOffset.UtcNow;
        using X509Certificate2 cert = request.CreateSelfSigned(now.AddMinutes(-5), now.AddDays(validDays));

        return cert.Export(X509ContentType.Pfx, password);
    }

    public static X509Certificate2 LoadOrCreateServerCertificate(
        string pfxPath,
        string password,
        string commonName = "SplendorServer",
        int validDays = 365,
        IEnumerable<string>? additionalDnsNames = null,
        IEnumerable<IPAddress>? additionalIpAddresses = null,
        bool regenerateIfExpired = true)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(pfxPath);
        ArgumentException.ThrowIfNullOrWhiteSpace(password);

        if (File.Exists(pfxPath))
        {
            X509Certificate2 existing = LoadPfxFromFile(pfxPath, password);
            if (!existing.HasPrivateKey)
            {
                existing.Dispose();

                throw new CryptographicException(
                    "Сертификат сервера не содержит закрытого ключа.");
            }

            if (IsWithinValidityPeriod(existing))
            {
                return existing;
            }

            existing.Dispose();
            if (!regenerateIfExpired)
            {
                throw new CryptographicException($"Срок действия сертификата '{pfxPath}' истёк (или ещё не наступил).");
            }
        }

        string? directory = Path.GetDirectoryName(pfxPath);
        if (!string.IsNullOrEmpty(directory))
        {
            Directory.CreateDirectory(directory);
        }

        byte[] pfxBytes = CreateSelfSignedServerPfx(
            password,
            commonName,
            validDays,
            additionalDnsNames,
            additionalIpAddresses);

        File.WriteAllBytes(pfxPath, pfxBytes);
        return LoadPfxFromFile(pfxPath, password);
    }

    /// <summary>
    /// Загружает сертификат из .pfx-файла без избыточного флага Exportable.
    /// UserKeySet обеспечивает работу Windows SChannel без установки сертификата в доверенные корни ОС.
    /// </summary>
    public static X509Certificate2 LoadPfxFromFile(string pfxPath, string password)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(pfxPath);
        ArgumentException.ThrowIfNullOrWhiteSpace(password);

        return X509CertificateLoader.LoadPkcs12FromFile(
            pfxPath,
            password,
            X509KeyStorageFlags.UserKeySet);
    }

    /// <summary>
    /// Загружает сертификат из массива байт .pfx без флага Exportable (удобно для консольной проверки).
    /// </summary>
    public static X509Certificate2 LoadPfxFromBytes(byte[] pfxBytes, string password)
    {
        ArgumentNullException.ThrowIfNull(pfxBytes);
        ArgumentException.ThrowIfNullOrWhiteSpace(password);

        return X509CertificateLoader.LoadPkcs12(
            pfxBytes,
            password,
            X509KeyStorageFlags.UserKeySet);
    }

    /// <summary>
    /// Проверяет, находится ли текущее UTC-время в интервале [NotBefore; NotAfter] сертификата.
    /// </summary>
    public static bool IsWithinValidityPeriod(X509Certificate2 certificate, DateTime? utcNow = null)
    {
        ArgumentNullException.ThrowIfNull(certificate);

        DateTime now = utcNow ?? DateTime.UtcNow;
        return now >= certificate.NotBefore.ToUniversalTime()
               && now <= certificate.NotAfter.ToUniversalTime();
    }

    /// <summary>
    /// Возвращает SHA-256 отпечаток сертификата в верхнем регистре (64 hex-символа) для Certificate Pinning.
    /// </summary>
    public static string GetSha256Fingerprint(X509Certificate certificate)
    {
        ArgumentNullException.ThrowIfNull(certificate);

        byte[] hash = certificate.GetCertHash(HashAlgorithmName.SHA256);
        return Convert.ToHexString(hash);
    }

    /// <summary>
    /// Упрощённая перегрузка Certificate Pinning для одного ожидаемого SHA-256 отпечатка.
    /// </summary>
    public static RemoteCertificateValidationCallback CreatePinningValidator(
        string expectedSha256Fingerprint,
        bool allowHostNameMismatch = false)
    {
        return CreatePinningValidator([expectedSha256Fingerprint], allowHostNameMismatch);
    }

    /// <summary>
    /// Создаёт коллбэк проверки сертификата сервера с поддержкой ротации (несколько доверенных SHA-256 отпечатков).
    /// Проверяет: наличие сертификата, допустимые SslPolicyErrors, статус цепочки (только UntrustedRoot),
    /// срок действия (NotBefore/NotAfter) и точное совпадение SHA-256 отпечатка.
    /// </summary>
    public static RemoteCertificateValidationCallback CreatePinningValidator(
        IEnumerable<string> expectedSha256Fingerprints,
        bool allowHostNameMismatch = false)
    {
        ArgumentNullException.ThrowIfNull(expectedSha256Fingerprints);

        List<byte[]> expectedHashes = [];
        foreach (string fp in expectedSha256Fingerprints)
        {
            if (string.IsNullOrWhiteSpace(fp))
            {
                throw new ArgumentException("SHA-256 отпечаток не может быть пустым.",
                    nameof(expectedSha256Fingerprints));
            }

            string normalized = fp.Replace(":", string.Empty).Replace(" ", string.Empty).Trim();
            byte[] hash = Convert.FromHexString(normalized);

            if (hash.Length != SHA256.HashSizeInBytes)
            {
                throw new ArgumentException(
                    $"Ожидался SHA-256 отпечаток длиной 64 hex-символа (32 байта), получено {hash.Length} байт.",
                    nameof(expectedSha256Fingerprints));
            }

            expectedHashes.Add(hash);
        }

        if (expectedHashes.Count == 0)
        {
            throw new ArgumentException(
                "Необходимо указать минимум один SHA-256 отпечаток для Certificate Pinning.",
                nameof(expectedSha256Fingerprints));
        }

        // Для самоподписанного сертификата ожидаема только ошибка недоверенного корня (RemoteCertificateChainErrors).
        // RemoteCertificateNotAvailable запрещена всегда; RemoteCertificateNameMismatch — запрещена по умолчанию.
        SslPolicyErrors allowedPolicyErrors = SslPolicyErrors.RemoteCertificateChainErrors;
        if (allowHostNameMismatch)
        {
            allowedPolicyErrors |= SslPolicyErrors.RemoteCertificateNameMismatch;
        }

        return (_, certificate, chain, sslPolicyErrors) =>
        {
            if (certificate is null)
            {
                return false;
            }

            if ((sslPolicyErrors & SslPolicyErrors.RemoteCertificateNotAvailable) != 0)
            {
                return false;
            }

            if ((sslPolicyErrors & ~allowedPolicyErrors) != 0)
            {
                return false;
            }

            // При ошибке цепочки допускаем ТОЛЬКО UntrustedRoot (следствие самоподписанного сертификата),
            // но отклоняем битую подпись, просроченный срок, некорректные ограничения и отзыв.
            if ((sslPolicyErrors & SslPolicyErrors.RemoteCertificateChainErrors) != 0)
            {
                if (chain is null)
                {
                    return false;
                }

                foreach (X509ChainStatus status in chain.ChainStatus)
                {
                    if (status.Status != X509ChainStatusFlags.NoError
                        && status.Status != X509ChainStatusFlags.UntrustedRoot)
                    {
                        return false;
                    }
                }
            }

            bool ownsCertCopy = false;
            X509Certificate2? cert2 = certificate as X509Certificate2;
            if (cert2 is null)
            {
                cert2 = X509CertificateLoader.LoadCertificate(certificate.GetRawCertData());
                ownsCertCopy = true;
            }

            try
            {
                if (!IsWithinValidityPeriod(cert2))
                {
                    return false;
                }

                byte[] actualHash = cert2.GetCertHash(HashAlgorithmName.SHA256);
                foreach (byte[] expectedHash in expectedHashes)
                {
                    if (CryptographicOperations.FixedTimeEquals(actualHash, expectedHash))
                    {
                        return true;
                    }
                }

                return false;
            }
            finally
            {
                if (ownsCertCopy)
                {
                    cert2.Dispose();
                }
            }
        };
    }
}