using MyHttpServer.Application.DTOs;

namespace MyHttpServer.Web.ViewModels;

public class CatalogViewModel
{
    public List<CardCatalogDto> Cards { get; set; } = new();
    public bool IsAdmin { get; set; }
}