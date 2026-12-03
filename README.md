# fscheck-test-examples

.NET 10 xUnit test library (`FsCheckExamples.Tests.dll`) using FsCheck 3 property tests.

- `Generators.cs` — static class of `Arbitrary<T>` factories built from `Gen` combinators.
- `PropertyTests.cs` — one `[Fact]`: generates a `Scenario`, computes results, passes each to a static `bool` property, `Labeled(prop(...))` (label = method name via `CallerArgumentExpression`), chains with `.And(...)`, runs via `Check.QuickThrowOnFailure`.
- `Domain.cs` — sample types under test.

```
dotnet build   # -> src/FsCheckExamples.Tests/bin/Debug/net10.0/FsCheckExamples.Tests.dll
dotnet test
```

## Nested and recursive generators (`Trees/`)

Plain FsCheck patterns, no reflection.

- **Fixed-depth nesting** (`Company → Department → Team → Employee`): one `Gen<T>` per type, built from the level below.
  Child collections are "pick a count, then `ListOf(count)`". Static fields must be declared after the generators they use.
- **Recursive tree** (`FolderNode`/`FileNode`): `Gen.Sized(Node)`, recursing with `size / 2`; size 0 forces a leaf,
  so depth ≤ ~log₂(size). Subtype results need an explicit `(FsNode)` cast (`Gen<T>` isn't covariant).

```csharp
public static Gen<FsNode> Node(int size)
{
    if (size <= 0) return File;
    Gen<FsNode> folder =
        from name in Name
        from count in Gen.Choose(0, 4)
        from children in Node(size / 2).ListOf(count)
        select (FsNode)new FolderNode(name, children);
    return Gen.OneOf(File, folder);
}
public static Gen<FsNode> Tree = Gen.Sized(Node);
```

## Regime (mixture) generators (`Regimes/`)

Independent per-element generation makes "all items have X" / "no item has X" exponentially rare (2^-k).
Fix: sample a hidden regime parameter first, then generate elements independently given it.

```csharp
public static Gen<double> ActiveFraction = Gen.Frequency(
    (1, Gen.Constant(0.0)), (1, Gen.Constant(1.0)), (3, Gen.Choose(0, 100).Select(x => x / 100.0)));

public static Gen<List<Item>> Items =
    from p in ActiveFraction
    from count in Gen.Choose(0, 20)
    from items in (from name in Gen.Elements("a", "b", "c")
                   from active in Bernoulli(p)
                   select new Item(name, active)).ListOf(count)
    select items;
```

`RegimeTests` runs both this and a naive generator through `Classify` and prints the class distribution
(`Check.Quick`; these tests report, they don't assert). Typical run:

| class | naive | regime |
|---|---|---|
| mixed | ~85–90% | ~45% |
| none active | ~2–6% | ~30% |
| all active | ~2–6% | ~20% |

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
