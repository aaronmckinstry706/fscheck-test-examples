namespace FsCheckExamples.Tests.Trees;

// ---------- 1. Fixed-depth nesting ----------
public record Employee(string Name, int Age);
public record Team(string Name, List<Employee> Members);
public record Department(string Name, List<Team> Teams);
public record Company(string Name, List<Department> Departments);

// ---------- 2. Recursive tree ----------
public abstract record FsNode(string Name);
public record FileNode(string Name, long Size) : FsNode(Name);
public record FolderNode(string Name, List<FsNode> Children) : FsNode(Name);

public static class TreeGenerators
{
    public static Gen<string> Name =
        from length in Gen.Choose(1, 8)
        from chars in Gen.Elements("abcdefghijklmnopqrstuvwxyz".ToCharArray()).ArrayOf(length)
        select new string(chars);

    // ---- Fixed depth: each level is built from the level below ----

    public static Gen<Employee> Employee =
        from name in Name
        from age in Gen.Choose(18, 70)
        select new Employee(name, age);

    public static Gen<Team> Team =
        from name in Name
        from count in Gen.Choose(1, 5)
        from members in Employee.ListOf(count)
        select new Team(name, members);

    public static Gen<Department> Department =
        from name in Name
        from count in Gen.Choose(1, 4)
        from teams in Team.ListOf(count)
        select new Department(name, teams);

    public static Gen<Company> Company =
        from name in Name
        from count in Gen.Choose(1, 3)
        from departments in Department.ListOf(count)
        select new Company(name, departments);

    // ---- Recursive: size shrinks each level, size 0 forces a leaf ----

    public static Gen<FsNode> File =
        from name in Name
        from size in Gen.Choose(0, 1_000_000)
        select (FsNode)new FileNode(name, size);

    public static Gen<FsNode> Node(int size)
    {
        if (size <= 0)
            return File;

        Gen<FsNode> folder =
            from name in Name
            from count in Gen.Choose(0, 4)
            from children in Node(size / 2).ListOf(count)
            select (FsNode)new FolderNode(name, children);

        return Gen.OneOf(File, folder);
    }

    // FsCheck passes in its current size (grows from small to large over the run).
    public static Gen<FsNode> Tree = Gen.Sized(Node);
}

public class TreeTests
{
    [Fact]
    public void Company_has_employees_at_every_leaf() =>
        Check.QuickThrowOnFailure(Prop.ForAll(TreeGenerators.Company.ToArbitrary(), c =>
            c.Departments.All(d => d.Teams.All(t => t.Members.Count > 0))));

    [Fact]
    public void Tree_total_size_is_sum_of_files() =>
        Check.QuickThrowOnFailure(Prop.ForAll(TreeGenerators.Tree.ToArbitrary(), t =>
            TotalSize(t) == Files(t).Sum(f => f.Size)));

    [Fact]
    public void Print_samples()
    {
        foreach (var t in TreeGenerators.Tree.Sample(8, 100))
            Console.WriteLine($"depth={Depth(t)} nodes={Count(t)}");
        Console.WriteLine(TreeGenerators.Company.Sample(10, 1).First());
    }

    static long TotalSize(FsNode n) => n switch
    {
        FileNode f => f.Size,
        FolderNode d => d.Children.Sum(TotalSize),
        _ => throw new InvalidOperationException()
    };
    static IEnumerable<FileNode> Files(FsNode n) => n switch
    {
        FileNode f => [f],
        FolderNode d => d.Children.SelectMany(Files),
        _ => []
    };
    static int Depth(FsNode n) => n is FolderNode d ? 1 + d.Children.Select(Depth).DefaultIfEmpty(0).Max() : 0;
    static int Count(FsNode n) => n is FolderNode d ? 1 + d.Children.Sum(Count) : 1;
}
