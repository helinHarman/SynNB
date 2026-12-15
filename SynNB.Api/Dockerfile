
# Build aşaması
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build

WORKDIR /src

COPY . .

RUN dotnet restore SynNB.Api/SynNB.Api.csproj

RUN dotnet publish SynNB.Api/SynNB.Api.csproj -c Release -o /app/publish --no-restore

# Çalıştırma aşaması
FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS final

WORKDIR /app

COPY --from=build /app/publish .

ENTRYPOINT ["dotnet", "SynNB.Api.dll"]
