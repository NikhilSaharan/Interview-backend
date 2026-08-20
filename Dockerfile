# ==============================================================================
# Stage 1: Build .NET Web API
# ==============================================================================
FROM mcr.microsoft.com/dotnet/sdk:10.0-preview AS build
WORKDIR /src

# Copy csproj and restore dependencies
COPY ["InterviewBackend.csproj", "./"]
RUN dotnet restore "InterviewBackend.csproj"

# Copy full source code
COPY . .

# Build and publish release output
RUN dotnet publish "InterviewBackend.csproj" -c Release -o /app/publish /p:UseAppHost=false

# ==============================================================================
# Stage 2: Runtime Image (Lightweight Linux Container)
# ==============================================================================
FROM mcr.microsoft.com/dotnet/aspnet:10.0-preview AS final
WORKDIR /app

EXPOSE 8080
EXPOSE 5059
EXPOSE 10000

# Fix Linux inotify limit on cloud container hosts (Render, Docker)
ENV DOTNET_USE_POLLING_FILE_WATCHER=1
ENV DOTNET_EnableDiagnostics=0
ENV ASPNETCORE_ENVIRONMENT=Production

COPY --from=build /app/publish .

ENTRYPOINT ["dotnet", "InterviewBackend.dll"]
