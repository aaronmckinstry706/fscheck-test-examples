namespace FsCheckExamples.Tests;

/// <summary>
/// One test. Each property is a static predicate over a computed result; the test
/// computes results from a generated <see cref="Scenario"/>, labels each predicate
/// with its own name, and chains them with And. On failure FsCheck throws and
/// reports the labels of the failing properties plus the counterexample.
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

            return Person_age_is_within_bounds(s.Person).Label(nameof(Person_age_is_within_bounds))
                .And(Person_email_contains_lowercased_name(s.Person).Label(nameof(Person_email_contains_lowercased_name)))
                .And(Person_name_is_capitalized(s.Person).Label(nameof(Person_name_is_capitalized)))
                .And(Money_add_is_commutative(sumAB, sumBA).Label(nameof(Money_add_is_commutative)))
                .And(Money_add_zero_is_identity(s.Money, plusZero).Label(nameof(Money_add_zero_is_identity)))
                .And(Money_add_rejects_currency_mismatch(s.Money, s.OtherMoney, mismatch).Label(nameof(Money_add_rejects_currency_mismatch)))
                .And(DateRange_contains_its_endpoints(s.Range).Label(nameof(DateRange_contains_its_endpoints)))
                .And(Reverse_twice_is_identity(s.Xs, reversedTwice).Label(nameof(Reverse_twice_is_identity)))
                .And(Sort_is_ordered(sorted).Label(nameof(Sort_is_ordered)))
                .And(Sort_is_a_permutation(s.Xs, sorted).Label(nameof(Sort_is_a_permutation)));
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

    private static Exception? Try(Action a)
    {
        try { a(); return null; }
        catch (Exception e) { return e; }
    }
}
