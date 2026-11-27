using System.Net;

namespace MyHttpServer.Framework.Auth;

public interface IRequestAuthenticator
{
    Task<AuthenticatedUser?> AuthenticateAsync(HttpListenerContext context);
}