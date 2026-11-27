using System.Security.Cryptography;
using System.Text;
using MyHttpServer.Application.Interfaces.Repositories;
using MyHttpServer.Application.Interfaces.Services;
using MyHttpServer.Domain.Models.Auth;
using MyHttpServer.Domain.Models.Entities;

namespace MyHttpServer.Application.Services;

public class AuthService : IAuthService
{
    public const string SessionCookieName = "clash_session";

    private const int SaltSize = 16;          // 128 бит 
    private const int HashSize = 32;          // 256 бит 
    private const int Iterations = 100_000;   // число итераций PBKDF2
    private static readonly TimeSpan SessionLifetime = TimeSpan.FromHours(12);

    private readonly IUserRepository _userRepository;
    private readonly ISessionRepository _sessionRepository;

    public AuthService(IUserRepository userRepository, ISessionRepository sessionRepository)
    {
        ArgumentNullException.ThrowIfNull(userRepository);
        ArgumentNullException.ThrowIfNull(sessionRepository);
        _userRepository = userRepository;
        _sessionRepository = sessionRepository;
    }

    public async Task<LoginResult> LoginAsync(
        string email,
        string password,
        CancellationToken cancellationToken = default)
    {
        User? user = await _userRepository.GetByEmailAsync(email, cancellationToken);
        if (user is null || !VerifyPassword(password, user.PasswordHash))
            return LoginResult.Fail("Неверный email или пароль.");

        string rawToken = Convert.ToHexString(RandomNumberGenerator.GetBytes(32)).ToLowerInvariant();
        string tokenHash = ComputeTokenHash(rawToken);

        var sessionEntity = new UserSessionEntity
        {
            TokenHash = tokenHash,
            UserId = user.Id,
            ExpiresAt = DateTime.UtcNow.Add(SessionLifetime)
        };

        await _sessionRepository.AddAsync(sessionEntity, cancellationToken);

        return LoginResult.Ok(rawToken, (int)SessionLifetime.TotalSeconds);
    }

    public async Task LogoutAsync(string? token, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(token))
            return;

        string tokenHash = ComputeTokenHash(token);
        UserSessionEntity? session = await _sessionRepository.GetByTokenHashAsync(tokenHash, cancellationToken);
        if (session is not null)
        {
            await _sessionRepository.DeleteByIdAsync(session.Id, cancellationToken);
        }
    }

    public async Task<UserSession?> GetSessionAsync(string? token, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(token))
            return null;

        string tokenHash = ComputeTokenHash(token);
        UserSessionEntity? sessionEntity = await _sessionRepository.GetByTokenHashAsync(tokenHash, cancellationToken);
        if (sessionEntity is null)
            return null;

        DateTime expiresAtUtc = DateTime.SpecifyKind(sessionEntity.ExpiresAt, DateTimeKind.Utc);
        if (expiresAtUtc <= DateTime.UtcNow)
        {
            await _sessionRepository.DeleteByIdAsync(sessionEntity.Id, cancellationToken);
            return null;
        }

        User? user = await _userRepository.GetByIdAsync(sessionEntity.UserId, cancellationToken);
        if (user is null)
        {
            await _sessionRepository.DeleteByIdAsync(sessionEntity.Id, cancellationToken);
            return null;
        }

        return new UserSession(user.Id, user.Username, user.Role, new DateTimeOffset(expiresAtUtc));
    }

    public async Task<bool> IsAdminAsync(string? token, CancellationToken cancellationToken = default)
    {
        UserSession? session = await GetSessionAsync(token, cancellationToken);
        return session is not null && session.Role.Equals(Roles.Admin, StringComparison.OrdinalIgnoreCase);
    }

    public Task CleanupExpiredSessionsAsync(CancellationToken cancellationToken = default) =>
        _sessionRepository.DeleteExpiredAsync(cancellationToken);

    public string HashPassword(string password)
    {
        ArgumentException.ThrowIfNullOrEmpty(password);

        byte[] salt = RandomNumberGenerator.GetBytes(SaltSize);
        byte[] hash = Rfc2898DeriveBytes.Pbkdf2(
            password,
            salt,
            Iterations,
            HashAlgorithmName.SHA256,
            HashSize);

        return $"{Iterations}.{Convert.ToBase64String(salt)}.{Convert.ToBase64String(hash)}";
    }

    public bool VerifyPassword(string password, string storedHash)
    {
        if (string.IsNullOrEmpty(password) || string.IsNullOrWhiteSpace(storedHash))
            return false;

        string[] parts = storedHash.Split('.');
        if (parts.Length != 3 || !int.TryParse(parts[0], out int iterations) || iterations <= 0)
            return false;

        try
        {
            byte[] salt = Convert.FromBase64String(parts[1]);
            byte[] expectedHash = Convert.FromBase64String(parts[2]);

            byte[] actualHash = Rfc2898DeriveBytes.Pbkdf2(
                password,
                salt,
                iterations,
                HashAlgorithmName.SHA256,
                expectedHash.Length);

            return CryptographicOperations.FixedTimeEquals(actualHash, expectedHash);
        }
        catch (FormatException)
        {
            return false;
        }
    }

    public async Task EnsureDefaultAdminAsync(CancellationToken cancellationToken = default)
    {
        User? existingAdmin = await _userRepository.GetByEmailAsync("admin@clash.ru", cancellationToken);
        if (existingAdmin is not null)
            return;

        var admin = new User
        {
            Username = "admin",
            Email = "admin@clash.ru",
            PasswordHash = HashPassword("admin123"),
            Role = Roles.Admin
        };

        await _userRepository.AddAsync(admin, cancellationToken);
    }

    private static string ComputeTokenHash(string rawToken)
    {
        byte[] hashBytes = SHA256.HashData(Encoding.UTF8.GetBytes(rawToken));
        return Convert.ToHexString(hashBytes).ToLowerInvariant();
    }
}