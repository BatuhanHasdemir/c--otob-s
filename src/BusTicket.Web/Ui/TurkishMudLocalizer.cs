using Microsoft.Extensions.Localization;
using MudBlazor;

namespace BusTicket.Web.Ui;

/// <summary>
/// Turkish names for MudBlazor's own buttons, which screen readers announce: the × of a field, the calendar's arrows,
/// the pager and the close buttons (phase 12). Keys without a translation here keep MudBlazor's English text.
/// </summary>
public sealed class TurkishMudLocalizer : MudLocalizer
{
    private static readonly Dictionary<string, string> Translations = new(StringComparer.Ordinal)
    {
        ["MudInput_Clear"] = "Temizle",
        ["MudInput_Increment"] = "Artır",
        ["MudInput_Decrement"] = "Azalt",
        ["MudBaseDatePicker_Open"] = "Takvimi aç",
        ["MudBaseDatePicker_PrevMonth"] = "Önceki ay",
        ["MudBaseDatePicker_NextMonth"] = "Sonraki ay",
        ["MudBaseDatePicker_PrevYear"] = "Önceki yıl",
        ["MudBaseDatePicker_NextYear"] = "Sonraki yıl",
        ["MudPagination_FirstPage"] = "İlk sayfa",
        ["MudPagination_PreviousPage"] = "Önceki sayfa",
        ["MudPagination_NextPage"] = "Sonraki sayfa",
        ["MudPagination_LastPage"] = "Son sayfa",
        ["MudSelect_SelectAll"] = "Tümünü seç",
        ["MudAlert_Close"] = "Kapat",
        ["MudDialog_Close"] = "Kapat",
        ["MudSnackbar_Close"] = "Kapat",
    };

    public override LocalizedString this[string key] =>
        Translations.TryGetValue(key, out var text) ? new LocalizedString(key, text) : new LocalizedString(key, key, resourceNotFound: true);
}
