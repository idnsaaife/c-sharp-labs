using SkipMaster.Contracts;

namespace SkipMaster.Core;

public interface ITeacherRuleFactory
{
    ITeacherRule[] CreateForSemester();
}

public sealed class TeacherRuleFactory(IRandomSource random) : ITeacherRuleFactory
{
    public ITeacherRule[] CreateForSemester()
    {
        var subjectCount = Enum.GetValues<Subject>().Length;
        var rules = new ITeacherRule[subjectCount];

        for (var i = 0; i < rules.Length; i++)
        {
            var kind = (RuleKind)(random.Next(3) + 1);
            switch (kind)
            {
                case RuleKind.Random:
                    rules[i] = new RandomRule(random);
                    break;
                case RuleKind.FollowSubject:
                    rules[i] = new FollowRule((Subject)random.Next(subjectCount));
                    break;
                default:
                    var a = random.Next(subjectCount);
                    var b = random.Next(subjectCount - 1);
                    if (b >= a) b++;
                    rules[i] = new ExclusiveOrRule((Subject)a, (Subject)b);
                    break;
            }
        }

        return rules;
    }
}
