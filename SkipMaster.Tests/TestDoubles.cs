using SkipMaster.Contracts;
using SkipMaster.Core;

namespace SkipMaster.Tests;

public class ScriptedRandom : IRandomSource
{
    private readonly Queue<int> _ints;
    private readonly Queue<bool> _bools;

    public ScriptedRandom(IEnumerable<int>? ints = null, IEnumerable<bool>? bools = null)
    {
        _ints = new Queue<int>(ints ?? []);
        _bools = new Queue<bool>(bools ?? []);
    }

    public List<int> RequestedMaxValues { get; } = new();
    public int RemainingInts => _ints.Count;

    public int Next(int maxExclusive)
    {
        RequestedMaxValues.Add(maxExclusive);
        var value = _ints.Dequeue();
        if (value < 0 || value >= maxExclusive)
            throw new InvalidOperationException($"Scripted value {value} is outside [0, {maxExclusive}).");
        return value;
    }

    public bool NextBool() => _bools.Dequeue();
}

public class ConstantRule(bool asks) : ITeacherRule
{
    public RuleKind Kind => RuleKind.Random;
    public Subject? A => null;
    public Subject? B => null;
    public bool ShouldAsk(IReadOnlyList<bool> askedYesterday) => asks;
}

public class SequenceRule(params bool[] sequence) : ITeacherRule
{
    public RuleKind Kind => RuleKind.Random;
    public Subject? A => null;
    public Subject? B => null;
    public int Calls { get; private set; }

    public bool ShouldAsk(IReadOnlyList<bool> askedYesterday) => sequence[Calls++];
}

public class FixedRuleFactory(ITeacherRule[] rules) : ITeacherRuleFactory
{
    public ITeacherRule[] CreateForSemester() => rules;
}

public class ScriptedStrategy(Func<int, IReadOnlyStudentHistory, bool[]> decide) : ISkipStrategy
{
    public string Name => "Scripted";
    public int Calls { get; private set; }

    public bool[] DecideDay(int day, IReadOnlyStudentHistory history)
    {
        Calls++;
        return decide(day, history);
    }

    public static ScriptedStrategy Constant(params bool[] attend) => new((_, _) => attend);
}

public static class TestData
{
    public static int SubjectCount => Enum.GetValues<Subject>().Length;

    public static bool[] All(bool value) => Enumerable.Repeat(value, SubjectCount).ToArray();

    public static ITeacherRule[] AllConstant(bool asks) =>
        Enumerable.Range(0, SubjectCount).Select(_ => (ITeacherRule)new ConstantRule(asks)).ToArray();

    public static StudentHistory BuildHistory(IReadOnlyList<ITeacherRule> rules, int days)
    {
        var history = new StudentHistory();
        var yesterday = new bool[SubjectCount];
        for (var day = 1; day <= days; day++)
        {
            var asked = rules.Select(r => r.ShouldAsk(yesterday)).ToArray();
            history.Record(day, All(true), asked);
            yesterday = asked;
        }
        return history;
    }

    public static bool[] Pattern(string tf) => tf.Select(c => c == 'T').ToArray();
}
