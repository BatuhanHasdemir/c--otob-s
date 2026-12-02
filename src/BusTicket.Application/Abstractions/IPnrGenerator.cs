namespace BusTicket.Application.Abstractions;

/// <summary>Creates booking references (PNR). Uniqueness is checked by the caller under the write lock.</summary>
public interface IPnrGenerator
{
    string Generate();
}
