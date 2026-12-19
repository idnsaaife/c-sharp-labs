using SkipMaster.Contracts;
using SkipMaster.Core;

namespace SkipMaster.Tests;

[TestFixture]
public class StudentHistoryTests
{
    [Test]
    public void WasAsked_IsNullOnlyWhenSkipped_AndReflectsAskedWhenAttended()
    {
        var history = new StudentHistory();
        history.Record(1,
            attended: [true, true, false, true, true, true],
            asked: [true, false, false, false, false, false]);

        Assert.That(history.Attended(1, Subject.Calculus), Is.True);
        Assert.That(history.WasAsked(1, Subject.Calculus), Is.True);
        Assert.That(history.WasAsked(1, Subject.LinearAlgebra), Is.False);
        Assert.That(history.Attended(1, Subject.DiscreteMath), Is.False);
        Assert.That(history.WasAsked(1, Subject.DiscreteMath), Is.Null);
    }

    [Test]
    public void Record_RequiresConsecutiveDays()
    {
        var history = new StudentHistory();

        Assert.Throws<InvalidOperationException>(() => history.Record(2, TestData.All(true), TestData.All(false)));
    }

    [TestCase(0)]
    [TestCase(2)]
    public void Access_OutsideRecordedDays_Throws(int day)
    {
        var history = new StudentHistory();
        history.Record(1, TestData.All(true), TestData.All(false));

        Assert.Throws<ArgumentOutOfRangeException>(() => history.Attended(day, Subject.Calculus));
        Assert.Throws<ArgumentOutOfRangeException>(() => history.WasAsked(day, Subject.Calculus));
    }

    [Test]
    public void Record_CopiesArrays_SoLaterMutationDoesNotChangeHistory()
    {
        var history = new StudentHistory();
        var attended = TestData.All(true);
        history.Record(1, attended, TestData.All(false));

        attended[0] = false;

        Assert.That(history.Attended(1, Subject.Calculus), Is.True);
    }
}
