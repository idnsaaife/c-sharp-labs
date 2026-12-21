using Microsoft.EntityFrameworkCore;
using SkipMaster.Contracts;
using SkipMaster.Core;

namespace SkipMaster.Persistence;

public sealed class SemesterSessionManager(IDbContextFactory<SkipMasterDbContext> contextFactory)
{
    public async Task<SemesterRuntime> StartNewAsync(
        int semesterDays,
        int seed,
        ISkipStrategy strategy,
        CancellationToken cancellationToken = default)
    {
        var simulator = CreateSimulator(semesterDays, seed, strategy);
        var sessionId = Guid.NewGuid();
        await using var db = await contextFactory.CreateDbContextAsync(cancellationToken);

        var session = new SemesterSessionEntity
        {
            Id = sessionId,
            RandomSeed = seed,
            SemesterDays = semesterDays,
            StartedAtUtc = DateTimeOffset.UtcNow,
            TeacherRules = simulator.Rules.Select((rule, index) => new TeacherRuleEntity
            {
                SessionId = sessionId,
                Subject = (Subject)index,
                Kind = rule.Kind,
                A = rule.A,
                B = rule.B
            }).ToList()
        };

        db.SemesterSessions.Add(session);
        await db.SaveChangesAsync(cancellationToken);
        return new SemesterRuntime(sessionId, simulator);
    }

    public async Task<Guid?> FindLatestUnfinishedAsync(CancellationToken cancellationToken = default)
    {
        await using var db = await contextFactory.CreateDbContextAsync(cancellationToken);
        return await db.SemesterSessions
            .Where(x => !x.IsCompleted && !x.IsExpelled)
            .OrderByDescending(x => x.StartedAtUtc)
            .Select(x => (Guid?)x.Id)
            .FirstOrDefaultAsync(cancellationToken);

    }

    public async Task<SemesterRuntime> ResumeAsync(
        Guid sessionId,
        Func<int, ISkipStrategy> strategyFactory,
        CancellationToken cancellationToken = default)
    {
        await using var db = await contextFactory.CreateDbContextAsync(cancellationToken);
        var session = await db.SemesterSessions
            .AsNoTracking()
            .AsSplitQuery()
            .Include(x => x.TeacherRules)
            .Include(x => x.Days)
            .ThenInclude(x => x.Subjects)
            .SingleOrDefaultAsync(x => x.Id == sessionId, cancellationToken)
            ?? throw new InvalidOperationException($"Semester {sessionId} was not found.");

        if (session.IsCompleted || session.IsExpelled)
            throw new InvalidOperationException("The selected semester is already finished.");

        var simulator = CreateSimulator(session.SemesterDays, session.RandomSeed, strategyFactory(session.SemesterDays));
        VerifyRules(session, simulator);

        foreach (var savedDay in session.Days.OrderBy(x => x.Day))
        {
            var replayed = simulator.PlayNextDay();
            VerifyDay(savedDay, replayed);
        }

        if (simulator.DaysPlayed != session.DaysPlayed || simulator.TotalPleasure != session.TotalPleasure)
            throw new InvalidOperationException("The saved semester state does not match its saved day history.");

        return new SemesterRuntime(sessionId, simulator);
    }

    public async Task<DayResult> PlayAndSaveNextDayAsync(
        SemesterRuntime runtime,
        CancellationToken cancellationToken = default)
    {
        await using var db = await contextFactory.CreateDbContextAsync(cancellationToken);
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);

        var session = await db.SemesterSessions
            .SingleAsync(x => x.Id == runtime.SessionId, cancellationToken);
        if (session.IsCompleted || session.DaysPlayed != runtime.Simulator.DaysPlayed)
            throw new InvalidOperationException("Session changed. Reload the saved semester.");
        var result = runtime.Simulator.PlayNextDay();
        session.DaysPlayed = result.Day;
        session.TotalPleasure = result.TotalPleasure;
        session.IsExpelled = result.Expelled;
        session.IsCompleted = runtime.Simulator.IsFinished;
        db.SemesterDays.Add(new SemesterDayEntity
        {
            SessionId = runtime.SessionId,
            Day = result.Day,
            GainedToday = result.GainedToday,
            TotalPleasure = result.TotalPleasure,
            Expelled = result.Expelled,
            Subjects = result.Attended.Select((attended, index) => new SubjectDayEntity
            {
                SessionId = runtime.SessionId,
                Day = result.Day,
                Subject = (Subject)index,
                Attended = attended,
                WasAsked = result.Asked[index]
            }).ToList()
        });

        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return result;
    }

    private static SemesterSimulator CreateSimulator(int days, int seed, ISkipStrategy strategy)
    {
        var random = new SeededRandomSource(seed);
        return new SemesterSimulator(strategy, new TeacherRuleFactory(random), new SemesterOptions(days));
    }

    private static void VerifyRules(SemesterSessionEntity session, SemesterSimulator simulator)
    {
        var savedRules = session.TeacherRules.OrderBy(x => x.Subject).ToArray();
        if (savedRules.Length != simulator.Rules.Count)
            throw new InvalidOperationException("The saved teacher rules are incomplete.");

        for (var i = 0; i < savedRules.Length; i++)
        {
            var rule = simulator.Rules[i];
            if (savedRules[i].Subject != (Subject)i || savedRules[i].Kind != rule.Kind ||
                savedRules[i].A != rule.A || savedRules[i].B != rule.B)
                throw new InvalidOperationException("The regenerated teacher rules do not match the saved rules.");
        }
    }

    private static void VerifyDay(SemesterDayEntity savedDay, DayResult result)
    {
        var savedSubjects = savedDay.Subjects.OrderBy(x => x.Subject).ToArray();
        if (savedDay.Day != result.Day || savedDay.GainedToday != result.GainedToday ||
            savedDay.TotalPleasure != result.TotalPleasure || savedDay.Expelled != result.Expelled ||
            savedSubjects.Length != result.Attended.Count)
            throw new InvalidOperationException($"Saved day {savedDay.Day} does not match the replayed day.");

        for (var i = 0; i < savedSubjects.Length; i++)
        {
            if (savedSubjects[i].Subject != (Subject)i ||
                savedSubjects[i].Attended != result.Attended[i] ||
                savedSubjects[i].WasAsked != result.Asked[i])
                throw new InvalidOperationException($"Saved subject results for day {savedDay.Day} do not match the replay.");
        }
    }
}
