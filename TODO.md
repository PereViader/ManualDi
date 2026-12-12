# TODO

## Unity 7 / Roslyn 4.4+ Upgrade

### C# 11 `file`-local type support in source generators (from #158)
Unity 6 (through 6.3) ships Roslyn 4.3 and C# 9.0, so `Microsoft.CodeAnalysis.CSharp` is currently pinned to `4.3.0` (which does not include `SyntaxKind.FileKeyword` or `INamedTypeSymbol.IsFileLocal`).

Once Unity 7 upgrades Roslyn (`Microsoft.CodeAnalysis.CSharp` >= `4.4.0`) and C# 11+ is supported:

1. **Skip `file`-local types in `GeneratorHelpers.IsValidClassSyntax`** (both `ManualDi.Sync.Generators` and `ManualDi.Async.Generators`):
   - Reject declarations with `SyntaxKind.FileKeyword` alongside `SyntaxKind.StaticKeyword` to filter out direct `[ManualDi]` / `[ManualDiInjectable]` `file class` declarations at the syntax stage.
2. **Check `INamedTypeSymbol.IsFileLocal` in `GeneratorHelpers.GetSymbolAccessibility`**:
   - A C# 11 `file class` reports `DeclaredAccessibility == Accessibility.Internal` and `IsFileLocal == true`, which causes the generators to emit a separate `.g.cs` referencing the file-local type (CS0246).
   - Check `IsFileLocal` on `symbol` (when `INamedTypeSymbol`) and on every `ContainingType` in the nesting chain, returning `Accessibility.Private` if any type in the chain is file-local. This covers:
     - Direct `file class`
     - `file partial class` where `[ManualDi]` / `[ManualDiInjectable]` is placed on a partial declaration that omits the `file` modifier
     - `public` / `internal` types nested inside `file class`, `file struct`, `file record`, or `file interface` (at any nesting depth)
3. **Add unit tests** in both `ManualDi.Sync.Tests` and `ManualDi.Async.Tests` covering all the cases above for both `ManualDiSourceGenerator` and `ManualDiInjectableSourceGenerator`.
