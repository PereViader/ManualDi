using ManualDi.Generators;
using Microsoft.CodeAnalysis;

namespace ManualDi.Sync.Generators
{
    [Generator]
    public partial class ManualDiInjectableSourceGenerator : IIncrementalGenerator
    {
        public void Initialize(IncrementalGeneratorInitializationContext context)
        {
            ManualDiInjectableSourceGeneratorCore.Initialize(context, GeneratorVariant.Sync);
        }
    }
}
