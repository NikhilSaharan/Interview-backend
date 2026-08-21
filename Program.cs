using InterviewBackend.Models;
using InterviewBackend.Services;
using Microsoft.AspNetCore.Http.Features;

// Fix Linux inotify limit in cloud containers (Render, Docker)
Environment.SetEnvironmentVariable("DOTNET_USE_POLLING_FILE_WATCHER", "1");

var builder = WebApplication.CreateBuilder(args);

// Configure dynamic port for Render / Cloud deployments
var port = Environment.GetEnvironmentVariable("PORT") ?? "5059";
builder.WebHost.UseUrls($"http://*:{port}");

// Configure Gemini Settings
builder.Services.Configure<GeminiSettings>(builder.Configuration.GetSection(GeminiSettings.SectionName));

// Configure Large Payload support for Base64 screenshots
builder.Services.Configure<FormOptions>(options =>
{
    options.ValueLengthLimit = int.MaxValue;
    options.MultipartBodyLengthLimit = 50 * 1024 * 1024; // 50MB
});

// Configure CORS (Supports localhost and deployed frontend URLs)
builder.Services.AddCors(options =>
{
    options.AddPolicy("AllowFrontend", policy =>
    {
        policy.SetIsOriginAllowed(origin => true) // Allow any frontend origin in production
              .AllowAnyHeader()
              .AllowAnyMethod()
              .AllowCredentials();
    });
});

// Register Application Services
builder.Services.AddSingleton<ISessionMemoryService, SessionMemoryService>();
builder.Services.AddSingleton<IStealthWindowManager, StealthWindowManager>();
builder.Services.AddSingleton<IDeviceRegistryService, DeviceRegistryService>();
builder.Services.AddHttpClient<IGeminiVisionService, GeminiVisionService>(client =>
{
    client.Timeout = TimeSpan.FromMinutes(3); // Extended timeout for LLM inference
});

builder.Services.AddControllers();
builder.Services.AddOpenApi();

var app = builder.Build();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

app.UseCors("AllowFrontend");

app.UseAuthorization();

app.MapControllers();

// Automatically launch Native Stealth Window on startup if running on Windows desktop
var stealthManager = app.Services.GetRequiredService<IStealthWindowManager>();
_ = Task.Run(async () =>
{
    await Task.Delay(1200);
    stealthManager.LaunchStealthWindow();
});

app.Run();
