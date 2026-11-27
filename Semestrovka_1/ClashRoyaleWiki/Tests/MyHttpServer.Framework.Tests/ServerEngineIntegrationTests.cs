using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace MyHttpServer.Framework.Tests;

[TestClass]
public class ServerEngineIntegrationTests
{
    private static TestServerFixture _fixture = null!;

    [ClassInitialize]
    public static void ClassInit(TestContext _)
    {
        _fixture = new TestServerFixture();
    }

    [ClassCleanup]
    public static async Task ClassCleanup()
    {
        await _fixture.DisposeAsync();
    }
    
    [TestMethod]
    public async Task Get_ControllerWithDependencyInjection_ReturnsExpectedHtml()
    {
        HttpResponseMessage response = await _fixture.Client.GetAsync("/greet?name=Valkyrie");
        string body = await response.Content.ReadAsStringAsync();

        Assert.AreEqual(HttpStatusCode.OK, response.StatusCode);
        Assert.AreEqual("text/html", response.Content.Headers.ContentType?.MediaType);
        Assert.AreEqual("Hello, Valkyrie!", body);
    }

    [TestMethod]
    public async Task Get_AsyncJsonAndAjaxHeader_ReturnsCamelCaseJson()
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, "/async-json?id=12");
        request.Headers.Add("X-Requested-With", "XMLHttpRequest");

        HttpResponseMessage response = await _fixture.Client.SendAsync(request);
        string body = await response.Content.ReadAsStringAsync();

        Assert.AreEqual(HttpStatusCode.OK, response.StatusCode);
        Assert.AreEqual("application/json", response.Content.Headers.ContentType?.MediaType);

        using var doc = JsonDocument.Parse(body);
        Assert.AreEqual(12, doc.RootElement.GetProperty("id").GetInt32());
        Assert.IsTrue(doc.RootElement.GetProperty("isAjax").GetBoolean());
    }

    [TestMethod]
    public async Task Get_CustomJsonStatusCode_PreservesHttp400()
    {
        HttpResponseMessage response = await _fixture.Client.GetAsync("/custom-status");
        string body = await response.Content.ReadAsStringAsync();

        Assert.AreEqual(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains("Bad input", body);
    }

    [TestMethod]
    public async Task Get_PageResult_RendersTemplateViaMiniTemplateEngine()
    {
        string url = $"/page?templatePath={Uri.EscapeDataString(_fixture.SampleTemplatePath)}&title=ClashWiki";

        HttpResponseMessage response = await _fixture.Client.GetAsync(url);
        string body = await response.Content.ReadAsStringAsync();

        Assert.AreEqual(HttpStatusCode.OK, response.StatusCode);
        Assert.AreEqual("<main>ClashWiki</main>", body);
    }

    [TestMethod]
    public async Task Put_RouteWithFormBody_ReturnsExpectedResponse()
    {
        using var content = new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["value"] = "updated"
        });

        HttpResponseMessage response = await _fixture.Client.PutAsync("/put-echo", content);
        string body = await response.Content.ReadAsStringAsync();

        Assert.AreEqual(HttpStatusCode.OK, response.StatusCode);
        Assert.AreEqual("PUT:updated", body);
    }
    
    [TestMethod]
    public async Task Get_ModelBindingQuery_ParsesPrimitiveNullableDecimalEnumBool()
    {
        HttpResponseMessage response =
            await _fixture.Client.GetAsync("/bind-query?name=Miner&count=3&speed=1.2&rarity=Legendary&flag=true");
        string body = await response.Content.ReadAsStringAsync();

        Assert.AreEqual(HttpStatusCode.OK, response.StatusCode);

        using var doc = JsonDocument.Parse(body);
        Assert.AreEqual("Miner", doc.RootElement.GetProperty("name").GetString());
        Assert.AreEqual(3, doc.RootElement.GetProperty("count").GetInt32());
        Assert.AreEqual(1.2m, doc.RootElement.GetProperty("speed").GetDecimal());
        Assert.AreEqual("Legendary", doc.RootElement.GetProperty("rarity").GetString());
        Assert.IsTrue(doc.RootElement.GetProperty("flag").GetBoolean());
    }

    [TestMethod]
    public async Task Get_ModelBindingInvalidNullableInt_BindsAsNullWithoutCrash()
    {
        HttpResponseMessage response =
            await _fixture.Client.GetAsync("/bind-query?name=Miner&count=not-a-number&speed=1.5&rarity=Rare&flag=false");
        string body = await response.Content.ReadAsStringAsync();

        Assert.AreEqual(HttpStatusCode.OK, response.StatusCode);

        using var doc = JsonDocument.Parse(body);
        Assert.AreEqual(JsonValueKind.Null, doc.RootElement.GetProperty("count").ValueKind);
    }

    [TestMethod]
    public async Task Post_ModelBindingFormUrlEncoded_BindsDtoAndCheckboxOn()
    {
        using var content = new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["Title"] = "Hog Rider",
            ["Cost"] = "4",
            ["Speed"] = "1.6",
            ["Rarity"] = "2",
            ["IsActive"] = "on"
        });

        HttpResponseMessage response = await _fixture.Client.PostAsync("/bind-form", content);
        string body = await response.Content.ReadAsStringAsync();

        Assert.AreEqual(HttpStatusCode.OK, response.StatusCode);

        using var doc = JsonDocument.Parse(body);
        Assert.AreEqual("Hog Rider", doc.RootElement.GetProperty("title").GetString());
        Assert.AreEqual(4, doc.RootElement.GetProperty("cost").GetInt32());
        Assert.AreEqual(1.6m, doc.RootElement.GetProperty("speed").GetDecimal());
        Assert.AreEqual("Rare", doc.RootElement.GetProperty("rarity").GetString());
        Assert.IsTrue(doc.RootElement.GetProperty("isActive").GetBoolean());
    }

    [TestMethod]
    public async Task Post_ModelBindingJson_DeserializesDtoCaseInsensitively()
    {
        const string payload = """{"title":"Log","cost":2,"speed":0.5,"rarity":4,"isActive":true}""";
        using var content = new StringContent(payload, Encoding.UTF8, "application/json");

        HttpResponseMessage response = await _fixture.Client.PostAsync("/bind-json", content);
        string body = await response.Content.ReadAsStringAsync();

        Assert.AreEqual(HttpStatusCode.OK, response.StatusCode);

        using var doc = JsonDocument.Parse(body);
        Assert.AreEqual("Log", doc.RootElement.GetProperty("title").GetString());
        Assert.AreEqual(2, doc.RootElement.GetProperty("cost").GetInt32());
        Assert.AreEqual("Legendary", doc.RootElement.GetProperty("rarity").GetString());
    }
    
    [TestMethod]
    public async Task Get_Redirect_Returns303WithLocationHeader()
    {
        HttpResponseMessage response = await _fixture.Client.GetAsync("/redirect-me");

        Assert.AreEqual(HttpStatusCode.SeeOther, response.StatusCode);
        Assert.AreEqual("/ok", response.Headers.Location?.ToString());
    }

    [TestMethod]
    public async Task Cookies_SetReadDelete_WorkCorrectly()
    {
        // Set
        HttpResponseMessage setResponse = await _fixture.Client.GetAsync("/cookie/set");
        string setCookie = string.Join("; ", setResponse.Headers.GetValues("Set-Cookie"));
        Assert.Contains("test_session=tok123", setCookie, $"Set-Cookie: {setCookie}");
        Assert.Contains("HttpOnly", setCookie, $"Set-Cookie: {setCookie}");
        Assert.Contains("Max-Age=3600", setCookie, $"Set-Cookie: {setCookie}");

        // Read
        using var readRequest = new HttpRequestMessage(HttpMethod.Get, "/cookie/read");
        readRequest.Headers.Add("Cookie", "test_session=tok123");
        HttpResponseMessage readResponse = await _fixture.Client.SendAsync(readRequest);
        Assert.AreEqual("tok123", await readResponse.Content.ReadAsStringAsync());

        // Delete
        HttpResponseMessage deleteResponse = await _fixture.Client.GetAsync("/cookie/delete");
        string deleteCookie = string.Join("; ", deleteResponse.Headers.GetValues("Set-Cookie"));
        Assert.Contains("test_session=;", deleteCookie, $"Set-Cookie: {deleteCookie}");
        Assert.Contains("Max-Age=0", deleteCookie, $"Set-Cookie: {deleteCookie}");
    }
    
    [TestMethod]
    public async Task Authorize_AnonymousBrowserRequest_Redirects303ToLogin()
    {
        HttpResponseMessage response = await _fixture.Client.GetAsync("/secure/panel");

        Assert.AreEqual(HttpStatusCode.SeeOther, response.StatusCode);
        Assert.AreEqual(TestServerFixture.LoginUrl, response.Headers.Location?.ToString());
    }

    [TestMethod]
    public async Task Authorize_AnonymousApiRequest_Returns401Json()
    {
        HttpResponseMessage response = await _fixture.Client.GetAsync("/api/secure/data");
        string body = await response.Content.ReadAsStringAsync();

        Assert.AreEqual(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.AreEqual("application/json", response.Content.Headers.ContentType?.MediaType);

        using var doc = JsonDocument.Parse(body);
        Assert.IsFalse(doc.RootElement.GetProperty("success").GetBoolean());
        Assert.AreEqual(TestServerFixture.LoginUrl, doc.RootElement.GetProperty("redirectUrl").GetString());
    }

    [TestMethod]
    public async Task Authorize_WrongRoleBrowserRequest_Returns403HtmlWithHomeLink()
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, "/secure/panel");
        request.Headers.Add("X-Test-User", "regular_user");
        request.Headers.Add("X-Test-Role", "User");

        HttpResponseMessage response = await _fixture.Client.SendAsync(request);
        string body = await response.Content.ReadAsStringAsync();

        Assert.AreEqual(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Contains(TestServerFixture.HomeUrl, body, $"Ожидалась ссылка на главную. Тело: {body}");
    }

    [TestMethod]
    public async Task Authorize_WrongRoleApiRequest_Returns403Json()
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, "/api/secure/data");
        request.Headers.Add("X-Test-User", "regular_user");
        request.Headers.Add("X-Test-Role", "User");

        HttpResponseMessage response = await _fixture.Client.SendAsync(request);
        string body = await response.Content.ReadAsStringAsync();

        Assert.AreEqual(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.AreEqual("application/json", response.Content.Headers.ContentType?.MediaType);
        Assert.Contains("Forbidden", body);
    }

    [TestMethod]
    public async Task Authorize_AdminRole_AllowsAccessAndSetsCurrentUser()
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, "/secure/panel");
        request.Headers.Add("X-Test-User", "boss");
        request.Headers.Add("X-Test-Role", "Admin");

        HttpResponseMessage response = await _fixture.Client.SendAsync(request);
        string body = await response.Content.ReadAsStringAsync();

        Assert.AreEqual(HttpStatusCode.OK, response.StatusCode);
        Assert.AreEqual("Welcome, boss", body);
    }

    [TestMethod]
    public async Task AllowAnonymous_OnMethodInsideAuthorizedController_Returns200()
    {
        HttpResponseMessage response = await _fixture.Client.GetAsync("/secure/public");
        string body = await response.Content.ReadAsStringAsync();

        Assert.AreEqual(HttpStatusCode.OK, response.StatusCode);
        Assert.AreEqual("public-ok", body);
    }


    [TestMethod]
    public async Task StaticFile_ExistingCss_Returns200WithCssMimeType()
    {
        HttpResponseMessage response = await _fixture.Client.GetAsync("/style.css");
        string body = await response.Content.ReadAsStringAsync();

        Assert.AreEqual(HttpStatusCode.OK, response.StatusCode);
        Assert.AreEqual("text/css", response.Content.Headers.ContentType?.MediaType);
        Assert.AreEqual("body { color: gold; }", body);
    }

    [TestMethod]
    public async Task StaticDirectoryWithIndex_WithoutTrailingSlash_Redirects301ThenServesIndex()
    {
        HttpResponseMessage redirectResponse = await _fixture.Client.GetAsync("/docs");

        Assert.AreEqual(HttpStatusCode.MovedPermanently, redirectResponse.StatusCode);
        Assert.AreEqual("/docs/", redirectResponse.Headers.Location?.ToString());

        HttpResponseMessage indexResponse = await _fixture.Client.GetAsync("/docs/");
        string body = await indexResponse.Content.ReadAsStringAsync();

        Assert.AreEqual(HttpStatusCode.OK, indexResponse.StatusCode);
        Assert.AreEqual("<h1>Docs Index</h1>", body);
    }

    [TestMethod]
    public async Task StaticFile_PathTraversalAttempt_BlocksAccessAndNeverLeaksFile()
    {
        using var tcp = new TcpClient("127.0.0.1", _fixture.Port);
        await using NetworkStream stream = tcp.GetStream();

        byte[] rawRequest = Encoding.ASCII.GetBytes(
            $"GET /%2e%2e/secret.txt HTTP/1.1\r\nHost: 127.0.0.1:{_fixture.Port}\r\nConnection: close\r\n\r\n");
        await stream.WriteAsync(rawRequest);

        using var reader = new StreamReader(stream, Encoding.UTF8);
        string rawResponse = await reader.ReadToEndAsync();
        
        bool blocked = rawResponse.StartsWith("HTTP/1.1 403", StringComparison.Ordinal) ||
                       rawResponse.StartsWith("HTTP/1.1 400", StringComparison.Ordinal);

        Assert.IsTrue(blocked, $"Ожидался 403 или 400, получено:\n{rawResponse}");
        Assert.DoesNotContain("TOP_SECRET_VALUE", rawResponse, "Утечка файла за пределами static!");
    }
    
    [TestMethod]
    public async Task UnknownRoute_Returns404WithHomeLink()
    {
        HttpResponseMessage response = await _fixture.Client.GetAsync("/does-not-exist-404");
        string body = await response.Content.ReadAsStringAsync();

        Assert.AreEqual(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Contains("404", body, $"Тело 404: {body}");
        Assert.Contains($"href=\"{TestServerFixture.HomeUrl}\"", body, $"Нет ссылки на главную: {body}");
    }
    
    [TestMethod]
    public async Task ControllerThrowsException_Returns500WithHomeLinkAndServerStaysAlive()
    {
        HttpResponseMessage errorResponse = await _fixture.Client.GetAsync("/boom");
        string errorBody = await errorResponse.Content.ReadAsStringAsync();

        Assert.AreEqual(HttpStatusCode.InternalServerError, errorResponse.StatusCode);
        Assert.Contains("500", errorBody, $"Тело 500: {errorBody}");
        Assert.Contains($"href=\"{TestServerFixture.HomeUrl}\"", errorBody, $"Нет ссылки на главную: {errorBody}");

        HttpResponseMessage nextResponse = await _fixture.Client.GetAsync("/ok");
        string nextBody = await nextResponse.Content.ReadAsStringAsync();

        Assert.AreEqual(HttpStatusCode.OK, nextResponse.StatusCode);
        Assert.AreEqual("<h1>OK</h1>", nextBody);
    }
}