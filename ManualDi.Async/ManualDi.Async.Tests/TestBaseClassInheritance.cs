
using NUnit.Framework;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using System;
using System.Collections.Generic;
using ManualDi.Async.Generators;

namespace ManualDi.Async.Tests
{
    public class TestBaseClassInheritance
    {
        [Test]
        public void TestBaseClassWithoutManualDiAttribute()
        {
            var code = @"
using ManualDi.Async;
using System.Threading.Tasks;

namespace ManualDi.Async.Tests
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
            Assert.That(generated, Does.Not.Contain("ManualDi_ManualDi_Async_Tests_AbstractViewLoader"));
        }

        [Test]
        public void TestBaseClassWithGenericRequirements()
        {
            var code = @"
using ManualDi.Async;
using System.Threading.Tasks;

namespace ManualDi.Async.Tests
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
            foreach (var error in errors)
            {
                Console.WriteLine(error);
            }
            Assert.That(errors, Is.Empty);
        }

        [Test]
        public void TestBaseClassWithMultipleGenericRequirements()
        {
            var code = @"
using ManualDi.Async;
using System.Threading.Tasks;

namespace ManualDi.Async.Tests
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
            foreach (var error in errors)
            {
                Console.WriteLine(error);
            }
            Assert.That(errors, Is.Empty);
        }

        [Test]
        public void TestBaseClassWithGenericSubclass()
        {
            var code = @"
using ManualDi.Async;
using System.Threading.Tasks;

namespace ManualDi.Async.Tests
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
            foreach (var error in errors)
            {
                Console.WriteLine(error);
            }
            Assert.That(errors, Is.Empty);
        }

        [Test]
        public void TestBaseClassWithGenericInject()
        {
            var code = @"
using ManualDi.Async;
using System.Threading.Tasks;

namespace ManualDi.Async.Tests
{
    public interface ISomething {}
    public class Other : ISomething {}

    [ManualDi]
    public class Base<T> where T : ISomething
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
            foreach (var error in errors)
            {
                Console.WriteLine(error);
            }
            Assert.That(errors, Is.Empty);
        }

        [Test]
        public void TestBaseClassInDifferentAssembly()
        {
            var baseCode = @"
using ManualDi.Async;
using System.Threading.Tasks;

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
                .Where(a => !a.IsDynamic && !string.IsNullOrEmpty(a.Location) && !a.Location.Contains("ManualDi.Async.Tests.dll"))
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
using ManualDi.Async;
using System.Threading.Tasks;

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
            foreach (var error in errors)
            {
                Console.WriteLine("ERROR: " + error);
            }
            Assert.That(errors, Is.Empty);
        }

        [Test]
        public void TestBaseClassWithNullableClassConstraint()
        {
            var code = @"
using ManualDi.Async;
using System.Threading.Tasks;

namespace ManualDi.Async.Tests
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
            foreach (var error in errors)
            {
                Console.WriteLine("DIAGNOSTIC: " + error);
            }
            Assert.That(errors, Is.Empty);
        }

        [Test]
        public void TestSkipDisposable_EmittedOnlyInFromConstructorForNonDisposable()
        {
            var code = @"
using System;
using System.Threading.Tasks;
using ManualDi.Async;

namespace ManualDi.Async.Tests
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

    [ManualDi]
    public sealed class SealedAsyncDisposableChild : NonSealedNonDisposableBase, IAsyncDisposable
    {
        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }
}
";
            var (generatedCode, diagnostics) = GeneratorTestHelper.Generate(code);
            Assert.That(diagnostics.Where(x => x.Severity == DiagnosticSeverity.Error), Is.Empty);

            var abstractGenerated = generatedCode.Single(x => x.Contains("class ManualDi_ManualDi_Async_Tests_AbstractNonDisposableBase_Extensions"));
            Assert.That(abstractGenerated, Does.Not.Contain("SkipDisposable"));

            var baseGenerated = generatedCode.Single(x => x.Contains("class ManualDi_ManualDi_Async_Tests_NonSealedNonDisposableBase_Extensions"));
            var baseDefaultIndex = baseGenerated.IndexOf("Default(", StringComparison.Ordinal);
            Assert.That(baseGenerated[..baseDefaultIndex], Does.Contain(".SkipDisposable()"));
            Assert.That(baseGenerated[baseDefaultIndex..], Does.Not.Contain("SkipDisposable"));

            var sealedNonDispGenerated = generatedCode.Single(x => x.Contains("class ManualDi_ManualDi_Async_Tests_SealedNonDisposable_Extensions"));
            var sealedDefaultIndex = sealedNonDispGenerated.IndexOf("Default(", StringComparison.Ordinal);
            Assert.That(sealedNonDispGenerated[..sealedDefaultIndex], Does.Contain(".SkipDisposable()"));
            Assert.That(sealedNonDispGenerated[sealedDefaultIndex..], Does.Not.Contain("SkipDisposable"));

            var sealedDispChildGenerated = generatedCode.Single(x => x.Contains("class ManualDi_ManualDi_Async_Tests_SealedDisposableChild_Extensions"));
            Assert.That(sealedDispChildGenerated, Does.Not.Contain("SkipDisposable"));

            var sealedAsyncDispChildGenerated = generatedCode.Single(x => x.Contains("class ManualDi_ManualDi_Async_Tests_SealedAsyncDisposableChild_Extensions"));
            Assert.That(sealedAsyncDispChildGenerated, Does.Not.Contain("SkipDisposable"));
        }

        [Test]
        public void TestVirtualOverride_SkipsDuplicateCallsInGeneratedCode()
        {
            var code = @"
using System.Threading;
using System.Threading.Tasks;
using ManualDi.Async;

namespace TestNs
{
    public class Dep { }

    [ManualDi]
    public class Base
    {
        public virtual void Inject(Dep dep) { }
        public virtual void Initialize() { }
        public virtual Task InitializeAsync(CancellationToken ct) => Task.CompletedTask;
    }

    [ManualDi]
    public class Derived : Base
    {
        public override void Inject(Dep dep) { }
        public override void Initialize() { }
        public override Task InitializeAsync(CancellationToken ct) => Task.CompletedTask;
    }

    [ManualDi]
    public sealed class SealedDerived : Derived
    {
        public override void Inject(Dep dep) { }
        public override void Initialize() { }
        public override Task InitializeAsync(CancellationToken ct) => Task.CompletedTask;
    }
}
";
            var (generatedCode, diagnostics) = GeneratorTestHelper.Generate(code);
            Assert.That(diagnostics.Where(x => x.Severity == DiagnosticSeverity.Error), Is.Empty);

            var baseGenerated = generatedCode.Single(x => x.Contains("class ManualDi_TestNs_Base_Extensions"));
            Assert.That(baseGenerated, Does.Contain(".Initialize("));
            Assert.That(baseGenerated, Does.Contain(".InitializeAsync("));
            Assert.That(baseGenerated, Does.Contain(".Inject("));

            var derivedGenerated = generatedCode.Single(x => x.Contains("class ManualDi_TestNs_Derived_Extensions"));
            Assert.That(derivedGenerated, Does.Contain("ManualDi_TestNs_Base_Extensions.DefaultImpl<TDefaultImpl>(binding);"));
            Assert.That(derivedGenerated, Does.Not.Contain(".Initialize("));
            Assert.That(derivedGenerated, Does.Not.Contain(".InitializeAsync("));
            Assert.That(derivedGenerated, Does.Not.Contain(".Inject("));

            var sealedGenerated = generatedCode.Single(x => x.Contains("class ManualDi_TestNs_SealedDerived_Extensions"));
            Assert.That(sealedGenerated, Does.Contain("ManualDi_TestNs_Derived_Extensions.DefaultImpl<global::TestNs.SealedDerived>(binding);"));
            Assert.That(sealedGenerated, Does.Not.Contain(".Initialize("));
            Assert.That(sealedGenerated, Does.Not.Contain(".InitializeAsync("));
            Assert.That(sealedGenerated, Does.Not.Contain(".Inject("));
        }

        [Test]
        public void TestVirtualOverride_Injectable_SkipsDuplicateCallsInGeneratedCode()
        {
            var code = @"
using ManualDi.Async;

namespace TestNs
{
    public class Dep { }

    [ManualDiInjectable]
    public class Base
    {
        public virtual void Inject(Dep dep) { }
    }

    public class UnmarkedMiddle : Base
    {
        public override void Inject(Dep dep) { }
    }

    [ManualDiInjectable]
    public class Derived : UnmarkedMiddle
    {
        public override void Inject(Dep dep) { }
    }
}
";
            var (generatedCode, diagnostics) = GeneratorTestHelper.GenerateInjectable(code);
            Assert.That(diagnostics.Where(x => x.Severity == DiagnosticSeverity.Error), Is.Empty);

            var baseInjector = generatedCode.Single(x => x.Contains("class ManualDi_TestNs_Base_Injector"));
            Assert.That(baseInjector, Does.Contain("target.Inject("));

            var derivedInjector = generatedCode.Single(x => x.Contains("class ManualDi_TestNs_Derived_Injector"));
            Assert.That(derivedInjector, Does.Contain("ManualDi_TestNs_Base_Injector.Inject(target, container);"));
            Assert.That(derivedInjector, Does.Not.Contain("target.Inject("));
        }

        [Test]
        public void TestVirtualOverride_InDifferentAssembly_SkipsDuplicateCalls()
        {
            var baseCode = @"
using System.Threading;
using System.Threading.Tasks;
using ManualDi.Async;

namespace AssemblyA
{
    public class Dep { }

    [ManualDi]
    [ManualDiInjectable]
    public class Base
    {
        public virtual void Inject(Dep dep) { }
        public virtual void Initialize() { }
        public virtual Task InitializeAsync(CancellationToken ct) => Task.CompletedTask;
    }
}
";
            var references = AppDomain.CurrentDomain
                .GetAssemblies()
                .Where(a => !a.IsDynamic && !string.IsNullOrEmpty(a.Location) && !a.Location.Contains("ManualDi.Async.Tests.dll"))
                .Select(a => MetadataReference.CreateFromFile(a.Location))
                .ToList();
            references.Add(MetadataReference.CreateFromFile(typeof(IDiContainer).Assembly.Location));

            var compA = CSharpCompilation.Create("AssemblyA",
                [CSharpSyntaxTree.ParseText(baseCode)],
                references,
                new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));

            var driverA = CSharpGeneratorDriver.Create(
                new ManualDiSourceGenerator().AsSourceGenerator(),
                new ManualDiInjectableSourceGenerator().AsSourceGenerator());
            driverA.RunGeneratorsAndUpdateCompilation(compA, out var outputCompA, out _);

            using var ms = new System.IO.MemoryStream();
            var emitResult = outputCompA.Emit(ms);
            Assert.That(emitResult.Success, Is.True);
            ms.Position = 0;
            var refA = MetadataReference.CreateFromStream(ms);

            var subclassCode = @"
using System.Threading;
using System.Threading.Tasks;
using AssemblyA;
using ManualDi.Async;

namespace AssemblyB
{
    [ManualDi]
    [ManualDiInjectable]
    public class Derived : Base
    {
        public override void Inject(Dep dep) { }
        public override void Initialize() { }
        public override Task InitializeAsync(CancellationToken ct) => Task.CompletedTask;
    }
}
";
            var referencesB = new List<MetadataReference>(references) { refA };
            var compB = CSharpCompilation.Create("AssemblyB",
                [CSharpSyntaxTree.ParseText(subclassCode)],
                referencesB,
                new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));

            var driverB = CSharpGeneratorDriver.Create(
                new ManualDiSourceGenerator().AsSourceGenerator(),
                new ManualDiInjectableSourceGenerator().AsSourceGenerator());
            driverB.RunGeneratorsAndUpdateCompilation(compB, out var outputCompB, out _);

            var errors = outputCompB.GetDiagnostics().Where(x => x.Severity == DiagnosticSeverity.Error).ToList();
            Assert.That(errors, Is.Empty);

            var generatedTrees = outputCompB.SyntaxTrees.Skip(1).Select(t => t.ToString()).ToList();
            var derivedExtensions = generatedTrees.Single(x => x.Contains("class ManualDi_AssemblyB_Derived_Extensions"));
            Assert.That(derivedExtensions, Does.Contain("ManualDi_AssemblyA_Base_Extensions.DefaultImpl"));
            Assert.That(derivedExtensions, Does.Not.Contain(".Initialize("));
            Assert.That(derivedExtensions, Does.Not.Contain(".InitializeAsync("));
            Assert.That(derivedExtensions, Does.Not.Contain(".Inject("));

            var derivedInjector = generatedTrees.Single(x => x.Contains("class ManualDi_AssemblyB_Derived_Injector"));
            Assert.That(derivedInjector, Does.Contain("ManualDi_AssemblyA_Base_Injector.Inject(target, container);"));
            Assert.That(derivedInjector, Does.Not.Contain("target.Inject("));
        }
    }
}
