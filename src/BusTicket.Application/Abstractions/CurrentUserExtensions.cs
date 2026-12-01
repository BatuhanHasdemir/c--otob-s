using BusTicket.Application.Common.Errors;

namespace BusTicket.Application.Abstractions;

public static class CurrentUserExtensions
{
    /// <summary>
    /// The caller's company id from the access token. Company endpoints are guarded by the CompanyAdmin
    /// policy, so a missing value means a wiring error; it is still refused rather than trusted.
    /// </summary>
    public static Guid RequireCompanyId(this ICurrentUser currentUser) =>
        currentUser.CompanyId ?? throw AppException.Forbidden();
}
