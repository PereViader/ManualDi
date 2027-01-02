[![Test and publish](https://github.com/PereViader/ManualDi/actions/workflows/TestAndPublish.yml/badge.svg)](https://github.com/PereViader/ManualDi/actions/workflows/TestAndPublish.yml) [![Unity version 6000.0](https://img.shields.io/badge/Unity-6000.0-57b9d3.svg?style=flat&logo=unity)](https://github.com/PereViader/ManualDi#unity3d) [![OpenUPM ManualDi.Sync](https://img.shields.io/npm/v/com.pereviader.manualdi.sync.unity3d?label=openupm%20sync&registry_uri=https://package.openupm.com)](https://openupm.com/packages/com.pereviader.manualdi.sync.unity3d/) [![OpenUPM ManualDi.Async](https://img.shields.io/npm/v/com.pereviader.manualdi.async.unity3d?label=openupm%20async&registry_uri=https://package.openupm.com)](https://openupm.com/packages/com.pereviader.manualdi.async.unity3d/) [![NuGet ManualDi.Sync](https://img.shields.io/nuget/v/ManualDi.Sync?label=nuget%20sync)](https://www.nuget.org/packages/ManualDi.Sync) [![NuGet ManualDi.Async](https://img.shields.io/nuget/v/ManualDi.Async?label=nuget%20async)](https://www.nuget.org/packages/ManualDi.Async) [![Release](https://img.shields.io/github/release/PereViader/ManualDi.svg?label=github%20release)](https://github.com/PereViader/ManualDi/releases/latest)

Welcome to ManualDi – a fast and extensible C# dependency injection library
- Unified API to create, inject, initialize and startup the application.
- Focuses on reducing boilerplate
- Synchronous and asynchronous library variants.
- Supercharge the container with tailored extensions for your application.
- Source generation, no reflection - Faster and more memory efficient than most other dependency injection containers.
- Seamless Unity3D game engine integration.

# Benchmark and Comparison

BenchmarkDotNet [benchmarks](https://github.com/PereViader/ManualDi/blob/main/Benchmark/Runtime/Project/Benchmark.cs) between Microsoft and ManualDi

```
| Method         |   Mean [ns] | Error [ns] | StdDev [ns] |   Gen0 |   Gen1 | Allocated [KB] |
|----------------|------------:|-----------:|------------:|-------:|-------:|---------------:|
| NoContainer    |    192.4 ns |    3.73 ns |     4.72 ns | 0.0477 | 0.0000 |        2.34 KB |
| ManualDi.Sync  |  3,046.6 ns |   58.75 ns |    86.12 ns | 0.4272 | 0.0267 |       20.93 KB |
| ManualDi.Async |  4,510.3 ns |   89.71 ns |   116.64 ns | 0.4578 | 0.0229 |       22.56 KB |
| MicrosoftDi    | 35,804.9 ns |  707.92 ns |   895.29 ns | 2.4414 | 0.6714 |      121.87 KB |
```

Unity3d [Sync](https://github.com/PereViader/ManualDi/blob/main/ManualDi.Sync.Unity3d/Assets/ManualDi.Sync.Unity3d/Tests/Benchmark.cs) and [Async](https://github.com/PereViader/ManualDi/blob/main/ManualDi.Async.Unity3d/Assets/ManualDi.Async.Unity3d/Tests/Benchmark.cs) benchmarks between [Zenject](https://github.com/modesttree/Zenject), [VContainer](https://github.com/hadashiA/VContainer), [Reflex](https://github.com/gustavopsantos/Reflex) and ManualDi


![Unity3d-Container-Benchmark](https://raw.githubusercontent.com/PereViader/ManualDi/main/Benchmark/Runtime/chart.svg)
- Zenject performance measured with Reflection Baking enabled
- VContainer performance measured with source generation enabled
- Performance measured on a windows standalone build

|                                 |ManualDi.Sync|ManualDi.Async|Reflex|VContainer|Zenject|
|---------------------------------|:-------------------------:|:--------------:|:--------------------:|:-------------------------------:|:-------------------------------:|
| Lifetimes                       |Single *(1)|Single *(1)|Single<br/>Transient|Single<br/>Transient<br/>Scoped|Single<br/>Transient<br/>Scoped|
| Runtime (lower is better)       |0.08|0.11|0.13|0.35|1|
| Memory (lower is better)        |0.12|0.13|0.21|0.53|1|
| Object Injection                |✅|✅|✅|✅|✅|
| Scopes                          |✅|✅|✅|✅|✅|
| Resolution During Installation  |✅|✅|✅|❌|❌|
| Object Initialization           |✅|✅|❌|❌|❌|
| Object Lifecycle Hooks          |✅|✅|❌|❌|❌|
| Startup Hooks                   |✅|✅|❌|❌|❌|
| Lazy                            |❌ *(2)|❌ *(2)|✅|❌|✅|
| Avoids Reflection               |✅|✅|❌ *(3)|❌ *(3)|❌ *(3)|

*This table is still WIP, please open a discussion if you have any suggestion.

- (1) ManualDi only works with Single scope.
  - Transient can be achieved by setting up a factory class. The factory class can be used to create the instance at runtime.
  - Scoped can be achieved by setting up the binding on the child container. That child container is effectively another scope.

- (2) ManualDi does not support lazy binding. All bound instances will get created and injected.
  - Lazy bindings are usually a source of bugs and confusion.

- (3) Reflex, VContainer, Zenject don't avoid reflection by default:
  - They do work on IL2CPP (some have some caveats).
  - Reflex only uses reflection on a few places.
  - VContainer has an optional Source Generator that can replace the reflection based execution.

# Installation

- Plain C#: Install it using nuget (netstandard2.1) 
  - Sync: https://www.nuget.org/packages/ManualDi.Sync/
  - Async: https://www.nuget.org/packages/ManualDi.Async/

- Unity3d [6000.0](https://github.com/PereViader/ManualDi/issues/25) or later 
    - (Recommended) OpenUPM [(instructions)](https://openupm.com/docs/getting-started.html)
        - Sync: https://openupm.com/packages/com.pereviader.manualdi.sync.unity3d/
        - Async: https://openupm.com/packages/com.pereviader.manualdi.async.unity3d/
    - From a tarball [(instructions)](https://docs.unity3d.com/6000.0/Documentation/Manual/upm-ui-tarball.html)
        - Download the `.tgz` package from [GitHub Releases](https://github.com/PereViader/ManualDi/releases/latest)

Note: \* [.Net Compact Framework](https://en.wikipedia.org/wiki/.NET_Compact_Framework) is [not compatible](https://learn.microsoft.com/en-us/dotnet/api/system.type.typehandle?view=net-8.0#system-type-typehandle) because of an [optimization](https://github.com/PereViader/ManualDi/commit/d7965d1b77b905084bb1fdf8fdad7c4f53f63fb5)

Note: Source generation will only happen in csproj that are linked both with the source generator and the library.
- In a regular C# project, this requires referencing the library on the csproj as a nuget package
- In a Unity3d project, this requires adding the library to the project through the Package Manager and then referencing ManualDi on each assembly definition where you want to use it

Note: Source generator will never run on 3rd party libraries and System classes because they won't reference the generator.

Note: Source generation is opt-in. You must decorate your classes with `[ManualDi]` attribute for the generator to process them. This ensures better performance and avoids generating code for unrelated classes.

# Container Lifecycle

- Binding Phase: Container binding configuration is defined 
- Building Phase: Binding configuration is used to create the object graph
- Startup Phase: Startup callbacks are run.
- Alive Phase: Container is returned to the user and it can be kept until it is no longer necessary. 
- Disposal Phase: The container and its resources are released.

In the section below we will add two examples to see an example of the lifecycle

- Creating the builder and installing the bindings is where the binding phase happens
- Within the execution of the `Build` method both the Building and Startup phase will happen
    - The container and object graph are created
    - Startup callbacks of the application are invoked
- Notice that the container variable is `using` or `await using` in order to ensure that the container is disposed of when it is no longer needed.

## ManualDi.Sync sample

```csharp
using IDiContainer diContainer = new DiContainerBindings()
    .Install(b => {
        // Setup the instances involved in the object graph
        // The order of instantiation, injection and subsequent initialization is the reverse of the dependency graph
        // A consistent and reliable order of execution prevents issues that happen when instances are used when not yet properly initialized
        b.Bind<SomeClass>().Default().FromConstructor();
        b.Bind<IOtherClass, OtherClass>().Default().FromConstructor();
        b.Bind<Startup>().Default().FromConstructor();

        // Instruct the container the Startup logic to run once all dependencies created and initialized.
        b.QueueStartup<Startup>(static startup => startup.Execute());
    })
    .Build();

public interface IOtherClass { }

[ManualDi]
public class OtherClass : IOtherClass, IDisposable
{
    // Runs first because the class does not depend on anything else
    public void Initialize() => Console.WriteLine("OtherClass.Initialize");

    // Runs last because the class does not depend on anything else
    public void Dispose() => Console.WriteLine("OtherClass.Dispose");
}

[ManualDi]
public class SomeClass(IOtherClass otherClass) : IDisposable
{
    // SomeClass.Initialize runs after OtherClass.Initialize
    public void Initialize() => Console.WriteLine("SomeClass.Initialize");

    // SomeClass.Dispose runs before OtherClass.Dispose
    public void Dispose() => Console.WriteLine("SomeClass.Dispose");
}

[ManualDi]
public class Startup(SomeClass someClass)
{
    private IOtherClass otherClass;

    //Inject runs after the constructor
    public void Inject(IOtherClass otherClass) => this.otherClass = otherClass;

    // Runs after OtherClass.Initialize and SomeClass.Initialize
    public void Execute() => Console.WriteLine("Startup.Execute");
}
```

Sample output

```
OtherClass.Initialize
SomeClass.Initialize
Startup.Execute
SomeClass.Dispose
OtherClass.Dispose
```

## ManualDi.Async sample

```csharp
await using IDiContainer diContainer = await new DiContainerBindings()
    .Install(b => {
        // Setup the instances involved in the object graph
        // The order of instantiation, injection and subsequent initialization is the reverse of the dependency graph
        // A consistent and reliable order of execution prevents issues that happen when instances are used when not yet properly initialized
        b.Bind<SomeClass>().Default().FromConstructor();
        b.Bind<IOtherClass, OtherClass>().Default().FromConstructor();
        b.Bind<Startup>().Default().FromConstructor();

        // Instruct the container the Startup logic to run once all dependencies created and initialized.
        b.QueueStartupAsync<Startup>(static (startup, ct) => startup.Execute(ct));
    })
    .Build(CancellationToken.None);

public interface IOtherClass { }

[ManualDi]
public class OtherClass : IOtherClass, IAsyncDisposable
{
    // Runs first because the class does not depend on anything else
    public Task InitializeAsync(CancellationToken ct)
    {
        Console.WriteLine("OtherClass.InitializeAsync");
        return Task.CompletedTask;
    }

    // Runs last because the class does not depend on anything else
    public ValueTask DisposeAsync()
    {
        Console.WriteLine("OtherClass.DisposeAsync");
        return default;
    }
}

[ManualDi]
public class SomeClass(IOtherClass otherClass) : IDisposable
{
    // SomeClass.Initialize runs after OtherClass.InitializeAsync
    public void Initialize() => Console.WriteLine("SomeClass.Initialize");

    // SomeClass.Dispose runs before OtherClass.DisposeAsync
    public void Dispose() => Console.WriteLine("SomeClass.Dispose");
}

[ManualDi]
public class Startup(SomeClass someClass)
{
    private IOtherClass otherClass;

    //Inject runs after the constructor
    public void Inject(IOtherClass otherClass) => this.otherClass = otherClass;

    // Runs after SomeClass.Initialize and OtherClass.InitializeAsync
    public Task Execute(CancellationToken ct)
    {
        Console.WriteLine("Startup.Execute");
        return Task.CompletedTask;
    }
}
```

Sample output

```
OtherClass.InitializeAsync
SomeClass.Initialize
Startup.Execute
SomeClass.Dispose
OtherClass.DisposeAsync
```

# Why use Dependency Injection

## General

- Fail Faster: The application can only start when the whole object graph is correct. Runtime failures on the object graph are much harder to implement into the codebase.

- Decouples Components: Classes do not create the objects they depend on. Instead, these dependencies are "injected" from an external source. This decoupling means that components are not tightly bound to specific implementations of their dependencies.

- Explicit Dependencies: With constructor/method injection, a class's dependencies are listed right in its signature. This makes the code self-documenting. You can immediately see what a class needs to function, making it far easier for new developers to understand the architecture and for you to reason about your own code.

- Enhances Flexibility: Because components are not tied to concrete classes but rather to abstractions, you can easily swap out implementations of a dependency without altering the dependent class. This easily lets you implement A/B tests and the implementation of a whole system without the consumers noticing as long as the interface contract is maintained.

- Encourages Reusable Components: By removing direct dependencies on other concrete classes, components become more self-contained and can be more easily reused across different parts of an application or even in different projects.

- Easier Refactoring: With loosely coupled components, refactoring or updating a part of the application is less likely to have a cascading effect on other parts of the codebase. Changes to a dependency's implementation details do not require changes in the classes that consume it, as long as the contract (interface) remains the same.

- Effortless Testing: When testing a component that is implemented with dependency injection in mind, you can inject mock/stub/fake/... implementations. This allows you to isolate the unit of code you are testing from the rest of the system, leading to more reliable and focused tests.

## Unity3d

- Supercharge Serialized objects: Unity has a great system to serialize data on UnityEngine.Objects. Adding a DiContainer on top means that you can easily connect that data with your code-driven implementation.

- Cross-Scene Dependencies: Object dependencies are tricky to interconnect when multiple dynamically loaded scenes and/or prefabs are loaded. ManualDi in Unity3d facilitates interconnecting those with minimal boilerplate.

# Quick concepts

Let's briefly discuss a few concepts from the library to get a high level overview

- The container is created using a builder `DiContainerBindings`.
- Container configuration is setup through a fluent API available through `Bind` methods.
- Speed is achieved via source generated, reflection-free, `Default` and `FromConstructor` methods.
- The `FromConstructor` method instructs the Binding to use `TConcrete`'s constructor, resolving parameters from the container.
- There are more construction methods other than `FromConstructor`.
- Method injection is accomplished by adding an `Inject` method to your Types.
- Instance initialization is accomplished by adding an `Initialize` or `InitializeAsync`** method.
- The `Default` method configures the `Binding` to use `TConcrete`'s `Inject`, `Initialize` and `InitializeAsync`** methods
- Instances are created injected and initialized in inverse dependency order.
- Once the object graph is created and initialized, `QueueStartup` callbacks are invoked
- Once all Startup callbacks are run, the container is returned to the user
- When the application wants to dispose of the object graph dangling from the container, it can do it by disposing of the container

# Binding

The container configuration is done through a fluent API available on `DiContainerBindings`.
This process can only be done during the initial phase and should not be altered afterwards. 

The fluent binding API begins by calling `Bind<TApparent, TConcrete>`.
- TApparent: It's the type that can be used when resolving the container.
- TConcrete: It's type of the actual instance behind the scenes.

Let's see an example
```csharp
interface IInterface;
class Implementation : IInterface;

b.Bind<IInterface, Implementation>()...
...
c.Resolve<IInterface>(); // Succeeds
c.Resolve<Implementation>(); // Runtime error
```

Use the fluent API available on the returned value of the `Bind` method, to configure the container how it should create, inject, initialize and dispose the instance.
The specific binding configuration is done through 6 categories of methods that, by convention, should be done in the order specified below.

```csharp
// * means source generated
// ** means ManualDi.Async only

Bind<(TApparent,)* TConcrete>()
    .Default*
    .From[Constructor*|Instance|Method|MethodAsync**|...]  //There are many more
    .DependsOn**
    .Inject
    .Initialize   // or .InitializeAsync**
    .Dispose      // or .DisposeAsync**
    .[Any other custom extension method your project implements]
```

`TApparent` is optional and will be equal to `TConcrete` when undefined

When you define one or more `TApparent` on a single binding, the underlying `TConcrete` instance will be redirected to each one of them

Keep in mind that you can have more than one binding to the same `TApparent` type. 

Resolving a type on the container will return the first registered binding for that type.

```csharp
b.Bind<SomeClass>().Default().FromConstructor(); // When calling c.Resolve<SomeClass>() this one is returned
b.Bind<SomeClass>().Default().FromConstructor();
```

## BindAll

`BindAll<TApparent1[, ...TApparent4], TConcrete>()` (1 to 4 apparent types) registers a single shared `Binding<TConcrete>` under both `TConcrete` itself and each specified `TApparent` type, sharing one instance and one lifecycle across all of them.

```csharp
interface IFirst;
interface ISecond;
[ManualDi]
class Implementation : IFirst, ISecond;

// Resolvable as Implementation, IFirst, and ISecond (single shared instance)
b.BindAll<IFirst, ISecond, Implementation>().Default().FromConstructor();
```

## Unbind and Rebind

- `Unbind<TApparent>()` removes all bindings registered for `TApparent` on the current `DiContainerBindings` (without affecting parent containers) and returns `DiContainerBindings` for chaining.
- `Rebind<TConcrete>()` and `Rebind<TApparent1[, ...TApparent4], TConcrete>()` (concrete-only or 1 to 4 apparent types) unbind each specified apparent type (or `TConcrete`) and register a replacement binding. Useful in tests or feature overrides.

```csharp
// Remove all bindings for IInterface in the current container bindings
b.Unbind<IInterface>();

// Replace existing binding(s) for IInterface (or up to 4 apparent types)
b.Rebind<IInterface, OtherImplementation>().Default().FromConstructor();
b.Rebind<IFirst, ISecond, ReplacementImplementation>().Default().FromConstructor();
```

## Default

This source generated method is where most of the "magic" of the library happens.
The source generator will inspect the `TConcrete` type and generate code to register `Inject`, `Initialize` and `InitializeAsync`** methods when available on the type.

Think of this system as "duck typing" via source generation. When the type has a method that matches the expected contract, the container will invoke it.

For detailed behavior on each of the registered methods, refer to the sections below.

When there are multiple candidates for a given method:
- `public` methods are preferred over `protected internal` and `internal` ones.
- in case multiple methods with the same visibility exist, the first one found top-to-bottom is selected (emitting warning `MDI006` for ignored `Inject` overloads).

```csharp
[ManualDi]
public class A;
[ManualDi]
public class B {
    public void Inject(A a) { } //Sample only, prefer using the constructor
}
[ManualDi]
public class C {
    public void Initialize() { }
}
[ManualDi]
public class D(A a) {
    public void Inject(C c, A a) { } //Sample only, prefer using the constructor
    public Task InitializeAsync(CancellationToken ct) { ... }
}

b.Bind<A>().Default().FromConstructor(); // Default does not call anything
b.Bind<B>().Default().FromConstructor(); // Default calls Inject
b.Bind<C>().Default().FromConstructor(); // Default calls Initialize
b.Bind<D>().Default().FromConstructor(); // Default calls Inject and InitializeAsync
```

Using `Default` is not required, but is the recommended pattern this library encourages.
By using it, developers only need to implement standardized DI boilerplate once.
Any subsequent changes to the types are automatically handled by the source generator.
For this reason, it’s best to always include it, even when the type doesn’t initially define any of the methods.

## From

The `From` methods define the instantiation strategy the container should use for each binding.

### Constructor

The container creates the instance using the selected constructor of `TConcrete`.
Any dependencies necessary on the constructor will get resolved from the container.

When multiple accessible instance constructors exist, ManualDi selects the highest-accessibility constructor (`public` > `protected internal` > `internal`), breaking ties top-to-bottom, and emits analyzer warning `MDI005` for the ignored constructors.

Accessible `required` properties and fields are also resolved from the container via an object initializer (supporting nullable, collection, and `[Keyed]` dependencies), unless the selected constructor is decorated with `[SetsRequiredMembers]`.

`FromConstructor` is omitted (while `Default` is still generated) when:
- `TConcrete` is `abstract`
- `TConcrete` has no accessible (`public`, `protected internal`, or `internal`) instance constructor
- `TConcrete` has an unresolvable or inaccessible `required` property or field (emitting warning `MDI009`, unless the selected constructor has `[SetsRequiredMembers]`)

Because `FromConstructor` knows the exact concrete type being instantiated, the source generator inspects `TConcrete` for `IDisposable` (and `IAsyncDisposable`** in `ManualDi.Async`) and emits `.SkipDisposable()` automatically when neither is implemented, skipping the runtime disposal interface check.

```csharp
b.Bind<T>().Default().FromConstructor();
```

### Instance

The container does not create the instance. It is provided externally and used as-is.

```csharp
b.Bind<T>().Default().FromInstance(new T());
```

### Method

The instance is created using the provided delegate. 

The delegate receives the container as a parameter, allowing it to resolve any required dependencies. 

```csharp
b.Bind<T>().Default().FromMethod(c => new T(c.Resolve<SomeService>()));
```

### MethodAsync 
(**ManualDi.Async only)

The instance is created using the provided async delegate.

The delegate receives the container as a parameter, allowing it to resolve any required dependencies.

The delegate also receives a cancellation token. That cancellation token will be canceled instantly when the container is disposed.

```csharp
b.Bind<T>().Default().FromMethodAsync(async (c, ct) => {
    // Work can be delayed for any reason
    // For example: HttpRequests, Loading from disk, etc
    await Task.Delay(300, ct); 
    return new T(c.Resolve<SomeService>());
    });
```

### ContainerResolve

You will rarely need to call this one.
Used for apparent type remapping. Or in other words, used to reexpose some binding as another binding.
Don't call `Default` when using this, otherwise you invoke `Inject`, `Initialize`, and `InitializeAsync`** more than once

In the example below, there is `SomeClass` that is bound individually and then two more bindings expose the `SomeClass`
```csharp
interface IFirst;
interface ISecond;
[ManualDi]
class SomeClass : IFirst, ISecond;

b.Bind<SomeClass>().Default().FromConstructor();
b.Bind<IFirst, SomeClass>().FromContainerResolve();
b.Bind<ISecond, SomeClass>().FromContainerResolve();
```

However the recommended pattern when implementing this is to use the `Bind` overload with multiple `TApparent`

```csharp
b.Bind<IFirst, ISecond, SomeClass>().Default().FromConstructor();
```

## DependsOn
(ManualDi.Async**)

In `ManualDi.Async`, bindings are topologically sorted before creation so that `FromMethod`/`FromMethodAsync`, `Inject`, and `Initialize` all run in dependency order (dependencies before dependents).

When using `[ManualDi]` with `.Default()` and `.FromConstructor()`, the source generator emits `.DependsOn(...)` calls automatically. You only need to call `.DependsOn(...)` manually when writing custom `.FromMethod`, `.FromMethodAsync`, or `.Inject` bindings.

`IDependencyResolver` provides the following methods:

- `ConstructorDependency<T>()`: Required single dependency (`Resolve<T>()`). Enforces creation, injection, and initialization order; throws if `T` is not registered.
- `NullableConstructorDependency<T>()`: Optional single dependency (`ResolveNullable<T>()`). Enforces ordering on the resolved binding if `T` is registered; does not throw if missing.
- `AllConstructorDependency<T>()`: Multi-binding dependency (`ResolveAll<T>()`). Wires every binding in the `T` chain and propagates to parent containers so that all `T` instances are created, injected, and initialized before the consumer.
- `InjectionDependency<T>()`: Required cyclic dependency (`[CyclicDependency]`). Validates that `T` is registered without enforcing creation/injection/initialization order.
- `NullableInjectionDependency<T>()`: Optional or collection cyclic dependency (`[CyclicDependency]`). Neither enforces ordering nor throws if `T` is missing.

```csharp
b.Bind<PluginRunner>()
    .FromMethod(c => new PluginRunner(c.ResolveAll<IPlugin>()))
    .DependsOn(d => d.AllConstructorDependency<IPlugin>());
```

Note: Non-cyclic `Inject(...)` parameters (without `[CyclicDependency]`) also use `ConstructorDependency<T>()`, `NullableConstructorDependency<T>()`, and `AllConstructorDependency<T>()` so that dependencies are injected and initialized before the consumer. A separate `AllInjectionDependency<T>()` is not needed for `[CyclicDependency]` collection parameters because all instances are already constructed before `Inject` runs, zero bindings is valid, and cyclic dependencies opt out of ordering.

Note: For keyed dependencies resolved via `ResolveKeyed<T, TKey>()`, `ResolveKeyedNullable<T, TKey>()`, or `ResolveAllKeyed<T, TKey>()`, pass `Keyed<T, TKey>` as the type argument to the dependency resolver methods (e.g., `d.ConstructorDependency<Keyed<IStorage, PrimaryKey>>()` or `d.AllConstructorDependency<Keyed<IStorage, PrimaryKey>>()`). The source generator emits this automatically for `[Keyed(typeof(TKey))]` parameters, collection parameters, and `required` members.

## Inject

The `Inject` method allows for post-construction injection of types. 

Avoid running any logic within `Inject` methods, only assign member variables with the parameters provided. All initialization logic is meant to be run on `Initialize` calls.

Binding injection happens in reverse dependency order. Injected objects will already be injected themselves.

The injection can be used to hook into the object creation lifecycle and run custom code. Each individual binding can have any amount of Inject calls that will be run in the order added.

As stated on the `Default` section, calling that source generated method will handle the registration of the `Inject` method on `TConcrete` automatically.

The inject method has two usecases
1. Inject dependencies when the constructor can't be used (this happens for instance in unity3d where all UnityEngine.Object can't use the constructor)
2. Workaround Cyclic dependencies that prevent the object graph from being wired

**Warning**: Cyclic dependencies usually highlight a problem in the design of the code. If you find such a problem in your codebase, consider redesigning the code before applying the proposal below.

This snippet below is an example of a cyclic dependency. It is not possible to implement this with ManualDi nor manually.

```csharp
[ManualDi]
public class A(B b);
[ManualDi]
public class B(A a);
```

In order to fix this, while keeping the same design, even if not recommended, the chain must be broken using the `Inject` method.

When using `ManualDi.Async` adding the `CyclicDependency`** attribute is also necessary in order to break down cyclic dependencies. Without the attribute it might work, but just due to chance. Using it, will update the creation order of dependencies to avoid issues.

```csharp
[ManualDi]
public class A(B b);
[ManualDi]
public class B
{
    public void Inject(A a) { } //ManualDi.Sync this will work
    public void Inject([CyclicDependency] A a) { } //ManualDi.Async
}
```

Note: When dealing with cyclic dependencies, the usual method execution order may not hold.
Normally, Initialize is called on a type’s dependencies before being called on the type itself.
However, with cyclic dependencies, this order cannot be guaranteed given the types are already breaking the necessary contract for this to be possible. When this happens, additional synchronization logic on those types may be required in order to ensure correct behavior.
That said, cyclic dependencies are often a sign of flawed design. If you encounter them, it’s usually better to refactor the architecture rather than patch around the issue.

While you should always keep an eye for cyclic dependencies while designing your object graph, you will quickly notice them once you run your application given it won't be able to start and fail during the building process of the container.

## Initialize

The Initialize method allows for post-injection initialization of types.

Binding initialization is done in reverse dependency order. Initialized objects will already be initialized themselves.

The initialization can be used to hook into the object creation lifecycle and run custom code. Each individual binding can have any amount of Initialize calls that will be run in the order added.

The initialization will not happen more than once for any instance.

Both `ManualDi.Sync` and `ManualDi.Async` provide `.Initialize(InitializeDelegate<TConcrete>)` (`void (TConcrete o)`). `ManualDi.Async` also provides `.InitializeAsync(InitializeAsyncDelegate<TConcrete>)` (`Task (TConcrete o, CancellationToken ct)`), which receives the container's `CancellationToken` and can be chained freely alongside `.Initialize(...)` (running in the order added).

As stated on the `Default` section, calling that source generated method will handle the registration of the `Initialize` (and, in `ManualDi.Async`, `InitializeAsync`) method automatically.


```csharp
b.Bind<object>()
    .FromInstance(new object())
    .Initialize(o => Console.WriteLine("1"))  // When object is resolved this is called first
    .Initialize(o => Console.WriteLine("2")); // And then this is called

// ManualDi.Async only
b.Bind<SomeAsyncService>()
    .FromConstructor()
    .InitializeAsync((o, ct) => o.InitializeAsync(ct));
```

In the example below, `A.Initialize` will be invoked first and then `B.Initialize` given `B` depends on `A`


```csharp
[ManualDi]
class A
{
    public void Initialize() { }
}

[ManualDi]
class B(A a)
{    
    public void Initialize() { }
}

//This is the manual implementation without Default
b.Bind<A>().FromConstructor().Initialize(o => o.Initialize());
b.Bind<B>().FromConstructor().Initialize(o => o.Initialize());

//And this is the equivalent and simpler implementation with Default
b.Bind<A>().Default().FromConstructor();
b.Bind<B>().Default().FromConstructor();
```

Creating custom extension methods that call Initialize is the recommended way to supercharge the container.

### Example: Interconnect some features

```csharp
[ManualDi]
class SomeFeature : IFeature;

b.Bind<SomeFeature>()
    .Default()
    .FromConstructor()
    .LinkFeature();
```

Imagine you have an `IFeature` interface in your project and you want to add some shared initialization code to the ones that have it. You can add this reusable code as "Link" extension method. Internally these extension methods can use the `Inject`/`Initialize` methods and add whatever extra logic the feature requires.

You may find further Link examples already present in the library [here](https://github.com/PereViader/ManualDi/blob/main/ManualDi.Sync.Unity3d/Assets/ManualDi.Sync.Unity3d/Runtime/Extensions/BindingLinkExtensions.cs)

## Dispose

When an object implements the `IDisposable` or `IAsyncDisposable`** interface, it doesn't need a manual `Dispose` call in the binding; it will be disposed of automatically.

Using the source-generated `FromConstructor` method provides a slight optimization by automatically calling `SkipDisposable()` when `TConcrete` does not implement `IDisposable` (or `IAsyncDisposable`**), skipping the runtime interface check.

The `Dispose` method (`DisposeDelegate<TConcrete>`, `void (TConcrete o)`) and, in `ManualDi.Async`, `DisposeAsync`** (`DisposeAsyncDelegate<TConcrete>`, `ValueTask (TConcrete o)`) allow defining behavior that will run when the object is disposed.
The container will dispose of the objects when itself is disposed.
The objects will be disposed in reverse creation order (dependents before their dependencies).

- In `ManualDi.Sync`, `.Dispose(...)` is a shorthand for calling `c.QueueDispose(...)` within an `.Inject(...)` callback. Calling `QueueDispose` directly avoids an extra delegate allocation when performance is critical.
- In `ManualDi.Async`, `.Dispose(...)` and `.DisposeAsync(...)` are hooked immediately after instance creation (during the creation phase, right after automatic `IAsyncDisposable`/`IDisposable` registration) so reverse-dependency disposal order is preserved even if a later binding fails during `Build`.

The delegates registered via `Dispose`, `DisposeAsync`**, `QueueDispose`, and `QueueAsyncDispose`** will always be run regardless of `SkipDisposable` being used.

```csharp
[ManualDi]
class A : IDisposable 
{ 
    public void Dispose() { }    
}

[ManualDi]
class B(A a)
{
    public void DoCleanup() { }
    public ValueTask DoCleanupAsync() => default;
}

b.Bind<A>().Default().FromConstructor(); // No need to call Dispose because the object is IDisposable
b.Bind<B>().Default().FromConstructor().Dispose(o => o.DoCleanup());
// ManualDi.Async only:
// b.Bind<B>().Default().FromConstructor().DisposeAsync(o => o.DoCleanupAsync());

c.Dispose(); // B is the first object disposed, then A (in ManualDi.Async: await c.DisposeAsync())
```

### SkipDisposable

When this extension method is used, the container skips the runtime check for `IDisposable` and `IAsyncDisposable`** during the disposal phase for the instance where it is used and, consequently, does not dispose the instance.

Delegates registered via `Dispose`, `DisposeAsync`**, `QueueDispose`, and `QueueAsyncDispose`** will still be invoked.


## BindKeyed

`BindKeyed` allows registering services associated with strongly-typed marker `struct` keys. This enables registering and resolving multiple implementations of the same service type without relying on string keys or runtime filters, keeping resolution fast and allocation-free.

Keyed bindings are isolated from unkeyed bindings: `BindKeyed` registers **only** `Keyed<TApparent, TKey>` (and never unkeyed `TApparent` or `TConcrete`), so keyed registrations never leak into or shadow unkeyed `Resolve`, `ResolveNullable`, `TryResolve`, `WouldResolve`, `ResolveAll`, or `ResolveInstance*` calls.

Multi-apparent overloads are available for up to 4 apparent types, sharing a single instance and lifecycle across all registered apparent keys:

```csharp
public struct PrimaryKey { }
public struct SecondaryKey { }

b.BindKeyed<IStorage, SqlStorage, PrimaryKey>().Default().FromConstructor();
b.BindKeyed<IStorage, CloudStorage, SecondaryKey>().Default().FromConstructor();

// Multi-apparent keyed bindings (2..4 apparent types)
b.BindKeyed<IReader, IWriter, FileStore, PrimaryKey>().Default().FromConstructor();

// Remove or replace keyed bindings during installation
b.UnbindKeyed<IStorage, SecondaryKey>();
b.RebindKeyed<IStorage, SqlStorage, PrimaryKey>().Default().FromConstructor();
b.RebindKeyed<IReader, IWriter, FileStore, PrimaryKey>().Default().FromConstructor();
```

If you explicitly want the same instance to be resolvable both keyed and unkeyed (or aliased under another key, or forwarded from a parent container), use `FromKeyed<TKey>()`. It handles `SkipDisposable()` automatically, and in `ManualDi.Async` it also wires `DependsOn(d => d.ConstructorDependency<Keyed<T, TKey>>())`:

```csharp
b.BindKeyed<IStorage, SqlStorage, PrimaryKey>().Default().FromConstructor();
b.Bind<IStorage>().FromKeyed<PrimaryKey>();

// Or alias another key to the same instance
b.BindKeyed<IStorage, SecondaryKey>().FromKeyed<PrimaryKey>();
```

### Source generator

You can inject keyed dependencies (including collections) into constructor or method parameters using the `[Keyed]` attribute:

```csharp
[ManualDi]
public class StorageConsumer(
    [Keyed(typeof(PrimaryKey))] IStorage primaryStorage,
    [Keyed(typeof(SecondaryKey))] IStorage? secondaryStorage,
    [Keyed(typeof(PrimaryKey))] IReadOnlyList<IStorage> primaryStorages)
{
}
```

# BindSubContainer

The instance is created using a sub-container built via the provided installer.
This is useful for encapsulating parts of the object graph into isolated sub-containers.
The sub-container inherits from the main container, allowing its bindings to depend on types registered in the parent.
When using this approach, do not call `Default` on the main binding. Default should be invoked within the sub-container’s installation instead.

Question: When/Why would I do this?
Answer: For instance, think of a Unity3d game that has many enemies on a scene and you want to bind all enemies to the container so that their dependencies are setup and it is properly initialized. By doing this, each enemy can have its own independent container scope and object graph. 

```csharp
[ManualDi]
class ParentDependency;
[ManualDi]
class SubDependency;
[ManualDi]
class Enemy : MonoBehaviour
{ 
    public void Inject(ParentDependency parentDependency, SubDependency subDependency) { }
    public void Initialize() { }
}

b.Bind<ParentDependency>().Default().FromConstructor();
foreach(var enemy in enemiesInScene)
{
    b.BindSubContainer<Enemy>(sub => {
        sub.Bind<Enemy>().Default().FromInstance(enemy);
        sub.Bind<SubDependency>().Default().FromConstructor();
    });
}
```

### BindIsolatedSubContainer

Works just like `BindSubContainer` but the subcontainer will not inherit from the main container.
Thus nothing from the main container will be resolvable. 

```csharp
[ManualDi]
class Enemy : MonoBehaviour
{ 
    public void Inject(SubDependency subDependency) { }
}
[ManualDi]
class SubDependency {}

foreach(var enemy in enemiesInScene)
{
    b.BindIsolatedSubContainer<Enemy>(sub => {
        sub.Bind<Enemy>().Default().FromInstance(enemy);
        sub.Bind<SubDependency>().Default().FromConstructor();
    });
}
```

### BindSubContainerKeyed and BindIsolatedSubContainerKeyed

Use `BindSubContainerKeyed<TApparent, TKey>` and `BindIsolatedSubContainerKeyed<TApparent, TKey>` to register subcontainer-backed services under a marker `struct` key. Inside the subcontainer installer, bind the root service as unkeyed `TApparent` so installers stay key-agnostic and reusable across keys:

```csharp
public struct PrimaryKey { }
public struct SecondaryKey { }

static void InstallStorage(DiContainerBindings sub)
{
    sub.Bind<IStorage, SqlStorage>().Default().FromConstructor();
}

b.BindSubContainerKeyed<IStorage, PrimaryKey>(InstallStorage);
b.BindIsolatedSubContainerKeyed<IStorage, SecondaryKey>(InstallStorage);
```

# Installers

In order to group features in a sensible way, bindings should be grouped on Installer classes.
These classes may be implemented either as object instances that implement `IInstaller` or as extension methods.
Unless you explicitly need to use actual instances, this library recommends using extension methods, given they can be used without creating garbage.

```csharp
[ManualDi]
class A;
[ManualDi]
class B;
interface IC;
[ManualDi]
class C : IC;

//Extension method installer (recommended)
static class SomeFeatureInstaller
{
    public static DiContainerBindings InstallSomeFunctionality(this DiContainerBindings b)
    {
        b.Bind<A>().Default().FromInstance(new A());
        b.Bind<B>().Default().FromConstructor();
        b.Bind<IC, C>().Default().FromConstructor();
        return b;
    }
}

//Installer instance 
class SomeFeatureInstaller : IInstaller
{
    public void Install(DiContainerBindings b)
    {
        b.Bind<A>().Default().FromInstance(new A());
        b.Bind<B>().Default().FromConstructor();
        b.Bind<IC, C>().Default().FromConstructor();
    }
}
```

# Building different object graphs at runtime

A common requirement when implementing gamemodes, doing A/B tests or taking any other data driven approach is to build different object graphs.

This can be accomplished in ManualDi by conditionally running different Bind statements.

The conditional logic can rely for example on external parameters provided to the installer.

```csharp
static class SomeFeatureInstaller
{
    public static DiContainerBindings InstallSomeFunctionality(this DiContainerBindings b, bool isEnabled)
    {
        if(isEnabled)
        {
            b.Bind<ISomeFeature, EnabledSomeFeature>().Default().FromConstructor();
        }
        else
        {
            b.Bind<ISomeFeature, DisabledSomeFeature>().Default().FromConstructor();
        }
        return b;
    }
}
```

This however requires adding parameters on installers which is not possible in all cases and can require undesired boilerplate.

Another way to do this is by resolving instances during the binding process of the container.

The available resolution methods available on `DiContainerBindings` are:
- `ResolveInstance` / `ResolveInstanceKeyed`
- `TryResolveInstance` / `TryResolveInstanceKeyed`
- `ResolveInstanceNullable` / `ResolveInstanceKeyedNullable`

Keyed variants resolve only `FromInstance` bindings registered with `BindKeyed` (including parent bindings and parent containers) and stay isolated from unkeyed registrations and other keys.

Bindings that are created using `FromInstance` can be resolved from `DiContainerBindings` after they have been bound. Keep in mind that instances are provided 'as is,' without any initialization or callbacks performed, because at the time of installation nothing will have been triggered yet.

When `WithParentContainer` is used, all bindings on the parent container can be resolved

When `BindSubContainer` is used, the subcontainer can access the same instances the base installer could

Keep in mind that using this is not always necessary you can also provide parameters on extension method / instance installers. However this is not always possible and can introduce a lot of boilerplate thus adding complexity for little gain. Using this feature trades compilation safety for less boilerplate, so you need to weigh what is the best approach for your use case.

This could be some sample feature implemented using this

```csharp
//On some installer do
b.Bind<SomeConfig>().FromInstance(new SomeConfig(IsEnabled: true));

//On another installer for the same container do
var config = b.ResolveInstance<SomeConfig>();
if(config.IsEnabled)
{
    b.Bind<ISomeFeature, EnabledSomeFeature>().Default().FromConstructor();
}
else
{
    b.Bind<ISomeFeature, DisabledSomeFeature>().Default().FromConstructor();
}
```

When doing A/B tests and doing continuous integration, my recommendation is that you implement some feature flag source that is always available and allows you to conditionally toggle features on and off easily without needing to have a custom config for each one

```csharp
//On some installer for the parent container do
b.Bind<IFeatureFlags, FeatureFlags>().Default().FromConstructor();

//On another installer for child container
var featureFlags = b.ResolveInstance<IFeatureFlags>();
if(featureFlags.IsEnabled(FeatureFlagConstants.SomeFeature))
{
    b.Bind<ISomeFeature, EnabledSomeFeature>().Default().FromConstructor();
}
else
{
    b.Bind<ISomeFeature, DisabledSomeFeature>().Default().FromConstructor();
}
```

# Failure debug report
(ManualDi.Async**)

An async object graph might sometimes be complicated to understand the order things will run. When an exception happens during the DiContainer creation and initialization it can sometimes be difficult to understand why.

The failure debug report adds extra data to the exception when one is thrown so that you can better understand the order in which things run.

This feature is opt in and can be used by enabling it on `DiContainerBindings`

```csharp
try
{
    await using var container = await new DiContainerBindings()
        .Install(b =>
        {
            b.Bind<object>()
                .DependsOn(x => x.ConstructorDependency<string>())
                .FromMethod(x => throw new Exception());
            b.Bind<string>();
        })
        .WithFailureDebugReport()  // enable the report
        .Build(CancellationToken.None);
}
catch (Exception e)
{
    var report = (string)e.Data[DiContainer.FailureDebugReportKey]!; // get the report
    //use this report to check the order of dependencies 
    return;
}
```

The report will return the order of creation, injection and initialization. The example above returns 

```csharp
Concrete: System.String
Concrete: System.Object
```

Note: If you think there is some other piece of data that should be added open a discussion with the suggestion.


# Extra Source Generator features

## Nullable

The source generator will take into account the nullability of the dependencies.
If a dependency is nullable, the resolution will not fail if it is missing.
If a dependency is not nullable, the resolution will fail if it is missing.

```csharp
[ManualDi]
public class A
{
    //object MUST be registered on the container
    //string may or may not be registered on the container
    public A(object obj, string? nullableString) { }
}

//This will create an instance of A with an object instance and a null string
b.Bind<A>().Default().FromConstructor();
b.Bind<object>().Default().FromInstance(new object());
```

## Collection

The source generator will inject all bound instances of a type if the dependency declared is one of the following 7 types: `T[]` (single-dimensional arrays), `List<T>`, `IList<T>`, `ICollection<T>`, `IReadOnlyList<T>`, `IReadOnlyCollection<T>`, and `IEnumerable<T>`.
The resolved dependencies will be resolved using `ResolveAll<T>()` (converting to an array with `.ToArray()` for `T[]`, and using `ResolveAllKeyed<T, TKey>()` when `[Keyed(typeof(TKey))]` is applied).

If the collection itself is declared nullable (e.g., `List<T>?` or `T[]?`), it will be `null` if no matching bindings are found. Otherwise (e.g., `List<T>` or `T[]`), an empty collection/array will be injected if no matching bindings are found. In both cases, when matching bindings exist, the collection/array will contain those instances found.
If the generic type argument `T` is nullable (e.g., `List<T?>`), the source generator will accommodate this. This is generally not recommended, as bindings are always expected to return non-null instances.



```csharp
[ManualDi]
public class A
{
    public A(
        object[] arrayObj,
        List<object> listObj,
        IList<string> iListString,
        ICollection<object> iCollectionObj,
        IReadOnlyList<object> iReadOnlyListObj,
        IReadOnlyCollection<string> iReadOnlyCollectionString,
        IEnumerable<string> iEnumerableString,
        List<object>? nullableList, // Either null or Count > 0
        object[]? nullableArray, // Either null or Length > 0
        List<object?> nullableGenericList // Valid but NOT recommended
        )
    {
    }
}
```



# Resolving

Notice that resolution can only be done on apparent types, not concrete types. Concrete types are there so the container can provide a type safe fluent API.

You should rarely use these methods, only using them when implementing reusable Link methods or some very edge case logic. Under most circumstances you should rely on the source generated methods that implement calling these for you.

Resolutions can be done in the following ways:

## Resolve

Resolve an instance from the container. An exception is thrown if it can't be resolved.

```csharp
SomeService service = container.Resolve<SomeService>();
```

## ResolveNullable

Resolve a reference type instance from the container. Returns null if it can't be resolved.

```csharp
SomeService? service = container.ResolveNullable<SomeService>();
```

## TryResolve

Resolve an instance from the container. Returns true if found and false if not.

```csharp
bool found = container.TryResolve<SomeService>(out SomeService? someService);
```

## WouldResolve

Checks whether a binding for the given apparent type is registered on the container or any parent container without resolving it. Both generic (`WouldResolve<T>()`) and non-generic (`WouldResolve(Type)`) overloads are available.

```csharp
bool isBound = container.WouldResolve<SomeService>();
bool isBoundByType = container.WouldResolve(typeof(SomeService));
```

## ResolveAll

Resolve all the registered instances from the container. If no instances are available the list is empty.

```csharp
List<SomeService> services = container.ResolveAll<SomeService>();
```

When calling `ResolveAll<T>()` inside a manual `FromMethod`/`FromMethodAsync` binding in `ManualDi.Async`, pair it with `.DependsOn(d => d.AllConstructorDependency<T>())` so all bindings of `T` (including chained and parent container bindings) are created before the consumer.

## ResolveKeyed

Resolve a keyed instance from the container bound with `BindKeyed`. An exception is thrown if it can't be resolved.

```csharp
IStorage primaryStorage = container.ResolveKeyed<IStorage, PrimaryKey>();
```

## ResolveKeyedNullable

Resolve a keyed reference type instance from the container bound with `BindKeyed`. Returns null if it can't be resolved.

```csharp
IStorage? secondaryStorage = container.ResolveKeyedNullable<IStorage, SecondaryKey>();
```

## TryResolveKeyed

Resolve a keyed instance from the container bound with `BindKeyed`. Returns true if found and false if not.

```csharp
bool found = container.TryResolveKeyed<IStorage, PrimaryKey>(out IStorage? primaryStorage);
```

## WouldResolveKeyed

Checks whether a keyed binding for the given apparent type and key is registered on the container or any parent container without resolving it.

```csharp
bool isBound = container.WouldResolveKeyed<IStorage, PrimaryKey>();
```

## ResolveAllKeyed

Resolve all registered keyed instances for the given apparent type and key from the container (including parent containers). If no instances are available the list is empty.

```csharp
List<IStorage> primaryStorages = container.ResolveAllKeyed<IStorage, PrimaryKey>();
```

When calling `ResolveAllKeyed<T, TKey>()` inside a manual `FromMethod`/`FromMethodAsync` binding in `ManualDi.Async`, pair it with `.DependsOn(d => d.AllConstructorDependency<Keyed<T, TKey>>())` so all matching keyed bindings are created before the consumer.

## InvokeDelegateUsingReflection

Available in both `ManualDi.Sync` and `ManualDi.Async`, `InvokeDelegateUsingReflection` invokes an arbitrary `Delegate` dynamically by resolving its parameters from the container.

> **Note:** This method (and `InvokeDelegateUsingReflectionAsync` below) **uses reflection** (`Delegate.DynamicInvoke` and parameter metadata inspection). Use it only for dynamic delegate invocation where source generation is not applicable.

Parameter resolution behavior:
- Reference-type services are resolved from the container, respecting C# nullable reference type (NRT) annotations across parameter, method, enclosing type, and module nullability contexts: unbound nullable parameters (`T?`) receive `null`, while unbound non-nullable (or nullable-oblivious) parameters throw `InvalidOperationException`.
- `[Keyed(typeof(TKey))]` is supported on reference-type parameters (resolving `Keyed<T, TKey>` with the same nullability rules).
- `IDiContainer` receives the container itself.
- `CancellationToken` receives `container.CancellationToken`.
- Other value types (including nullable value types like `int?`) are not supported and throw `InvalidOperationException`. Default parameter values are not used as fallbacks.
- Closed extension-method delegates (bound to a receiver instance) automatically skip the bound `this` parameter and resolve the remaining parameters.
- `TargetInvocationException` is unwrapped with the original exception type and stack trace preserved.

```csharp
object? result = container.InvokeDelegateUsingReflection(
    (SomeService service, [Keyed(typeof(PrimaryKey))] IStorage? storage, CancellationToken ct) =>
    {
        return service.Run(storage, ct);
    });
```

## InvokeDelegateUsingReflectionAsync

Available in both `ManualDi.Sync` and `ManualDi.Async`, `InvokeDelegateUsingReflectionAsync` uses the same reflection-based parameter resolution rules as `InvokeDelegateUsingReflection`, and additionally handles asynchronous return values:
- Awaits `Task`, `Task<T>`, `ValueTask`, and `ValueTask<T>` return values.
- Returns `null` for `void`, `Task`, `ValueTask`, or `null` return values, and returns the unwrapped result for `Task<T>`, `ValueTask<T>`, or synchronous non-null return values.
- Unwraps `TargetInvocationException` with the original exception type and stack trace preserved.

```csharp
object? result = await container.InvokeDelegateUsingReflectionAsync(
    async (SomeService service, CancellationToken ct) =>
    {
        return await service.RunAsync(ct);
    });
```

# On-Demand Injection (ManualDiInjector)

In addition to container-managed bindings, ManualDi provides **`ManualDiInjector`** for fast, reflection-free on-demand injection into existing instances (such as objects created outside the container, game entities, or factory-produced instances).

## [ManualDiInjectable]

Decorate any class with the `[ManualDiInjectable]` attribute and define an `Inject(...)` method. The source generator automatically produces a specialized static injector and registers the type for `O(1)` runtime lookup:

```csharp
[ManualDiInjectable]
public class CharacterMovement
{
    public IInputService InputService { get; private set; }
    public IAudioService? AudioService { get; private set; }

    public void Inject(IInputService inputService, IAudioService? audioService)
    {
        InputService = inputService;
        AudioService = audioService;
    }
}
```

The `Inject` method parameters support:
- Standard container dependencies (`container.Resolve<T>()`)
- Keyed bindings (`[Keyed(typeof(TKey))]`)
- Nullable dependencies (`ResolveNullable<T>()`)
- Collections & Arrays (`List<T>`, `T[]`, `IEnumerable<T>`, etc. via `ResolveAll<T>()`)
- Container reference (`IDiContainer`)
- Cancellation tokens (`CancellationToken`)
- Inherited base class `[ManualDiInjectable]` chains (base injection runs before derived injection)

## Injecting at Runtime

Use `ManualDiInjector.Inject(target, container)` to inject dependencies into the instance:

```csharp
var character = new CharacterMovement();

// Inject dependencies on-demand
ManualDiInjector.Inject(character, diContainer);
```

You can also check if a type or object has a registered injector:

```csharp
if (ManualDiInjector.CanInject(character))
{
    ManualDiInjector.Inject(character, diContainer);
}
```

## Manual Registration

If you need to inject into external types without source generation, you can manually register an injector delegate:

```csharp
ManualDiInjector.Register(typeof(ExternalService), (target, container) =>
{
    ((ExternalService)target).Configure(container.Resolve<ILogger>());
});
```

# Startups

The container provides functionality that queues work to be done once the container is built and ready.
By using this you can define the entry points of your application declaratively during the installation of the container.

```csharp
[ManualDi]
class Startup(SomeService someService)
{
    public void Start() { ... }
}

[ManualDi]
class SomeService
{
    public void Initialize() { ... }
}

b.Bind<SomeService>().Default().FromConstructor();
b.Bind<Startup>().Default().FromConstructor();
b.QueueStartup<Startup>(o => o.Start());
```

In the snippet above, the following will happen when the container is built:
- `SomeService` is created
- `Startup` is created
- `SomeService`'s `Initialize` method is called
- `Startup`'s `Start` method is called

## Tradeoffs

ManualDi is not perfect, it does have some tradeoffs, that of course in my opinion are completely worth it.

Positive:
- Less code: Because the code is implemented using source generation and using a dynamic layer that handles the execution order, there is much less code to write. A single line of ManualDi code handles: creation, disposal and order of execution.
- Agile: Because there is less code to write and the code to write is updated automatically when requirements change, the team can be faster.
- Fewer source control conflicts: Because each component is implemented in isolation to the others, source control conflicts are much less likely to happen.
- Dynamically configurable: ManualDi can create dependencies with different types at runtime easily. Compile safe code requires adding even more code when anything like it.

Negative:

- Not compile safe: Because the container is adding a dynamic layer, the compiler can't verify all the required dependencies are properly registered. 
- Slower: Because the container is adding a dynamic layer, the indirection makes the code slower than the compile safe counterpart.
    - Even if slower, ManualDi is significantly fast to the point where it is usually not a problem



---
# Unity3d
From this point below, the documentation is Unity3d integration specific.

When using the container in unity, avoid relying on `Awake` / `Start`. Instead, rely on Inject / Initialize / InitializeAsync.
You may still use `Awake` / `Start` if the classes involved are not injected through the container.

By relying on the container and not on native Unity3d callbacks you can be certain that the dependencies of your classes are Injected and Initialized in the proper order.

## Installers

The container provides two specialized Installers 
- `MonoBehaviourInstaller` 
- `ScriptableObjectInstaller`

This is the idiomatic Unity way to have both the configuration and engine object references in the same place.
Using these classes is not required, they are just abstract classes that implement `IInstaller`. Feel free to use `IInstaller` directly if you prefer that.

```csharp
public class SomeFeatureInstaller : MonoBehaviourInstaller
{
    public Image Image;
    public Toggle Toggle;
    public Transform Transform;

    public override void Install(DiContainerBindings b)
    {
        b.Bind<Image>().FromInstance(Image);
        b.Bind<Toggle>().FromInstance(Toggle);
        b.Bind<Transform>().FromInstance(Transform);
    }
}
```

## Binding

When using the container in the Unity3d game engine the library provides specialized extensions for object construction

- `FromGameObjectGetComponent`: Retrieves a component directly from a given GameObject.
- `FromGameObjectGetComponentInChildren`: Retrieves a component from the children of a given GameObject.
- `FromGameObjectGetComponentInParent`: Retrieves a component from the parent of a given GameObject.
- `FromGameObjectAddComponent`: Adds a new component to a GameObject and optionally schedules it for destruction on disposal.
- `FromInstantiateComponent`: Instantiates a given component, optionally setting a parent and scheduling it for destruction on disposal.
- `FromInstantiateGameObjectGetComponent`: Instantiates a GameObject and retrieves a specific component from it.
- `FromInstantiateGameObjectGetComponentInChildren`: Instantiates a GameObject and retrieves a component from one of its children.
- `FromInstantiateGameObjectAddComponent`: Instantiates a GameObject and adds a new component to it.
- `FromAsyncInstantiateOperation`**: Binds using a user-supplied asynchronous component instantiation operation.
- `FromAsyncInstantiateOperationGetComponent`**: Asynchronously instantiates a GameObject and retrieves a specific component from it.
- `FromAsyncInstantiateOperationGetComponentInChildren`**: Asynchronously instantiates a GameObject and retrieves a specific component from one of its children.
- `FromLoadSceneAsyncGetComponent`**: Loads a scene additively and retrieves a specific component from the root GameObjects of the scene.
- `FromLoadSceneAsyncGetComponentInChildren`**: Loads a scene additively and retrieves a specific component from any children in the root GameObjects of the scene.
- `FromAddressablesLoadAssetAsync`**: Asynchronously loads an asset from the Addressables system using a key.
- `FromAddressablesLoadAssetAsyncGetComponent`**: Loads a GameObject asset from Addressables and retrieves a component from it.
- `FromAddressablesLoadAssetAsyncGetComponentInChildren`**: Loads a GameObject asset from Addressables and retrieves a component from its children.
- `FromAddressablesLoadSceneAsyncGetComponent`**: Loads a scene via Addressables and retrieves a specific component from the root GameObjects of the scene.
- `FromAddressablesLoadSceneAsyncGetComponentInChildren`**: Loads a scene via Addressables and retrieves a specific component from any children in the root GameObjects of the scene.
- `FromAddressablesInstantiateAsync`**: Asynchronously instantiates a GameObject from Addressables using a key, optionally setting a parent and releasing the instance on disposal.
- `FromAddressablesInstantiateAsyncGetComponent`**: Asynchronously instantiates a GameObject from Addressables and retrieves a component from it.
- `FromAddressablesInstantiateAsyncGetComponentInChildren`**: Asynchronously instantiates a GameObject from Addressables and retrieves a component from its children.
- `FromObjectResource`: Loads an object from the Unity Resources folder.
- `FromInstantiateGameObjectResourceGetComponent`: Instantiates a GameObject from the Resources folder and retrieves a component from it.
- `FromInstantiateGameObjectResourceGetComponentInChildren`: Instantiates a GameObject from the Resources folder and retrieves a component from one of its children.
- `FromInstantiateGameObjectResourceAddComponent`: Instantiates a GameObject from the Resources folder and adds a new component to it.


Use them like this.

```csharp
public class SomeFeatureInstaller : MonoBehaviourInstaller
{
    public Transform canvasTransform;
    public string ResourcePath;
    public Toggle TogglePrefab;
    public GameObject SomeGameObject;
    public AssetReference SceneReference;

    public override void Install(DiContainerBindings b)
    {
        b.Bind<Toggle>().FromInstantiateComponent(TogglePrefab, canvasTransform);
        b.Bind<Image>().FromInstantiateGameObjectResourceGetComponent(ResourcePath);
        b.Bind<SomeFeature>().Default().FromGameObjectGetComponent(SomeGameObject);
        b.Bind<SceneReferences>().Default().FromAddressablesLoadSceneAsyncGetComponent(SceneReference); // ManualDi.Async only
    }
}
```

There is no need to remember them exactly, just use your IDE autocomplete functionality.

UnityEngine.Object dependencies should be serialized on installers and bound during installation.

Most of the From methods that do instantiation, have several optional parameters. For instance:
- `Transform? parent = null` defines the parent transform used when instantiating new instances.
- `bool destroyOnDispose = true` will cleanup instantiated instances upon disposal of the container
- `bool includeInactive = false` includes inactive GameObjects when searching children or parents in `*GetComponentInChildren` and `*GetComponentInParent` methods.

## EntryPoints

An entry point is the place where some context of your application is meant to start.
In the case of ManualDi, it is where the object graph is configured and then the container is started.

The last binding of an entry point will usually make use of QueueStartup, to actually initiate the behaviour for the context it represents.

In simple terms, an EntryPoint is a root Installer where you call other Installers from 

### RootEntryPoint

Root entry points will not depend on any other container.
Root entry points may be started either manually or on the Unity Start callback. This is configured through the inspector.

Use the appropriate type depending on how you want to structure your application:
- `MonoBehaviourRootEntryPoint`
- `ScriptableObjectRootEntryPoint`

```csharp
[ManualDi]
public class Startup
{
    public Startup(Dependency1 d1, Dependency2 d2) { ... }
    public void Start() { ... }
}

class InitialSceneEntryPoint : MonoBehaviourRootEntryPoint
{
    public Dependency1 dependency1;
    public Dependency2 dependency2;

    public override void Install(DiContainerBindings b)
    {
        b.Bind<Dependency1>().Default().FromInstance(dependency1);
        b.Bind<Dependency2>().Default().FromInstance(dependency2);
        b.Bind<Startup>().Default().FromConstructor();
        b.QueueStartup<Startup>(o => o.Start());
    }
}
```

### SubordinateEntryPoint

 
Subordinate entry points are entry points that cannot be started by themselves. 
They need to be started by some other part of your application because they depend on external data / container.
These entry points may optionally also return some `TContext` to the caller.

The data provided to the container is available on the entrypoint through the `Data` property.
When the data implements `IInstaller` it is also installed to the container.
When access to a parent container is necessary, doing it on the data type is the recommended pattern.

```csharp
public class EntryPointData : IInstaller
{
    public IDiContainer ParentDiContainer { get; set; }

    public void Install(DiContainerBindings b)
    {
        b.WithParentContainer(ParentDiContainer);
    }
}
```

These entry points may also optionally return a `TContext` object resolved from the container.

That `TContext` can be used as a facade for the external system to interact with it.

Use the appropriate type depending on how you want to structure your application:
- `MonoBehaviourSubordinateEntryPoint<TData>`
- `MonoBehaviourSubordinateEntryPoint<TData, TContext>`
- `ScriptableObjectSubordinateEntryPoint<TData>`
- `ScriptableObjectSubordinateEntryPoint<TData, TContext>`

Note: MonoBehaviour ones will probably be the most common

```csharp
[ManualDi]
public class Startup
{
    public Startup(Dependency1? d1, Dependency2 d2) { ... }
    public void Start() { ... }
}

public class EntryPointData : IInstaller
{
    public Dependency1? Dependency1 { get; set; }

    public void Install(DiContainerBindings b)
    {
        if(Dependency1 is not null)
        {
            b.Bind<Dependency1>().FromInstance(Dependency1).SkipDisposable();
        }
    }
}

[ManualDi]
public class Facade : MonoBehaviour
{
    private Dependency1? _dependency1;
    private Dependency2 _dependency2;

    public void Inject(Dependency1? dependency1, Dependency2 dependency2)
    {
        _dependency1 = dependency1;
        _dependency2 = dependency2;
    }

    public void DoSomething1()
    {
        _dependency1?.DoSomething1();
    }

    public void DoSomething2()
    {
        _dependency2.DoSomething2();
    }
}

class InitialSceneEntryPoint : MonoBehaviourSubordinateEntryPoint<EntryPointData, Facade>
{
    public Dependency2 dependency2;
    public Facade Facade;

    public override void Install(DiContainerBindings b)
    {
        b.Bind<Dependency2>().Default().FromInstance(dependency2);
        b.Bind<Facade>().Default().FromInstance(Facade);
        b.Bind<Startup>().Default().FromConstructor();
        b.QueueStartup<Startup>(o => o.Start());
    }
}
```

And this is an example of how a subordinate entry point on a scene or as a prefab could be initiated

```csharp
public class Data
{
    public string Name { get; set; }
}

[ManualDi]
public class SceneFacade
{
    private readonly Data _data;

    public SceneFacade(Data data) 
    {
        _data = data;
    }

    public void DoSomething() 
    {  
        Console.WriteLine(_data.Name);
    }
}

public class SceneEntryPoint : MonoBehaviourSubordinateEntryPoint<Data, SceneFacade>
{
    public override void Install(DiContainerBindings b)
    {
        b.Bind<Data>().FromInstance(Data!);
        b.Bind<SceneFacade>().Default().FromConstructor();
    }
}

class Example
{
    async Task Run()
    {
        await SceneManager.LoadSceneAsync("TheScene", LoadSceneMode.Additive);
        
        var entryPoint = Object.FindFirstObjectByType<SceneEntryPoint>();
        var data = new Data() { Name = "Charles" };
        var facade = entryPoint.Initiate(data);
        
        facade.DoSomething();
    }
}
```

and this is an example of how you could initiate a subordinate entry point that is part of a prefab


```csharp
class Example : MonoBehaviour
{
    public SceneEntryPoint EntryPointPrefab;

    void Start()
    {        
        var data = new Data() { Name = "Charles" };

        var entryPoint = Instantiate(EntryPointPrefab, transform);
        var facade = entryPoint.Initiate(data);
        
        facade.DoSomething();
    }
}
```

The container provides you with the puzzle pieces necessary. The actual composition of these pieces is up to you to decide.
Feel free to ignore the container classes and implement your custom entry points if you have any special need.

## Hierarchy & GameObject Injection (ManualDiUnityEngineObjectInjector)

For GameObjects and prefabs that contain multiple injectable `MonoBehaviour`s or `ScriptableObject`s, ManualDi provides **`ManualDiUnityEngineObjectInjector`**. It pre-bakes references in the Editor, eliminating runtime reflection and expensive runtime hierarchy traversal (`GetComponentsInChildren`).

### Setting up in the Editor

1. Attach `ManualDiUnityEngineObjectInjector` to a root or sub-root GameObject in your scene or prefab (*Add Component > ManualDi > ManualDi UnityEngine Object Injector*).
2. Ensure components in the hierarchy you want to inject are decorated with `[ManualDiInjectable]` and define an `Inject(...)` method.
3. Click **"Populate Injectables"** in the Inspector.
   - The editor scans child components and populates the `Objects` array.
   - You can also manually drag and drop `ScriptableObject` assets or external references into the `Objects` array.

### Nested Injectors & Hierarchy Segmentation

If your prefab or scene contains nested `ManualDiUnityEngineObjectInjector` components on child GameObjects:
- The parent injector will include the child injector in its `Objects` array.
- The child injector's descendants are excluded from the parent and managed solely by the child injector.
- When re-populating, components that moved under a child injector or had `[ManualDiInjectable]` removed are pruned automatically.

```
Root GameObject (ManualDiUnityEngineObjectInjector) -> Objects: [PlayerController, WeaponSubRoot (Child Injector)]
└── WeaponSubRoot (ManualDiUnityEngineObjectInjector) -> Objects: [Gun, MeleeWeapon]
```

### Injecting at Runtime

Call `injector.Inject(container)` (or `ManualDiInjector.Inject(injector, container)` since the injector is itself `[ManualDiInjectable]`):

```csharp
public class LevelEntryPoint : MonoBehaviourRootEntryPoint
{
    public ManualDiUnityEngineObjectInjector RootInjector;

    public override void Install(DiContainerBindings b)
    {
        // Bind your services...
        b.Bind<IInputService, InputService>().Default().FromConstructor();
        b.Bind<IAudioService, AudioService>().Default().FromConstructor();
        
        // Inject the hierarchy after building the container
        b.QueueStartup(c => RootInjector.Inject(c));
    }
}
```

When `RootInjector.Inject(container)` is called:
- All direct injectable components in `Objects` are injected.
- Any nested child injectors are invoked recursively, injecting their child components.
- Null, destroyed, or missing references are safely skipped.

## Link

Link methods are a great way to interconnect different features right from the container.
The library provides a few, but adding your own custom ones for your use cases is a great way to speed up development.

- `LinkDontDestroyOnLoad`: The GameObject associated with the bound component will have `DontDestroyOnLoad` called on it when the container is bound. Behaviour can be customized with the optional parameters.
- `LinkButtonOnClick(Button button, Action<TConcrete, IDiContainer> onClick)`: Subscribes to `button.onClick` and automatically removes the listener when the container is disposed. *(Requires `com.unity.ugui`)*
- `LinkToggleOnValueChanged(Toggle toggle, Action<TConcrete, IDiContainer, bool> onValueChanged)`: Subscribes to `toggle.onValueChanged` and automatically removes the listener when the container is disposed. *(Requires `com.unity.ugui`)*
- `LinkSliderOnValueChanged(Slider slider, Action<TConcrete, IDiContainer, float> onValueChanged)`: Subscribes to `slider.onValueChanged` and automatically removes the listener when the container is disposed. *(Requires `com.unity.ugui`)*

```csharp
class Installer : MonoBehaviourInstaller
{
    public SomeService SomeService;
    public Button SubmitButton;
    public Toggle MuteToggle;
    public Slider VolumeSlider;

    public override void Install(DiContainerBindings b)
    {
        b.Bind<SomeService>()
            .Default()
            .FromInstance(SomeService)
            .LinkDontDestroyOnLoad()
            // uGUI extensions (require com.unity.ugui):
            .LinkButtonOnClick(SubmitButton, (o, c) => o.OnSubmit())
            .LinkToggleOnValueChanged(MuteToggle, (o, c, isOn) => o.SetMuted(isOn))
            .LinkSliderOnValueChanged(VolumeSlider, (o, c, value) => o.SetVolume(value));
    }
}
```

Note: There is a sample in the package that provides a Tickable system and a LinkTickable extension. This system allows for having Update like behaviour on any class.


# How and why does ManualDi help

## Comparing manual creation and injection to ManualDi 
In order to understand how ManualDi will help you write fewer and better lines of code, let's see the difference between a composition root with and without ManualDi.

Note: For the sake of the example, we will use an API inspired by the Unity3d engine. Keep in mind that the Unity3d engine API is not exactly like the example below.

Imagine you have a very simple game with a gameplay scene and a player
```csharp
var gameplayScene = await SceneManager.LoadSceneAsync("GameplayScene");
var player = await Addressables.InstantiateAsync<Player>("Player");

gameplayScene.Inject(player);
player.Initialize();

...

Addressable.Unload(player);
SceneManager.UnloadScene(gameplayScene);
```

Notice that we are doing manual creation and injection of instances followed up by the required initialization calls each component requires.
Let's add a new piece of functionality to the example and observe how it changes. 

```csharp
var gameplayScene = await SceneManager.LoadSceneAsync("GameplayScene");
var player = await Addressables.InstantiateAsync<Player>("Player");
var saveSystem = new SaveSystem(player);

gameplayScene.Inject(player);
player.Initialize();
await saveSystem.InitializeAsync();
gameplayScene.Initialize();

...

Addressable.Unload(player);
SceneManager.UnloadScene(gameplayScene);
```

Notice that we required to add some new piece of creation of injection on top and then called the associated piece of initialization code below.
Notice that the order of injection and initialization call is very important, those calls cannot be executed in any random way, the order of execution of these methods must be the reverse of dependencies in order to have a logically sound execution.

Let's change the save system to do more work and also handle storing some scene data.

```csharp
var gameplayScene = await SceneManager.LoadSceneAsync("GameplayScene");
var player = await Addressables.InstantiateAsync<Player>("Player");
var saveSystem = new SaveSystem(player, gameplayScene);

gameplayScene.Inject(player);
player.Initialize();
gameplayScene.Initialize();
await saveSystem.InitializeAsync();

...

Addressable.Unload(player);
SceneManager.UnloadScene(gameplayScene);
```

Notice that in order to keep the rule stated above where dependencies are initialized in reverse dependency order, the initialize call has been moved some lines below.
Not following this rule is a common source of bugs given components can use non initialized components.

ManualDi handles all of this automatically, freeing us from maintaining all of it.

Initially, when just two components were present. The equivalent code using ManualDi would be

```csharp
b.Bind<GameplayScene>().Default().FromLoadSceneAsync("GameplayScene");
b.Bind<Player>().Default().FromAddressableInstantiate("Player");
```

Then adding the SaveSystem

```csharp
b.Bind<GameplayScene>().Default().FromLoadSceneAsync("GameplayScene");
b.Bind<Player>().Default().FromAddressableInstantiate("Player");
b.Bind<SaveSystem>().Default().FromConstructor();
```

Notice that the snippet above works for both when the save system interacts with just the player and both the player and scene. This is because ManualDi always runs things in the proper order by taking into account the dependencies of components.

Also notice that all of the disposal responsibilities are also handled by ManualDi without specifying anything about it.
