namespace BusTicket.Application.Audit;

/// <summary>
/// Security events that are not data changes (PLAN.md §9): refresh token reuse and account lockout. Data
/// changes are recorded by the audit interceptor; these are written by the service that detects them.
/// </summary>
public interface ISecurityAuditLog
{
    /// <summary>
    /// Writes the event about <paramref name="userId"/> immediately, under the user's company. It deliberately
    /// ignores the request's cancellation: a caller that aborts the request must not be able to skip the record.
    /// </summary>
    Task RecordAsync(string action, Guid userId);
}
