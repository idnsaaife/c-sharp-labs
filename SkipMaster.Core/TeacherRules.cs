using SkipMaster.Contracts;

namespace SkipMaster.Core;

public enum RuleKind
{
    Random = 1,
    FollowSubject = 2,
    ExclusiveOr = 3
}

public interface ITeacherRule
{
    RuleKind Kind { get; }
    Subject? A { get; }
    Subject? B { get; }

    bool ShouldAsk(IReadOnlyList<bool> askedYesterday);
}

public sealed class RandomRule(IRandomSource random) : ITeacherRule
{
    public RuleKind Kind => RuleKind.Random;
    public Subject? A => null;
    public Subject? B => null;

    public bool ShouldAsk(IReadOnlyList<bool> askedYesterday) => random.NextBool();
}

public sealed class FollowRule(Subject a) : ITeacherRule
{
    public RuleKind Kind => RuleKind.FollowSubject;
    public Subject? A => a;
    public Subject? B => null;

    public bool ShouldAsk(IReadOnlyList<bool> askedYesterday) => askedYesterday[(int)a];
}

public sealed class ExclusiveOrRule : ITeacherRule
{
    private readonly Subject _a;
    private readonly Subject _b;

    public ExclusiveOrRule(Subject a, Subject b)
    {
        if (a == b) throw new ArgumentException("Subjects A and B must be different.");
        _a = a;
        _b = b;
    }

    public RuleKind Kind => RuleKind.ExclusiveOr;
    public Subject? A => _a;
    public Subject? B => _b;

    public bool ShouldAsk(IReadOnlyList<bool> askedYesterday) =>
        askedYesterday[(int)_a] != askedYesterday[(int)_b];
}
