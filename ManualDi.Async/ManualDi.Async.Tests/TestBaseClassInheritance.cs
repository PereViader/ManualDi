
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
            driverA.RunGeneratorsAndUpdateCompilation(compA, out var outputCompA, out var genDiagnosticsA);
            Assert.That(genDiagnosticsA, Is.Empty);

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
            driver.RunGeneratorsAndUpdateCompilation(compB, out var outputComp, out var genDiagnosticsB);
            Assert.That(genDiagnosticsB, Is.Empty);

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
        public void TestGrandparentWithManualDiAttribute_SkipsUnmarkedMiddle()
        {
            var code = @"
using System.Threading;
using System.Threading.Tasks;
using ManualDi.Async;

namespace ManualDi.Async.Tests
{
    [ManualDi]
    public class GrandBase
    {
        public void Inject(object x) { }
        public void Initialize() { }
        public Task InitializeAsync(CancellationToken ct) => Task.CompletedTask;
    }

    public class UnmarkedMiddle : GrandBase
    {
    }

    [ManualDi]
    public class Child : UnmarkedMiddle
    {
    }

    [ManualDi]
    public sealed class SealedChild : UnmarkedMiddle
    {
    }
}
";
            var (generatedCode, diagnostics) = GeneratorTestHelper.Generate(code);
            Assert.That(diagnostics.Where(x => x.Severity == DiagnosticSeverity.Error || x.Severity == DiagnosticSeverity.Warning), Is.Empty);

            var childGenerated = generatedCode.Single(x => x.Contains("class ManualDi_ManualDi_Async_Tests_Child_Extensions"));
            Assert.That(childGenerated, Does.Contain("global::ManualDi.Async.ManualDi_ManualDi_Async_Tests_GrandBase_Extensions.DefaultImpl<TDefaultImpl>(binding);"));
            Assert.That(childGenerated, Does.Not.Contain("UnmarkedMiddle"));

            var sealedChildGenerated = generatedCode.Single(x => x.Contains("class ManualDi_ManualDi_Async_Tests_SealedChild_Extensions"));
            Assert.That(sealedChildGenerated, Does.Contain("global::ManualDi.Async.ManualDi_ManualDi_Async_Tests_GrandBase_Extensions.DefaultImpl<global::ManualDi.Async.Tests.SealedChild>(binding);"));
            Assert.That(sealedChildGenerated, Does.Not.Contain("UnmarkedMiddle"));
        }

        [Test]
        public void TestGrandparentWithGenericUnmarkedMiddle_NoDiagnostics()
        {
            var code = @"
using ManualDi.Async;

namespace ManualDi.Async.Tests
{
    public interface ISomething {}
    public class Other : ISomething {}

    [ManualDi]
    public class Base<TKey, TValue> where TKey : class where TValue : class, ISomething
    {
        public void Inject(TKey key, TValue value) { }
    }

    public class Middle<U> : Base<string, U> where U : class, ISomething
    {
    }

    [ManualDi]
    public class ConcreteChild : Middle<Other>
    {
    }

    [ManualDi]
    public class GenericChild<T> : Middle<T> where T : class, ISomething
    {
    }
}
";
            var (generatedCode, diagnostics) = GeneratorTestHelper.Generate(code);
            Assert.That(diagnostics.Where(x => x.Severity == DiagnosticSeverity.Error || x.Severity == DiagnosticSeverity.Warning), Is.Empty);

            var concreteGenerated = generatedCode.Single(x => x.Contains("class ManualDi_ManualDi_Async_Tests_ConcreteChild_Extensions"));
            Assert.That(concreteGenerated, Does.Contain("global::ManualDi.Async.ManualDi_ManualDi_Async_Tests_Base_TKey_TValue_Extensions.DefaultImpl<TDefaultImpl, string, global::ManualDi.Async.Tests.Other>(binding);"));

            var genericGenerated = generatedCode.Single(x => x.Contains("class ManualDi_ManualDi_Async_Tests_GenericChild_T_Extensions"));
            Assert.That(genericGenerated, Does.Contain("global::ManualDi.Async.ManualDi_ManualDi_Async_Tests_Base_TKey_TValue_Extensions.DefaultImpl<TDefaultImpl, string, T>(binding);"));
        }

        [Test]
        public void TestGrandparentInDifferentAssembly_WithUnmarkedMiddle_NoDiagnostics()
        {
            var baseCode = @"
using System.Threading;
using System.Threading.Tasks;
using ManualDi.Async;

namespace AssemblyA
{
    public interface ISomething {}
    public class Other : ISomething {}

    [ManualDi]
    public class Base<T> where T : class, ISomething
    {
        public void Inject(T dep) { }
        public void Initialize() { }
        public Task InitializeAsync(CancellationToken ct) => Task.CompletedTask;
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
            driverA.RunGeneratorsAndUpdateCompilation(compA, out var outputCompA, out var genDiagnosticsA);
            Assert.That(genDiagnosticsA, Is.Empty);

            using var msA = new System.IO.MemoryStream();
            Assert.That(outputCompA.Emit(msA).Success, Is.True);
            msA.Position = 0;
            var refA = MetadataReference.CreateFromStream(msA);

            var middleCode = @"
using AssemblyA;

namespace AssemblyB
{
    public class Middle<T> : Base<T> where T : class, ISomething
    {
    }
}
";
            var compB = CSharpCompilation.Create("AssemblyB",
                [CSharpSyntaxTree.ParseText(middleCode)],
                [.. references, refA],
                new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));

            using var msB = new System.IO.MemoryStream();
            Assert.That(compB.Emit(msB).Success, Is.True);
            msB.Position = 0;
            var refB = MetadataReference.CreateFromStream(msB);

            var childCode = @"
using AssemblyA;
using AssemblyB;
using ManualDi.Async;

namespace AssemblyC
{
    [ManualDi]
    public class Child : Middle<Other>
    {
    }
}
";
            var compC = CSharpCompilation.Create("AssemblyC",
                [CSharpSyntaxTree.ParseText(childCode)],
                [.. references, refA, refB],
                new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));

            var driverC = CSharpGeneratorDriver.Create(new ManualDiSourceGenerator());
            driverC.RunGeneratorsAndUpdateCompilation(compC, out var outputCompC, out var genDiagnostics);

            Assert.That(genDiagnostics, Is.Empty);
            Assert.That(outputCompC.GetDiagnostics().Where(x => x.Severity == DiagnosticSeverity.Error || x.Severity == DiagnosticSeverity.Warning), Is.Empty);

            var generated = outputCompC.SyntaxTrees.Skip(1).Single().ToString();
            Assert.That(generated, Does.Contain("global::ManualDi.Async.ManualDi_AssemblyA_Base_T_Extensions.DefaultImpl<TDefaultImpl, global::AssemblyA.Other>(binding);"));
        }

        [Test]
        public void TestProtectedInternalAttributedGrandparent_CallsGrandparentExtensions()
        {
            var code = @"
using ManualDi.Async;

namespace ManualDi.Async.Tests
{
    public class Outer
    {
        [ManualDi]
        protected internal class ProtectedInternalBase
        {
            public void Inject(object x) { }
        }

        internal class UnmarkedMiddle : ProtectedInternalBase
        {
        }

        [ManualDi]
        internal class InternalChild : UnmarkedMiddle
        {
        }
    }
}
";
            var (generatedCode, diagnostics) = GeneratorTestHelper.Generate(code);
            Assert.That(diagnostics.Where(x => x.Severity == DiagnosticSeverity.Error || x.Severity == DiagnosticSeverity.Warning), Is.Empty);

            var childGenerated = generatedCode.Single(x => x.Contains("class ManualDi_ManualDi_Async_Tests_Outer_InternalChild_Extensions"));
            Assert.That(childGenerated, Does.Contain("global::ManualDi.Async.ManualDi_ManualDi_Async_Tests_Outer_ProtectedInternalBase_Extensions.DefaultImpl<TDefaultImpl>(binding);"));
        }

        [Test]
        public void TestUnmarkedProtectedInternalMiddle_CallsPublicAttributedGrandparent()
        {
            var code = @"
using ManualDi.Async;

namespace ManualDi.Async.Tests
{
    [ManualDi]
    public class PublicGrandBase
    {
        public void Inject(object x) { }
    }

    public class Outer
    {
        protected internal class UnmarkedMiddle : PublicGrandBase
        {
        }

        [ManualDi]
        internal class InternalChild : UnmarkedMiddle
        {
        }
    }
}
";
            var (generatedCode, diagnostics) = GeneratorTestHelper.Generate(code);
            Assert.That(diagnostics.Where(x => x.Severity == DiagnosticSeverity.Error || x.Severity == DiagnosticSeverity.Warning), Is.Empty);

            var childGenerated = generatedCode.Single(x => x.Contains("class ManualDi_ManualDi_Async_Tests_Outer_InternalChild_Extensions"));
            Assert.That(childGenerated, Does.Contain("global::ManualDi.Async.ManualDi_ManualDi_Async_Tests_PublicGrandBase_Extensions.DefaultImpl<TDefaultImpl>(binding);"));
        }
    }
}
