namespace MyHttpServer.Framework.Attributes;

[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method)]
public class AuthorizeAttribute(params string[] roles) : Attribute
{
    public string[] Roles { get; } = roles ?? [];
}