namespace FsCheckExamples.Tests;

/// <summary>
/// FsCheck data generators. Each member returns an <see cref="Arbitrary{T}"/>
/// built from <see cref="Gen"/> combinators (with optional shrinker).
/// </summary>
public static class Generators
{
    private static readonly string[] Currencies = ["USD", "EUR", "GBP", "JPY"];

    public static Arbitrary<string> Name() =>
        Gen.Elements("abcdefghijklmnopqrstuvwxyz".ToCharArray())
           .ArrayOf()
           .Where(cs => cs.Length is >= 1 and <= 20)
           .Select(cs => char.ToUpperInvariant(cs[0]) + new string(cs[1..]))
           .ToArbitrary();

    public static Arbitrary<Person> Person() =>
        (from name in Name().Generator
         from age in Gen.Choose(0, 120)
         from domain in Gen.Elements("example.com", "test.org", "mail.net")
         select new Person(name, age, $"{name.ToLowerInvariant()}@{domain}"))
        .ToArbitrary();

    public static Arbitrary<string> Currency() => Gen.Elements(Currencies).ToArbitrary();

    /// <summary>Money with 2-decimal precision, amount in [-1_000_000.00, 1_000_000.00].</summary>
    public static Arbitrary<Money> Money() =>
        (from cents in Gen.Choose(-100_000_000, 100_000_000)
         from currency in Currency().Generator
         select new Money(cents / 100m, currency))
        .ToArbitrary();

    /// <summary>Two Money values sharing one currency.</summary>
    public static Arbitrary<(Money, Money)> SameCurrencyPair() =>
        (from currency in Currency().Generator
         from a in Gen.Choose(-100_000_000, 100_000_000)
         from b in Gen.Choose(-100_000_000, 100_000_000)
         select (new Money(a / 100m, currency), new Money(b / 100m, currency)))
        .ToArbitrary();

    public static Arbitrary<DateOnly> Date() =>
        Gen.Choose(new DateOnly(1900, 1, 1).DayNumber, new DateOnly(2100, 12, 31).DayNumber)
           .Select(DateOnly.FromDayNumber)
           .ToArbitrary();

    /// <summary>Valid ranges only: Start &lt;= End.</summary>
    public static Arbitrary<DateRange> DateRange() =>
        (from a in Date().Generator
         from b in Date().Generator
         select a <= b ? new DateRange(a, b) : new DateRange(b, a))
        .ToArbitrary();

    /// <summary>Int lists with FsCheck's default shrinker for lists.</summary>
    public static Arbitrary<int[]> IntArray() =>
        ArbMap.Default.ArbFor<int[]>();

    public static Arbitrary<Scenario> Scenario() =>
        (from person in Person().Generator
         from money in Money().Generator
         from other in Money().Generator
         from pair in SameCurrencyPair().Generator
         from range in DateRange().Generator
         from xs in IntArray().Generator
         select new Scenario(person, money, other, pair, range, xs))
        .ToArbitrary();
}
