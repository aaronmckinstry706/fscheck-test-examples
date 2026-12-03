# fscheck-test-examples

.NET 10 xUnit test library (`FsCheckExamples.Tests.dll`) using FsCheck 3 property tests.

- `Generators.cs` — static class of `Arbitrary<T>` factories built from `Gen` combinators.
- `PropertyTests.cs` — one `[Fact]`: generates a `Scenario`, computes results, passes each to a static `bool` property, `Labeled(prop(...))` (label = method name via `CallerArgumentExpression`), chains with `.And(...)`, runs via `Check.QuickThrowOnFailure`.
- `Domain.cs` — sample types under test.

```
dotnet build   # -> src/FsCheckExamples.Tests/bin/Debug/net10.0/FsCheckExamples.Tests.dll
dotnet test
```

## Scoped structural generator (`Swarm/`)

`SwarmGen.For<T>(scope)` generates a record tree in two phases: sample a policy per field path
(`$.Departments[].Teams[].Members[].Active` → all true / none true / mixed / fixed / edge values / list sizes),
then generate conditioned on it. Lists can resample policies per instance, so sibling subtrees get different regimes.

`Scope` restricts what varies, for partially implemented code:

```csharp
Scope.PinnedByDefault()
    .Count("$.Departments[].Teams[].Members", 1, 4)
    .Vary("$.Departments[].Teams[].Members[].Active")
    .Vary("$.Departments[].Teams[].Members[].Role", Role.Engineer, Role.Manager)
    .VaryAll("$.Departments[].Teams");
```

Unknown paths and type mismatches throw at construction, listing valid paths.
Supported field types: `bool`, enums, `int`, `string`, `List<T>`, records/classes with a constructor. No recursive types, no shrinking.
