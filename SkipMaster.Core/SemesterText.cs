namespace SkipMaster.Core;

public static class SemesterText
{
    public const string Started = "Semester started.";
    public const string Completed = "Semester completed.";
    public const string Expelled = "Expelled.";

    public static string Day(int day, int total) =>
        FormattableString.Invariant($"Day {day} | Total: {total} | Avg: {(double)total / day:F2}");
}
