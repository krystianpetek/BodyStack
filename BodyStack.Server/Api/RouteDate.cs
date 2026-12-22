using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using BodyStack.Server.Domain.Days;

namespace BodyStack.Server.Api;

/// <summary>A date in a URL, only accepted as yyyy-MM-dd and within a sensible range.</summary>
public readonly record struct RouteDate(DateOnly Value)
{
    public static bool TryParse([NotNullWhen(true)] string? text, out RouteDate date)
    {
        var valid = DateOnly.TryParseExact(text, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var value)
            && IsSensible(value.Year);
        date = new RouteDate(value);
        return valid;
    }

    internal static bool IsSensible(int year) => year is >= 2000 and < 2100;
}

/// <summary>A month in a URL, only accepted as yyyy-MM and within a sensible range.</summary>
public readonly record struct RouteMonth(YearMonth Value)
{
    public static bool TryParse([NotNullWhen(true)] string? text, out RouteMonth month)
    {
        var valid = YearMonth.TryParse(text, out var value) && RouteDate.IsSensible(value.Year);
        month = new RouteMonth(value);
        return valid;
    }
}
