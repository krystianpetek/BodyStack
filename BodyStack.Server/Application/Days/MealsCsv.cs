using System.Globalization;
using System.Text;
using BodyStack.Server.Domain.Meals;

namespace BodyStack.Server.Application.Days;

public static class MealsCsv
{
    public static string Build(IEnumerable<(DateOnly Date, IReadOnlyList<Meal> Meals)> days)
    {
        var csv = new StringBuilder();
        csv.AppendLine("date,kcal,protein,fat,carbohydrate,fiber,sugars,salt");

        foreach (var (date, meals) in days)
        {
            var totals = Nutrients.Sum(meals.Select(meal => meal.GetTotals()));
            decimal[] values =
            [
                totals.Energy, totals.Protein, totals.Fat, totals.Carbohydrate, totals.Fiber, totals.Sugars, totals.Salt,
            ];

            csv.Append(date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
            foreach (var value in values)
            {
                csv.Append(',').Append(Math.Round(value, 1, MidpointRounding.AwayFromZero).ToString("0.0", CultureInfo.InvariantCulture));
            }

            csv.AppendLine();
        }

        return csv.ToString();
    }
}
