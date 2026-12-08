using System.Text;
using System.Globalization;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using SkipMaster.Contracts;
using SkipMaster.Core;
using SkipMaster.HostApp;
using SkipMaster.Strategy;

Console.OutputEncoding = Encoding.UTF8;
CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
var host = Host.CreateDefaultBuilder(args)
    .ConfigureAppConfiguration((_, configuration) =>
    {
        foreach (var source in configuration.Sources.OfType<FileConfigurationSource>())
            source.ReloadOnChange = false;
    })
    .ConfigureServices((_, services) =>
    {
        services.AddSingleton<IRandomSource>(_ => new SystemRandomSource());
        services.AddSingleton(new SemesterOptions());
        services.AddSingleton(new SimulationOptions(TimeSpan.FromSeconds(5)));
        services.AddSingleton<ISkipStrategy>(provider =>
            new BayesSkipStrategy(provider.GetRequiredService<SemesterOptions>().Days));
        services.AddSingleton<ITeacherRuleFactory, TeacherRuleFactory>();
        services.AddSingleton<ISemesterSimulator, SemesterSimulator>();
        services.AddSingleton<IDayReporter, ConsoleDayReporter>();

        services.AddHostedService<SimulationWorker>();
        services.AddHostedService<KeyListener>();
    })
    .Build();

await host.RunAsync();
