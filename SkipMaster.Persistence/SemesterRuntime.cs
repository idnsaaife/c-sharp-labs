using SkipMaster.Core;

namespace SkipMaster.Persistence;

public sealed record SemesterRuntime(Guid SessionId, SemesterSimulator Simulator);
