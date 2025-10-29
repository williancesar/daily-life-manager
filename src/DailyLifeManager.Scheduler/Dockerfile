# syntax=docker/dockerfile:1

# Build stage
FROM mcr.microsoft.com/dotnet/sdk:9.0 AS build
WORKDIR /src

# Copy solution and project files
COPY ["daily-life-manager.sln", "./"]
COPY ["src/DailyLifeManager.Scheduler/DailyLifeManager.Scheduler.csproj", "src/DailyLifeManager.Scheduler/"]
COPY ["src/DailyLifeManager.Core/DailyLifeManager.Core.csproj", "src/DailyLifeManager.Core/"]
COPY ["src/DailyLifeManager.Infrastructure/DailyLifeManager.Infrastructure.csproj", "src/DailyLifeManager.Infrastructure/"]
COPY ["src/DailyLifeManager.Agent/DailyLifeManager.Agent.csproj", "src/DailyLifeManager.Agent/"]
COPY ["src/DailyLifeManager.Shared/DailyLifeManager.Shared.csproj", "src/DailyLifeManager.Shared/"]

# Restore dependencies
RUN dotnet restore "src/DailyLifeManager.Scheduler/DailyLifeManager.Scheduler.csproj"

# Copy source code
COPY . .

# Build and publish
WORKDIR "/src/src/DailyLifeManager.Scheduler"
RUN dotnet build "DailyLifeManager.Scheduler.csproj" -c Release -o /app/build
RUN dotnet publish "DailyLifeManager.Scheduler.csproj" -c Release -o /app/publish /p:UseAppHost=false

# Runtime stage
FROM mcr.microsoft.com/dotnet/aspnet:9.0 AS final
WORKDIR /app

# Install curl for healthcheck
RUN apt-get update && apt-get install -y curl && rm -rf /var/lib/apt/lists/*

# Copy published app
COPY --from=build /app/publish .

# Set environment variables
ENV ASPNETCORE_URLS=http://+:80
ENV ASPNETCORE_ENVIRONMENT=Production

# Expose port
EXPOSE 80

# Health check
HEALTHCHECK --interval=30s --timeout=10s --start-period=30s --retries=3 \
  CMD curl -f http://localhost:80/health || exit 1

# Run the application
ENTRYPOINT ["dotnet", "DailyLifeManager.Scheduler.dll"]
