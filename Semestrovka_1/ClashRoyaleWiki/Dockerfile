FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

COPY ["src/MyHttpServer/MyHttpServer.csproj", "src/MyHttpServer/"]
COPY ["src/MyHttpServer.Framework/MyHttpServer.Framework.csproj", "src/MyHttpServer.Framework/"]
COPY ["src/MyHttpServer.ORM/MyHttpServer.ORM.csproj", "src/MyHttpServer.ORM/"]
COPY ["src/MiniTemplateEngine/MiniTemplateEngine.csproj", "src/MiniTemplateEngine/"]

RUN dotnet restore "src/MyHttpServer/MyHttpServer.csproj"

COPY src/ src/
RUN dotnet publish "src/MyHttpServer/MyHttpServer.csproj" -c Release -o /app/publish --no-restore

FROM mcr.microsoft.com/dotnet/runtime:10.0 AS runtime
WORKDIR /app

COPY --from=build /app/publish .

EXPOSE 8080
ENTRYPOINT ["dotnet", "MyHttpServer.dll"]