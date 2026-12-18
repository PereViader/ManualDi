using ManualDi.Generators;
using Microsoft.CodeAnalysis;

namespace ManualDi.Sync.Generators
{
    [Generator]
    public partial class ManualDiSourceGenerator : IIncrementalGenerator
    {
        public void Initialize(IncrementalGeneratorInitializationContext context)
        {
            ManualDiSourceGeneratorCore.Initialize(context, GeneratorVariant.Sync);
        }
    }
}
