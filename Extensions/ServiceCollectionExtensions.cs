using InterviewBackend.Admin;
using InterviewBackend.Nijex;
using Microsoft.Extensions.DependencyInjection;

namespace InterviewBackend.Extensions;

/// <summary>
/// Dependency injection registration extensions for application modules and services.
/// </summary>
public static class ServiceCollectionExtensions
{
    /// <summary>
    /// Registers all feature modules and domain services into the DI container.
    /// </summary>
    public static IServiceCollection AddInterviewBackendModules(this IServiceCollection services)
    {
        services.AddSingleton<AdminService>();
        services.AddSingleton<NijexService>();

        return services;
    }
}
