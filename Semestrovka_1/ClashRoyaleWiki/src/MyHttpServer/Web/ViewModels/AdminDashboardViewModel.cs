using MyHttpServer.Domain.Models.Entities.Cards;

namespace MyHttpServer.Web.ViewModels;

public class AdminDashboardViewModel
{
    public string AdminUsername { get; set; } = "admin";
    public List<Card> Cards { get; set; } = [];
    public int TotalCards => Cards.Count;
    public bool HasCards => Cards.Count > 0;
}