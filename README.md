# fscheck-test-examples

.NET 10 xUnit test library (`FsCheckExamples.Tests.dll`) using FsCheck 3 property tests.

- `Generators.cs` — static class of `Arbitrary<T>` factories built from `Gen` combinators.
- `PropertyTests.cs` — each `[Fact]` is one call: `Check.QuickThrowOnFailure(Prop.ForAll(Generators.X(), predicate))`.
- `Domain.cs` — sample types under test.

```
dotnet build   # -> src/FsCheckExamples.Tests/bin/Debug/net10.0/FsCheckExamples.Tests.dll
dotnet test
```
