namespace BodyStack.Server.Domain.Checks;

/// <summary>What happened on the day before a night.</summary>
public enum CheckCause
{
    LateWorkout,
    Deficit,
    HardWorkout,
    LongRun,
    Nap,
}

/// <summary>What the watch measured in the night.</summary>
public enum CheckEffect
{
    /// <summary>Average heart rate variability, in milliseconds.</summary>
    Hrv,

    /// <summary>In beats per minute.</summary>
    LowestHeartRate,

    /// <summary>In minutes.</summary>
    DeepSleep,

    /// <summary>In minutes.</summary>
    SleepLength,
}

/// <summary>A question to a person's own data: are nights after such a day different from the others?</summary>
public readonly record struct NightQuestion(CheckCause Cause, CheckEffect Effect)
{
    /// <summary>All questions there are.</summary>
    public static readonly int Count = Enum.GetValues<CheckCause>().Length * Enum.GetValues<CheckEffect>().Length;

    /// <summary>
    /// Whoever asks many questions finds something by chance. So each answer is held to a stricter measure, with which
    /// all of them together have a 5% chance of even one false "yes" (Bonferroni).
    /// </summary>
    public static readonly double Confidence = 1 - (0.05 / Count);

    /// <summary>A question that only the watch can answer needs no meals.</summary>
    public bool NeedsMeals => Cause == CheckCause.Deficit;
}
