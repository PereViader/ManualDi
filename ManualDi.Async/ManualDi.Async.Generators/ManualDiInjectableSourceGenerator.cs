using ManualDi.Generators;
using Microsoft.CodeAnalysis;

namespace ManualDi.Async.Generators
{
    [Generator]
    public partial class ManualDiInjectableSourceGenerator : IIncrementalGenerator
    {
        public void Initialize(IncrementalGeneratorInitializationContext context)
        {
            ManualDiInjectableSourceGeneratorCore.Initialize(context, GeneratorVariant.Async);
        }
    }
}
