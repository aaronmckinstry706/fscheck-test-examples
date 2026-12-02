namespace FsCheckExamples.Tests;

/// <summary>
/// Each test is a single call: Check.QuickThrowOnFailure(Prop.ForAll(generator, property)).
/// On a counterexample FsCheck throws, which fails the xUnit test with the shrunk input in the message.
/// </summary>
public class PropertyTests
{
    [Fact]
    public void Person_age_is_within_bounds() =>
        Check.QuickThrowOnFailure(Prop.ForAll(Generators.Person(), p => p.Age is >= 0 and <= 120));

    [Fact]
    public void Person_email_contains_lowercased_name() =>
        Check.QuickThrowOnFailure(Prop.ForAll(Generators.Person(), p => p.Email.StartsWith(p.Name.ToLowerInvariant() + "@")));

    [Fact]
    public void Person_name_is_capitalized() =>
        Check.QuickThrowOnFailure(Prop.ForAll(Generators.Name(), n => char.IsUpper(n[0])));

    [Fact]
    public void Money_add_is_commutative() =>
        Check.QuickThrowOnFailure(Prop.ForAll(Generators.SameCurrencyPair(), t => t.Item1.Add(t.Item2) == t.Item2.Add(t.Item1)));

    [Fact]
    public void Money_add_zero_is_identity() =>
        Check.QuickThrowOnFailure(Prop.ForAll(Generators.Money(), m => m.Add(m with { Amount = 0m }) == m));

    [Fact]
    public void Money_add_rejects_currency_mismatch() =>
        Check.QuickThrowOnFailure(Prop.ForAll(Generators.Money(), Generators.Money(), (a, b) =>
            a.Currency == b.Currency || Throws<InvalidOperationException>(() => a.Add(b))));

    [Fact]
    public void DateRange_contains_its_endpoints() =>
        Check.QuickThrowOnFailure(Prop.ForAll(Generators.DateRange(), r => r.Contains(r.Start) && r.Contains(r.End) && r.Days >= 0));

    [Fact]
    public void Reverse_twice_is_identity() =>
        Check.QuickThrowOnFailure(Prop.ForAll(Generators.IntArray(), xs => xs.Reverse().Reverse().SequenceEqual(xs)));

    [Fact]
    public void Sort_is_ordered_and_a_permutation() =>
        Check.QuickThrowOnFailure(Prop.ForAll(Generators.IntArray(), xs =>
        {
            var sorted = xs.Order().ToArray();
            return sorted.Zip(sorted.Skip(1)).All(p => p.First <= p.Second)
                && sorted.Length == xs.Length
                && !sorted.Except(xs).Any();
        }));

    private static bool Throws<TEx>(Action a) where TEx : Exception
    {
        try { a(); return false; }
        catch (TEx) { return true; }
    }
}
