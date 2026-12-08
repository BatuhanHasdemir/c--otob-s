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

    /// <summary>
    /// The dative ("to") of a proper name with its apostrophe, following vowel harmony; a name ending in a vowel takes
    /// the buffer "y". Proper names keep their last consonant in writing (Elazığ'a, not Elazı'ğa).
    /// </summary>
    /// <example>Ankara'ya, İzmir'e, Muş'a, Rize'ye, Ağrı'ya</example>
    public static string Dative(string name)
    {
        var lower = name.ToLower(Display.Turkish);
        var lastVowel = lower.LastOrDefault(c => BackVowels.Contains(c) || FrontVowels.Contains(c));
        var vowel = FrontVowels.Contains(lastVowel) ? 'e' : 'a';
        var endsInVowel = lower.Length > 0 && (BackVowels.Contains(lower[^1]) || FrontVowels.Contains(lower[^1]));
        return endsInVowel ? $"{name}'y{vowel}" : $"{name}'{vowel}";
    }
}
