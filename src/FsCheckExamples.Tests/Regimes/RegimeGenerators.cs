namespace FsCheckExamples.Tests.Regimes;

public record Item(string Name, bool Active);

public static class RegimeGenerators
{
    // Bernoulli(p): true with probability p.
    public static Gen<bool> Bernoulli(double p) =>
        Gen.Choose(0, 9_999).Select(x => x < p * 10_000);

    // Step 1: pick the regime (a fraction p). Point masses at 0 and 1 make "none"/"all" common.
    public static Gen<double> ActiveFraction =
        Gen.Frequency(
            (1, Gen.Constant(0.0)),
            (1, Gen.Constant(1.0)),
            (3, Gen.Choose(0, 100).Select(x => x / 100.0)));

    // Step 2: given p, items are iid. Overall distribution is a mixture over p.
    public static Gen<List<Item>> Items =
        from p in ActiveFraction
        from count in Gen.Choose(0, 20)
        from items in (from name in Gen.Elements("a", "b", "c")
                       from active in Bernoulli(p)
                       select new Item(name, active)).ListOf(count)
        select items;

    public static Gen<List<Item>> NaiveItems =
        (from name in Gen.Elements("a", "b", "c")
         from active in Gen.Elements(true, false)
         select new Item(name, active)).ListOf();
}

public class RegimeTests
{
    static Property Classified(List<Item> xs) =>
        true.ToProperty()
            .Classify(xs.Count == 0, "empty")
            .Classify(xs.Count > 0 && xs.All(i => i.Active), "all active")
            .Classify(xs.Count > 0 && xs.All(i => !i.Active), "none active")
            .Classify(xs.Count > 1 && xs.Any(i => i.Active) && xs.Any(i => !i.Active), "mixed");

    [Fact] public void Regime() => Check.Quick(Prop.ForAll(RegimeGenerators.Items.ToArbitrary(), Classified));
    [Fact] public void Naive()  => Check.Quick(Prop.ForAll(RegimeGenerators.NaiveItems.ToArbitrary(), Classified));
}
