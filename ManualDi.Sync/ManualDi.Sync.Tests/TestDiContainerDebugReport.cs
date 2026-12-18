using System;
using System.Threading.Tasks;
using NUnit.Framework;
using VerifyNUnit;

namespace ManualDi.Sync.Tests;

public class TestDiContainerDebugReport
{
    [Test]
    public async Task TestDebugReport()
    {
        try
        {
            using var container = new DiContainerBindings()
                .Install(b =>
                {
                    b.Bind<object>()
                        .FromMethod(x =>
                        {
                            _ = x.Resolve<string>();
                            throw new Exception();
                        });
                    b.Bind<string>().FromInstance("value");
                })
                .WithFailureDebugReport()
                .Build();
        }
        catch (Exception e)
        {
            var report = (string)e.Data[DiContainer.FailureDebugReportKey]!;
            await Verifier.Verify(report);
            return;
        }

        throw new Exception("Could not verify debug report");
    }
}
