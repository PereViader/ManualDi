using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using ManualDi.Async.Generators;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using NUnit.Framework;

namespace ManualDi.Async.Tests;

// --- C# 11 file-local types (compiled by .NET SDK Roslyn with ManualDi.Async.Generators attached as Analyzer) ---

[ManualDi]
[ManualDiInjectable]
file class FileLocalService
{
    public FileLocalService(object dep) { }
    public void Inject(object dep) { }
    public void Initialize() { }
    public Task InitializeAsync(CancellationToken ct) => Task.CompletedTask;
}

file partial class FileLocalPartialService
{
}

[ManualDi]
[ManualDiInjectable]
partial class FileLocalPartialService
{
    public void Inject(object dep) { }
    public void Initialize() { }
}

file class FileLocalOuter
{
    [ManualDi]
    [ManualDiInjectable]
    public class PublicNestedInFileOuter
    {
        public void Inject(object dep) { }
    }

    public class PublicMiddleInFileOuter
    {
        [ManualDi]
        [ManualDiInjectable]
        public class PublicLeafInFileOuter
        {
            public void Inject(object dep) { }
        }
    }
}

file struct FileLocalOuterStruct
{
    [ManualDi]
    [ManualDiInjectable]
    public class PublicNestedInFileStruct
    {
        public void Inject(object dep) { }
    }
}

file record FileLocalOuterRecord
{
    [ManualDi]
    [ManualDiInjectable]
    public class PublicNestedInFileRecord
    {
        public void Inject(object dep) { }
    }
}

[TestFixture]
public class TestAccessibilityAndFileLocal
{
    // --- Runtime test types ---

    public class Dep { }
    public class Dep2 { }

    public class ProtectedInternalContainer
    {
        [ManualDi]
        [ManualDiInjectable]
        protected internal class ProtectedInternalNested
        {
            public Dep CtorDep { get; }
            public Dep? InjectedDep { get; private set; }
            public bool Initialized { get; private set; }
            public bool InitializedAsync { get; private set; }

            protected internal ProtectedInternalNested(Dep ctorDep)
            {
                CtorDep = ctorDep;
            }

            protected internal void Inject(Dep dep)
            {
                InjectedDep = dep;
            }

            protected internal void Initialize()
            {
                Initialized = true;
            }

            protected internal Task InitializeAsync(CancellationToken ct)
            {
                InitializedAsync = true;
                return Task.CompletedTask;
            }
        }

        protected internal class ProtectedInternalMiddle
        {
            [ManualDi]
            [ManualDiInjectable]
            public class PublicInnerInProtectedInternalMiddle
            {
                public Dep CtorDep { get; }
                public Dep? InjectedDep { get; private set; }

                public PublicInnerInProtectedInternalMiddle(Dep ctorDep)
                {
                    CtorDep = ctorDep;
                }

                protected internal void Inject(Dep dep)
                {
                    InjectedDep = dep;
                }
            }
        }

        [ManualDi]
        [ManualDiInjectable]
        protected internal class ProtectedInternalBase
        {
            public List<string> Calls { get; } = new();

            protected internal void Inject(Dep dep)
            {
                Calls.Add("BaseInject");
            }

            protected internal void Initialize()
            {
                Calls.Add("BaseInit");
            }

            protected internal Task InitializeAsync(CancellationToken ct)
            {
                Calls.Add("BaseInitAsync");
                return Task.CompletedTask;
            }
        }

        [ManualDi]
        [ManualDiInjectable]
        protected internal class ProtectedInternalDerived : ProtectedInternalBase
        {
            protected internal ProtectedInternalDerived() { }

            protected internal void Inject(Dep2 dep2)
            {
                Calls.Add("DerivedInject");
            }
        }
    }

    internal class InternalOuterWithPrivateMiddle
    {
        private class PrivateMiddle
        {
            [ManualDi]
            [ManualDiInjectable]
            public class PublicInner
            {
                public void Inject(Dep dep) { }
            }
        }
    }

    // --- Runtime tests ---

    [Test]
    public void FileLocalClasses_AreSkippedByGeneratorsAndNotRegisteredForInjection()
    {
        // Compilation of this test assembly with the analyzer attached verifies no CS0246 is produced.
        Assert.That(ManualDiInjector.CanInject(typeof(FileLocalService)), Is.False);
        Assert.That(ManualDiInjector.CanInject(typeof(FileLocalPartialService)), Is.False);
        Assert.That(ManualDiInjector.CanInject(typeof(FileLocalOuter.PublicNestedInFileOuter)), Is.False);
        Assert.That(ManualDiInjector.CanInject(typeof(FileLocalOuter.PublicMiddleInFileOuter.PublicLeafInFileOuter)), Is.False);
        Assert.That(ManualDiInjector.CanInject(typeof(FileLocalOuterStruct.PublicNestedInFileStruct)), Is.False);
        Assert.That(ManualDiInjector.CanInject(typeof(FileLocalOuterRecord.PublicNestedInFileRecord)), Is.False);
    }

    [Test]
    public async Task Runtime_ProtectedInternalNestedTypeAndMembers_WorkWithManualDi()
    {
        await using var container = await new DiContainerBindings()
            .Install(b =>
            {
                b.Bind<Dep>().FromInstance(new Dep());
                b.Bind<ProtectedInternalContainer.ProtectedInternalNested>().Default().FromConstructor();
            })
            .Build(CancellationToken.None);

        var instance = container.Resolve<ProtectedInternalContainer.ProtectedInternalNested>();
        Assert.That(instance.CtorDep, Is.Not.Null);
        Assert.That(instance.InjectedDep, Is.Not.Null);
        Assert.That(instance.Initialized, Is.True);
        Assert.That(instance.InitializedAsync, Is.True);
    }

    [Test]
    public async Task Runtime_PublicInnerInProtectedInternalMiddle_WorksWithManualDiAndInjectable()
    {
        await using var container = await new DiContainerBindings()
            .Install(b =>
            {
                b.Bind<Dep>().FromInstance(new Dep());
                b.Bind<ProtectedInternalContainer.ProtectedInternalMiddle.PublicInnerInProtectedInternalMiddle>()
                    .Default()
                    .FromConstructor();
            })
            .Build(CancellationToken.None);

        var resolved = container.Resolve<ProtectedInternalContainer.ProtectedInternalMiddle.PublicInnerInProtectedInternalMiddle>();
        Assert.That(resolved.CtorDep, Is.Not.Null);
        Assert.That(resolved.InjectedDep, Is.Not.Null);

        var manualTarget = new ProtectedInternalContainer.ProtectedInternalMiddle.PublicInnerInProtectedInternalMiddle(new Dep());
        Assert.That(ManualDiInjector.CanInject(manualTarget), Is.True);
        ManualDiInjector.Inject(manualTarget, container);
        Assert.That(manualTarget.InjectedDep, Is.Not.Null);
    }

    [Test]
    public async Task Runtime_ProtectedInternalBaseAndDerived_WorkWithManualDiAndInjectable()
    {
        await using var container = await new DiContainerBindings()
            .Install(b =>
            {
                b.Bind<Dep>().FromInstance(new Dep());
                b.Bind<Dep2>().FromInstance(new Dep2());
                b.Bind<ProtectedInternalContainer.ProtectedInternalDerived>().Default().FromConstructor();
            })
            .Build(CancellationToken.None);

        var resolved = container.Resolve<ProtectedInternalContainer.ProtectedInternalDerived>();
        Assert.That(resolved.Calls, Is.EqualTo(new[] { "BaseInject", "DerivedInject", "BaseInit", "BaseInitAsync" }));

        var manualTarget = new ProtectedInternalContainer.ProtectedInternalDerived();
        Assert.That(ManualDiInjector.CanInject(manualTarget), Is.True);
        ManualDiInjector.Inject(manualTarget, container);
        Assert.That(manualTarget.Calls, Is.EqualTo(new[] { "BaseInject", "DerivedInject" }));
    }

    // --- Generator tests ---

    [Test]
    public void ThreeLevelNesting_InaccessibleMiddle_IsSkippedWithNoDiagnostics()
    {
        const string code = """
            using ManualDi.Async;

            namespace TestNs
            {
                public class Dep { }

                internal class InternalOuter
                {
                    private class PrivateMiddle
                    {
                        [ManualDi]
                        [ManualDiInjectable]
                        public class PublicInner
                        {
                            public PublicInner(Dep dep) { }
                            public void Inject(Dep dep) { }
                        }
                    }

                    protected class ProtectedMiddle
                    {
                        [ManualDi]
                        [ManualDiInjectable]
                        public class PublicInner
                        {
                            public void Inject(Dep dep) { }
                        }
                    }

                    private protected class PrivateProtectedMiddle
                    {
                        [ManualDi]
                        [ManualDiInjectable]
                        public class PublicInner
                        {
                            public void Inject(Dep dep) { }
                        }
                    }
                }

                public class PublicOuter
                {
                    protected internal class ProtectedInternalMiddle
                    {
                        private class PrivateDeep
                        {
                            [ManualDi]
                            [ManualDiInjectable]
                            public class PublicLeaf
                            {
                                public void Inject(Dep dep) { }
                            }
                        }
                    }

                    internal class InternalMiddle
                    {
                        private class PrivateDeep
                        {
                            [ManualDi]
                            [ManualDiInjectable]
                            protected internal class ProtectedInternalLeaf
                            {
                                public void Inject(Dep dep) { }
                            }
                        }
                    }
                }
            }
            """;

        var (diCode, diDiagnostics) = GeneratorTestHelper.Generate(code);
        Assert.That(diDiagnostics, Is.Empty);
        Assert.That(diCode, Is.Empty);

        var (injCode, injDiagnostics) = GeneratorTestHelper.GenerateInjectable(code);
        Assert.That(injDiagnostics, Is.Empty);
        Assert.That(injCode, Is.Empty);
    }

    [Test]
    public void ProtectedInternal_NestedTypes_EmitInternalMethodsAndNoDiagnostics()
    {
        const string code = """
            using System.Threading;
            using System.Threading.Tasks;
            using ManualDi.Async;

            namespace TestNs
            {
                public class Dep { }

                public class PublicOuter
                {
                    [ManualDi]
                    [ManualDiInjectable]
                    protected internal class DirectProtectedInternal
                    {
                        protected internal DirectProtectedInternal(Dep dep) { }
                        protected internal void Inject(Dep dep) { }
                        protected internal void Initialize() { }
                        protected internal Task InitializeAsync(CancellationToken ct) => Task.CompletedTask;
                    }

                    protected internal class ProtectedInternalMiddle
                    {
                        [ManualDi]
                        [ManualDiInjectable]
                        public class PublicLeaf
                        {
                            public PublicLeaf(Dep dep) { }
                            public void Inject(Dep dep) { }
                        }
                    }
                }
            }
            """;

        var (diCode, diDiagnostics) = GeneratorTestHelper.Generate(code);
        Assert.That(diDiagnostics, Is.Empty);
        var diFiles = diCode.ToList();
        Assert.That(diFiles, Has.Count.EqualTo(2));

        var directFile = diFiles.Single(f => f.Contains("DirectProtectedInternal_Extensions"));
        Assert.That(directFile, Does.Contain("internal static global::ManualDi.Async.Binding<global::TestNs.PublicOuter.DirectProtectedInternal> FromConstructor"));
        Assert.That(directFile, Does.Contain("internal static global::ManualDi.Async.Binding<global::TestNs.PublicOuter.DirectProtectedInternal> Default("));
        Assert.That(directFile, Does.Contain("to.Inject("));
        Assert.That(directFile, Does.Contain(".Initialize()"));
        Assert.That(directFile, Does.Contain(".InitializeAsync(ct)"));

        var leafFile = diFiles.Single(f => f.Contains("PublicLeaf_Extensions"));
        Assert.That(leafFile, Does.Contain("internal static global::ManualDi.Async.Binding<global::TestNs.PublicOuter.ProtectedInternalMiddle.PublicLeaf> FromConstructor"));
        Assert.That(leafFile, Does.Contain("internal static global::ManualDi.Async.Binding<global::TestNs.PublicOuter.ProtectedInternalMiddle.PublicLeaf> Default("));

        var (injCode, injDiagnostics) = GeneratorTestHelper.GenerateInjectable(code);
        Assert.That(injDiagnostics, Is.Empty);
        var injFiles = injCode.ToList();
        Assert.That(injFiles, Has.Count.EqualTo(3)); // 2 injectors + 1 registration

        var directInj = injFiles.Single(f => f.Contains("public static class ManualDi_TestNs_PublicOuter_DirectProtectedInternal_Injector"));
        Assert.That(directInj, Does.Contain("internal static void Inject(global::TestNs.PublicOuter.DirectProtectedInternal target"));
        Assert.That(directInj, Does.Contain("target.Inject("));

        var leafInj = injFiles.Single(f => f.Contains("public static class ManualDi_TestNs_PublicOuter_ProtectedInternalMiddle_PublicLeaf_Injector"));
        Assert.That(leafInj, Does.Contain("internal static void Inject(global::TestNs.PublicOuter.ProtectedInternalMiddle.PublicLeaf target"));
    }

    [Test]
    public void ProtectedInternal_Members_PriorityAndNegativeCases()
    {
        const string code = """
            using System.Threading;
            using System.Threading.Tasks;
            using ManualDi.Async;

            namespace TestNs
            {
                public class DepPublic { }
                public class DepProtInt { }
                public class DepInternal { }

                [ManualDi]
                [ManualDiInjectable]
                public class PreferProtIntOverInternal
                {
                    internal PreferProtIntOverInternal(DepInternal d) { }
                    protected internal PreferProtIntOverInternal(DepProtInt d) { }

                    internal void Inject(DepInternal d) { }
                    protected internal void Inject(DepProtInt d) { }

                    protected internal void Initialize() { }
                    protected internal Task InitializeAsync(CancellationToken ct) => Task.CompletedTask;
                }

                [ManualDi]
                [ManualDiInjectable]
                public class PreferPublicOverProtInt
                {
                    protected internal PreferPublicOverProtInt(DepProtInt d) { }
                    public PreferPublicOverProtInt(DepPublic d) { }

                    protected internal void Inject(DepProtInt d) { }
                    public void Inject(DepPublic d) { }
                }

                [ManualDi]
                [ManualDiInjectable]
                public class ProtectedAndPrivateProtectedMembersSkipped
                {
                    protected ProtectedAndPrivateProtectedMembersSkipped(DepProtInt d) { }
                    private protected ProtectedAndPrivateProtectedMembersSkipped(DepInternal d) { }

                    protected void Inject(DepProtInt d) { }
                    private protected void Initialize() { }
                    protected Task InitializeAsync(CancellationToken ct) => Task.CompletedTask;
                }
            }
            """;

        var (diCode, diDiagnostics) = GeneratorTestHelper.Generate(code);
        Assert.That(diDiagnostics, Is.Empty);
        var diFiles = diCode.ToList();

        var protIntFile = diFiles.Single(f => f.Contains("PreferProtIntOverInternal_Extensions"));
        Assert.That(protIntFile, Does.Contain("new global::TestNs.PreferProtIntOverInternal(\r\n                    c.Resolve<global::TestNs.DepProtInt>())"));
        Assert.That(protIntFile, Does.Contain("to.Inject(\r\n                        c.Resolve<global::TestNs.DepProtInt>())"));
        Assert.That(protIntFile, Does.Contain(".Initialize()"));
        Assert.That(protIntFile, Does.Contain(".InitializeAsync(ct)"));

        var publicFile = diFiles.Single(f => f.Contains("PreferPublicOverProtInt_Extensions"));
        Assert.That(publicFile, Does.Contain("new global::TestNs.PreferPublicOverProtInt(\r\n                    c.Resolve<global::TestNs.DepPublic>())"));
        Assert.That(publicFile, Does.Contain("to.Inject(\r\n                        c.Resolve<global::TestNs.DepPublic>())"));

        var skippedFile = diFiles.Single(f => f.Contains("ProtectedAndPrivateProtectedMembersSkipped_Extensions"));
        Assert.That(skippedFile, Does.Not.Contain("FromConstructor"));
        Assert.That(skippedFile, Does.Not.Contain(".Inject("));
        Assert.That(skippedFile, Does.Not.Contain(".Initialize("));
        Assert.That(skippedFile, Does.Not.Contain(".InitializeAsync("));

        var (injCode, injDiagnostics) = GeneratorTestHelper.GenerateInjectable(code);
        Assert.That(injDiagnostics, Is.Empty);
        var injFiles = injCode.ToList();

        var protIntInj = injFiles.Single(f => f.Contains("public static class ManualDi_TestNs_PreferProtIntOverInternal_Injector"));
        Assert.That(protIntInj, Does.Contain("container.Resolve<global::TestNs.DepProtInt>()"));

        var publicInj = injFiles.Single(f => f.Contains("public static class ManualDi_TestNs_PreferPublicOverProtInt_Injector"));
        Assert.That(publicInj, Does.Contain("container.Resolve<global::TestNs.DepPublic>()"));

        var skippedInj = injFiles.Single(f => f.Contains("public static class ManualDi_TestNs_ProtectedAndPrivateProtectedMembersSkipped_Injector"));
        Assert.That(skippedInj, Does.Not.Contain("target.Inject("));
    }

    [Test]
    public void ProtectedInternal_RequiredMembers_AreResolvedInFromConstructor()
    {
        const string code = """
            using ManualDi.Async;

            namespace TestNs
            {
                public class Dep { }

                [ManualDi]
                internal class InternalServiceWithProtectedInternalRequired
                {
                    protected internal required Dep Prop { get; init; }
                    public required Dep PropWithProtIntInit { get; protected internal init; }
                    protected internal required Dep Field;
                }

                public class Outer
                {
                    [ManualDi]
                    protected internal class ProtectedInternalServiceWithRequired
                    {
                        public required Dep Prop { get; init; }
                    }
                }
            }
            """;

        var (diCode, diDiagnostics) = GeneratorTestHelper.Generate(code, LanguageVersion.Preview);
        Assert.That(diDiagnostics, Is.Empty);

        var files = diCode.ToList();
        Assert.That(files, Has.Count.EqualTo(2));

        var internalFile = files.Single(f => f.Contains("InternalServiceWithProtectedInternalRequired_Extensions"));
        Assert.That(internalFile, Does.Contain("FromConstructor"));
        Assert.That(internalFile, Does.Contain("Prop = c.Resolve<global::TestNs.Dep>()"));
        Assert.That(internalFile, Does.Contain("PropWithProtIntInit = c.Resolve<global::TestNs.Dep>()"));
        Assert.That(internalFile, Does.Contain("Field = c.Resolve<global::TestNs.Dep>()"));

        var protIntFile = files.Single(f => f.Contains("ProtectedInternalServiceWithRequired_Extensions"));
        Assert.That(protIntFile, Does.Contain("internal static global::ManualDi.Async.Binding<global::TestNs.Outer.ProtectedInternalServiceWithRequired> FromConstructor"));
        Assert.That(protIntFile, Does.Contain("Prop = c.Resolve<global::TestNs.Dep>()"));
    }

    [Test]
    public void GetAccessibilityString_ProtectedOrInternal_ReturnsInternal()
    {
        Assert.That(GeneratorHelpers.GetAccessibilityString(Accessibility.ProtectedOrInternal), Is.EqualTo("internal"));
        Assert.That(GeneratorHelpers.GetAccessibilityString(Accessibility.Internal), Is.EqualTo("internal"));
        Assert.That(GeneratorHelpers.GetAccessibilityString(Accessibility.Public), Is.EqualTo("public"));
    }
}
