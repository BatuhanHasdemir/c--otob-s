namespace BusTicket.Web.Ui;

/// <summary>
/// The origin and destination chosen on the home page (phase 11), shared by the search fields and the map so that a
/// choice in one shows in the other. Both change together, so a swap never passes through "same city twice".
/// </summary>
public readonly record struct RoutePick(int? OriginCityId, int? DestinationCityId);
