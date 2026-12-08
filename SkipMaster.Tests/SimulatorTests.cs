using SkipMaster.Contracts;
using SkipMaster.Core;
using SkipMaster.Core.Strategies;

namespace SkipMaster.Tests;

[TestFixture]
public class SimulatorTests
{
    private static SemesterSimulator Create(ISkipStrategy strategy, ITeacherRule[] rules, int days = 100) =>
        new(strategy, new FixedRuleFactory(rules), new SemesterOptions(days));

    // все кейсы пришел/не пришел спросили/не спросили
    [TestCase(true, true, false, 1, 1)]    // пришёл и спросили -> пирожок
    [TestCase(true, false, false, 1, 1)]   // пришёл и не спросили -> пирожок
    [TestCase(false, false, false, 2, 2)]  // не пришёл и не спросили -> пирожок + прогул
    [TestCase(false, true, true, 0, 0)]    // не пришёл и спросили -> вылет(((
    public void FourCombinations_GiveCorrectOutcome(
        bool attend, bool asked, bool expectedExpelled, int expectedGain, int expectedTotal)
    {
        var rules = TestData.AllConstant(false);
        rules[0] = new ConstantRule(asked);
        var strategy = ScriptedStrategy.Constant(attend, true, true, true, true, true);
        var simulator = Create(strategy, rules);

        var result = simulator.PlayNextDay();

        Assert.That(result.Expelled, Is.EqualTo(expectedExpelled));
        Assert.That(result.GainedToday, Is.EqualTo(expectedGain));
        Assert.That(result.TotalPleasure, Is.EqualTo(expectedTotal));
        Assert.That(simulator.IsExpelled, Is.EqualTo(expectedExpelled));
        Assert.That(result.Asked[0], Is.EqualTo(asked));
    }

    [Test]
    public void SeveralSkipsInOneDay_EachGivesOnePleasure()
    {
        var simulator = Create(ScriptedStrategy.Constant(false, false, false, true, true, true), TestData.AllConstant(false));

        var result = simulator.PlayNextDay();

        Assert.That(result.GainedToday, Is.EqualTo(4));
    }

    [Test]
    public void PleasureAccumulatesAcrossDays()
    {
        var simulator = Create(ScriptedStrategy.Constant(false, true, true, true, true, true), TestData.AllConstant(false));

        simulator.PlayNextDay();
        simulator.PlayNextDay();
        simulator.PlayNextDay();

        Assert.That(simulator.TotalPleasure, Is.EqualTo(6));
        Assert.That(simulator.AveragePerDay, Is.EqualTo(2.0).Within(1e-9));
    }

    // проверяем что правила используют результаты предыдущего дня

    [Test]
    public void YesterdayState_IsUpdatedEveryDay_AndEmptyOnFirstDay()
    {
        var rules = TestData.AllConstant(false);
        rules[0] = new SequenceRule(true, false, false); // спрашивает только в 1ый день
        rules[1] = new FollowRule(Subject.Calculus); // повторяет вчерашний результат
        rules[2] = new ExclusiveOrRule(Subject.Calculus, Subject.LinearAlgebra);
        var simulator = Create(ScriptedStrategy.Constant(true, true, true, true, true, true), rules);

        var day1 = simulator.PlayNextDay();
        var day2 = simulator.PlayNextDay();
        var day3 = simulator.PlayNextDay();

        Assert.That(day1.Asked.Take(3), Is.EqualTo(new[] { true, false, false }), "Yesterday is empty on the first day.");
        Assert.That(day2.Asked.Take(3), Is.EqualTo(new[] { false, true, true }));
        Assert.That(day3.Asked.Take(3), Is.EqualTo(new[] { false, false, true }));
    }

    [Test]
    public void StrategyReceivesHistory_WithNullForSkippedNotAsked()
    {
        var rules = TestData.AllConstant(false);
        rules[0] = new ConstantRule(true);
        var seen = (calculus: (bool?)null, linear: (bool?)null, discrete: (bool?)null);
        var strategy = new ScriptedStrategy((day, history) =>
        {
            if (day == 2)
                seen = (history.WasAsked(1, Subject.Calculus),
                        history.WasAsked(1, Subject.LinearAlgebra),
                        history.WasAsked(1, Subject.DiscreteMath));
            return [true, false, true, true, true, true];
        });
        var simulator = Create(strategy, rules);

        simulator.PlayNextDay();
        simulator.PlayNextDay();

        Assert.That(seen.calculus, Is.True);
        Assert.That(seen.linear, Is.Null);
        Assert.That(seen.discrete, Is.False);
    }


    [Test]
    public void Expulsion_ZeroesPleasure_StopsSimulation_AndLaterDaysAreNotProcessed()
    {
        var teacher0 = new SequenceRule(false, false, true);
        var rules = TestData.AllConstant(false);
        rules[0] = teacher0;
        var strategy = ScriptedStrategy.Constant(false, true, true, true, true, true);
        var simulator = Create(strategy, rules);

        var results = new List<DayResult>();
        while (!simulator.IsFinished)
            results.Add(simulator.PlayNextDay());

        Assert.That(results, Has.Count.EqualTo(3));
        Assert.That(results[1].TotalPleasure, Is.EqualTo(4), "Pleasure accumulated before the expulsion.");
        Assert.That(results[2].Expelled, Is.True);
        Assert.That(simulator.TotalPleasure, Is.EqualTo(0));
        Assert.That(simulator.AveragePerDay, Is.EqualTo(0));
        Assert.That(simulator.IsExpelled, Is.True);
        Assert.That(simulator.DaysPlayed, Is.EqualTo(3));
        Assert.That(strategy.Calls, Is.EqualTo(3), "The strategy is not called after expulsion.");
        Assert.That(teacher0.Calls, Is.EqualTo(3), "Teachers are not queried after expulsion.");
        Assert.Throws<InvalidOperationException>(() => simulator.PlayNextDay());
    }

    [Test]
    public void Expulsion_OnFirstDay_GivesZero()
    {
        var rules = TestData.AllConstant(true);
        var simulator = Create(ScriptedStrategy.Constant(false, true, true, true, true, true), rules);

        var result = simulator.PlayNextDay();

        Assert.That(result.Expelled, Is.True);
        Assert.That(simulator.TotalPleasure, Is.EqualTo(0));
        Assert.That(simulator.IsFinished, Is.True);
    }

    // завершение, перезапуск и некорректный ответ стратегии

    [Test]
    public void Semester_EndsAfterConfiguredDays()
    {
        var simulator = Create(new AlwaysAttendStrategy(), TestData.AllConstant(false), days: 5);

        while (!simulator.IsFinished)
            simulator.PlayNextDay();

        Assert.That(simulator.DaysPlayed, Is.EqualTo(5));
        Assert.That(simulator.IsExpelled, Is.False);
        Assert.That(simulator.TotalPleasure, Is.EqualTo(5));
        Assert.That(simulator.AveragePerDay, Is.EqualTo(1.0).Within(1e-9));
        Assert.Throws<InvalidOperationException>(() => simulator.PlayNextDay());
    }

    [Test]
    public void StartNewSemester_ResetsState()
    {
        var simulator = Create(new AlwaysAttendStrategy(), TestData.AllConstant(false), days: 5);
        simulator.PlayNextDay();
        simulator.PlayNextDay();
        Assert.That(simulator.SemesterNumber, Is.EqualTo(1));

        simulator.StartNewSemester();

        Assert.That(simulator.SemesterNumber, Is.EqualTo(2));
        Assert.That(simulator.DaysPlayed, Is.EqualTo(0));
        Assert.That(simulator.TotalPleasure, Is.EqualTo(0));
        Assert.That(simulator.IsFinished, Is.False);
        Assert.That(simulator.PlayNextDay().Day, Is.EqualTo(1));
    }

    [Test]
    public void StrategyReturningWrongNumberOfDecisions_IsRejected()
    {
        var simulator = Create(ScriptedStrategy.Constant(true, true), TestData.AllConstant(false));

        Assert.Throws<InvalidOperationException>(() => simulator.PlayNextDay());
    }
}
