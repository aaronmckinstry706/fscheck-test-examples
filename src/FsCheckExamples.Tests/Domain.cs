namespace FsCheckExamples.Tests;

/// <summary>Sample domain types exercised by the property tests.</summary>
public sealed record Person(string Name, int Age, string Email);

public sealed record Money(decimal Amount, string Currency)
{
    public Money Add(Money other)
    {
        if (other.Currency != Currency)
            throw new InvalidOperationException($"Currency mismatch: {Currency} vs {other.Currency}");
        return this with { Amount = Amount + other.Amount };
    }
}

public sealed record DateRange(DateOnly Start, DateOnly End)
{
    public int Days => End.DayNumber - Start.DayNumber;
    public bool Contains(DateOnly d) => d >= Start && d <= End;
}

/// <summary>Composite generated input: one instance feeds every property in the single test.</summary>
public sealed record Scenario(
    Person Person,
    Money Money,
    Money OtherMoney,
    (Money A, Money B) SameCurrency,
    DateRange Range,
    int[] Xs);
