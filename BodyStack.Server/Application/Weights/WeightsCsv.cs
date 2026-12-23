using System.Globalization;
using BodyStack.Server.Domain.Exceptions;
using BodyStack.Server.Domain.Weights;

namespace BodyStack.Server.Application.Weights;

/// <summary>Reads weights from a CSV file, as other apps and spreadsheets save them.</summary>
/// <remarks>
/// Columns are separated with a semicolon, a tab or a comma. A header is optional. Without one, the date comes first and
/// the weight second. The weight is in kilograms, with a decimal point or comma. When the file says that it is in another
/// unit, all of it is refused.
/// </remarks>
public static class WeightsCsv
{
    private static readonly string[] DateFormats = ["yyyy-MM-dd", "yyyy-M-d", "dd.MM.yyyy", "d.M.yyyy", "yyyy/MM/dd", "yyyy.MM.dd"];

    /// <param name="Weights">The last weight of each day in the file.</param>
    /// <param name="SkippedLines">Numbers of the lines without a usable date and weight, starting from 1.</param>
    public sealed record Result(IReadOnlyDictionary<DateOnly, decimal> Weights, IReadOnlyList<int> SkippedLines);

    /// <param name="IsInKilograms">The header says so. Units named elsewhere are then about something else.</param>
    private sealed record Columns(int Date, int Weight, int Count, bool IsInKilograms);

    /// <param name="today">Later dates are skipped.</param>
    /// <exception cref="WeightsInOtherUnitException">The weights are not in kilograms.</exception>
    public static Result Parse(string text, DateOnly today)
    {
        var lines = text.TrimStart('\uFEFF').ReplaceLineEndings("\n").Split('\n');
        var weights = new Dictionary<DateOnly, decimal>();
        var skipped = new List<int>();
        Columns? columns = null;
        var namesOtherUnit = false;

        for (var i = 0; i < lines.Length; i++)
        {
            if (string.IsNullOrWhiteSpace(lines[i]))
            {
                continue;
            }

            var separator = SeparatorOf(lines[i]);
            var fields = Split(lines[i], separator);
            if (columns is null)
            {
                columns = FindColumns(fields);
                if (columns is not null)
                {
                    namesOtherUnit |= fields.Any(WeightUnits.NamesOther);
                    continue;
                }

                // A title can come before the header, so only a line with a date shows that there is none.
                if (fields.Any(field => TryParseDate(field, out _)))
                {
                    columns = new Columns(Date: 0, Weight: 1, Count: 2, IsInKilograms: false);
                }
            }

            namesOtherUnit |= NamesOtherUnit(fields, columns);
            if (columns is not null
                && TryParseDate(fields.ElementAtOrDefault(columns.Date), out var date)
                && date.Year >= 2000
                && date <= today
                && TryParseWeight(WeightField(fields, columns, separator), out var kilograms))
            {
                weights[date] = kilograms;
            }
            else
            {
                skipped.Add(i + 1);
            }
        }

        return namesOtherUnit && columns is not { IsInKilograms: true }
            ? throw new WeightsInOtherUnitException()
            : new Result(weights, skipped);
    }

    private static char SeparatorOf(string line) => line.Contains(';') ? ';' : line.Contains('\t') ? '\t' : ',';

    private static List<string> Split(string line, char separator)
    {
        var fields = new List<string>();
        var field = new System.Text.StringBuilder();
        var quoted = false;
        foreach (var c in line)
        {
            if (c == '"')
            {
                quoted = !quoted;
            }
            else if (c == separator && !quoted)
            {
                fields.Add(field.ToString().Trim());
                field.Clear();
            }
            else
            {
                field.Append(c);
            }
        }

        fields.Add(field.ToString().Trim());
        return fields;
    }

    /// <returns>Null when the line is not a header.</returns>
    /// <exception cref="WeightsInOtherUnitException">There is a column with the weight, but only in another unit.</exception>
    private static Columns? FindColumns(List<string> header)
    {
        var date = header.FindIndex(name => Contains(name, "date") || Contains(name, "data"));
        if (date < 0)
        {
            return null;
        }

        // Next to the weight there can be the mass of muscles, or the index in kg/m², so the clearest name wins.
        var weights = header.Select((name, index) => (Name: name, Index: index))
            .Where(column => column.Index != date && RankOf(column.Name) < 3 && !IsRowNumber(column.Name, column.Index))
            .OrderBy(column => RankOf(column.Name))
            .ToList();
        if (weights.Count == 0)
        {
            return null;
        }

        var best = weights.Where(column => RankOf(column.Name) == RankOf(weights[0].Name)).ToList();
        var usable = best.Where(column => !WeightUnits.IsInOther(column.Name)).OrderByDescending(column => WeightUnits.IsInKilograms(column.Name)).ToList();
        return usable.Count > 0
            ? new Columns(date, usable[0].Index, header.Count, WeightUnits.IsInKilograms(usable[0].Name))
            : throw new WeightsInOtherUnitException();

        static int RankOf(string name)
            => Contains(name, "/m") ? 3
                : Contains(name, "weight") || Contains(name, "waga") ? 0
                : Contains(name, "masa") || Contains(name, "mass") ? 1
                : WeightUnits.IsInKilograms(name) || WeightUnits.NamesOther(name) || WeightUnits.IsPoundSign(name) ? 2
                : 3;

        // Before the date, "#" is the number of the line.
        bool IsRowNumber(string name, int index) => WeightUnits.IsPoundSign(name) && index < date;

        static bool Contains(string name, string part) => name.Contains(part, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>Whether a line other than the header says that the weights are not in kilograms.</summary>
    /// <param name="columns">Null in a line before the header.</param>
    private static bool NamesOtherUnit(List<string> fields, Columns? columns)
    {
        // "165.2 lb", or "(lbs)" in a line with units below the header.
        if (columns is not null && fields.ElementAtOrDefault(columns.Weight) is { } weight && WeightUnits.IsInOther(weight))
        {
            return true;
        }

        // A title above the header, or a line with units below it. In a line with a weight, only a column of its own counts.
        return columns is null || !TryParseDate(fields.ElementAtOrDefault(columns.Date), out _)
            ? fields.Any(WeightUnits.NamesOther)
            : fields.Where((_, index) => index != columns.Date).Any(WeightUnits.IsOther);
    }

    private static string? WeightField(List<string> fields, Columns columns, char separator)
    {
        var field = fields.ElementAtOrDefault(columns.Weight);

        // "2026-05-04,74,5" has one column too many, because the comma also separates the decimals.
        return separator == ','
            && fields.Count == columns.Count + 1
            && fields.ElementAtOrDefault(columns.Weight + 1) is { Length: 1 or 2 } decimals
            && decimals.All(char.IsAsciiDigit)
                ? $"{field}.{decimals}"
                : field;
    }

    private static bool TryParseDate(string? text, out DateOnly date)
    {
        // A time of day may follow the date.
        var day = text?.Split(' ', 'T')[0];
        return DateOnly.TryParseExact(day, DateFormats, CultureInfo.InvariantCulture, DateTimeStyles.None, out date);
    }

    private static bool TryParseWeight(string? text, out decimal kilograms)
    {
        var number = text?.Replace("kg", "", StringComparison.OrdinalIgnoreCase).Trim().Replace(',', '.');
        var valid = decimal.TryParse(number, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out kilograms);
        kilograms = WeightRecord.Round(kilograms);
        return valid && WeightRecord.IsSensible(kilograms);
    }
}
