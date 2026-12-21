using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using SkipMaster.Contracts;
using SkipMaster.Core;
using SkipMaster.Persistence;
using SkipMaster.Strategy;
using System.Security.Cryptography;

var connectionString = Environment.GetEnvironmentVariable("SKIPMASTER_CONNECTION_STRING")
    ?? "Host=127.0.0.1;Port=5433;Database=skipmaster;Username=skipmaster;Password=skipmaster";
var mode = args.FirstOrDefault()?.ToLowerInvariant();
if (mode is not ("new" or "resume"))
{
    Console.Error.WriteLine("Invalid semester mode.");
    Environment.ExitCode = 1;
    return;
}

var days = ReadInt(args, "--days") ?? SemesterDefaults.Days;
if (days <= 0) throw new ArgumentOutOfRangeException(nameof(days), "Semester days must be positive.");
var pauseMilliseconds = ReadInt(args, "--pause-ms") ?? 0;
if (pauseMilliseconds < 0) throw new ArgumentOutOfRangeException(nameof(pauseMilliseconds));
var seed = ReadInt(args, "--seed") ?? RandomNumberGenerator.GetInt32(int.MaxValue);

var options = new DbContextOptionsBuilder<SkipMasterDbContext>()
    .UseNpgsql(connectionString)
    .Options;
var factory = new PooledDbContextFactory<SkipMasterDbContext>(options);
await using (var db = await factory.CreateDbContextAsync())
    await db.Database.MigrateAsync();

var manager = new SemesterSessionManager(factory);
using var cancellation = new CancellationTokenSource();
Console.CancelKeyPress += (_, eventArgs) =>
{
    eventArgs.Cancel = true;
    cancellation.Cancel();
};

SemesterRuntime runtime;
if (mode == "new")
{
    runtime = await manager.StartNewAsync(days, seed, new BayesSkipStrategy(days), cancellation.Token);
    Console.WriteLine(SemesterText.Started);
}
else
{
    var sessionId = await manager.FindLatestUnfinishedAsync(cancellation.Token);
    if (sessionId is null)
    {
        Console.WriteLine("No unfinished semester found.");
        return;
    }

    runtime = await manager.ResumeAsync(sessionId.Value, savedDays => new BayesSkipStrategy(savedDays), cancellation.Token);
    Console.WriteLine($"Resumed after day {runtime.Simulator.DaysPlayed}.");
}

try
{
    while (!runtime.Simulator.IsFinished && !cancellation.IsCancellationRequested)
    {
        var result = await manager.PlayAndSaveNextDayAsync(runtime);
        Console.WriteLine(SemesterText.Day(result.Day, result.TotalPleasure));
        if (pauseMilliseconds > 0 && !runtime.Simulator.IsFinished)
            await Task.Delay(pauseMilliseconds, cancellation.Token);
    }
}
catch (OperationCanceledException) when (cancellation.IsCancellationRequested)
{
}

if (runtime.Simulator.IsExpelled)
    Console.WriteLine(SemesterText.Expelled);
else if (runtime.Simulator.IsFinished)
    Console.WriteLine(SemesterText.Completed);
else
    Console.WriteLine($"Stopped after day {runtime.Simulator.DaysPlayed}.");

static int? ReadInt(string[] arguments, string option)
{
    var index = Array.IndexOf(arguments, option);
    if (index < 0) return null;
    if (index + 1 >= arguments.Length || !int.TryParse(arguments[index + 1], out var value))
        throw new ArgumentException($"{option} requires an integer value.");
    return value;
}
