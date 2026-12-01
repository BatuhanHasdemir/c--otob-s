namespace BusTicket.Domain.Common;

/// <summary>
/// Thrown when a domain invariant or state transition rule is violated.
/// <see cref="Code"/> is a stable, machine-readable English error code (e.g. "gender_rule_violation");
/// <see cref="Details"/> carries optional extra data (e.g. the list of layout errors).
/// </summary>
public class DomainException(
    string code,
    string message,
    IReadOnlyDictionary<string, object?>? details = null) : Exception(message)
{
    private static readonly IReadOnlyDictionary<string, object?> NoDetails = new Dictionary<string, object?>();

    public string Code { get; } = code;

    public IReadOnlyDictionary<string, object?> Details { get; } = details ?? NoDetails;
}
