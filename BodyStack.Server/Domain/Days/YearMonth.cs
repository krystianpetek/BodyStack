using System.Diagnostics.CodeAnalysis;
using System.Globalization;

namespace BodyStack.Server.Domain.Days;

/// <summary>A calendar month, written as yyyy-MM.</summary>
public readonly record struct YearMonth(int Year, int Month)
{
    public DateOnly FirstDay => new(Year, Month, 1);
    public DateOnly LastDay => new(Year, Month, DateTime.DaysInMonth(Year, Month));

    public IEnumerable<DateOnly> Days()
    {
        for (var day = FirstDay; day <= LastDay; day = day.AddDays(1))
        {
            yield return day;
        }
    }

    public static bool TryParse([NotNullWhen(true)] string? text, out YearMonth month)
    {
        var valid = DateOnly.TryParseExact(text, "yyyy-MM", CultureInfo.InvariantCulture, DateTimeStyles.None, out var day);
        month = valid ? new YearMonth(day.Year, day.Month) : default;
        return valid;
    }

    public override string ToString() => FirstDay.ToString("yyyy-MM", CultureInfo.InvariantCulture);
}
