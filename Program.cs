using InterviewBackend.Extensions;
using InterviewBackend.Infra.AspNet.Bootstrap;
using Microsoft.AspNetCore.Builder;

// Step 1: Pre-builder environment initialization & Serilog bootstrap
MicroserviceBootstrap.Init("InterviewBackend");

// Step 2: Create WebApplicationBuilder
var builder = WebApplication.CreateBuilder(args);

// Step 3: Register application feature modules
builder.Services.AddInterviewBackendModules();

// Step 4: Register shared enterprise infrastructure defaults
builder.AddMicroserviceDefaults(new MicroserviceOptions { port = 5059 });

// Step 5: Build and configure HTTP request pipeline
var app = builder.Build();

app.UseMicroserviceDefaults();

app.Run();
