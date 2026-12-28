using System.Globalization;
using BenchmarkDotNet.Configs;
using BenchmarkDotNet.Reports;
using BenchmarkDotNet.Running;
using ManualDi.Runtime.Benchmark;
using Perfolizer.Horology;
using Perfolizer.Metrology;

var config = ManualConfig
    .Create(DefaultConfig.Instance)
    .WithSummaryStyle(new SummaryStyle(
        cultureInfo: CultureInfo.InvariantCulture,
        printUnitsInHeader: true,
        sizeUnit: SizeUnit.KB,
        timeUnit: TimeUnit.Nanosecond,
        printZeroValuesInContent: true
    ))
    .WithOptions(ConfigOptions.DisableLogFile);

BenchmarkRunner.Run<Benchmark>(config, args);
