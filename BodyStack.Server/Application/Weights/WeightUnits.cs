using System.Text.RegularExpressions;

namespace BodyStack.Server.Application.Weights;

/// <summary>Recognises units in the words of a file. A weight in pounds would look like a believable one in kilograms.</summary>
internal static partial class WeightUnits
{
    private static readonly HashSet<string> Kilograms = new(StringComparer.OrdinalIgnoreCase)
    {
        "kg", "kgs", "kilo", "kilos", "kilogram", "kilograms", "kilogramme", "kilogrammes", "kilogramy", "kilogramów", "kilogramach",
    };

    private static readonly HashSet<string> Others = new(StringComparer.OrdinalIgnoreCase)
    {
        "lb", "lbs", "lbm", "pound", "pounds", "funt", "funty", "funtów", "funtach",
        "st", "stone", "stones", "kamień", "kamienie", "kamieni", "kamieniach",
        "oz", "ounce", "ounces", "uncja", "uncje", "uncji", "uncjach",
        "jin", "catty", "catties", "斤", "市斤",
    };

    // Food and body composition are often in grams, so these count only where the weight itself is.
    private static readonly HashSet<string> Grams = new(StringComparer.OrdinalIgnoreCase)
    {
        "g", "gr", "gram", "grams", "gramme", "grammes", "gramy", "gramów", "gramach", "dag", "dkg",
    };

    public static bool IsInKilograms(string text) => Words(text).Any(Kilograms.Contains);

    /// <summary>Whether a text that is not about the weight itself names a unit that only weights of people come in.</summary>
    public static bool NamesOther(string text) => !IsInKilograms(text) && Words(text).Any(Others.Contains);

    /// <summary>Whether a weight, or the name of its column, is in another unit than kilograms.</summary>
    public static bool IsInOther(string text) => NamesOther(text) || (!IsInKilograms(text) && Words(text).Any(Grams.Contains));

    /// <summary>Whether a field holds nothing but another unit, as in a column of its own.</summary>
    public static bool IsOther(string text) => IsInOther(text) && Words(text).Count() == 1 && !text.Any(char.IsDigit);

    /// <summary>Also takes "WeightLbs", "weightlbs", "weight_lb" and "165lb" apart. The "st" of "1st" is not a unit, so it stays with its number.</summary>
    private static IEnumerable<string> Words(string text) => Word().Matches(GluedName().Replace(text, "$0 ")).Select(word => word.Value);

    [GeneratedRegex(@"(?:weight|waga|masa|mass)(?=\p{L})", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex GluedName();

    // A number starts only where no digit comes before it. Otherwise a very long one would be read again from every digit.
    [GeneratedRegex(@"(?<!\d)\d+(?:st|nd|rd|th)\b(?!\s*\d)|\p{Lu}?\p{Ll}+|\p{Lu}+(?!\p{Ll})|\p{Lo}+")]
    private static partial Regex Word();
}
