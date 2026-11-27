using MyHttpServer.Application.DTOs;
using MyHttpServer.Application.Interfaces.Services;
using MyHttpServer.Domain.Models.Auth;
using MyHttpServer.Framework;
using MyHttpServer.Framework.Attributes;
using MyHttpServer.Framework.Results;
using MyHttpServer.Web.ViewModels;

namespace MyHttpServer.Web.Controllers;

[Controller("cards")]
public class CardsController : ControllerBase
{
    private readonly ICardService _cardService;

    public CardsController(ICardService cardService)
    {
        _cardService = cardService;
    }

    [Get("/")]
    public IActionResult Root()
    {
        return Redirect("/cards");
    }

    [Get("/cards")]
    public async Task<IActionResult> Index(
        string? search = null,
        string? rarity = null,
        string? elixir = null,
        string? sort = null,
        string? form = null)
    {
        List<CardCatalogDto> cards = await _cardService.GetCatalogCardsAsync(search, rarity, elixir, sort, form);

        var viewModel = new CatalogViewModel
        {
            Cards = cards,
            IsAdmin = CurrentUser?.IsInRole(Roles.Admin) == true
        };

        return Page("Views/Cards/Index.html", viewModel);
    }

    [Get("/cards/details")]
    public async Task<IActionResult> Details(string? slug)
    {
        if (string.IsNullOrWhiteSpace(slug))
            return Redirect("/cards");

        CardDetailsData? details = await _cardService.GetCardDetailsBySlugAsync(slug);
        if (details is null)
        {
            Context.Response.StatusCode = 404;
            return Html("""
                <h1>404 — Карта не найдена</h1>
                <p>Запрошенная карта отсутствует в библиотеке.</p>
                <p><a href="/cards">Вернуться в каталог карт</a></p>
                """);
        }

        var viewModel = new CardDetailsViewModel
        {
            Card = details.Card,
            Stats = details.Stats,
            Forms = details.Forms,
            IsAdmin = CurrentUser?.IsInRole(Roles.Admin) == true
        };

        return Page("Views/Cards/Details.html", viewModel);
    }
}