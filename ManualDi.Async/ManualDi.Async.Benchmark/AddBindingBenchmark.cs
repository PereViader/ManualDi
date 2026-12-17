using BenchmarkDotNet.Attributes;

namespace ManualDi.Async.Benchmark;

[MemoryDiagnoser]
[SimpleJob(warmupCount: 3, iterationCount: 5)]
public class AddBindingBenchmark
{
    public interface IService;
    public sealed class ServiceImpl : IService;

    private static readonly ServiceImpl SharedInstance = new();

    [Benchmark]
    public DiContainerBindings SingleBindingPerType_20Types()
    {
        var b = new DiContainerBindings(bindingsCapacity: 20);
        b.Bind<Service1>().FromInstance(null!);
        b.Bind<Service2>().FromInstance(null!);
        b.Bind<Service3>().FromInstance(null!);
        b.Bind<Service4>().FromInstance(null!);
        b.Bind<Service5>().FromInstance(null!);
        b.Bind<Service6>().FromInstance(null!);
        b.Bind<Service7>().FromInstance(null!);
        b.Bind<Service8>().FromInstance(null!);
        b.Bind<Service9>().FromInstance(null!);
        b.Bind<Service10>().FromInstance(null!);
        b.Bind<Service11>().FromInstance(null!);
        b.Bind<Service12>().FromInstance(null!);
        b.Bind<Service13>().FromInstance(null!);
        b.Bind<Service14>().FromInstance(null!);
        b.Bind<Service15>().FromInstance(null!);
        b.Bind<Service16>().FromInstance(null!);
        b.Bind<Service17>().FromInstance(null!);
        b.Bind<Service18>().FromInstance(null!);
        b.Bind<Service19>().FromInstance(null!);
        b.Bind<Service20>().FromInstance(null!);
        return b;
    }

    [Benchmark]
    public DiContainerBindings TwoBindingsPerType_20Types()
    {
        var b = new DiContainerBindings(bindingsCapacity: 20);
        b.Bind<Service1>().FromInstance(null!); b.Bind<Service1>().FromInstance(null!);
        b.Bind<Service2>().FromInstance(null!); b.Bind<Service2>().FromInstance(null!);
        b.Bind<Service3>().FromInstance(null!); b.Bind<Service3>().FromInstance(null!);
        b.Bind<Service4>().FromInstance(null!); b.Bind<Service4>().FromInstance(null!);
        b.Bind<Service5>().FromInstance(null!); b.Bind<Service5>().FromInstance(null!);
        b.Bind<Service6>().FromInstance(null!); b.Bind<Service6>().FromInstance(null!);
        b.Bind<Service7>().FromInstance(null!); b.Bind<Service7>().FromInstance(null!);
        b.Bind<Service8>().FromInstance(null!); b.Bind<Service8>().FromInstance(null!);
        b.Bind<Service9>().FromInstance(null!); b.Bind<Service9>().FromInstance(null!);
        b.Bind<Service10>().FromInstance(null!); b.Bind<Service10>().FromInstance(null!);
        b.Bind<Service11>().FromInstance(null!); b.Bind<Service11>().FromInstance(null!);
        b.Bind<Service12>().FromInstance(null!); b.Bind<Service12>().FromInstance(null!);
        b.Bind<Service13>().FromInstance(null!); b.Bind<Service13>().FromInstance(null!);
        b.Bind<Service14>().FromInstance(null!); b.Bind<Service14>().FromInstance(null!);
        b.Bind<Service15>().FromInstance(null!); b.Bind<Service15>().FromInstance(null!);
        b.Bind<Service16>().FromInstance(null!); b.Bind<Service16>().FromInstance(null!);
        b.Bind<Service17>().FromInstance(null!); b.Bind<Service17>().FromInstance(null!);
        b.Bind<Service18>().FromInstance(null!); b.Bind<Service18>().FromInstance(null!);
        b.Bind<Service19>().FromInstance(null!); b.Bind<Service19>().FromInstance(null!);
        b.Bind<Service20>().FromInstance(null!); b.Bind<Service20>().FromInstance(null!);
        return b;
    }

    [Benchmark]
    [Arguments(100)]
    [Arguments(1000)]
    public async Task<int> ManyBindingsSameType_BindAndResolveAll(int count)
    {
        var b = new DiContainerBindings(bindingsCapacity: 1);
        for (int i = 0; i < count; i++)
        {
            b.Bind<IService, ServiceImpl>().FromInstance(SharedInstance);
        }
        await using var container = await b.Build(CancellationToken.None);
        return container.ResolveAll<IService>().Count;
    }
}
