namespace BusTicket.Domain.Common;

/// <summary>
/// Marks an entity that belongs to exactly one company (bus types, buses, trips).
/// Infrastructure applies a company isolation query filter to every such entity as a safety net;
/// services still check ownership explicitly.
/// </summary>
public interface ICompanyOwned
{
    Guid CompanyId { get; }
}
