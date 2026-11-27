using MyHttpServer.Application.DTOs;
using MyHttpServer.Application.Interfaces.Services;
using MyHttpServer.Domain.Models.Auth;
using MyHttpServer.Domain.Models.Entities.Cards;
using MyHttpServer.Framework;
using MyHttpServer.Framework.Attributes;
using MyHttpServer.Framework.Results;
using MyHttpServer.Web.ViewModels;

namespace MyHttpServer.Web.Controllers;

[Controller("admin")]
[Authorize(Roles.Admin)]
public class AdminController : ControllerBase
{
    private readonly ICardService _cardService;
    private readonly IValidationService _validationService;
    private readonly IImageStorageService _imageStorageService;

    public AdminController(
        ICardService cardService,
        IValidationService validationService,
        IImageStorageService imageStorageService)
    {
        _cardService = cardService;
        _validationService = validationService;
        _imageStorageService = imageStorageService;
    }

    [Get("/admin")]
    public async Task<IActionResult> Index()
    {
        List<Card> cards = await _cardService.GetAllForAdminAsync();

        var viewModel = new AdminDashboardViewModel
        {
            AdminUsername = CurrentUser!.Username,
            Cards = cards
        };

        return Page("Views/Admin/Index.html", viewModel);
    }

    [Get("/admin/cards/create")]
    public IActionResult CreateCardPage()
    {
        var viewModel = new EditCardViewModel
        {
            Card = new Card
            {
                ElixirCost = 3,
                ReleaseYear = 2026
            },
            Stats = new CardStat
            {
                HitSpeed = "1.2s"
            }
        };

        return Page("Views/Admin/EditCard.html", viewModel);
    }

    [Get("/admin/cards/edit")]
    public async Task<IActionResult> EditCardPage(int id)
    {
        CardDetailsData? details = await _cardService.GetCardDetailsByIdAsync(id);
        if (details is null)
            return Redirect("/admin");

        var viewModel = new EditCardViewModel
        {
            Card = details.Card,
            Stats = details.Stats,
            Forms = details.Forms
        };

        return Page("Views/Admin/EditCard.html", viewModel);
    }

    [Post("/admin/cards/save")]
    public async Task<IActionResult> SaveCard(SaveCardDto dto)
    {
        dto ??= new SaveCardDto();

        // валидация
        ValidationResult validation = _validationService.ValidateCard(dto);
        if (!validation.IsValid)
            return await SaveCardErrorAsync(dto, validation.AllErrors, validation.Errors);

        // проверка Slug 
        int? excludeId = dto.Id > 0 ? dto.Id : null;
        if (await _cardService.IsSlugTakenAsync(dto.Slug, excludeId))
            return await SaveCardErrorAsync(dto, $"Карта со slug '{dto.Slug}' уже существует.");

        // сохранение картинки 
        string resolvedIconUrl = dto.IconUrl?.Trim() ?? string.Empty;
        if (!string.IsNullOrWhiteSpace(dto.ImageBase64))
        {
            var saveResult = await _imageStorageService.SaveBase64ImageAsync(dto.ImageBase64, dto.ImageExt, dto.Slug);
            if (!saveResult.Success)
                return await SaveCardErrorAsync(dto, saveResult.ErrorMessage!);

            resolvedIconUrl = saveResult.Url!;
        }

        //  запись в бд
        if (dto.Id > 0)
        {
            await _cardService.UpdateCardAsync(dto, resolvedIconUrl);
        }
        else
        {
            await _cardService.CreateCardAsync(dto, resolvedIconUrl);
        }

        if (IsAjaxRequest())
        {
            return Json(new
            {
                success = true,
                redirectUrl = "/admin"
            });
        }

        return Redirect("/admin");
    }

    [Post("/admin/cards/delete")]
    public async Task<IActionResult> DeleteCard(int id)
    {
        await _cardService.DeleteCardAsync(id);
        return Redirect("/admin");
    }

    [Post("/admin/forms/add")]
    public async Task<IActionResult> AddCardForm(CreateCardFormDto dto)
    {
        dto ??= new CreateCardFormDto();

        CardDetailsData? details = await _cardService.GetCardDetailsByIdAsync(dto.CardId);
        if (details is null)
        {
            if (IsAjaxRequest())
            {
                return Json(new
                {
                    success = false,
                    message = "Карта не найдена.",
                    errors = new[] { "Карта не найдена." }
                }, 404);
            }

            return Redirect("/admin");
        }

        ValidationResult validation = _validationService.ValidateCardForm(dto);
        if (!validation.IsValid)
        {
            if (IsAjaxRequest())
            {
                return Json(new
                {
                    success = false,
                    message = validation.AllErrors,
                    errors = validation.Errors
                }, 400);
            }

            return Page("Views/Cards/Details.html", new CardDetailsViewModel
            {
                Card = details.Card,
                Stats = details.Stats,
                Forms = details.Forms,
                ErrorMessage = validation.AllErrors,
                IsAdmin = true
            });
        }

        string formIconUrl = string.IsNullOrWhiteSpace(dto.FormIconUrl)
            ? details.Card.IconUrl
            : dto.FormIconUrl.Trim();

        await _cardService.AddCardFormAsync(dto, formIconUrl);

        string targetSlug = !string.IsNullOrWhiteSpace(dto.CardSlug) ? dto.CardSlug : details.Card.Slug;
        string redirectUrl = $"/cards/details?slug={Uri.EscapeDataString(targetSlug)}";

        if (IsAjaxRequest())
        {
            return Json(new
            {
                success = true,
                redirectUrl
            });
        }

        return Redirect(redirectUrl);
    }

    [Post("/admin/forms/delete")]
    public async Task<IActionResult> DeleteCardForm(int id, int cardId)
    {
        await _cardService.DeleteCardFormAsync(id);

        return cardId > 0
            ? Redirect($"/admin/cards/edit?id={cardId}")
            : Redirect("/admin");
    }

    private async Task<IActionResult> SaveCardErrorAsync(
        SaveCardDto dto,
        string errorMessage,
        IReadOnlyList<string>? errors = null)
    {
        if (IsAjaxRequest())
        {
            return Json(new
            {
                success = false,
                message = errorMessage,
                errors = errors ?? [errorMessage]
            }, 400);
        }

        return await RenderEditWithErrorAsync(dto, errorMessage);
    }

    private async Task<IActionResult> RenderEditWithErrorAsync(SaveCardDto dto, string errorMessage)
    {
        List<CardForm> existingForms = [];
        if (dto.Id > 0)
        {
            CardDetailsData? existing = await _cardService.GetCardDetailsByIdAsync(dto.Id);
            if (existing is not null)
                existingForms = existing.Forms;
        }

        var viewModel = new EditCardViewModel
        {
            Card = new Card
            {
                Id = dto.Id,
                Slug = dto.Slug,
                Name = dto.Name,
                Rarity = dto.Rarity,
                Type = dto.Type,
                ElixirCost = dto.ElixirCost,
                ReleaseYear = dto.ReleaseYear,
                IconUrl = dto.IconUrl,
                Description = dto.Description
            },
            Stats = new CardStat
            {
                CardId = dto.Id,
                Targets = dto.Targets,
                RangeType = dto.RangeType,
                HitSpeed = dto.HitSpeed,
                MovementSpeed = dto.MovementSpeed,
                CustomStrategyHtml = dto.CustomStrategyHtml
            },
            Forms = existingForms,
            ErrorMessage = errorMessage
        };

        return Page("Views/Admin/EditCard.html", viewModel);
    }
}