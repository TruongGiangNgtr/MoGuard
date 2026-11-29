FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY Guardian.Api/Guardian.Api.csproj Guardian.Api/
RUN dotnet restore Guardian.Api/Guardian.Api.csproj
COPY Guardian.Api/ Guardian.Api/
RUN dotnet publish Guardian.Api/Guardian.Api.csproj -c Release -o /app --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:10.0
WORKDIR /app
COPY --from=build /app .
# Render injects PORT; Program.cs binds to it.
ENV PORT=8080
EXPOSE 8080
ENTRYPOINT ["dotnet", "Guardian.Api.dll"]
