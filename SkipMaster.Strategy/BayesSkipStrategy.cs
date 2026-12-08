using SkipMaster.Contracts;

namespace SkipMaster.Strategy;

public sealed class BayesSkipStrategy : ISkipStrategy
{
    private const int FirstDay = 1;
    private const double ExpectedGainPerDay = 5.0;

    private readonly int _semesterDays;

    public BayesSkipStrategy() : this(SemesterDefaults.Days)
    {
    }

    public BayesSkipStrategy(int semesterDays)
    {
        if (semesterDays <= 0) throw new ArgumentOutOfRangeException(nameof(semesterDays));
        _semesterDays = semesterDays;
    }

    private enum Kind { Random, Follow, Xor }

    private record Hypothesis(Kind Kind, int A, int B, double Prior);

    private static readonly int SubjectCount = Enum.GetValues<Subject>().Length;
    private static readonly Hypothesis[] Hypotheses = BuildHypotheses();

    public string Name => "Bayes";

    public bool[] DecideDay(int day, IReadOnlyStudentHistory history)
    {
        var past = day - FirstDay;
        var asked = new bool[past + 1, SubjectCount];
        var skips = 0;

        for (var row = 1; row <= past; row++)
        {
            var d = FirstDay + row - 1;
            for (var s = 0; s < SubjectCount; s++)
            {
                var subject = (Subject)s;
                var attended = history.Attended(d, subject);
                if (!attended) skips++;
                asked[row, s] = attended && history.WasAsked(d, subject) == true;
            }
        }

        var accumulated = past + skips;
        var remaining = Math.Max(1, _semesterDays - past);
        var stake = accumulated + remaining * ExpectedGainPerDay;

        var attend = new bool[SubjectCount];
        var weights = new double[Hypotheses.Length];

        for (var t = 0; t < SubjectCount; t++)
        {
            var pAsked = ProbabilityAskedToday(t, asked, past, weights);
            attend[t] = pAsked * stake >= 1.0;
        }

        return attend;
    }

    private static double ProbabilityAskedToday(int teacher, bool[,] asked, int past, double[] weights)
    {
        for (var i = 0; i < Hypotheses.Length; i++) weights[i] = Hypotheses[i].Prior;

        for (var row = 1; row <= past; row++)
        {
            var observed = asked[row, teacher];
            for (var i = 0; i < Hypotheses.Length; i++)
            {
                if (weights[i] == 0.0) continue;
                var h = Hypotheses[i];
                if (h.Kind == Kind.Random) weights[i] *= 0.5;
                else if (Predict(h, asked, row - 1) != observed) weights[i] = 0.0;
            }
        }

        var total = 0.0;
        var weightedAsk = 0.0;
        for (var i = 0; i < Hypotheses.Length; i++)
        {
            var w = weights[i];
            if (w == 0.0) continue;
            var h = Hypotheses[i];
            total += w;
            weightedAsk += h.Kind == Kind.Random ? 0.5 * w : (Predict(h, asked, past) ? w : 0.0);
        }

        return total <= 0 ? 1.0 : weightedAsk / total;
    }

    private static bool Predict(Hypothesis h, bool[,] asked, int yesterdayRow) =>
        h.Kind == Kind.Follow
            ? asked[yesterdayRow, h.A]
            : asked[yesterdayRow, h.A] != asked[yesterdayRow, h.B];

    private static Hypothesis[] BuildHypotheses()
    {
        var list = new List<Hypothesis> { new(Kind.Random, 0, 0, 1.0 / 3) };
        for (var a = 0; a < SubjectCount; a++)
            list.Add(new Hypothesis(Kind.Follow, a, 0, 1.0 / 3 / SubjectCount));
        for (var a = 0; a < SubjectCount; a++)
            for (var b = a + 1; b < SubjectCount; b++)
                list.Add(new Hypothesis(Kind.Xor, a, b, 1.0 / 3 / 15));
        return list.ToArray();
    }
}
