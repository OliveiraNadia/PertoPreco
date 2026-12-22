using System.Reflection;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.OpenApi.Models;
using PertoPreco.BuildingBlocks.Errors;
using PertoPreco.BuildingBlocks.Http;
using PertoPreco.BuildingBlocks.Messaging;
using PertoPreco.BuildingBlocks.Persistence;

namespace PertoPreco.BuildingBlocks.Hosting;

/// <summary>Cross-cutting setup shared by all services: logging, errors, Swagger, health, messaging.</summary>
public static class ServiceDefaults
{
    public const string DemoSeedCorrelationId = "demo-seed";

    public static WebApplicationBuilder AddServiceDefaults(this WebApplicationBuilder builder, string serviceName, string description)
    {
        builder.Logging.ClearProviders();
        builder.Logging.AddJsonConsole(o =>
        {
            o.IncludeScopes = true;
            o.TimestampFormat = "yyyy-MM-ddTHH:mm:ss.fffZ ";
            o.UseUtcTimestamp = true;
        });

        builder.Services.AddControllers()
            .AddJsonOptions(o => o.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter()));
        builder.Services.AddProblemDetails();
        builder.Services.AddExceptionHandler<GlobalExceptionHandler>();
        builder.Services.Configure<ApiBehaviorOptions>(o =>
        {
            o.InvalidModelStateResponseFactory = ctx =>
            {
                var problem = new ValidationProblemDetails(ctx.ModelState)
                {
                    Status = 400,
                    Title = "Dados inválidos",
                    Instance = ctx.HttpContext.Request.Path,
                    Detail = "Um ou mais campos não passaram na validação."
                };
                problem.Extensions["correlationId"] = CorrelationContext.Current;
                return new BadRequestObjectResult(problem) { ContentTypes = { "application/problem+json" } };
            };
        });

        builder.Services.AddEndpointsApiExplorer();
        builder.Services.AddSwaggerGen(o =>
        {
            o.SwaggerDoc("v1", new OpenApiInfo { Title = $"PertoPreço — {serviceName}", Version = "v1", Description = description });
            var xml = Path.Combine(AppContext.BaseDirectory, $"{Assembly.GetEntryAssembly()?.GetName().Name}.xml");
            if (File.Exists(xml)) o.IncludeXmlComments(xml);
        });

        builder.Services.AddCors(o => o.AddDefaultPolicy(p => p
            .WithOrigins(builder.Configuration.GetSection("Cors:Origins").Get<string[]>() ?? ["http://localhost:5173", "http://localhost:8080"])
            .AllowAnyHeader().AllowAnyMethod().WithExposedHeaders(CorrelationContext.HeaderName)));

        builder.Services.AddHealthChecks().AddCheck("self", () => HealthCheckResult.Healthy(), tags: ["live"]);
        builder.Services.AddTransient<CorrelationIdDelegatingHandler>();
        return builder;
    }

    /// <summary>Registers the service's own PostgreSQL database plus the outbox dispatcher.</summary>
    public static WebApplicationBuilder AddServiceDatabase<TContext>(this WebApplicationBuilder builder)
        where TContext : DbContext, IMessagingDbContext
    {
        var cs = builder.Configuration.GetConnectionString("Database")
                 ?? throw new InvalidOperationException("ConnectionStrings:Database is not configured.");
        builder.Services.AddDbContext<TContext>(o => o.UseNpgsql(cs, npg => npg.EnableRetryOnFailure(3)));
        builder.Services.AddHealthChecks().AddDbContextCheck<TContext>("database", tags: ["ready"]);
        return builder;
    }

    public static WebApplicationBuilder AddMessaging(this WebApplicationBuilder builder)
    {
        builder.Services.Configure<RabbitMqOptions>(builder.Configuration.GetSection(RabbitMqOptions.SectionName));
        builder.Services.AddSingleton<RabbitMqConnection>();
        builder.Services.AddSingleton<IEventPublisher, RabbitMqEventPublisher>();
        builder.Services.AddHealthChecks().AddCheck<RabbitMqHealthCheck>("rabbitmq", tags: ["ready"]);
        return builder;
    }

    public static WebApplicationBuilder AddOutbox<TContext>(this WebApplicationBuilder builder)
        where TContext : DbContext, IMessagingDbContext
    {
        builder.Services.AddHostedService<OutboxDispatcher<TContext>>();
        return builder;
    }

    public static WebApplication UseServiceDefaults(this WebApplication app)
    {
        app.UseMiddleware<CorrelationIdMiddleware>();
        app.UseExceptionHandler();
        app.UseCors();
        app.UseSwagger();
        app.UseSwaggerUI(o => o.DocumentTitle = "PertoPreço API");
        app.MapGet("/", () => Results.Redirect("/swagger")).ExcludeFromDescription();
        app.MapHealthChecks("/health/live", new HealthCheckOptions { Predicate = c => c.Tags.Contains("live") });
        app.MapHealthChecks("/health", new HealthCheckOptions { ResponseWriter = HealthResponseWriter.WriteAsync });
        app.MapControllers();
        return app;
    }

    /// <summary>Applies pending EF Core migrations (with retry while PostgreSQL starts) and runs the seeder.</summary>
    public static async Task MigrateAndSeedAsync<TContext>(this WebApplication app, Func<TContext, CancellationToken, Task>? seed = null)
        where TContext : DbContext
    {
        var logger = app.Services.GetRequiredService<ILoggerFactory>().CreateLogger("Database");
        for (var attempt = 1; ; attempt++)
        {
            try
            {
                await using var scope = app.Services.CreateAsyncScope();
                var db = scope.ServiceProvider.GetRequiredService<TContext>();
                await db.Database.MigrateAsync();
                logger.LogInformation("Database migrated: {Migrations}", string.Join(", ", await db.Database.GetAppliedMigrationsAsync()));
                if (seed is not null && app.Configuration.GetValue("Database:SeedDemoData", true))
                {
                    CorrelationContext.Current = DemoSeedCorrelationId; // seed events are not notified on Teams
                    await seed(db, CancellationToken.None);
                }
                return;
            }
            catch (Exception ex) when (attempt < 10)
            {
                logger.LogWarning("Database not ready (attempt {Attempt}): {Error}", attempt, ex.Message);
                await Task.Delay(TimeSpan.FromSeconds(3));
            }
        }
    }
}

public sealed class RabbitMqHealthCheck(RabbitMqConnection connection) : IHealthCheck
{
    public Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken cancellationToken = default) =>
        Task.FromResult(connection.IsConnected
            ? HealthCheckResult.Healthy("Connected")
            : HealthCheckResult.Degraded("Not connected yet (events stay in the outbox until the broker is reachable)"));
}

internal static class HealthResponseWriter
{
    public static Task WriteAsync(HttpContext context, HealthReport report) =>
        context.Response.WriteAsJsonAsync(new
        {
            status = report.Status.ToString(),
            totalDurationMs = report.TotalDuration.TotalMilliseconds,
            checks = report.Entries.Select(e => new { name = e.Key, status = e.Value.Status.ToString(), description = e.Value.Description })
        });
}
