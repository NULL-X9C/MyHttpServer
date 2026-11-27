using System.Net;
using System.Text.RegularExpressions;
using MyHttpServer.Application.DTOs;
using MyHttpServer.Application.Interfaces.Services;
using MyHttpServer.Domain.Models.Entities.Cards.Enums;

namespace MyHttpServer.Application.Services;

public partial class ValidationService : IValidationService
{
    private const int MaxDescriptionLength = 1000;
    private const int MaxStrategyTextLength = 500;
    private const int MaxStrategyRawHtmlLength = 4000;

    [GeneratedRegex(@"^[a-zA-Z0-9._%+-]+@[a-zA-Z0-9.-]+\.[a-zA-Z]{2,}$", RegexOptions.Compiled)]
    private static partial Regex EmailRegex();

    [GeneratedRegex(@"^[a-z0-9]+(?:-[a-z0-9]+)*$", RegexOptions.Compiled)]
    private static partial Regex SlugRegex();

    [GeneratedRegex(@"^(?:[-—]|(?:0\.[1-9]\d?|[1-9]\d?(?:\.\d{1,2})?)s)$", RegexOptions.Compiled)]
    private static partial Regex HitSpeedRegex();

    [GeneratedRegex(@"^(?!.*\.\.)(?:/images/[a-zA-Z0-9._/-]+|https?://\S+)\.(?:png|webp|jpe?g)$",
        RegexOptions.Compiled | RegexOptions.IgnoreCase)]
    private static partial Regex ImageUrlRegex();

    [GeneratedRegex(@"<[^>]*>", RegexOptions.Compiled)]
    private static partial Regex HtmlTagRegex();

    public ValidationResult ValidateLogin(LoginDto dto)
    {
        var errors = new List<string>();

        string email = dto.Email?.Trim() ?? string.Empty;
        if (string.IsNullOrWhiteSpace(email) || email.Length > 100 || !EmailRegex().IsMatch(email))
            errors.Add("Введите корректный Email (до 100 символов).");

        if (string.IsNullOrEmpty(dto.Password) || dto.Password.Length < 4 || dto.Password.Length > 128)
            errors.Add("Пароль должен содержать от 4 до 128 символов.");

        return errors.Count == 0 ? ValidationResult.Success() : ValidationResult.Fail(errors);
    }

    public ValidationResult ValidateCard(SaveCardDto dto)
    {
        var errors = new List<string>();

        string name = dto.Name?.Trim() ?? string.Empty;
        if (name.Length < 2 || name.Length > 100)
            errors.Add("Название карты должно содержать от 2 до 100 символов.");

        string slug = dto.Slug?.Trim() ?? string.Empty;
        if (string.IsNullOrWhiteSpace(slug) || slug.Length > 64 || !SlugRegex().IsMatch(slug))
            errors.Add(
                "Slug должен содержать только строчные латинские буквы, цифры и дефисы (до 64 символов, напр.: hog-rider).");

        if (!Enum.IsDefined(typeof(CardRarity), dto.Rarity))
            errors.Add("Выбрана некорректная редкость карты.");

        if (!Enum.IsDefined(typeof(CardType), dto.Type))
            errors.Add("Выбран некорректный тип карты.");

        if (dto.ElixirCost is < 1 or > 10)
            errors.Add("Стоимость эликсира должна быть от 1 до 10.");

        if (dto.ReleaseYear is < 2016 or > 2030)
            errors.Add("Год выхода карты должен быть в диапазоне 2016–2030.");

        string description = dto.Description?.Trim() ?? string.Empty;
        if (string.IsNullOrWhiteSpace(description) || description.Length > MaxDescriptionLength)
            errors.Add($"Описание карты обязательно и не должно превышать {MaxDescriptionLength} символов.");

        if (!Enum.IsDefined(typeof(CardTargets), dto.Targets))
            errors.Add("Выбраны некорректные цели атаки.");

        if (!Enum.IsDefined(typeof(CardRangeType), dto.RangeType))
            errors.Add("Выбрана некорректная дальность атаки.");

        if (!Enum.IsDefined(typeof(CardMovementSpeed), dto.MovementSpeed))
            errors.Add("Выбрана некорректная скорость передвижения.");

        string hitSpeed = dto.HitSpeed?.Trim() ?? string.Empty;
        if (string.IsNullOrWhiteSpace(hitSpeed) || hitSpeed.Length > 20 || !HitSpeedRegex().IsMatch(hitSpeed))
            errors.Add("Скорость атаки должна быть в формате \"1.6s\", \"0.4s\", \"-\" или \"—\".");

        string iconUrl = dto.IconUrl?.Trim() ?? string.Empty;
        bool hasUploadedFile = !string.IsNullOrWhiteSpace(dto.ImageBase64);

        if (!hasUploadedFile)
        {
            if (string.IsNullOrWhiteSpace(iconUrl))
            {
                errors.Add("Загрузите изображение карты или укажите путь к иконке.");
            }
            else if (iconUrl.Length > 255 || !ImageUrlRegex().IsMatch(iconUrl))
            {
                errors.Add(
                    "Путь к картинке должен быть не длиннее 255 символов, начинаться с /images/ (или https://) и заканчиваться на .png, .webp или .jpg.");
            }
        }

        if (!string.IsNullOrWhiteSpace(dto.CustomStrategyHtml))
        {
            if (dto.CustomStrategyHtml.Length > MaxStrategyRawHtmlLength)
            {
                errors.Add("HTML-разметка экспертной стратегии слишком большая.");
            }
            else
            {
                string plainText = WebUtility.HtmlDecode(HtmlTagRegex().Replace(dto.CustomStrategyHtml, string.Empty))
                    .Trim();
                if (plainText.Length > MaxStrategyTextLength)
                {
                    errors.Add(
                        $"Экспертная стратегия не должна превышать {MaxStrategyTextLength} символов (сейчас: {plainText.Length}).");
                }
            }
        }

        return errors.Count == 0 ? ValidationResult.Success() : ValidationResult.Fail(errors);
    }

    public ValidationResult ValidateCardForm(CreateCardFormDto dto)
    {
        var errors = new List<string>();

        if (dto.CardId <= 0)
            errors.Add("Не указана карточка для привязки формы.");

        if (!Enum.IsDefined(typeof(CardFormType), dto.FormType))
            errors.Add("Выберите корректный тип формы (Evolution или Hero).");

        string title = dto.Title?.Trim() ?? string.Empty;
        if (title.Length < 2 || title.Length > 100)
            errors.Add("Название формы должно содержать от 2 до 100 символов.");

        if (dto.CyclesOrCost is < 1 or > 10)
            errors.Add("Количество циклов или стоимость способности должно быть от 1 до 10.");

        string formIconUrl = dto.FormIconUrl?.Trim() ?? string.Empty;
        if (!string.IsNullOrWhiteSpace(formIconUrl) &&
            (formIconUrl.Length > 255 || !ImageUrlRegex().IsMatch(formIconUrl)))
        {
            errors.Add(
                "Путь к картинке формы должен быть до 255 символов, начинаться с /images/ (или https://) и заканчиваться на .png, .webp или .jpg.");
        }

        string desc = dto.AbilityDescription?.Trim() ?? string.Empty;
        if (string.IsNullOrWhiteSpace(desc))
            errors.Add("Описание способности обязательно для заполнения.");
        else if (desc.Length > 300)
            errors.Add("Описание способности не может превышать 300 символов.");

        return errors.Count == 0 ? ValidationResult.Success() : ValidationResult.Fail(errors);
    }
}
