namespace SantanderProductRecommendation.Extensions;

public static class WebApplicationExtensions
{
    public static WebApplication ConfigureApi(this WebApplication app)
    {
        if (app.Environment.IsDevelopment())
        {
            app.MapOpenApi();
            app.UseSwagger();
            app.UseSwaggerUI(options =>
            {
                options.SwaggerEndpoint("/swagger/v1/swagger.json", "Santander Product Recommendation API");
            });
        }

        app.UseSantanderExceptionHandler();
        app.UseSantanderCors();
        app.UseHttpsRedirection();
        app.UseAuthorization();
        app.MapControllers();
        
        app.MapGet("/health", () => Results.Ok(new { status = "healthy", timestamp = DateTime.UtcNow }))
           .WithName("HealthCheck");

        return app;
    }

    public static IApplicationBuilder UseSantanderExceptionHandler(this IApplicationBuilder app)
    {
        app.UseExceptionHandler();
        return app;
    }

    public static IApplicationBuilder UseSantanderCors(this IApplicationBuilder app)
    {
        app.UseCors("AllowAll");
        return app;
    }
}
