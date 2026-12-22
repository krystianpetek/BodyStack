namespace BodyStack.Server.Domain.Meals;

/// <summary>Energy in kcal, everything else in grams.</summary>
public sealed record Nutrients(
    decimal Energy,
    decimal Protein,
    decimal Fat,
    decimal Carbohydrate,
    decimal Fiber,
    decimal Sugars,
    decimal Salt)
{
    public static Nutrients Zero { get; } = new(0, 0, 0, 0, 0, 0, 0);

    public static Nutrients Sum(IEnumerable<Nutrients> parts) => parts.Aggregate(Zero, (a, b) => a + b);

    public static Nutrients operator +(Nutrients a, Nutrients b)
        => new(
            a.Energy + b.Energy,
            a.Protein + b.Protein,
            a.Fat + b.Fat,
            a.Carbohydrate + b.Carbohydrate,
            a.Fiber + b.Fiber,
            a.Sugars + b.Sugars,
            a.Salt + b.Salt);
}
