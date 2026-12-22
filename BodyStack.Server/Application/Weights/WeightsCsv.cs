using System.Globalization;
using BodyStack.Server.Domain.Weights;

namespace BodyStack.Server.Application.Weights;

/// <summary>Reads weights from a CSV file, as other apps and spreadsheets save them.</summary>
/// <remarks>
/// Columns are separated with a semicolon, a tab or a comma. A header is optional. Without one, the date comes first and
/// the weight second. The weight is in kilograms, with a decimal point or comma.
/// </remarks>
public static class WeightsCsv
{
    private static readonly string[] DateFormats = ["yyyy-MM-dd", "yyyy-M-d", "dd.MM.yyyy", "d.M.yyyy", "yyyy/MM/dd", "yyyy.MM.dd"];

    /// <param name="Weights">The last weight of each day in the file.</param>
    /// <param name="SkippedLines">Numbers of the lines without a usable date and weight, starting from 1.</param>
    public sealed record Result(IReadOnlyDictionary<DateOnly, decimal> Weights, IReadOnlyList<int> SkippedLines);

    private sealed record Columns(int Date, int Weight, int Count);

    /// <param name="today">Later dates are skipped.</param>
    public static Result Parse(string text, DateOnly today)
    {
        var lines = text.TrimStart('\uFEFF').ReplaceLineEndings("\n").Split('\n');
        var weights = new Dictionary<DateOnly, decimal>();
        var skipped = new List<int>();
        Columns? columns = null;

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
                    continue;
                }

                columns = new Columns(Date: 0, Weight: 1, Count: 2);
            }

            if (TryParseDate(fields.ElementAtOrDefault(columns.Date), out var date)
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

        return new Result(weights, skipped);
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
    private static Columns? FindColumns(List<string> header)
    {
        var date = header.FindIndex(name => Contains(name, "date") || Contains(name, "data"));

        // A weight in pounds would look like a believable one in kilograms.
        var weight = header.FindIndex(name =>
            (Contains(name, "weight") || Contains(name, "waga") || Contains(name, "masa") || Contains(name, "kg")) && !Contains(name, "lb"));
        return date >= 0 && weight >= 0 ? new Columns(date, weight, header.Count) : null;

        static bool Contains(string name, string part) => name.Contains(part, StringComparison.OrdinalIgnoreCase);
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
