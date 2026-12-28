using BenchmarkDotNet.Attributes;
using Microsoft.Extensions.DependencyInjection;

namespace ManualDi.Runtime.Benchmark;

[MemoryDiagnoser]
public class Benchmark
{
    [Benchmark(Description = "NoContainer")]
    public Service100 NoContainer()
    {
        return NoContainerFactory.CreateWithoutContainer();
    }

    [Benchmark(Description = "ManualDi.Sync")]
    public Service100 ManualDiSync()
    {
        var manualDiContainer = new ManualDi.Sync.DiContainerBindings()
            .InstallServices()
            .Build();

        return ManualDi.Sync.DiContainerResolveExtensions.Resolve<Service100>(manualDiContainer);
    }

    [Benchmark(Description = "ManualDi.Async")]
    public async Task<Service100> ManualDiAsync()
    {
        var manualDiContainer = await new ManualDi.Async.DiContainerBindings()
            .InstallServices()
            .Build(CancellationToken.None);

        return ManualDi.Async.DiContainerResolveExtensions.Resolve<Service100>(manualDiContainer);
    }

    [Benchmark(Description = "MicrosoftDi")]
    public Service100 MicrosoftDi()
    {
        var microsoftDiContainer = new ServiceCollection()
            .AddServices()
            .BuildServiceProvider();

        return microsoftDiContainer.GetRequiredService<Service100>();
    }
}
