using SkipMaster.Contracts;
using SkipMaster.Core;
using SkipMaster.Core.Strategies;
using SkipMaster.Strategy;

namespace SkipMaster.Tests;

[TestFixture]
public class StrategyTests
{
    private readonly BayesSkipStrategy _strategy = new(100);

    private const string RandomPatternA = "TFTTFFTFTTFTFFTTFTFF";
    private const string RandomPatternB = "FTTFTFFTTFTTFFTFTTFT";

    private static string WithLastDay(string pattern, bool last) => pattern[..^1] + (last ? 'T' : 'F');

    private static void AssertDecision(bool[] decision, params bool[] expected) =>
        Assert.That(decision, Is.EqualTo(expected));

    // простой сценарий

    [Test]
    public void EmptyHistory_AttendsEverything()
    {
        var decision = _strategy.DecideDay(1, new StudentHistory());

        AssertDecision(decision, TestData.All(true));
    }

    [Test]
    public void ReturnsDecisionForEverySubject()
    {
        Assert.That(_strategy.DecideDay(1, new StudentHistory()), Has.Length.EqualTo(TestData.SubjectCount));
    }

    [Test]
    public void FewQuietDays_StillTooRiskyToSkip()
    {
        var history = TestData.BuildHistory(TestData.AllConstant(false), days: 3);

        AssertDecision(_strategy.DecideDay(4, history), TestData.All(true));
    }

    [Test]
    public void LongStableSilence_SkipsEverything()
    {
        var history = TestData.BuildHistory(TestData.AllConstant(false), days: 30);

        AssertDecision(_strategy.DecideDay(31, history), TestData.All(false));
    }

    [Test]
    public void StablyAsked_AttendsEverything()
    {
        var history = TestData.BuildHistory(TestData.AllConstant(true), days: 10);

        AssertDecision(_strategy.DecideDay(11, history), TestData.All(true));
    }

    [Test]
    public void DayBeyondSemesterLength_DoesNotBreak()
    {
        var history = TestData.BuildHistory(TestData.AllConstant(false), days: 105);

        Assert.DoesNotThrow(() => _strategy.DecideDay(106, history));
    }

    // распознает ли стратегия правила в смешанной истории

    [TestCase(false)]
    [TestCase(true)]
    public void LearnsFollowRule_AndDecidesEachSubjectIndependently(bool randomTeacherAskedYesterday)
    {
        // первый преподаватель случайный, остальные нет
        var pattern = TestData.Pattern(WithLastDay(RandomPatternA, randomTeacherAskedYesterday));
        var rules = new ITeacherRule[]
        {
            new RandomRule(new ScriptedRandom(bools: pattern)),
            new FollowRule(Subject.Calculus), new FollowRule(Subject.Calculus), new FollowRule(Subject.Calculus),
            new FollowRule(Subject.Calculus), new FollowRule(Subject.Calculus)
        };
        var history = TestData.BuildHistory(rules, days: 20);

        var decision = _strategy.DecideDay(21, history);

        AssertDecision(decision, true,
            randomTeacherAskedYesterday, randomTeacherAskedYesterday, randomTeacherAskedYesterday,
            randomTeacherAskedYesterday, randomTeacherAskedYesterday);
    }

    [TestCase(false, false, true, false, false)]
    [TestCase(false, true, true, true, false)]
    [TestCase(true, false, true, true, false)]
    [TestCase(true, true, true, false, false)]
    public void LearnsExclusiveOrRule(bool calculusAskedYesterday, bool programmingAskedYesterday,
        bool expectedAttendCalculus, bool expectedAttendXorTeacher, bool expectedAttendConstantTeacher)
    {
        var rules = new ITeacherRule[]
        {
            new RandomRule(new ScriptedRandom(bools: TestData.Pattern(WithLastDay(RandomPatternA, calculusAskedYesterday)))),
            new ExclusiveOrRule(Subject.Calculus, Subject.Programming),
            new ConstantRule(false),
            new RandomRule(new ScriptedRandom(bools: TestData.Pattern(WithLastDay(RandomPatternB, programmingAskedYesterday)))),
            new ConstantRule(false),
            new ConstantRule(false)
        };
        var history = TestData.BuildHistory(rules, days: 20);

        var decision = _strategy.DecideDay(21, history);

        Assert.That(decision[(int)Subject.Calculus], Is.EqualTo(expectedAttendCalculus), "Always attend the random subject.");
        Assert.That(decision[(int)Subject.LinearAlgebra], Is.EqualTo(expectedAttendXorTeacher));
        Assert.That(decision[(int)Subject.Programming], Is.EqualTo(true), "Always attend the random subject.");
        Assert.That(decision[(int)Subject.DiscreteMath], Is.EqualTo(expectedAttendConstantTeacher));
        Assert.That(decision[(int)Subject.Physics], Is.EqualTo(false));
        Assert.That(decision[(int)Subject.English], Is.EqualTo(false));
    }

    [Test]
    public void IsStateless_SameHistoryGivesSameDecision()
    {
        var rules = new ITeacherRule[]
        {
            new RandomRule(new ScriptedRandom(bools: TestData.Pattern(RandomPatternA))),
            new FollowRule(Subject.Calculus), new ConstantRule(false), new ConstantRule(false),
            new ConstantRule(false), new ConstantRule(false)
        };
        var history = TestData.BuildHistory(rules, days: 20);

        var first = _strategy.DecideDay(21, history);
        var second = new BayesSkipStrategy(100).DecideDay(21, history);

        Assert.That(second, Is.EqualTo(first));
    }



    [Test]
    public void InDeterministicQuietWorld_SkipsMostOfTheSemester_WithoutBeingExpelled()
    {
        var simulator = new SemesterSimulator(
            _strategy, new FixedRuleFactory(TestData.AllConstant(false)), new SemesterOptions());

        while (!simulator.IsFinished)
            simulator.PlayNextDay();

        Assert.That(simulator.IsExpelled, Is.False);
        Assert.That(simulator.TotalPleasure, Is.GreaterThan(600));
    }

    [Test, Category("Statistical")]
    public void OnRandomRules_BeatsAlwaysAttend_WithRareExpulsions()
    {
        const int runs = 200;
        var total = 0;
        var expulsions = 0;

        for (var seed = 0; seed < runs; seed++)
        {
            var simulator = new SemesterSimulator(
                _strategy, new TeacherRuleFactory(new SystemRandomSource(seed)), new SemesterOptions());
            while (!simulator.IsFinished)
                simulator.PlayNextDay();

            total += simulator.TotalPleasure;
            if (simulator.IsExpelled) expulsions++;
        }

        var average = (double)total / runs;
        Assert.That(average, Is.GreaterThan(250), "The average is well above the baseline of 100 pastries.");
        Assert.That(expulsions, Is.LessThanOrEqualTo(runs / 20), "No more than 5% of students are expelled.");
    }
}
