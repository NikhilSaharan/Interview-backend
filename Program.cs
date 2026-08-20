using InterviewBackend.Models;
using InterviewBackend.Services;
using Microsoft.AspNetCore.Http.Features;

var builder = WebApplication.CreateBuilder(args);

// Configure Gemini Settings
builder.Services.Configure<GeminiSettings>(builder.Configuration.GetSection(GeminiSettings.SectionName));

// Configure Large Payload support for Base64 screenshots
builder.Services.Configure<FormOptions>(options =>
{
    options.ValueLengthLimit = int.MaxValue;
    options.MultipartBodyLengthLimit = 50 * 1024 * 1024; // 50MB
});

// Configure CORS
var allowedOrigins = builder.Configuration.GetSection("Cors:AllowedOrigins").Get<string[]>() 
                     ?? new[] { "http://localhost:5173", "http://localhost:5174", "http://localhost:3000" };

builder.Services.AddCors(options =>
{
    options.AddPolicy("AllowFrontend", policy =>
    {
        policy.WithOrigins(allowedOrigins)
              .AllowAnyHeader()
              .AllowAnyMethod()
              .AllowCredentials();
    });
});

// Register Application Services
builder.Services.AddSingleton<ISessionMemoryService, SessionMemoryService>();
builder.Services.AddSingleton<IStealthWindowManager, StealthWindowManager>();
builder.Services.AddHttpClient<IGeminiVisionService, GeminiVisionService>(client =>
{
    client.Timeout = TimeSpan.FromMinutes(3); // Extended timeout for LLM inference
});

builder.Services.AddControllers();
builder.Services.AddOpenApi();

var app = builder.Build();

// Configure the HTTP request pipeline
if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

app.UseCors("AllowFrontend");

app.UseAuthorization();

app.MapControllers();

// Automatically launch Native Stealth Window on startup (Always ON, 100% Invisible to Zoom/Teams/Meet)
var stealthManager = app.Services.GetRequiredService<IStealthWindowManager>();
Task.Run(async () =>
{
    await Task.Delay(1200); // Allow server to bind endpoints first
    stealthManager.LaunchStealthWindow();
});

app.Run();
