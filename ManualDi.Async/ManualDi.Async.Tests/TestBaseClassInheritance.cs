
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
        public void TestVirtualAbstractOverrideLifecycleMethods_ReportsMdi001AndSkipsEmission()
        {
            var code = @"
using System.Threading;
using System.Threading.Tasks;
using ManualDi.Async;

namespace TestNs
{
    public class Dep { }

    [ManualDi]
    public abstract class AbstractBase
    {
        public abstract void Inject(Dep dep);
        public abstract void Initialize();
        public abstract Task InitializeAsync(CancellationToken ct);
    }

    [ManualDi]
    public class VirtualBase
    {
        public virtual void Inject(Dep dep) { }
        public virtual void Initialize() { }
        public virtual Task InitializeAsync(CancellationToken ct) => Task.CompletedTask;
    }

    [ManualDi]
    public class OverrideDerived : VirtualBase
    {
        public override void Inject(Dep dep) { }
        public override void Initialize() { }
        public override Task InitializeAsync(CancellationToken ct) => Task.CompletedTask;
    }

    [ManualDi]
    public sealed class SealedOverrideDerived : OverrideDerived
    {
        public sealed override void Inject(Dep dep) { }
        public sealed override void Initialize() { }
        public sealed override Task InitializeAsync(CancellationToken ct) => Task.CompletedTask;
    }

    [ManualDi]
    public class InternalVirtualAndNewVirtual : VirtualBase
    {
        internal virtual void Inject() { }
        public new virtual void Initialize() { }
        public new virtual Task InitializeAsync(CancellationToken ct) => Task.CompletedTask;
    }
}
";
            var (generatedCode, diagnostics) = GeneratorTestHelper.Generate(code);

            var mdi001 = diagnostics.Where(d => d.Id == "MDI001").ToList();
            Assert.That(mdi001, Has.Count.EqualTo(15));
            Assert.That(mdi001, Is.All.Matches<Diagnostic>(d => d.Severity == DiagnosticSeverity.Error));
            Assert.That(mdi001, Is.All.Matches<Diagnostic>(d => d.Location != Location.None));

            foreach (var generated in generatedCode)
            {
                Assert.That(generated, Does.Not.Contain(".Inject("));
                Assert.That(generated, Does.Not.Contain(".Initialize("));
                Assert.That(generated, Does.Not.Contain(".InitializeAsync("));
            }
        }

        [Test]
        public void TestVirtualAbstractOverrideInjectable_ReportsMdi001AndSkipsEmission()
        {
            var code = @"
using ManualDi.Async;

namespace TestNs
{
    public class Dep { }

    [ManualDiInjectable]
    public abstract class AbstractInjectable
    {
        public abstract void Inject(Dep dep);
    }

    [ManualDiInjectable]
    public class VirtualInjectable
    {
        public virtual void Inject(Dep dep) { }
    }

    [ManualDiInjectable]
    public class OverrideInjectable : VirtualInjectable
    {
        public override void Inject(Dep dep) { }
    }

    [ManualDiInjectable]
    public sealed class SealedOverrideInjectable : OverrideInjectable
    {
        public sealed override void Inject(Dep dep) { }
    }
}
";
            var (generatedCode, diagnostics) = GeneratorTestHelper.GenerateInjectable(code);

            var mdi001 = diagnostics.Where(d => d.Id == "MDI001").ToList();
            Assert.That(mdi001, Has.Count.EqualTo(4));
            Assert.That(mdi001, Is.All.Matches<Diagnostic>(d => d.Severity == DiagnosticSeverity.Error));

            foreach (var generated in generatedCode)
            {
                Assert.That(generated, Does.Not.Contain("target.Inject("));
            }
        }

        [Test]
        public void TestVirtualInjectOverloadAlongsideNonVirtual_ReportsMdi001AndEmitsNonVirtual()
        {
            var code = @"
using ManualDi.Async;

namespace TestNs
{
    public class DepA { }
    public class DepB { }

    [ManualDi]
    [ManualDiInjectable]
    public class NonVirtualFirst
    {
        public void Inject(DepA a) { }
        public virtual void Inject(DepB b) { }
    }

    [ManualDi]
    [ManualDiInjectable]
    public class VirtualFirst
    {
        public virtual void Inject(DepB b) { }
        public void Inject(DepA a) { }
    }
}
";
            var (diCode, diDiag) = GeneratorTestHelper.Generate(code);
            Assert.That(diDiag.Where(d => d.Id == "MDI001").Count(), Is.EqualTo(2));
            foreach (var generated in diCode)
            {
                Assert.That(generated, Does.Contain("c.Resolve<global::TestNs.DepA>()"));
                Assert.That(generated, Does.Not.Contain("DepB"));
            }

            var (injCode, injDiag) = GeneratorTestHelper.GenerateInjectable(code);
            Assert.That(injDiag.Where(d => d.Id == "MDI001").Count(), Is.EqualTo(2));
            foreach (var generated in injCode.Where(x => !x.Contains("ManualDi_Injection_Registration")))
            {
                Assert.That(generated, Does.Contain("container.Resolve<global::TestNs.DepA>()"));
                Assert.That(generated, Does.Not.Contain("DepB"));
            }
        }

        [Test]
        public void TestAllowedNonVirtualInterfaceAndProtectedVirtual_NoDiagnostics()
        {
            var code = @"
using System.Threading;
using System.Threading.Tasks;
using ManualDi.Async;

namespace TestNs
{
    public class Dep { }

    public interface ILifecycle
    {
        void Inject(Dep dep);
        void Initialize();
        Task InitializeAsync(CancellationToken ct);
    }

    [ManualDi]
    [ManualDiInjectable]
    public class InterfaceImpl : ILifecycle
    {
        public void Inject(Dep dep) { }
        public void Initialize() { }
        public Task InitializeAsync(CancellationToken ct) => Task.CompletedTask;
    }

    [ManualDi]
    [ManualDiInjectable]
    public class BaseNonVirtual
    {
        public void Inject(Dep dep) { }
        public void Initialize() { }
        public Task InitializeAsync(CancellationToken ct) => Task.CompletedTask;
    }

    [ManualDi]
    [ManualDiInjectable]
    public class DerivedHidingWithNew : BaseNonVirtual
    {
        public new void Inject(Dep dep) { }
        public new void Initialize() { }
        public new Task InitializeAsync(CancellationToken ct) => Task.CompletedTask;
    }

    [ManualDi]
    [ManualDiInjectable]
    public class ProtectedVirtualOnly
    {
        protected virtual void Inject(Dep dep) { }
        protected virtual void Initialize() { }
        protected virtual Task InitializeAsync(CancellationToken ct) => Task.CompletedTask;
    }

    [ManualDiInjectable]
    public class InjectableWithVirtualInitialize
    {
        public void Inject(Dep dep) { }
        public virtual void Initialize() { }
        public virtual Task InitializeAsync(CancellationToken ct) => Task.CompletedTask;
    }
}
";
            var (diCode, diDiag) = GeneratorTestHelper.Generate(code);
            Assert.That(diDiag, Is.Empty);
            var ifaceDi = diCode.Single(x => x.Contains("class ManualDi_TestNs_InterfaceImpl_Extensions"));
            Assert.That(ifaceDi, Does.Contain(".Inject("));
            Assert.That(ifaceDi, Does.Contain(".Initialize("));
            Assert.That(ifaceDi, Does.Contain(".InitializeAsync("));

            var (injCode, injDiag) = GeneratorTestHelper.GenerateInjectable(code);
            Assert.That(injDiag, Is.Empty);
            var ifaceInj = injCode.Single(x => x.Contains("class ManualDi_TestNs_InterfaceImpl_Injector"));
            Assert.That(ifaceInj, Does.Contain("target.Inject("));
        }
    }
}
