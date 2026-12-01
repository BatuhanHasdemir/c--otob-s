namespace BusTicket.Application.Contracts.Common;

// Contract-level enums. DTOs do not reference domain types, so they can later move to a project shared
// with the Blazor client (PLAN.md §13) without dragging the domain along. Serialized as strings.

public enum GenderDto
{
    Male,
    Female,
}
