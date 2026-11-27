using MyHttpServer.Domain.Models.Auth;

namespace MyHttpServer.Application.Interfaces.Services;

public interface IAuthService
{
    Task<LoginResult> LoginAsync(string email, string password, CancellationToken cancellationToken = default);
    Task LogoutAsync(string? token, CancellationToken cancellationToken = default);
    Task<UserSession?> GetSessionAsync(string? token, CancellationToken cancellationToken = default);
    Task<bool> IsAdminAsync(string? token, CancellationToken cancellationToken = default);
    Task CleanupExpiredSessionsAsync(CancellationToken cancellationToken = default);

    string HashPassword(string password);
    bool VerifyPassword(string password, string storedHash);
    Task EnsureDefaultAdminAsync(CancellationToken cancellationToken = default);
}