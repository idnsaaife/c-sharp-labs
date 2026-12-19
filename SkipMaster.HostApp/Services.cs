using Microsoft.Extensions.Hosting;
using SkipMaster.Contracts;
using SkipMaster.Core;

namespace SkipMaster.HostApp;

public record SimulationOptions(TimeSpan DayInterval);

public interface IDayReporter
{
    void SemesterStarted(ISemesterSimulator simulator);
    void DayPlayed(ISemesterSimulator simulator, DayResult result);
    void SemesterFinished(ISemesterSimulator simulator);
}

public sealed class ConsoleDayReporter : IDayReporter
{
    public void SemesterStarted(ISemesterSimulator simulator) =>
        Console.WriteLine($"======== Semester {simulator.SemesterNumber} started =======");

    public void DayPlayed(ISemesterSimulator simulator, DayResult result)
    {
        var skipped = Enumerable.Range(0, result.Attended.Count)
            .Where(i => !result.Attended[i])
            .Select(i => ((Subject)i).ToString());
        var skippedText = string.Join(", ", skipped);

        Console.WriteLine(
            $"Day {result.Day,3}: skipped [{(skippedText.Length == 0 ? "-" : skippedText)}], " +
            $"total pleasure {simulator.TotalPleasure}, daily average {simulator.AveragePerDay:F2}");

        if (result.Expelled)
            Console.WriteLine("The student was asked during a skipped class and was expelled. Pleasure was reset to zero.");
    }

    public void SemesterFinished(ISemesterSimulator simulator) =>
        Console.WriteLine($"=== Semester completed: {simulator.TotalPleasure} total ({simulator.AveragePerDay:F2} per day) ===");
}

public sealed class SimulationWorker(
    ISemesterSimulator simulator,
    IDayReporter reporter,
    SimulationOptions options,
    IHostApplicationLifetime lifetime) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        reporter.SemesterStarted(simulator);
        try
        {
            while (!stoppingToken.IsCancellationRequested)
            {
                var result = simulator.PlayNextDay();
                reporter.DayPlayed(simulator, result);

                if (result.Expelled)
                {
                    lifetime.StopApplication();
                    return;
                }

                if (simulator.IsFinished)
                {
                    reporter.SemesterFinished(simulator);
                    simulator.StartNewSemester();
                    reporter.SemesterStarted(simulator);
                }

                await Task.Delay(options.DayInterval, stoppingToken);
            }
        }
        catch (OperationCanceledException)
        {

        }
    }
}

public sealed class KeyListener(IHostApplicationLifetime lifetime) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (Console.IsInputRedirected) return;

        Console.WriteLine("Press any key to stop.");
        try
        {
            while (!stoppingToken.IsCancellationRequested)
            {
                if (Console.KeyAvailable)
                {
                    Console.ReadKey(intercept: true);
                    lifetime.StopApplication();
                    return;
                }
                await Task.Delay(100, stoppingToken);
            }
        }
        catch (OperationCanceledException)
        {
        }
    }
}
