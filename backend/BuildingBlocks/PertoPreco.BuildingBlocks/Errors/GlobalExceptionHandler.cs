using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Npgsql;
using PertoPreco.BuildingBlocks.Http;

namespace PertoPreco.BuildingBlocks.Errors;

/// <summary>
/// Translates every unhandled exception into an RFC 7807 ProblemDetails response,
/// always carrying the correlation id so the error can be traced in the logs.
/// </summary>
public sealed class GlobalExceptionHandler(ILogger<GlobalExceptionHandler> logger) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext context, Exception exception, CancellationToken ct)
    {
        var problem = Map(exception);
        problem.Instance = context.Request.Path;
        problem.Extensions["correlationId"] = CorrelationContext.Current;
        problem.Extensions["traceId"] = context.TraceIdentifier;

        if (problem.Status >= 500)
            logger.LogError(exception, "Unhandled error {Status} on {Path}", problem.Status, context.Request.Path);
        else
            logger.LogWarning("Request rejected {Status} on {Path}: {Message}", problem.Status, context.Request.Path, exception.Message);

        context.Response.StatusCode = problem.Status ?? 500;
        // Serialize with the runtime type so ValidationProblemDetails keeps its "errors" field.
        await context.Response.WriteAsJsonAsync(problem, problem.GetType(), (System.Text.Json.JsonSerializerOptions?)null, "application/problem+json", ct);
        return true;
    }

    public static ProblemDetails Map(Exception exception) => exception switch
    {
        DomainValidationException v when v.Errors.Count > 0 =>
            new ValidationProblemDetails(v.Errors.ToDictionary(k => k.Key, k => k.Value))
            { Status = v.StatusCode, Title = v.Title, Detail = v.Message },
        AppException app => new ProblemDetails { Status = app.StatusCode, Title = app.Title, Detail = app.Message },
        DbUpdateException { InnerException: PostgresException { SqlState: PostgresErrorCodes.UniqueViolation } } =>
            new ProblemDetails { Status = 409, Title = "Conflito", Detail = "Já existe um registro com os mesmos dados únicos." },
        DbUpdateException { InnerException: PostgresException { SqlState: PostgresErrorCodes.ForeignKeyViolation } } =>
            new ProblemDetails { Status = 409, Title = "Conflito", Detail = "Operação viola a integridade referencial." },
        BadHttpRequestException bad =>
            new ProblemDetails { Status = 400, Title = "Requisição inválida", Detail = bad.Message },
        _ => new ProblemDetails { Status = 500, Title = "Erro interno", Detail = "Ocorreu um erro inesperado. Informe o correlationId ao suporte." }
    };
}
