using SantanderProductRecommendation.Configuration;
using SantanderProductRecommendation.Middlewares;
using SantanderProductRecommendation.Services.Ingestion.Interfaces;
using SantanderProductRecommendation.Services.Ingestion.Implementations;
using SantanderProductRecommendation.Services.FeatureEngineering.Interfaces;
using SantanderProductRecommendation.Services.FeatureEngineering.Implementations;

namespace SantanderProductRecommendation.Extensions;

public static class ServiceCollectionExtensions
{
    public static IServiceCollection AddApiServices(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddControllers();
        services
            .AddEndpointsApiExplorer()
            .AddSwaggerGen() 
            .AddExceptionHandlerServices()
            .AddIngestionServices(configuration)
            .AddHostedService<IngestionBackgroundService>()
            .AddFeatureEngineeringServices()
            .AddCors(options =>
            {
                options.AddPolicy("AllowAll", policy =>
                {
                    policy.AllowAnyOrigin()
                          .AllowAnyMethod()
                          .AllowAnyHeader();
                });
            });

        return services;
    }

    public static IServiceCollection AddIngestionServices(this IServiceCollection services, IConfiguration configuration)
    {
        services.Configure<IngestionOptions>(configuration.GetSection("Ingestion"));

        services
            .AddSingleton<DataIngestionService>()
            .AddSingleton<IFileStorageService, FileStorageService>()
            .AddSingleton<ICsvValidationService, CsvValidationService>()
            .AddSingleton<IJobRepository, JobRepository>()
            .AddSingleton<IIngestionService, IngestionService>();

        return services;
    }

    public static IServiceCollection AddFeatureEngineeringServices(this IServiceCollection services)
    {
        services
            .AddSingleton<IFeatureJobRepository, FeatureJobRepository>()
            .AddSingleton<IFeatureEngineeringRepository, FeatureEngineeringRepository>()
            .AddSingleton<IFeatureEngineeringService, FeatureEngineeringService>()
            .AddHostedService<FeatureEngineeringBackgroundService>();

        return services;
    }

    public static IServiceCollection AddExceptionHandlerServices(this IServiceCollection services)
    {
        services
            .AddExceptionHandler<GlobalExceptionHandler>()
            .AddProblemDetails();

        return services;
    }
}
