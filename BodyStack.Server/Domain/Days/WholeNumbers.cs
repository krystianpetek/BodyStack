namespace BodyStack.Server.Domain.Days;

public static class WholeNumbers
{
    public static int Round(decimal value) => (int)Math.Round(value, MidpointRounding.AwayFromZero);

    /// <summary>
    /// Rounds every part so that together they give exactly the total. Rounding each on its own could miss it by a few.
    /// </summary>
    /// <param name="total">The parts' sum, rounded either way.</param>
    /// <returns>The parts in the same order, each less than 1 away from its real value.</returns>
    public static IReadOnlyList<int> Split(int total, IReadOnlyList<decimal> parts)
    {
        var whole = parts.Select(part => (int)Math.Floor(part)).ToArray();

        // Whatever is still missing goes to the parts that lost the most.
        var missing = total - whole.Sum();
        foreach (var index in Enumerable.Range(0, parts.Count).OrderByDescending(i => parts[i] - whole[i]).Take(missing))
        {
            whole[index]++;
        }

        return whole;
    }
}
