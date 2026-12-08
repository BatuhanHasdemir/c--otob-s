namespace BusTicket.Web.Ui;

/// <summary>Turkish suffixes for city names in running text.</summary>
public static class TurkishGrammar
{
    private const string BackVowels = "aıouâû";
    private const string FrontVowels = "eiöüî";
    private const string VoicelessConsonants = "çfhkpsşt";

    /// <summary>
    /// The ablative ("from") of a proper name with its apostrophe, following vowel harmony and consonant assimilation.
    /// </summary>
    /// <example>İstanbul'dan, İzmir'den, Muş'tan, Kilis'ten, Rize'den</example>
    public static string Ablative(string name)
    {
        var lower = name.ToLower(Display.Turkish);
        var lastVowel = lower.LastOrDefault(c => BackVowels.Contains(c) || FrontVowels.Contains(c));
        var vowel = FrontVowels.Contains(lastVowel) ? 'e' : 'a';
        var consonant = lower.Length > 0 && VoicelessConsonants.Contains(lower[^1]) ? 't' : 'd';
        return $"{name}'{consonant}{vowel}n";
    }
}
