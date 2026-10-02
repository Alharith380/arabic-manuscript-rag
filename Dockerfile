FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /src

# Project files first so restore is cached until a csproj changes.
COPY src/ManuscriptRag.Domain/ManuscriptRag.Domain.csproj src/ManuscriptRag.Domain/
COPY src/ManuscriptRag.Application/ManuscriptRag.Application.csproj src/ManuscriptRag.Application/
COPY src/ManuscriptRag.Infrastructure/ManuscriptRag.Infrastructure.csproj src/ManuscriptRag.Infrastructure/
COPY src/ManuscriptRag.Skills/ManuscriptRag.Skills.csproj src/ManuscriptRag.Skills/
COPY src/ManuscriptRag.API/ManuscriptRag.API.csproj src/ManuscriptRag.API/
RUN dotnet restore src/ManuscriptRag.API/ManuscriptRag.API.csproj

COPY . .
RUN dotnet publish src/ManuscriptRag.API/ManuscriptRag.API.csproj -c Release -o /app/publish --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:8.0
WORKDIR /app
COPY --from=build /app/publish .
COPY --from=build /src/frontend ./frontend

ENV ASPNETCORE_URLS=http://+:8080 \
    Frontend__Path=/app/frontend \
    Database__ConnectionString="Data Source=/app/data/manuscripts.db" \
    FileStorage__BasePath=/app/uploads

EXPOSE 8080
ENTRYPOINT ["dotnet", "ManuscriptRag.API.dll"]
