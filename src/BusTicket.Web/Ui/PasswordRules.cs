using BusTicket.Contracts.Common;

namespace BusTicket.Web.Ui;

/// <summary>
/// What the checklist under a new password ticks off while it is typed (Components/PasswordChecklist.razor): the
/// length the server asks for (PLAN §7, no character-class rules) and that the second field repeats the first. The
/// form's own validation still decides; these only show the way there.
/// </summary>
public static class PasswordRules
{
    public static bool IsLongEnough(string password) => password.Length >= ContractLimits.PasswordMinLength;

    /// <summary>Only once something is typed in the second field: an empty confirmation matches nothing yet.</summary>
    public static bool Matches(string password, string confirmation) =>
        confirmation.Length > 0 && string.Equals(confirmation, password, StringComparison.Ordinal);
}
