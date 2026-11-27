namespace MyHttpServer.Framework.Auth;

public record AuthenticatedUser(int UserId, string Username, string Role)
{
    public bool IsInRole(string role) =>
        !string.IsNullOrWhiteSpace(role) && 
        Role.Equals(role, StringComparison.OrdinalIgnoreCase);
}