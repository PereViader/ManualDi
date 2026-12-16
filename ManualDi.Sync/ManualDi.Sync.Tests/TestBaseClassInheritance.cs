
using NUnit.Framework;
using ManualDi.Sync.Generators;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using System.Linq;
using System.Reflection;
using System;
using System.Collections.Generic;

namespace ManualDi.Sync.Tests
{
    public class TestBaseClassInheritance
    {
        [Test]
        public void TestBaseClassWithoutManualDiAttribute()
        {
            var code = @"
using ManualDi.Sync;

namespace ManualDi.Sync.Tests
{
    public class AbstractViewLoader<T> 
    {
    }

    [ManualDi]
    public class ConcreteViewLoader : AbstractViewLoader<int>
    {
    }
}
";
            var (generatedCode, diagnostics) = GeneratorTestHelper.Generate(code);

            // We expect the generated code for ConcreteViewLoader NOT to call ManualDi_AbstractViewLoader_..._Extensions.DefaultImpl
            // because AbstractViewLoader does not have [ManualDi].

            var generated = generatedCode.FirstOrDefault(x => x.Contains("ConcreteViewLoader"));
            Assert.That(generated, Is.Not.Null, "Should generate code for ConcreteViewLoader");

            // Check that it does NOT contain a call to the base extension
            Assert.That(generated, Does.Not.Contain("ManualDi_ManualDi_Sync_Tests_AbstractViewLoader"));
        }

        [Test]
        public void TestBaseClassWithGenericRequirements()
        {
            var code = @"
using ManualDi.Sync;

namespace ManualDi.Sync.Tests
{
    public interface ISomething {}
    public class Other : ISomething {}

    [ManualDi]
    public class Base<T> where T : ISomething
    {
    }

    [ManualDi]
    public class Something : Base<Other>
    {
    }
}
";
            var (generatedCode, diagnostics) = GeneratorTestHelper.Generate(code);

            var errors = diagnostics.Where(x => x.Severity == DiagnosticSeverity.Error).ToList();
            Assert.That(errors, Is.Empty);
        }

        [Test]
        public void TestBaseClassWithMultipleGenericRequirements()
        {
            var code = @"
using ManualDi.Sync;

namespace ManualDi.Sync.Tests
{
    public interface ISomething {}
    public class Other : ISomething {}

    [ManualDi]
    public class Base<TKey, TValue> where TValue : ISomething
    {
    }

    [ManualDi]
    public class Something : Base<string, Other>
    {
    }
}
";
            var (generatedCode, diagnostics) = GeneratorTestHelper.Generate(code);

            var errors = diagnostics.Where(x => x.Severity == DiagnosticSeverity.Error).ToList();
            Assert.That(errors, Is.Empty);
        }

        [Test]
        public void TestBaseClassWithGenericSubclass()
        {
            var code = @"
using ManualDi.Sync;

namespace ManualDi.Sync.Tests
{
    public interface ISomething {}

    [ManualDi]
    public class Base<T> where T : ISomething
    {
    }

    [ManualDi]
    public class Something<T> : Base<T> where T : ISomething
    {
    }
}
";
            var (generatedCode, diagnostics) = GeneratorTestHelper.Generate(code);

            var errors = diagnostics.Where(x => x.Severity == DiagnosticSeverity.Error).ToList();
            Assert.That(errors, Is.Empty);
        }

        [Test]
        public void TestBaseClassWithGenericInject()
        {
            var code = @"
using ManualDi.Sync;

namespace ManualDi.Sync.Tests
{
    public interface ISomething {}
    public class Other : ISomething {}

    [ManualDi]
    public class Base<T> where T : class, ISomething
    {
        public void Inject(T dependency) {}
    }

    [ManualDi]
    public class Something : Base<Other>
    {
    }
}
";
            var (generatedCode, diagnostics) = GeneratorTestHelper.Generate(code);

            var errors = diagnostics.Where(x => x.Severity == DiagnosticSeverity.Error).ToList();
            Assert.That(errors, Is.Empty);
        }

        [Test]
        public void TestBaseClassInDifferentAssembly()
        {
            var baseCode = @"
using ManualDi.Sync;

namespace AssemblyA
{
    public interface ISomething {}
    public class Other : ISomething {}

    [ManualDi]
    public class Base<T> where T : ISomething
    {
    }
}
";
            var references = AppDomain.CurrentDomain
                .GetAssemblies()
                .Where(a => !a.IsDynamic && !string.IsNullOrEmpty(a.Location) && !a.Location.Contains("ManualDi.Sync.Tests.dll"))
                .Select(a => MetadataReference.CreateFromFile(a.Location))
                .ToList();
            references.Add(MetadataReference.CreateFromFile(typeof(IDiContainer).Assembly.Location));

            var compA = CSharpCompilation.Create("AssemblyA",
                [CSharpSyntaxTree.ParseText(baseCode)],
                references,
                new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));

            var driverA = CSharpGeneratorDriver.Create(new ManualDiSourceGenerator());
            driverA.RunGeneratorsAndUpdateCompilation(compA, out var outputCompA, out _);

            using var ms = new System.IO.MemoryStream();
            var emitResult = outputCompA.Emit(ms);
            Assert.That(emitResult.Success, Is.True);
            ms.Position = 0;
            var refA = MetadataReference.CreateFromStream(ms);

            var subclassCode = @"
using AssemblyA;
using ManualDi.Sync;

namespace AssemblyB
{
    [ManualDi]
    public class Something : Base<Other>
    {
    }
}
";
            var referencesB = new List<MetadataReference>(references) { refA };
            var compB = CSharpCompilation.Create("AssemblyB",
                [CSharpSyntaxTree.ParseText(subclassCode)],
                referencesB,
                new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));

            var driver = CSharpGeneratorDriver.Create(new ManualDiSourceGenerator());
            driver.RunGeneratorsAndUpdateCompilation(compB, out var outputComp, out _);

            var errors = outputComp.GetDiagnostics().Where(x => x.Severity == DiagnosticSeverity.Error).ToList();
            Assert.That(errors, Is.Empty);
        }

        [Test]
        public void TestBaseClassWithNullableClassConstraint()
        {
            var code = @"
using ManualDi.Sync;

namespace ManualDi.Sync.Tests
{
    [ManualDi]
    public class Base<T> where T : class?
    {
    }

    [ManualDi]
    public class Something : Base<string>
    {
    }
}
";
            var (generatedCode, diagnostics) = GeneratorTestHelper.Generate(code);

            var errors = diagnostics.Where(x => x.Severity == DiagnosticSeverity.Error || x.Severity == DiagnosticSeverity.Warning).ToList();
            Assert.That(errors, Is.Empty);
        }

        [Test]
        public void TestSkipDisposable_EmittedOnlyInFromConstructorForNonDisposable()
        {
            var code = @"
using System;
using ManualDi.Sync;

namespace ManualDi.Sync.Tests
{
    [ManualDi]
    public abstract class AbstractNonDisposableBase
    {
    }

    [ManualDi]
    public class NonSealedNonDisposableBase
    {
    }

    [ManualDi]
    public sealed class SealedNonDisposable
    {
    }

    [ManualDi]
    public sealed class SealedDisposableChild : NonSealedNonDisposableBase, IDisposable
    {
        public void Dispose() { }
    }
}
";
            var (generatedCode, diagnostics) = GeneratorTestHelper.Generate(code);
            Assert.That(diagnostics.Where(x => x.Severity == DiagnosticSeverity.Error), Is.Empty);

            var abstractGenerated = generatedCode.Single(x => x.Contains("class ManualDi_ManualDi_Sync_Tests_AbstractNonDisposableBase_Extensions"));
            Assert.That(abstractGenerated, Does.Not.Contain("SkipDisposable"));

            var baseGenerated = generatedCode.Single(x => x.Contains("class ManualDi_ManualDi_Sync_Tests_NonSealedNonDisposableBase_Extensions"));
            var baseDefaultIndex = baseGenerated.IndexOf("Default(", StringComparison.Ordinal);
            Assert.That(baseGenerated[..baseDefaultIndex], Does.Contain(".SkipDisposable()"));
            Assert.That(baseGenerated[baseDefaultIndex..], Does.Not.Contain("SkipDisposable"));

            var sealedNonDispGenerated = generatedCode.Single(x => x.Contains("class ManualDi_ManualDi_Sync_Tests_SealedNonDisposable_Extensions"));
            var sealedDefaultIndex = sealedNonDispGenerated.IndexOf("Default(", StringComparison.Ordinal);
            Assert.That(sealedNonDispGenerated[..sealedDefaultIndex], Does.Contain(".SkipDisposable()"));
            Assert.That(sealedNonDispGenerated[sealedDefaultIndex..], Does.Not.Contain("SkipDisposable"));

            var sealedDispChildGenerated = generatedCode.Single(x => x.Contains("class ManualDi_ManualDi_Sync_Tests_SealedDisposableChild_Extensions"));
            Assert.That(sealedDispChildGenerated, Does.Not.Contain("SkipDisposable"));
        }
    }
}
