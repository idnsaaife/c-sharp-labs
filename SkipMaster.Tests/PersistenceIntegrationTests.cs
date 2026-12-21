using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using SkipMaster.Contracts;
using SkipMaster.Core;
using SkipMaster.Persistence;
using SkipMaster.Strategy;

namespace SkipMaster.Tests;

[TestFixture]
public sealed class PersistenceIntegrationTests
{
    private IDbContextFactory<SkipMasterDbContext> _factory = null!;

    [OneTimeSetUp]
    public async Task SetUp()
    {
        var connectionString = Environment.GetEnvironmentVariable("SKIPMASTER_TEST_CONNECTION");
        if (string.IsNullOrWhiteSpace(connectionString))
            Assert.Ignore("Set SKIPMASTER_TEST_CONNECTION to a dedicated PostgreSQL test database to run persistence integration tests.");

        var options = new DbContextOptionsBuilder<SkipMasterDbContext>()
            .UseNpgsql(connectionString)
            .Options;
        _factory = new PooledDbContextFactory<SkipMasterDbContext>(options);
        await using var db = await _factory.CreateDbContextAsync();
        await db.Database.MigrateAsync();
    }

    [Test]
    public async Task ResumeRestoresTheSavedStateAndMatchesAnUninterruptedRun()
    {
        const int semesterDays = 30;
        const int seed = 92417;
        const int savedDayCount = 9;
        var manager = new SemesterSessionManager(_factory);
        var runtime = await manager.StartNewAsync(
            semesterDays, seed, new BayesSkipStrategy(semesterDays));

        try
        {
            for (var i = 0; i < savedDayCount; i++)
                await manager.PlayAndSaveNextDayAsync(runtime);

            var resumed = await manager.ResumeAsync(
                runtime.SessionId,
                days => new BayesSkipStrategy(days));

            Assert.That(resumed.Simulator.DaysPlayed, Is.EqualTo(runtime.Simulator.DaysPlayed));
            Assert.That(resumed.Simulator.TotalPleasure, Is.EqualTo(runtime.Simulator.TotalPleasure));
            Assert.That(resumed.Simulator.IsExpelled, Is.EqualTo(runtime.Simulator.IsExpelled));
            Assert.That(resumed.Simulator.Rules.Select(RuleSignature),
                Is.EqualTo(runtime.Simulator.Rules.Select(RuleSignature)));

            var uninterrupted = new SemesterSimulator(
                new BayesSkipStrategy(semesterDays),
                new TeacherRuleFactory(new SeededRandomSource(seed)),
                new SemesterOptions(semesterDays));
            while (!uninterrupted.IsFinished)
                uninterrupted.PlayNextDay();

            while (!resumed.Simulator.IsFinished)
                await manager.PlayAndSaveNextDayAsync(resumed);

            Assert.That(resumed.Simulator.TotalPleasure, Is.EqualTo(uninterrupted.TotalPleasure));
            Assert.That(resumed.Simulator.IsExpelled, Is.EqualTo(uninterrupted.IsExpelled));
            Assert.That(resumed.Simulator.DaysPlayed, Is.EqualTo(uninterrupted.DaysPlayed));
        }
        finally
        {
            await using var db = await _factory.CreateDbContextAsync();
            var session = await db.SemesterSessions.SingleOrDefaultAsync(x => x.Id == runtime.SessionId);
            if (session is not null)
            {
                db.SemesterSessions.Remove(session);
                await db.SaveChangesAsync();
            }
        }
    }

    private static string RuleSignature(ITeacherRule rule) =>
        $"{rule.Kind}:{rule.A}:{rule.B}";
}
