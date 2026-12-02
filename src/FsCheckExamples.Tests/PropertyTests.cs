using System.Runtime.CompilerServices;

namespace FsCheckExamples.Tests;

/// <summary>
/// One test. Each property is a static predicate over a computed result; the test
/// computes results from a generated <see cref="Scenario"/>, labels each predicate
/// with its own method name (via CallerArgumentExpression in Labeled), and chains
/// them with And. On failure FsCheck throws and reports the failing labels plus the
/// counterexample.
/// </summary>
public class PropertyTests
{
    [Fact]
    public void All_properties_hold() =>
        Check.QuickThrowOnFailure(Prop.ForAll(Generators.Scenario(), s =>
        {
            // Computations under test.
            var (a, b) = s.SameCurrency;
            var sumAB = a.Add(b);
            var sumBA = b.Add(a);
            var plusZero = s.Money.Add(s.Money with { Amount = 0m });
            var mismatch = Try(() => s.Money.Add(s.OtherMoney));
            var reversedTwice = s.Xs.Reverse().Reverse().ToArray();
            var sorted = s.Xs.Order().ToArray();

            return Labeled(Person_age_is_within_bounds(s.Person))
                .And(Labeled(Person_email_contains_lowercased_name(s.Person)))
                .And(Labeled(Person_name_is_capitalized(s.Person)))
                .And(Labeled(Money_add_is_commutative(sumAB, sumBA)))
                .And(Labeled(Money_add_zero_is_identity(s.Money, plusZero)))
                .And(Labeled(Money_add_rejects_currency_mismatch(s.Money, s.OtherMoney, mismatch)))
                .And(Labeled(DateRange_contains_its_endpoints(s.Range)))
                .And(Labeled(Reverse_twice_is_identity(s.Xs, reversedTwice)))
                .And(Labeled(Sort_is_ordered(sorted)))
                .And(Labeled(Sort_is_a_permutation(s.Xs, sorted)));
        }));

    // ---- Properties: pure predicates over results ----

    public static bool Person_age_is_within_bounds(Person p) => p.Age is >= 0 and <= 120;

    public static bool Person_email_contains_lowercased_name(Person p) =>
        p.Email.StartsWith(p.Name.ToLowerInvariant() + "@", StringComparison.Ordinal);

    public static bool Person_name_is_capitalized(Person p) => char.IsUpper(p.Name[0]);

    public static bool Money_add_is_commutative(Money ab, Money ba) => ab == ba;

    public static bool Money_add_zero_is_identity(Money m, Money mPlusZero) => mPlusZero == m;

    public static bool Money_add_rejects_currency_mismatch(Money a, Money b, Exception? thrown) =>
        a.Currency == b.Currency ? thrown is null : thrown is InvalidOperationException;

    public static bool DateRange_contains_its_endpoints(DateRange r) =>
        r.Contains(r.Start) && r.Contains(r.End) && r.Days >= 0;

    public static bool Reverse_twice_is_identity(int[] xs, int[] reversedTwice) => reversedTwice.SequenceEqual(xs);

    public static bool Sort_is_ordered(int[] sorted) => sorted.Zip(sorted.Skip(1)).All(p => p.First <= p.Second);

    public static bool Sort_is_a_permutation(int[] xs, int[] sorted) =>
        xs.CountBy(x => x).OrderBy(g => g.Key).SequenceEqual(sorted.CountBy(x => x).OrderBy(g => g.Key));

    /// <summary>
    /// Converts a property result to a <see cref="Property"/> labeled with the name of the
    /// method that produced it, taken from the call site: Labeled(Foo(x)) -> label "Foo".
    /// </summary>
    private static Property Labeled(bool result, [CallerArgumentExpression(nameof(result))] string expression = "")
    {
        var paren = expression.IndexOf('(');
        return result.Label(paren > 0 ? expression[..paren].Trim() : expression);
    }

    private static Exception? Try(Action a)
    {
        try { a(); return null; }
        catch (Exception e) { return e; }
    }
}
