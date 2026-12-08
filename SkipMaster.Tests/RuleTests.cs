using SkipMaster.Contracts;
using SkipMaster.Core;

namespace SkipMaster.Tests;

[TestFixture]
public class RuleTests
{
    private static bool[] State(params Subject[] asked)
    {
        var state = new bool[Enum.GetValues<Subject>().Length];
        foreach (var s in asked) state[(int)s] = true;
        return state;
    }

    [Test]
    public void RandomRule_UsesCoinFromRandomSource()
    {
        var rule = new RandomRule(new ScriptedRandom(bools: [true, false, false, true]));
        var yesterday = State();

        var actual = Enumerable.Range(0, 4).Select(_ => rule.ShouldAsk(yesterday)).ToArray();

        Assert.That(actual, Is.EqualTo(new[] { true, false, false, true }));
    }

    [Test]
    public void RandomRule_IgnoresYesterday()
    {
        var rule = new RandomRule(new ScriptedRandom(bools: [true, true]));

        Assert.That(rule.ShouldAsk(State()), Is.True);
        Assert.That(rule.ShouldAsk(State(Subject.Calculus, Subject.English)), Is.True);
    }

    [Test]
    public void FollowRule_AsksExactlyWhenSubjectAWasAskedYesterday()
    {
        var rule = new FollowRule(Subject.Physics);

        Assert.That(rule.ShouldAsk(State()), Is.False, "No one was asked.");
        Assert.That(rule.ShouldAsk(State(Subject.Physics)), Is.True, "Subject A was asked.");
        Assert.That(rule.ShouldAsk(State(Subject.Calculus, Subject.English)), Is.False, "Other subjects were asked but not subject A.");
        Assert.That(rule.ShouldAsk(State(Subject.Physics, Subject.Calculus)), Is.True, "Subject A and another subject was asked.");
    }

    [Test]
    public void FollowRule_CanReferToOwnSubject()
    {
        var rule = new FollowRule(Subject.Programming);

        Assert.That(rule.ShouldAsk(State(Subject.Programming)), Is.True);
        Assert.That(rule.ShouldAsk(State()), Is.False);
    }

    [Test]
    public void FollowRule_FollowsSequenceOfDays()
    {
        var rule = new FollowRule(Subject.Calculus);
        var yesterdays = new[]
        {
            State(), State(Subject.Calculus), State(Subject.Calculus), State(), State(Subject.Calculus)
        };

        var actual = yesterdays.Select(rule.ShouldAsk).ToArray();

        Assert.That(actual, Is.EqualTo(new[] { false, true, true, false, true }));
    }

    [TestCase(false, false, false)]
    [TestCase(true, false, true)]
    [TestCase(false, true, true)]
    [TestCase(true, true, false)]
    public void ExclusiveOrRule_AsksWhenExactlyOneOfAandBWasAsked(bool askedA, bool askedB, bool expected)
    {
        var rule = new ExclusiveOrRule(Subject.LinearAlgebra, Subject.English);
        var state = new bool[Enum.GetValues<Subject>().Length];
        state[(int)Subject.LinearAlgebra] = askedA;
        state[(int)Subject.English] = askedB;

        Assert.That(rule.ShouldAsk(state), Is.EqualTo(expected));
    }

    [Test]
    public void ExclusiveOrRule_IgnoresOtherSubjects()
    {
        var rule = new ExclusiveOrRule(Subject.Calculus, Subject.Physics);

        Assert.That(rule.ShouldAsk(State(Subject.English, Subject.Programming)), Is.False);
    }

    [Test]
    public void ExclusiveOrRule_RejectsEqualSubjects()
    {
        Assert.Throws<ArgumentException>(() => new ExclusiveOrRule(Subject.Physics, Subject.Physics));
    }
}

[TestFixture]
public class TeacherRuleFactoryTests
{
    [Test]
    public void CreatesRulesAccordingToRandomChoices()
    {
        var random = new ScriptedRandom(ints:
        [
            0,
            1, 2,
            2, 3, 3,
            2, 4, 0,
            1, 4,
            0
        ]);

        var rules = new TeacherRuleFactory(random).CreateForSemester();

        Assert.That(rules, Has.Length.EqualTo(6));
        Assert.That(rules[0].Kind, Is.EqualTo(RuleKind.Random));
        Assert.That(rules[1].Kind, Is.EqualTo(RuleKind.FollowSubject));
        Assert.That(rules[1].A, Is.EqualTo(Subject.DiscreteMath));
        Assert.That(rules[2].Kind, Is.EqualTo(RuleKind.ExclusiveOr));
        Assert.That(rules[2].A, Is.EqualTo(Subject.Programming));
        Assert.That(rules[2].B, Is.EqualTo(Subject.Physics));
        Assert.That(rules[3].A, Is.EqualTo(Subject.Physics));
        Assert.That(rules[3].B, Is.EqualTo(Subject.Calculus));
        Assert.That(rules[4].A, Is.EqualTo(Subject.Physics));
        Assert.That(rules[5].Kind, Is.EqualTo(RuleKind.Random));
        Assert.That(random.RemainingInts, Is.EqualTo(0), "All scripted values should have been used.");
    }

    [Test]
    public void AskedRangesMatchSpecification()
    {
        var random = new ScriptedRandom(ints: [2, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0]);

        var rules = new TeacherRuleFactory(random).CreateForSemester();

        Assert.That(rules[0].B, Is.EqualTo(Subject.LinearAlgebra));
        Assert.That(random.RequestedMaxValues.Take(3), Is.EqualTo(new[] { 3, 6, 5 }));
    }

    [Test]
    public void Property_SubjectsAandBNeverCoincide_AndRuleParametersAreSet()
    {
        for (var seed = 0; seed < 500; seed++)
        {
            var rules = new TeacherRuleFactory(new SystemRandomSource(seed)).CreateForSemester();

            Assert.That(rules, Has.Length.EqualTo(6));
            foreach (var rule in rules)
            {
                switch (rule.Kind)
                {
                    case RuleKind.Random:
                        Assert.That(rule.A, Is.Null);
                        break;
                    case RuleKind.FollowSubject:
                        Assert.That(rule.A, Is.Not.Null);
                        break;
                    case RuleKind.ExclusiveOr:
                        Assert.That(rule.A, Is.Not.Null);
                        Assert.That(rule.B, Is.Not.Null);
                        Assert.That(rule.A, Is.Not.EqualTo(rule.B));
                        break;
                }
            }
        }
    }
}
