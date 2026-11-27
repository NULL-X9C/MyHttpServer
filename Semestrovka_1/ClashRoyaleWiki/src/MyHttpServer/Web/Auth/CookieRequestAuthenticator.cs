using System.Net;
using MyHttpServer.Application.Interfaces.Services;
using MyHttpServer.Application.Services;
using MyHttpServer.Domain.Models.Auth;
using MyHttpServer.Framework.Auth;

namespace MyHttpServer.Web.Auth;

public class CookieRequestAuthenticator : IRequestAuthenticator
{
    private readonly IAuthService _authService;

    public CookieRequestAuthenticator(IAuthService authService)
    {
        ArgumentNullException.ThrowIfNull(authService);
        _authService = authService;
    }

    public async Task<AuthenticatedUser?> AuthenticateAsync(HttpListenerContext context)
    {
        string? rawToken = context.Request.Cookies[AuthService.SessionCookieName]?.Value;
        if (string.IsNullOrWhiteSpace(rawToken))
            return null;

        UserSession? session = await _authService.GetSessionAsync(rawToken);
        if (session is null)
            return null;

        return new AuthenticatedUser(session.UserId, session.Username, session.Role);
    }
}