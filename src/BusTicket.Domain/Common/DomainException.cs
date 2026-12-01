namespace BusTicket.Domain.Common;

/// <summary>
/// Thrown when a domain invariant or state transition rule is violated.
/// <see cref="Code"/> is a stable, machine-readable English error code (e.g. "gender_rule_violation").
/// </summary>
public class DomainException(string code, string message) : Exception(message)
{
    public string Code { get; } = code;
}
