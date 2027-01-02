using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using NUnit.Framework;

namespace ManualDi.Async.Tests;

[TestFixture]
public partial class TestRecordTypes
{
    public struct PrimaryKey { }
    public interface IDep { }

    public class DepA : IDep { }
    public class DepB : IDep { }
    public class OptionalDep { }

    [ManualDi]
    public record PositionalRecord(
        DepA Dep,
        [Keyed(typeof(PrimaryKey))] IDep KeyedDep,
        OptionalDep? NullableDep,
        IReadOnlyList<IDep> AllDeps,
        IDiContainer Container,
        CancellationToken CancellationToken);

    [ManualDi]
    public record class ExplicitRecordClass(DepA Dep);

    [ManualDi]
    public record ImplicitParamlessRecord
    {
        public DepA? InjectedDep { get; private set; }
        public bool Initialized { get; private set; }

        public void Inject(DepA dep) => InjectedDep = dep;
        public Task InitializeAsync(CancellationToken ct)
        {
            Initialized = true;
            return Task.CompletedTask;
        }
    }

    [ManualDi]
    public record ExplicitCtorRecord
    {
        public DepA Dep { get; }

        public ExplicitCtorRecord(DepA dep)
        {
            Dep = dep;
        }
    }

    [ManualDi]
    public record RequiredMembersRecord
    {
        public required DepA Prop { get; init; }
        [Keyed(typeof(PrimaryKey))]
        public required IDep KeyedProp { get; init; }
        public required DepB Field;
        public required OptionalDep? NullableProp { get; init; }
    }

    [ManualDi]
    public record SetsRequiredMembersRecord
    {
        public required DepA Prop { get; init; }

        [SetsRequiredMembers]
        public SetsRequiredMembersRecord()
        {
            Prop = new DepA();
        }
    }

    [ManualDi]
    public sealed record SealedRecord(DepA Dep);

    [ManualDi]
    public abstract record AbstractBaseRecord
    {
        public List<string> Calls { get; } = new();
        public DepA? BaseDep { get; private set; }

        public void Inject(DepA dep)
        {
            BaseDep = dep;
            Calls.Add("Base.Inject");
        }

        public void Initialize()
        {
            Calls.Add("Base.Initialize");
        }

        public Task InitializeAsync(CancellationToken ct)
        {
            Calls.Add("Base.InitializeAsync");
            return Task.CompletedTask;
        }
    }

    [ManualDi]
    public record DerivedRecord : AbstractBaseRecord
    {
        public DepB? DerivedDep { get; private set; }

        public void Inject(DepB dep)
        {
            DerivedDep = dep;
            Calls.Add("Derived.Inject");
        }

        public new void Initialize()
        {
            Calls.Add("Derived.Initialize");
        }

        public new Task InitializeAsync(CancellationToken ct)
        {
            Calls.Add("Derived.InitializeAsync");
            return Task.CompletedTask;
        }
    }

    public record UnattributedBaseRecord
    {
        [Keyed(typeof(PrimaryKey))]
        public required IDep BaseKeyed { get; init; }
    }

    [ManualDi]
    public record DerivedFromUnattributedBaseRecord : UnattributedBaseRecord
    {
        public required DepA DerivedProp { get; init; }
    }

    [ManualDi]
    public partial record PartialRecord(DepA Dep);

    public partial record PartialRecord
    {
        public DepB? Extra { get; private set; }

        public void Inject(DepB extra) => Extra = extra;
    }

    [ManualDi]
    public record GenericRecord<T>(T Value) where T : class;

    [ManualDi]
    public record DisposableBaseRecord : IDisposable
    {
        public bool Disposed { get; private set; }

        public void Dispose()
        {
            Disposed = true;
        }
    }

    [ManualDi]
    public record DerivedDisposableRecord : DisposableBaseRecord;

    [ManualDi]
    public record AsyncDisposableRecord : IAsyncDisposable
    {
        public bool DisposedAsync { get; private set; }

        public ValueTask DisposeAsync()
        {
            DisposedAsync = true;
            return ValueTask.CompletedTask;
        }
    }

    [ManualDiInjectable]
    public record InjectableBaseRecord
    {
        public List<string> Calls { get; } = new();
        public DepA? BaseDep { get; private set; }

        public void Inject(DepA dep)
        {
            BaseDep = dep;
            Calls.Add("Base.Inject");
        }
    }

    [ManualDiInjectable]
    public record InjectableDerivedRecord : InjectableBaseRecord
    {
        public DepB? DerivedDep { get; private set; }

        public void Inject(DepB dep)
        {
            DerivedDep = dep;
            Calls.Add("Derived.Inject");
        }
    }

    public class OuterContainer
    {
        [ManualDi]
        public record NestedRecord(DepA Dep);
    }

    [Test]
    public void Generator_PositionalRecordUnderCSharp9_GeneratesValidCode()
    {
        const string code = """
            using ManualDi.Async;

            namespace System.Runtime.CompilerServices
            {
                internal static class IsExternalInit { }
            }

            namespace TestNs
            {
                public class Dep { }

                [ManualDi]
                public record PositionalCSharp9Record(Dep Dep);

                [ManualDiInjectable]
                public record InjectableCSharp9Record(Dep Dep)
                {
                    public Dep? Injected { get; private set; }
                    public void Inject(Dep dep) => Injected = dep;
                }
            }
            """;

        var (diCode, diDiag) = GeneratorTestHelper.Generate(code, LanguageVersion.CSharp9);
        Assert.That(diDiag.Where(d => d.Severity == DiagnosticSeverity.Error), Is.Empty);
        Assert.That(diCode.ToList(), Has.Count.EqualTo(1));
        Assert.That(diCode.Single(), Does.Contain("FromConstructor"));

        var (injCode, injDiag) = GeneratorTestHelper.GenerateInjectable(code, LanguageVersion.CSharp9);
        Assert.That(injDiag.Where(d => d.Severity == DiagnosticSeverity.Error), Is.Empty);
        Assert.That(injCode.ToList(), Has.Count.EqualTo(2));
        Assert.That(injCode, Has.Some.Contains("InjectableCSharp9Record"));
    }

    [Test]
    public void Generator_ExplicitRecordClassAndPartialRecord_GeneratesExpectedExtensions()
    {
        const string code = """
            using System.Collections.Generic;
            using System.Threading;
            using ManualDi.Async;

            namespace TestNs
            {
                public struct KeyA { }
                public class Dep { }

                [ManualDi]
                public record class ExplicitRecord(
                    Dep Dep,
                    [Keyed(typeof(KeyA))] Dep KeyedDep,
                    Dep? NullableDep,
                    IReadOnlyList<Dep> AllDeps,
                    IDiContainer Container,
                    CancellationToken CancellationToken);

                [ManualDi]
                public partial record SplitPartialRecord(Dep Dep);

                public partial record SplitPartialRecord
                {
                    public Dep? Extra { get; private set; }
                    public void Inject(Dep extra) => Extra = extra;
                }
            }
            """;

        var (diCode, diDiag) = GeneratorTestHelper.Generate(code, LanguageVersion.Preview);
        Assert.That(diDiag.Where(d => d.Severity == DiagnosticSeverity.Error), Is.Empty);
        var generated = diCode.ToList();
        Assert.That(generated, Has.Count.EqualTo(2));
        Assert.That(generated, Has.Some.Contains("ExplicitRecord"));
        Assert.That(generated, Has.Some.Contains("ResolveKeyed<global::TestNs.Dep, global::TestNs.KeyA>()"));
        Assert.That(generated, Has.Some.Contains("SplitPartialRecord"));
    }

    [Test]
    public void Generator_PartialInjectableRecord_GeneratesInjectorOnce()
    {
        const string code = """
            using ManualDi.Async;

            namespace TestNs
            {
                public class Dep { }

                [ManualDiInjectable]
                public partial record SplitInjectableRecord(Dep Dep);

                public partial record SplitInjectableRecord
                {
                    public Dep? Extra { get; private set; }
                    public void Inject(Dep extra) => Extra = extra;
                }
            }
            """;

        var (injCode, injDiag) = GeneratorTestHelper.GenerateInjectable(code, LanguageVersion.Preview);
        Assert.That(injDiag.Where(d => d.Severity == DiagnosticSeverity.Error), Is.Empty);
        var generated = injCode.ToList();
        Assert.That(generated, Has.Count.EqualTo(2));
        Assert.That(generated, Has.Some.Contains("SplitInjectableRecord_Injector"));
    }

    [Test]
    public void Generator_RecordStructWithAttributes_EmitsNoCode()
    {
        const string code = """
            using ManualDi.Async;

            namespace TestNs
            {
                public class Dep { }

                [ManualDi]
                public record struct AttributedDiRecordStruct(Dep Dep);

                [ManualDiInjectable]
                public record struct AttributedInjectableRecordStruct(Dep Dep)
                {
                    public void Inject(Dep dep) { }
                }
            }
            """;

        var (diCode, diDiag) = GeneratorTestHelper.Generate(code, LanguageVersion.Preview);
        Assert.That(diCode, Is.Empty);
        Assert.That(diDiag.Any(d => d.Id == "CS0592"), Is.True);

        var (injCode, injDiag) = GeneratorTestHelper.GenerateInjectable(code, LanguageVersion.Preview);
        Assert.That(injCode, Is.Empty);
        Assert.That(injDiag.Any(d => d.Id == "CS0592"), Is.True);
    }

    [Test]
    public async Task Runtime_PositionalAndExplicitRecords_ResolveCorrectly()
    {
        await using var container = await new DiContainerBindings()
            .Install(b =>
            {
                b.Bind<DepA>().FromInstance(new DepA());
                b.Bind<DepB>().FromInstance(new DepB());
                b.BindKeyed<IDep, DepA, PrimaryKey>().FromInstance(new DepA());
                b.Bind<IDep, DepA>().FromInstance(new DepA());
                b.Bind<IDep, DepB>().FromInstance(new DepB());
                b.Bind<PositionalRecord>().Default().FromConstructor();
                b.Bind<ExplicitRecordClass>().Default().FromConstructor();
                b.Bind<SealedRecord>().Default().FromConstructor();
                b.Bind<PartialRecord>().Default().FromConstructor();
                b.Bind<OuterContainer.NestedRecord>().Default().FromConstructor();
                b.Bind<GenericRecord<DepA>>().Default().FromConstructor();
            })
            .Build(CancellationToken.None);

        var positional = container.Resolve<PositionalRecord>();
        Assert.That(positional.Dep, Is.Not.Null);
        Assert.That(positional.KeyedDep, Is.TypeOf<DepA>());
        Assert.That(positional.NullableDep, Is.Null);
        Assert.That(positional.AllDeps, Has.Count.EqualTo(2));
        Assert.That(positional.Container, Is.SameAs(container));
        Assert.That(positional.CancellationToken, Is.EqualTo(container.CancellationToken));

        Assert.That(container.Resolve<ExplicitRecordClass>().Dep, Is.Not.Null);
        Assert.That(container.Resolve<SealedRecord>().Dep, Is.Not.Null);

        var partial = container.Resolve<PartialRecord>();
        Assert.That(partial.Dep, Is.Not.Null);
        Assert.That(partial.Extra, Is.Not.Null);

        Assert.That(container.Resolve<OuterContainer.NestedRecord>().Dep, Is.Not.Null);
        Assert.That(container.Resolve<GenericRecord<DepA>>().Value, Is.Not.Null);
    }

    [Test]
    public async Task Runtime_NonPositionalAndRequiredMemberRecords_ResolveCorrectly()
    {
        await using var container = await new DiContainerBindings()
            .Install(b =>
            {
                b.Bind<DepA>().FromInstance(new DepA());
                b.Bind<DepB>().FromInstance(new DepB());
                b.BindKeyed<IDep, DepA, PrimaryKey>().FromInstance(new DepA());
                b.Bind<ImplicitParamlessRecord>().Default().FromConstructor();
                b.Bind<ExplicitCtorRecord>().Default().FromConstructor();
                b.Bind<RequiredMembersRecord>().Default().FromConstructor();
                b.Bind<SetsRequiredMembersRecord>().Default().FromConstructor();
                b.Bind<DerivedFromUnattributedBaseRecord>().Default().FromConstructor();
            })
            .Build(CancellationToken.None);

        var implicitRec = container.Resolve<ImplicitParamlessRecord>();
        Assert.That(implicitRec.InjectedDep, Is.Not.Null);
        Assert.That(implicitRec.Initialized, Is.True);

        Assert.That(container.Resolve<ExplicitCtorRecord>().Dep, Is.Not.Null);

        var requiredRec = container.Resolve<RequiredMembersRecord>();
        Assert.That(requiredRec.Prop, Is.Not.Null);
        Assert.That(requiredRec.KeyedProp, Is.TypeOf<DepA>());
        Assert.That(requiredRec.Field, Is.Not.Null);
        Assert.That(requiredRec.NullableProp, Is.Null);

        var setsRequired = container.Resolve<SetsRequiredMembersRecord>();
        Assert.That(setsRequired.Prop, Is.Not.Null);

        var derivedBase = container.Resolve<DerivedFromUnattributedBaseRecord>();
        Assert.That(derivedBase.BaseKeyed, Is.TypeOf<DepA>());
        Assert.That(derivedBase.DerivedProp, Is.Not.Null);
    }

    [Test]
    public async Task Runtime_InheritedRecordLifecycleAndDisposable_WorkAsExpected()
    {
        DerivedRecord derived;
        DerivedDisposableRecord disposedRecord;
        AsyncDisposableRecord asyncDisposedRecord;
        DerivedDisposableRecord skippedRecord;
        AsyncDisposableRecord skippedAsyncRecord;

        await using (var container = await new DiContainerBindings()
            .Install(b =>
            {
                b.Bind<DepA>().FromInstance(new DepA());
                b.Bind<DepB>().FromInstance(new DepB());
                b.Bind<DerivedRecord>().Default().FromConstructor();
                b.Bind<DerivedDisposableRecord>().Default().FromConstructor();
                b.Bind<AsyncDisposableRecord>().Default().FromConstructor();
            })
            .Build(CancellationToken.None))
        {
            derived = container.Resolve<DerivedRecord>();
            disposedRecord = container.Resolve<DerivedDisposableRecord>();
            asyncDisposedRecord = container.Resolve<AsyncDisposableRecord>();
        }

        Assert.That(derived.BaseDep, Is.Not.Null);
        Assert.That(derived.DerivedDep, Is.Not.Null);
        Assert.That(derived.Calls, Is.EqualTo(new[]
        {
            "Base.Inject",
            "Derived.Inject",
            "Base.Initialize",
            "Base.InitializeAsync",
            "Derived.Initialize",
            "Derived.InitializeAsync"
        }));
        Assert.That(disposedRecord.Disposed, Is.True);
        Assert.That(asyncDisposedRecord.DisposedAsync, Is.True);

        await using (var container = await new DiContainerBindings()
            .Install(b =>
            {
                b.Bind<DerivedDisposableRecord>().Default().FromConstructor().SkipDisposable();
                b.Bind<AsyncDisposableRecord>().Default().FromConstructor().SkipDisposable();
            })
            .Build(CancellationToken.None))
        {
            skippedRecord = container.Resolve<DerivedDisposableRecord>();
            skippedAsyncRecord = container.Resolve<AsyncDisposableRecord>();
        }

        Assert.That(skippedRecord.Disposed, Is.False);
        Assert.That(skippedAsyncRecord.DisposedAsync, Is.False);
    }

    [Test]
    public async Task Runtime_InjectableRecords_InjectViaManualDiInjector()
    {
        await using var container = await new DiContainerBindings()
            .Install(b =>
            {
                b.Bind<DepA>().FromInstance(new DepA());
                b.Bind<DepB>().FromInstance(new DepB());
            })
            .Build(CancellationToken.None);

        var baseTarget = new InjectableBaseRecord();
        Assert.That(ManualDiInjector.CanInject(baseTarget), Is.True);
        ManualDiInjector.Inject(baseTarget, container);
        Assert.That(baseTarget.BaseDep, Is.Not.Null);
        Assert.That(baseTarget.Calls, Is.EqualTo(new[] { "Base.Inject" }));

        var derivedTarget = new InjectableDerivedRecord();
        Assert.That(ManualDiInjector.CanInject(derivedTarget), Is.True);
        ManualDiInjector.Inject(derivedTarget, container);
        Assert.That(derivedTarget.BaseDep, Is.Not.Null);
        Assert.That(derivedTarget.DerivedDep, Is.Not.Null);
        Assert.That(derivedTarget.Calls, Is.EqualTo(new[] { "Base.Inject", "Derived.Inject" }));
    }
}
