namespace BusTicket.Application.Abstractions;

/// <summary>
/// The caller of the current request, read from the validated access token.
/// Outside a request (background jobs) every value is null, meaning "system".
/// </summary>
public interface ICurrentUser
{
    bool IsAuthenticated { get; }

    Guid? UserId { get; }

    string? Role { get; }

    /// <summary>Set only for CompanyAdmin users (from the <c>company_id</c> claim).</summary>
    Guid? CompanyId { get; }

    string? IpAddress { get; }
}
