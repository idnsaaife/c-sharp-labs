using SkipMaster.Contracts;
using SkipMaster.Core;

namespace SkipMaster.Persistence;

public sealed class SemesterSessionEntity
{
    public Guid Id { get; set; }
    public int RandomSeed { get; set; }
    public int SemesterDays { get; set; }
    public int DaysPlayed { get; set; }
    public int TotalPleasure { get; set; }
    public bool IsExpelled { get; set; }
    public bool IsCompleted { get; set; }
    public DateTimeOffset StartedAtUtc { get; set; }
    public List<TeacherRuleEntity> TeacherRules { get; set; } = [];
    public List<SemesterDayEntity> Days { get; set; } = [];
}

public sealed class TeacherRuleEntity
{
    public Guid SessionId { get; set; }
    public Subject Subject { get; set; }
    public RuleKind Kind { get; set; }
    public Subject? A { get; set; }
    public Subject? B { get; set; }
    public SemesterSessionEntity? Session { get; set; }
}

public sealed class SemesterDayEntity
{
    public Guid SessionId { get; set; }
    public int Day { get; set; }
    public int GainedToday { get; set; }
    public int TotalPleasure { get; set; }
    public bool Expelled { get; set; }
    public SemesterSessionEntity? Session { get; set; }
    public List<SubjectDayEntity> Subjects { get; set; } = [];
}

public sealed class SubjectDayEntity
{
    public Guid SessionId { get; set; }
    public int Day { get; set; }
    public Subject Subject { get; set; }
    public bool Attended { get; set; }
    public bool WasAsked { get; set; }
    public SemesterDayEntity? SemesterDay { get; set; }
}

public sealed class HistoryEntryEntity
{
    public Guid SessionId { get; set; }
    public int Day { get; set; }
    public Subject Subject { get; set; }
    public bool Attended { get; set; }
    public bool WasAsked { get; set; }
    public DateTimeOffset RecordedAtUtc { get; set; }
}
