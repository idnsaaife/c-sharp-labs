using System.Security.Cryptography;
using System.Text;
using SkipMaster.Contracts;
using SkipMaster.Core;

namespace SkipMaster.TeacherService;

public static class TeacherRuleSelector
{
    public static TeacherRule ForSession(TeacherOptions options, Guid sessionId)
    {
        var random = new Random(CreateSeed(options.RuleSecret, $"rule:{sessionId:N}:{options.Subject}"));
        var kind = (RuleKind)(random.Next(3) + 1);
        var subjectCount = Enum.GetValues<Subject>().Length;

        return kind switch
        {
            RuleKind.Random => new TeacherRule(kind, null, null),
            RuleKind.FollowSubject => new TeacherRule(kind, (Subject)random.Next(subjectCount), null),
            RuleKind.ExclusiveOr => CreateExclusiveOrRule(random, subjectCount),
            _ => throw new InvalidOperationException("Unknown teacher rule kind.")
        };
    }

    public static bool RandomAsk(TeacherOptions options, Guid sessionId, int day) =>
        new Random(CreateSeed(options.RuleSecret, $"ask:{sessionId:N}:{day}:{options.Subject}")).Next(2) == 1;

    private static TeacherRule CreateExclusiveOrRule(Random random, int subjectCount)
    {
        var a = random.Next(subjectCount);
        var b = random.Next(subjectCount - 1);
        if (b >= a) b++;
        return new TeacherRule(RuleKind.ExclusiveOr, (Subject)a, (Subject)b);
    }

    private static int CreateSeed(string secret, string value)
    {
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes($"{secret}:{value}"));
        return BitConverter.ToInt32(bytes, 0);
    }
}
