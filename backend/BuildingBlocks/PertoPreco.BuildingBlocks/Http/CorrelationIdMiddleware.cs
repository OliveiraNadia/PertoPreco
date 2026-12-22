using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;

namespace PertoPreco.BuildingBlocks.Http;

/// <summary>Reads or creates the X-Correlation-Id header and pushes it into the logging scope.</summary>
public sealed class CorrelationIdMiddleware(RequestDelegate next, ILogger<CorrelationIdMiddleware> logger)
{
    public async Task InvokeAsync(HttpContext context)
    {
        var incoming = context.Request.Headers[CorrelationContext.HeaderName].ToString();
        var correlationId = string.IsNullOrWhiteSpace(incoming) || incoming.Length > 64
            ? Guid.NewGuid().ToString("N")
            : incoming;
        CorrelationContext.Current = correlationId;
        context.Response.Headers[CorrelationContext.HeaderName] = correlationId;

        using (logger.BeginScope(new Dictionary<string, object> { ["CorrelationId"] = correlationId }))
        {
            var started = System.Diagnostics.Stopwatch.GetTimestamp();
            await next(context);
            if (!context.Request.Path.StartsWithSegments("/health"))
            {
                logger.LogInformation("HTTP {Method} {Path} responded {StatusCode} in {ElapsedMs:0.0} ms",
                    context.Request.Method, context.Request.Path, context.Response.StatusCode,
                    System.Diagnostics.Stopwatch.GetElapsedTime(started).TotalMilliseconds);
            }
        }
    }
}

/// <summary>Propagates the correlation id on outgoing HttpClient calls (service-to-service).</summary>
public sealed class CorrelationIdDelegatingHandler : DelegatingHandler
{
    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        request.Headers.Remove(CorrelationContext.HeaderName);
        request.Headers.Add(CorrelationContext.HeaderName, CorrelationContext.Current);
        return base.SendAsync(request, cancellationToken);
    }
}
