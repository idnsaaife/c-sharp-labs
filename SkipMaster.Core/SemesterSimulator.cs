using SkipMaster.Contracts;

namespace SkipMaster.Core;

public sealed record SemesterOptions(int Days = SemesterDefaults.Days);

public sealed record DayResult(
    int Day,
    IReadOnlyList<bool> Attended,
    IReadOnlyList<bool> Asked,
    bool Expelled,
    int GainedToday,
    int TotalPleasure);

public interface ISemesterSimulator
{
    int SemesterNumber { get; }
    int DaysPlayed { get; }
    int TotalPleasure { get; }
    double AveragePerDay { get; }
    bool IsExpelled { get; }
    bool IsFinished { get; }
    IReadOnlyList<ITeacherRule> Rules { get; }

    DayResult PlayNextDay();
    void StartNewSemester();
}

public sealed class SemesterSimulator : ISemesterSimulator
{
    private readonly ISkipStrategy _strategy;
    private readonly ITeacherRuleFactory _ruleFactory;
    private readonly SemesterOptions _options;

    private ITeacherRule[] _rules = [];
    private StudentHistory _history = new();
    private bool[] _askedYesterday = new bool[Enum.GetValues<Subject>().Length];

    public SemesterSimulator(ISkipStrategy strategy, ITeacherRuleFactory ruleFactory, SemesterOptions options)
    {
        if (options.Days <= 0)
            throw new ArgumentOutOfRangeException(nameof(options), "Duration of semester must be > 0");

        _strategy = strategy;
        _ruleFactory = ruleFactory;
        _options = options;
        StartNewSemester();
    }

    public int SemesterNumber { get; private set; }
    public int DaysPlayed { get; private set; }
    public int TotalPleasure { get; private set; }
    public double AveragePerDay => DaysPlayed == 0 ? 0 : (double)TotalPleasure / DaysPlayed;
    public bool IsExpelled { get; private set; }
    public bool IsFinished => IsExpelled || DaysPlayed >= _options.Days;
    public IReadOnlyList<ITeacherRule> Rules => _rules;

    public void StartNewSemester()
    {
        var rules = _ruleFactory.CreateForSemester();
        var subjectCount = Enum.GetValues<Subject>().Length;
        if (rules.Length != subjectCount)
            throw new InvalidOperationException($"Not enough subject rules for {subjectCount} teachers.");

        _rules = rules;
        _history = new StudentHistory();
        _askedYesterday = new bool[subjectCount];
        DaysPlayed = 0;
        TotalPleasure = 0;
        IsExpelled = false;
        SemesterNumber++;
    }

    public DayResult PlayNextDay()
    {
        if (IsFinished) throw new InvalidOperationException("Semester ended");

        var day = DaysPlayed + 1;
        var attend = _strategy.DecideDay(day, _history);
        var subjectCount = Enum.GetValues<Subject>().Length;
        if (attend is null || attend.Length != subjectCount)
            throw new InvalidOperationException($"The strategy must return one decision for each of the {subjectCount} subjects.");

        var asked = new bool[subjectCount];
        for (var s = 0; s < asked.Length; s++)
            asked[s] = _rules[s].ShouldAsk(_askedYesterday);

        var expelled = false;
        var skipped = 0;
        for (var s = 0; s < asked.Length; s++)
        {
            if (attend[s]) continue;
            skipped++;
            if (asked[s]) expelled = true;
        }

        var gained = 0;
        if (expelled)
        {
            TotalPleasure = 0; 
            gained = 0;
            IsExpelled = true;
        }
        else
        {
            gained = skipped + 1; 
            TotalPleasure += gained;
        }

        _history.Record(day, attend, asked);
        _askedYesterday = asked;
        DaysPlayed = day;

        return new DayResult(day, attend, asked, expelled, gained, TotalPleasure);
    }
}
