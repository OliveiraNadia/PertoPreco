namespace PertoPreco.BuildingBlocks.Http;

/// <summary>Ambient correlation id flowing through HTTP calls, logs and events.</summary>
public static class CorrelationContext
{
    public const string HeaderName = "X-Correlation-Id";
    private static readonly AsyncLocal<string?> _current = new();

    public static string Current
    {
        get => _current.Value ??= Guid.NewGuid().ToString("N");
        set => _current.Value = value;
    }
}
