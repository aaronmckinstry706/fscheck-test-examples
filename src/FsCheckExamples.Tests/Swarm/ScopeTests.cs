namespace FsCheckExamples.Tests.Swarm;

public class ScopeTests
{
    const string Members = "$.Departments[].Teams[].Members";
    const string Member = Members + "[]";

    // Stage 1: one department, one team; only member count and Active vary.
    static readonly Scope Stage1 = Scope.PinnedByDefault()
        .Count(Members, 1, 4)
        .Vary(Member + ".Active");

    // Stage 2: + Role varies, but Intern isn't implemented yet; + several teams per department.
    static readonly Scope Stage2 = Scope.PinnedByDefault()
        .Count("$.Departments[].Teams", 1, 3, resample: true)
        .Count(Members, 1, 4)
        .Vary(Member + ".Active")
        .Vary(Member + ".Role", Role.Engineer, Role.Manager);

    // Stage 3: whole team subtree open, still no Interns.
    static readonly Scope Stage3 = Scope.PinnedByDefault()
        .VaryAll("$.Departments[].Teams")
        .Vary(Member + ".Role", Role.Engineer, Role.Manager);

    static void Show(string title, Scope scope)
    {
        Console.WriteLine($"== {title}");
        foreach (var c in SwarmGen.For<Company>(scope).Sample(3, 20))
            foreach (var d in c.Departments)
                foreach (var t in d.Teams)
                    Console.WriteLine($"  dept '{d.Name}' team '{t.Name}': " +
                        string.Join(" ", t.Members.Select(m => $"[{m.Name},{m.Age},{(m.Active ? "A" : "-")},{m.Role}]")));
    }

    [Fact] public void Stage1_samples() => Show("stage 1", Stage1);
    [Fact] public void Stage2_samples() => Show("stage 2", Stage2);
    [Fact] public void Stage3_samples() => Show("stage 3", Stage3);

    [Fact]
    public void No_interns_until_implemented() =>
        Check.QuickThrowOnFailure(Prop.ForAll(SwarmGen.For<Company>(Stage3).ToArbitrary(), c =>
            c.Departments.SelectMany(d => d.Teams).SelectMany(t => t.Members).All(m => m.Role != Role.Intern)));

    [Fact]
    public void Typo_fails_fast()
    {
        var ex = Assert.Throws<ArgumentException>(() => SwarmGen.For<Company>(
            Scope.PinnedByDefault().Vary(Members + "[].Actve").Pin(Member + ".Age", "forty")));
        Console.WriteLine("== typo\n" + ex.Message);
    }
}
