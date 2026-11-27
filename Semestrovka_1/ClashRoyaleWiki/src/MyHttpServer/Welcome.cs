using MyHttpServer.Application.Interfaces.Repositories;
using MyHttpServer.Application.Interfaces.Services;
using MyHttpServer.Application.Services;
using MyHttpServer.Framework.Auth;
using MyHttpServer.Framework.Configuration;
using MyHttpServer.Framework.Handlers;
using MyHttpServer.Framework.Http;
using MyHttpServer.Framework.Routing;
using MyHttpServer.Infrastructure.Repositories;
using MyHttpServer.Infrastructure.Storage;
using MyHttpServer.ORM;
using MyHttpServer.Web.Auth;
using MyHttpServer.Web.Controllers;

namespace MyHttpServer;

public class Welcome
{
    public async Task Run()
    {
        var staticFolder = Path.Combine(Directory.GetCurrentDirectory(), "static");
        var settings = Settings.SingleSettings.Current
                       ?? throw new InvalidOperationException("Не найден файл настроек settings.json");

        string connectionString = settings.Database.ConnectionString;
        if (string.IsNullOrWhiteSpace(connectionString))
            throw new InvalidOperationException(
                "Не задана строка подключения Database.ConnectionString в settings.json");

        var mimeResolver = new MimeTypeResolver();

        IOrmContext orm = new OrmContext(connectionString);

        ICardRepository cardRepository = new CardRepository(orm);
        ICardStatRepository statRepository = new CardStatRepository(orm);
        ICardFormRepository formRepository = new CardFormRepository(orm);
        IUserRepository userRepository = new UserRepository(orm);
        ISessionRepository sessionRepository = new SessionRepository(orm);

        ICardService cardService = new CardService(cardRepository, statRepository, formRepository);
        IValidationService validationService = new ValidationService();
        IAuthService authService = new AuthService(userRepository, sessionRepository);
        IImageStorageService imageStorageService = new ImageStorageService(staticFolder);
        
        await authService.EnsureDefaultAdminAsync();
        await authService.CleanupExpiredSessionsAsync();

        IRequestAuthenticator requestAuthenticator = new CookieRequestAuthenticator(authService);
        
        var services = new Dictionary<Type, object>
        {
            [typeof(ICardService)] = cardService,
            [typeof(IValidationService)] = validationService,
            [typeof(IAuthService)] = authService,
            [typeof(IImageStorageService)] = imageStorageService,
            [typeof(IRequestAuthenticator)] = requestAuthenticator
        };

        const string homeUrl = "/cards";

        var exceptionHandler = new ExceptionHandler(homeUrl);
        var staticHandler = new StaticFilesHandler(staticFolder, mimeResolver, homeUrl);
        var controllersHandler = new ControllersHandler(
            typeof(CardsController).Assembly,
            services,
            "/login",
            "/cards");
        var notFoundHandler = new NotFoundHandler(staticFolder, homeUrl);

        exceptionHandler
            .SetNext(staticHandler)
            .SetNext(controllersHandler)
            .SetNext(notFoundHandler);

        var server = new HttpServer(settings, exceptionHandler);
        var serverHost = new ServerHost(server);
        await serverHost.StartHostAsync();
    }
}