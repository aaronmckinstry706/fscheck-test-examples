namespace FsCheckExamples.Tests;

/// <summary>
/// Each property is a static method (Checks c, inputs...) that runs the computation under test
/// and asserts on it. One generated test runs them all; a failure lists every failing check and
/// a replay command (FsCheck seed) that reruns exactly that case.
/// </summary>
public class PropertyTests
{
    [Fact]
    public void All_properties_hold() =>
        Properties.ForAll(Generators.Scenario(), (c, s) =>
        {
            c.Run(Person_age_is_within_bounds, s.Person);
            c.Run(Person_email_contains_lowercased_name, s.Person);
            c.Run(Person_name_is_capitalized, s.Person);
            c.Run(Money_add_is_commutative, s.SameCurrency.A, s.SameCurrency.B);
            c.Run(Money_add_zero_is_identity, s.Money);
            c.Run(Money_add_rejects_currency_mismatch, s.Money, s.OtherMoney);
            c.Run(DateRange_contains_its_endpoints, s.Range);
            c.Run(Reverse_twice_is_identity, s.Xs);
            c.Run(Sort_is_ordered, s.Xs);
            c.Run(Sort_is_a_permutation, s.Xs);
        });

    // ---- Code under test (stand-in) ----
    static int[] Sort(int[] xs) => xs.Order().ToArray();

    // ---- Properties ----

    static void Person_age_is_within_bounds(Checks c, Person p) =>
        c.That(p.Age is >= 0 and <= 120, $"Age={p.Age}");

    static void Person_email_contains_lowercased_name(Checks c, Person p) =>
        c.That(p.Email.StartsWith(p.Name.ToLowerInvariant() + "@", StringComparison.Ordinal),
               $"Name={p.Name}, Email={p.Email}");

    static void Person_name_is_capitalized(Checks c, Person p) =>
        c.That(p.Name.Length > 0 && char.IsUpper(p.Name[0]), $"Name={Checks.Show(p.Name)}");

    static void Money_add_is_commutative(Checks c, Money a, Money b) => c.Equal(a.Add(b), b.Add(a));

    static void Money_add_zero_is_identity(Checks c, Money m) => c.Equal(m, m.Add(m with { Amount = 0m }));

    static void Money_add_rejects_currency_mismatch(Checks c, Money a, Money b)
    {
        Exception? thrown = null;
        try { a.Add(b); } catch (Exception e) { thrown = e; }
        if (a.Currency == b.Currency)
            c.That(thrown is null, $"same currency {a.Currency} but threw {thrown?.GetType().Name}");
        else
            c.That(thrown is InvalidOperationException, $"{a.Currency} + {b.Currency} threw {thrown?.GetType().Name ?? "nothing"}");
    }

    static void DateRange_contains_its_endpoints(Checks c, DateRange r)
    {
        c.That(r.Contains(r.Start), $"Start={r.Start:O}");
        c.That(r.Contains(r.End), $"End={r.End:O}");
        c.That(r.Days >= 0, $"Days={r.Days}");
    }

    static void Reverse_twice_is_identity(Checks c, int[] xs) =>
        c.SequenceEqual(xs, xs.Reverse().Reverse().ToArray());

    static void Sort_is_ordered(Checks c, int[] xs)
    {
        var sorted = Sort(xs);
        for (var i = 1; i < sorted.Length; i++)
            if (!c.That(sorted[i - 1] <= sorted[i], $"sorted={Checks.Show(sorted)}, i={i}"))
                break;
    }

    static void Sort_is_a_permutation(Checks c, int[] xs)
    {
        var sorted = Sort(xs);
        var before = xs.CountBy(x => x).ToDictionary();
        var after = sorted.CountBy(x => x).ToDictionary();
        var missing = before.Where(kv => after.GetValueOrDefault(kv.Key) < kv.Value).Select(kv => kv.Key).ToArray();
        var extra = after.Where(kv => before.GetValueOrDefault(kv.Key) < kv.Value).Select(kv => kv.Key).ToArray();
        c.That(missing.Length == 0 && extra.Length == 0,
               $"sorted={Checks.Show(sorted)}, missing {Checks.Show(missing)}, extra {Checks.Show(extra)}");
    }
}
