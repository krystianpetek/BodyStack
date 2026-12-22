using System.Globalization;
using System.Text;
using BodyStack.Server.Domain.Meals;

namespace BodyStack.Server.Application.Days;

public static class MealsCsv
{
    private const int ValueCount = 7;

    public static string Build(IEnumerable<(DateOnly Date, IReadOnlyList<Meal> Meals)> days)
    {
        var csv = new StringBuilder();
        csv.AppendLine("date,kcal,protein,fat,carbohydrate,fiber,sugars,salt");

        foreach (var (date, meals) in days)
        {
            csv.Append(date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));

            // Fitatu also lists meals that nothing was entered for. Without food nobody knows what was eaten, and a 0 would claim that nothing was.
            if (meals.All(meal => meal.Items.Count == 0))
            {
                csv.AppendLine(new string(',', ValueCount));
                continue;
            }

            var totals = Nutrients.Sum(meals.Select(meal => meal.GetTotals()));
            decimal[] values =
            [
                totals.Energy, totals.Protein, totals.Fat, totals.Carbohydrate, totals.Fiber, totals.Sugars, totals.Salt,
            ];

            foreach (var value in values)
            {
                csv.Append(',').Append(Math.Round(value, 1, MidpointRounding.AwayFromZero).ToString("0.0", CultureInfo.InvariantCulture));
            }

            csv.AppendLine();
        }

        return csv.ToString();
    }
}
