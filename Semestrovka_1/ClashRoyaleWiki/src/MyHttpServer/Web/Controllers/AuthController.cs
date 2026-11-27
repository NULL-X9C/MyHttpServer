using MyHttpServer.Application.DTOs;
using MyHttpServer.Application.Interfaces.Services;
using MyHttpServer.Application.Services;
using MyHttpServer.Domain.Models.Auth;
using MyHttpServer.Framework;
using MyHttpServer.Framework.Attributes;
using MyHttpServer.Framework.Results;
using MyHttpServer.Web.ViewModels;

namespace MyHttpServer.Web.Controllers;

[Controller("auth")]
public class AuthController : ControllerBase
{
    private readonly IAuthService _authService;
    private readonly IValidationService _validationService;

    public AuthController(IAuthService authService, IValidationService validationService)
    {
        _authService = authService;
        _validationService = validationService;
    }

    [Get("/login")]
    public IActionResult LoginPage()
    {
        if (CurrentUser?.IsInRole(Roles.Admin) == true)
            return Redirect("/admin");

        return Page("Views/Auth/Login.html", new LoginViewModel());
    }

    [Post("/login")]
    public async Task<IActionResult> Login(LoginDto? dto)
    {
        dto ??= new LoginDto();

        ValidationResult validation = _validationService.ValidateLogin(dto);
        if (!validation.IsValid)
        {
            if (IsAjaxRequest())
            {
                return Json(new
                {
                    success = false,
                    message = validation.AllErrors,
                    errors = validation.Errors
                }, 400);
            }

            return Page("Views/Auth/Login.html", new LoginViewModel
            {
                Email = dto.Email,
                ErrorMessage = validation.AllErrors
            });
        }

        LoginResult loginResult = await _authService.LoginAsync(dto.Email, dto.Password);
        if (!loginResult.Success)
        {
            string errorMessage = loginResult.ErrorMessage ?? "Ошибка авторизации.";

            if (IsAjaxRequest())
            {
                return Json(new
                {
                    success = false,
                    message = errorMessage,
                    errors = new[] { errorMessage }
                }, 401);
            }

            return Page("Views/Auth/Login.html", new LoginViewModel
            {
                Email = dto.Email,
                ErrorMessage = errorMessage
            });
        }

        SetHttpOnlyCookie(AuthService.SessionCookieName, loginResult.Token!, loginResult.MaxAgeSeconds);

        string redirectUrl = await _authService.IsAdminAsync(loginResult.Token)
            ? "/admin"
            : "/cards";

        if (IsAjaxRequest())
        {
            return Json(new
            {
                success = true,
                redirectUrl
            });
        }

        return Redirect(redirectUrl);
    }

    [Post("/logout")]
    public async Task<IActionResult> Logout()
    {
        string? token = GetCookie(AuthService.SessionCookieName);
        await _authService.LogoutAsync(token);
        DeleteCookie(AuthService.SessionCookieName);

        return Redirect("/cards");
    }
}