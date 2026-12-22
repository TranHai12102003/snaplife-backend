# Stage 1: Build & Publish (.NET 8 SDK)
FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /src

# Restore dependencies first for better Docker layer caching
COPY ["SL.Domain/SL.Domain.csproj", "SL.Domain/"]
COPY ["SL.Infrastructures/SL.Infrastructures.csproj", "SL.Infrastructures/"]
COPY ["SL.Services/SL.Services.csproj", "SL.Services/"]
COPY ["SL.WebApi/SL.WebApi.csproj", "SL.WebApi/"]
RUN dotnet restore "SL.WebApi/SL.WebApi.csproj"

# Copy source code and publish Release build
COPY SL.Domain/ SL.Domain/
COPY SL.Infrastructures/ SL.Infrastructures/
COPY SL.Services/ SL.Services/
COPY SL.WebApi/ SL.WebApi/

RUN dotnet publish "SL.WebApi/SL.WebApi.csproj" -c Release -o /app/publish /p:UseAppHost=false

# Stage 2: Runtime (.NET 8 ASP.NET Core on Debian)
FROM mcr.microsoft.com/dotnet/aspnet:8.0 AS final
WORKDIR /app

# Clear default ASPNETCORE_HTTP_PORTS so Render's dynamic $PORT binds cleanly via ASPNETCORE_URLS
ENV ASPNETCORE_HTTP_PORTS=""
ENV ASPNETCORE_ENVIRONMENT=Production
ENV DOTNET_EnableDiagnostics=0

COPY --from=build /app/publish .
EXPOSE 10000

ENTRYPOINT ["sh", "-c", "ASPNETCORE_URLS=http://0.0.0.0:${PORT:-10000} exec dotnet SL.WebApi.dll"]
