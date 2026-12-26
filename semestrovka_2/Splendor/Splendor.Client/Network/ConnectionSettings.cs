using System.ComponentModel.DataAnnotations;

namespace Splendor.Client.Network;

public sealed class ConnectionSettings : IValidatableObject
{
    [Required(ErrorMessage = "Введите никнейм.")]
    [StringLength(24, ErrorMessage = "В никнейме может быть до 24 символов.")]
    public string Nickname { get; set; } = "";

    [Required(ErrorMessage = "Введите почту.")]
    [StringLength(254, ErrorMessage = "В адресе почты может быть до 254 символов.")]
    [EmailAddress(ErrorMessage = "Проверьте адрес почты.")]
    public string Email { get; set; } = "";

    [Required(ErrorMessage = "Введите адрес сервера.")]
    public string Host { get; set; } = "localhost";

    [Range(1, 65535, ErrorMessage = "Порт должен быть от 1 до 65535.")]
    public int Port { get; set; } = 8888;

    [Required(ErrorMessage = "Введите отпечаток сертификата сервера.")]
    [RegularExpression(@"(?:[ :]*[0-9a-fA-F]){64}[ :]*",
        ErrorMessage = "В отпечатке SHA-256 должно быть 64 шестнадцатеричных символа.")]
    public string Fingerprint { get; set; } = "";

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (Uri.CheckHostName(Host.Trim()) == UriHostNameType.Unknown)
        {
            yield return new ValidationResult("Введите IP-адрес или имя сервера без порта и протокола.", [nameof(Host)]);
        }
    }
}
