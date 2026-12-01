namespace BusTicket.Application.Auth;

/// <summary>The identity facts needed to issue tokens. Every user has exactly one role.</summary>
public sealed record AuthUser(Guid Id, string Email, string FullName, string Role, Guid? CompanyId);
