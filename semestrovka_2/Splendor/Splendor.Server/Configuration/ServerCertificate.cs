using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using Splendor.Protocol.Security;

namespace Splendor.Server.Configuration;

public static class ServerCertificate
{
    public static X509Certificate2 Open(ServerOptions options)
    {
        if (options.UseDevEphemeralCert)
        {
            string temporaryPassword =
                Convert.ToHexString(
                    RandomNumberGenerator.GetBytes(32));

            byte[] bytes =
                TlsCertificateHelper.CreateSelfSignedServerPfx(
                    temporaryPassword,
                    additionalDnsNames: options.AdditionalDnsNames,
                    additionalIpAddresses: options.AdditionalIpAddresses);

            return TlsCertificateHelper.LoadPfxFromBytes(
                bytes,
                temporaryPassword);
        }

        if (string.IsNullOrWhiteSpace(options.CertPassword))
        {
            throw new ArgumentException(
                "Задайте SPLENDOR_CERT_PASSWORD или запустите с --dev-ephemeral-cert.");
        }

        return TlsCertificateHelper.LoadOrCreateServerCertificate(
            options.CertPath,
            options.CertPassword,
            additionalDnsNames: options.AdditionalDnsNames,
            additionalIpAddresses: options.AdditionalIpAddresses);
    }
}