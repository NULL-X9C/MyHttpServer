using System.Net;
using System.Net.Sockets;
using MyHttpServer.Framework.Abstraction;
using MyHttpServer.Framework.Attributes;
using MyHttpServer.Framework.Auth;
using MyHttpServer.Framework.Configuration;
using MyHttpServer.Framework.Handlers;
using MyHttpServer.Framework.Http;
using MyHttpServer.Framework.Results;
using MyHttpServer.Framework.Routing;
using ExceptionHandler = MyHttpServer.Framework.Handlers.ExceptionHandler;

namespace MyHttpServer.Framework.Tests;

internal sealed class TestSettings : AbstractSettings<Server>
{
    public override Server Server { get; set; }

    public TestSettings(int port)
    {
        Server = new Server
        {
            Host = "127.0.0.1",
            Port = port.ToString(),
            Path = "/"
        };
    }
}

public interface ITestGreetingService
{
    string BuildGreeting(string name);
}

internal sealed class TestGreetingService : ITestGreetingService
{
    public string BuildGreeting(string name) => $"Hello, {name}!";
}

internal sealed class FakeRequestAuthenticator : IRequestAuthenticator
{
    public Task<AuthenticatedUser?> AuthenticateAsync(HttpListenerContext context)
    {
        string? username = context.Request.Headers["X-Test-User"];
        string? role = context.Request.Headers["X-Test-Role"];

        if (string.IsNullOrWhiteSpace(username) || string.IsNullOrWhiteSpace(role))
            return Task.FromResult<AuthenticatedUser?>(null);

        return Task.FromResult<AuthenticatedUser?>(new AuthenticatedUser(1, username, role));
    }
}

public enum TestBindingRarity
{
    Common = 1,
    Rare = 2,
    Legendary = 4
}

public class TestFormDto
{
    public string Title { get; set; } = string.Empty;
    public int Cost { get; set; }
    public decimal Speed { get; set; }
    public TestBindingRarity Rarity { get; set; }
    public bool IsActive { get; set; }
}

[Controller("test")]
public class FakeController : ControllerBase
{
    private readonly ITestGreetingService _greetingService;

    public FakeController(ITestGreetingService greetingService)
    {
        _greetingService = greetingService;
    }

    [Get("/ok")]
    public IActionResult Ok() => Html("<h1>OK</h1>");

    [Get("/greet")]
    public IActionResult Greet(string name) => Html(_greetingService.BuildGreeting(name));

    [Get("/async-json")]
    public async Task<IActionResult> AsyncJson(int id)
    {
        await Task.Delay(5);
        return Json(new { Id = id, IsAjax = IsAjaxRequest() });
    }

    [Get("/custom-status")]
    public IActionResult CustomStatus() => Json(new { Error = "Bad input" }, 400);

    [Get("/page")]
    public IActionResult RenderPage(string templatePath, string title) =>
        Page(templatePath, new { Title = title });

    [Get("/bind-query")]
    public IActionResult BindQuery(
        string name,
        int? count,
        decimal speed,
        TestBindingRarity rarity,
        bool flag) =>
        Json(new { Name = name, Count = count, Speed = speed, Rarity = rarity.ToString(), Flag = flag });

    [Post("/bind-form")]
    public IActionResult BindForm(TestFormDto dto) =>
        Json(new { dto.Title, dto.Cost, dto.Speed, Rarity = dto.Rarity.ToString(), dto.IsActive });

    [Post("/bind-json")]
    public IActionResult BindJson(TestFormDto dto) =>
        Json(new { dto.Title, dto.Cost, dto.Speed, Rarity = dto.Rarity.ToString(), dto.IsActive });

    [Put("/put-echo")]
    public IActionResult PutEcho(string value) => Html($"PUT:{value}");

    [Get("/redirect-me")]
    public IActionResult RedirectMe() => Redirect("/ok");

    [Get("/cookie/set")]
    public IActionResult SetCookieAction()
    {
        SetHttpOnlyCookie("test_session", "tok123", 3600);
        return Html("set");
    }

    [Get("/cookie/read")]
    public IActionResult ReadCookieAction() => Html(GetCookie("test_session") ?? "none");

    [Get("/cookie/delete")]
    public IActionResult DeleteCookieAction()
    {
        DeleteCookie("test_session");
        return Html("deleted");
    }

    [Get("/boom")]
    public IActionResult Boom() => throw new InvalidOperationException("Simulated controller failure");
}

[Controller("secure")]
[Authorize("Admin")]
public class ProtectedFakeController : ControllerBase
{
    [Get("/secure/panel")]
    public IActionResult AdminPanel() => Html($"Welcome, {CurrentUser!.Username}");

    [Get("/api/secure/data")]
    public IActionResult AdminApi() => Json(new { User = CurrentUser!.Username, Role = CurrentUser.Role });

    [Get("/secure/public")]
    [AllowAnonymous]
    public IActionResult PublicAction() => Html("public-ok");
}

internal sealed class TestServerFixture : IAsyncDisposable
{
    public const string HomeUrl = "/home";
    public const string LoginUrl = "/login";

    private readonly CancellationTokenSource _cts = new();
    private readonly Task _serverTask;

    public int Port { get; }
    public string BaseUrl => $"http://127.0.0.1:{Port}";
    public string TempRoot { get; }
    public string StaticDir { get; }
    public string SampleTemplatePath { get; }
    public HttpClient Client { get; }

    public TestServerFixture()
    {
        Port = GetFreeTcpPort();

        TempRoot = Path.Combine(Path.GetTempPath(), $"myhttp_tests_{Guid.NewGuid():N}");
        StaticDir = Path.Combine(TempRoot, "static");
        string docsDir = Path.Combine(StaticDir, "docs");
        string viewsDir = Path.Combine(TempRoot, "views");

        Directory.CreateDirectory(docsDir);
        Directory.CreateDirectory(viewsDir);

        File.WriteAllText(Path.Combine(TempRoot, "secret.txt"), "TOP_SECRET_VALUE");
        File.WriteAllText(Path.Combine(StaticDir, "style.css"), "body { color: gold; }");
        File.WriteAllText(Path.Combine(docsDir, "index.html"), "<h1>Docs Index</h1>");

        SampleTemplatePath = Path.Combine(viewsDir, "sample.html");
        File.WriteAllText(SampleTemplatePath, "<main>${Title}</main>");

        var services = new Dictionary<Type, object>
        {
            [typeof(ITestGreetingService)] = new TestGreetingService(),
            [typeof(IRequestAuthenticator)] = new FakeRequestAuthenticator()
        };

        var exceptionHandler = new ExceptionHandler(HomeUrl);
        var staticHandler = new StaticFilesHandler(StaticDir, new MimeTypeResolver(), HomeUrl);
        var controllersHandler = new ControllersHandler(
            typeof(FakeController).Assembly,
            services,
            LoginUrl,
            HomeUrl);
        var notFoundHandler = new NotFoundHandler(StaticDir, HomeUrl);

        exceptionHandler
            .SetNext(staticHandler)
            .SetNext(controllersHandler)
            .SetNext(notFoundHandler);

        var server = new HttpServer(new TestSettings(Port), exceptionHandler);
        _serverTask = server.StartAsync(_cts.Token);

        if (_serverTask.IsFaulted)
            throw _serverTask.Exception!;

        var handler = new HttpClientHandler
        {
            AllowAutoRedirect = false,
            UseCookies = false
        };
        Client = new HttpClient(handler)
        {
            BaseAddress = new Uri(BaseUrl),
            Timeout = TimeSpan.FromSeconds(5)
        };
    }

    public async ValueTask DisposeAsync()
    {
        Client.Dispose();
        await _cts.CancelAsync();

        try
        {
            await _serverTask.WaitAsync(TimeSpan.FromSeconds(5));
        }
        catch
        {
            //
        }

        _cts.Dispose();

        if (Directory.Exists(TempRoot))
        {
            try
            {
                Directory.Delete(TempRoot, recursive: true);
            }
            catch
            {
                //
            }
        }
    }

    private static int GetFreeTcpPort()
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        int port = ((IPEndPoint)listener.LocalEndpoint).Port;
        listener.Stop();
        return port;
    }
}