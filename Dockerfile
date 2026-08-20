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

# Expose default HTTP ports
EXPOSE 8080
EXPOSE 5059

# Render.com automatically assigns a dynamic $PORT environment variable
ENV ASPNETCORE_URLS=http://+:8080;http://+:5059
ENV ASPNETCORE_ENVIRONMENT=Production

COPY --from=build /app/publish .

# Start the Web API
ENTRYPOINT ["dotnet", "InterviewBackend.dll"]
