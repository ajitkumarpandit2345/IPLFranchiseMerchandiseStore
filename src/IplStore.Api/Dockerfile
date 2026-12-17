FROM mcr.microsoft.com/dotnet/sdk:11.0 AS build
WORKDIR /src
COPY Directory.Build.props .
COPY IplStore.slnx .
COPY src/IplStore.Domain/IplStore.Domain.csproj src/IplStore.Domain/
COPY src/IplStore.Application/IplStore.Application.csproj src/IplStore.Application/
COPY src/IplStore.Infrastructure/IplStore.Infrastructure.csproj src/IplStore.Infrastructure/
COPY src/IplStore.Api/IplStore.Api.csproj src/IplStore.Api/
RUN dotnet restore src/IplStore.Api/IplStore.Api.csproj

COPY src/ src/
RUN dotnet publish src/IplStore.Api/IplStore.Api.csproj -c Release -o /app/publish --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:11.0 AS runtime
WORKDIR /app
EXPOSE 8080
COPY --from=build /app/publish .
CMD ["sh", "-c", "ASPNETCORE_URLS=http://+:${PORT:-8080} dotnet IplStore.Api.dll"]
