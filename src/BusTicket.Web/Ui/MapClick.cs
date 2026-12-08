namespace BusTicket.Web.Ui;

/// <summary>
/// What a click on the home page's map does to the chosen route (phase 11, second click on the origin in phase 12).
/// The first province clicked is the origin, the next one the destination; a second click undoes a choice:
/// on the destination it goes back to all of the origin's routes, on the origin it cancels the whole choice.
/// </summary>
public static class MapClick
{
    public static RoutePick OnProvince(int? origin, int? destination, int city)
    {
        if (origin is not { } from)
        {
            return new RoutePick(city, null);
        }

        if (city == from)
        {
            return default;
        }

        return new RoutePick(from, city == destination ? null : city);
    }

    /// <summary>
    /// A pin's label is the origin's or one of its destinations'. The chosen destination's label does nothing, so that
    /// reading its price does not undo the choice; null when nothing changes.
    /// </summary>
    public static RoutePick? OnPin(int? origin, int? destination, int city)
    {
        if (origin is not { } from)
        {
            return null;
        }

        if (city == from)
        {
            return default(RoutePick);
        }

        return city == destination ? null : new RoutePick(from, city);
    }
}
