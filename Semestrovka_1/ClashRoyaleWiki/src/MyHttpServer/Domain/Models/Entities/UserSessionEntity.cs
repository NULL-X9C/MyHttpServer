namespace MyHttpServer.Domain.Models.Entities;

public class UserSessionEntity
{
    public int Id { get; set; }
    public string TokenHash { get; set; } = string.Empty;
    public int UserId { get; set; }
    public DateTime ExpiresAt { get; set; }
}