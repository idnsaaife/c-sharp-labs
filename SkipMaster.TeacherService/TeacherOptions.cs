using SkipMaster.Contracts;
using SkipMaster.Core;

namespace SkipMaster.TeacherService;

public sealed record TeacherOptions(Subject Subject, string RuleSecret, string HistoryBaseUrl);

public sealed record TeacherRule(RuleKind Kind, Subject? A, Subject? B);
