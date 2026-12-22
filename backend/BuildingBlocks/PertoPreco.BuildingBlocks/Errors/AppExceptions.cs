namespace PertoPreco.BuildingBlocks.Errors;

/// <summary>Base for exceptions that map to a well-defined HTTP status.</summary>
public abstract class AppException(string message) : Exception(message)
{
    public abstract int StatusCode { get; }
    public abstract string Title { get; }
}

public sealed class NotFoundException(string resource, object id)
    : AppException($"{resource} '{id}' não encontrado.")
{
    public override int StatusCode => 404;
    public override string Title => "Recurso não encontrado";
}

public sealed class ConflictException(string message) : AppException(message)
{
    public override int StatusCode => 409;
    public override string Title => "Conflito";
}

/// <summary>Business-rule violation. Carries field-level errors when available.</summary>
public sealed class DomainValidationException : AppException
{
    public DomainValidationException(string message) : base(message) =>
        Errors = new Dictionary<string, string[]>();

    public DomainValidationException(string field, string message) : base(message) =>
        Errors = new Dictionary<string, string[]> { [field] = [message] };

    public IReadOnlyDictionary<string, string[]> Errors { get; }
    public override int StatusCode => 400;
    public override string Title => "Dados inválidos";
}

/// <summary>A downstream service required to fulfil the request is unavailable.</summary>
public sealed class DependencyUnavailableException(string dependency, string detail)
    : AppException($"O serviço '{dependency}' está indisponível no momento. {detail}".Trim())
{
    public string Dependency { get; } = dependency;
    public override int StatusCode => 503;
    public override string Title => "Dependência indisponível";
}
