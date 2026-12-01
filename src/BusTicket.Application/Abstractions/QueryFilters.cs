namespace BusTicket.Application.Abstractions;

/// <summary>Names of the global query filters, for queries that must deliberately bypass one.</summary>
public static class QueryFilters
{
    /// <summary>
    /// Limits company-owned entities to the caller's company and shows nothing to callers without one.
    /// Bypass it only where the query is meant to cross companies (system-wide uniqueness checks,
    /// platform admin views, public trip search) and say why at the call site.
    /// </summary>
    public const string CompanyIsolation = "CompanyIsolation";
}
