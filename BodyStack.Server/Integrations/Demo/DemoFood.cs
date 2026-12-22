using System.Globalization;
using BodyStack.Server.Domain.Meals;

namespace BodyStack.Server.Integrations.Demo;

/// <summary>A name in both languages of the app.</summary>
internal sealed record DemoName(string Polish, string English)
{
    /// <summary>In the language of the current request, see UseRequestLocalization in Program.cs.</summary>
    public string Localized => CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == "pl" ? Polish : English;
}

/// <summary>A food with its nutrients in grams per 100 g.</summary>
internal sealed record DemoFood(
    string Polish, string English, double Protein, double Fat, double Carbohydrate, double Fiber, double Sugars, double Salt)
{
    public DemoName Name { get; } = new(Polish, English);

    /// <summary>Energy follows from the nutrients, as on a label, so the two always agree.</summary>
    public double KilocaloriesPerGram => ((4 * Protein) + (9 * Fat) + (4 * Carbohydrate) + (2 * Fiber)) / 100;

    public Nutrients NutrientsIn(double grams)
    {
        return new Nutrients(
            Round(KilocaloriesPerGram * grams, 0),
            In(Protein), In(Fat), In(Carbohydrate), In(Fiber), In(Sugars), In(Salt));

        decimal In(double per100Grams) => Round(per100Grams * grams / 100, 1);
        static decimal Round(double value, int decimals) => Math.Round((decimal)value, decimals, MidpointRounding.AwayFromZero);
    }
}

/// <param name="IsFlexible">The portion grows and shrinks with appetite. Others come in fixed pieces, like an egg.</param>
internal sealed record DemoPortion(DemoFood Food, double Grams, bool IsFlexible = false);
