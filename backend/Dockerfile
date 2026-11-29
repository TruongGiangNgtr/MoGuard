FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY MoGuard.Api/MoGuard.Api.csproj MoGuard.Api/
RUN dotnet restore MoGuard.Api/MoGuard.Api.csproj
COPY MoGuard.Api/ MoGuard.Api/
RUN dotnet publish MoGuard.Api/MoGuard.Api.csproj -c Release -o /app --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:10.0
WORKDIR /app
COPY --from=build /app .
# Render injects PORT; Program.cs binds to it.
ENV PORT=8080
EXPOSE 8080
ENTRYPOINT ["dotnet", "MoGuard.Api.dll"]
