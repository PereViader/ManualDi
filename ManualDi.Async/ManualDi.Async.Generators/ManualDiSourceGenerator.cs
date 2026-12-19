using ManualDi.Generators;
using Microsoft.CodeAnalysis;

namespace ManualDi.Async.Generators
{
    [Generator]
    public partial class ManualDiSourceGenerator : IIncrementalGenerator
    {
        public void Initialize(IncrementalGeneratorInitializationContext context)
        {
            ManualDiSourceGeneratorCore.Initialize(context, GeneratorVariant.Async);
        }
    }
}
