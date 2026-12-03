using System.Collections;
using System.Collections.Immutable;

namespace FsCheckExamples.Tests.Swarm;

// ---------- Policies: the category chosen for one field path ----------
public abstract record Policy;
public sealed record PickFrom(object[] Allowed) : Policy
{ public override string ToString() => $"PickFrom{{{string.Join(",", Allowed)}}}"; }
public sealed record Fixed(object Value) : Policy
{ public override string ToString() => $"Fixed({(Value is "" ? "\"\"" : Value)})"; }
public sealed record Free(Gen<object> Values, string Label) : Policy
{ public override string ToString() => $"Free({Label})"; }
public sealed record Count(int Min, int Max, bool Resample) : Policy
{ public override string ToString() => $"Count({Min}..{Max}{(Resample ? ", resample" : "")})"; }

/// <summary>
/// Which paths may vary, and how. Unlisted paths are pinned (or fully varied, for VaryByDefault).
/// Precedence: exact path rule > longest VaryAll prefix > default.
/// </summary>
public sealed class Scope
{
    internal readonly Dictionary<string, (Type? Expected, Func<Type, Gen<Policy>> Policy)> Exact = new();
    internal readonly List<string> Subtrees = new();
    internal bool VaryUnlisted;

    public static Scope PinnedByDefault() => new() { VaryUnlisted = false };
    public static Scope VaryByDefault() => new() { VaryUnlisted = true };

    /// Full set of categories for this path (any type).
    public Scope Vary(string path) => Set(path, null, SwarmGen.FullPolicy);

    /// Vary, but only over these values (e.g. enum cases you've implemented so far).
    public Scope Vary<T>(string path, params T[] allowed) =>
        Set(path, typeof(T), _ => SwarmGen.RestrictedPolicy(allowed.Cast<object>().ToArray()));

    /// Every instance at this path gets this value.
    public Scope Pin<T>(string path, T value) =>
        Set(path, typeof(T), _ => Gen.Constant((Policy)new Fixed(value!)));

    /// List length range; resample = each list instance draws its own sub-plan.
    public Scope Count(string path, int min, int max, bool resample = false) =>
        Set(path, typeof(IList), _ => Gen.Constant((Policy)new Count(min, max, resample)));

    /// Everything at or below this path varies with full categories (exact rules still win).
    public Scope VaryAll(string prefix) { Subtrees.Add(prefix); return this; }

    Scope Set(string path, Type? expected, Func<Type, Gen<Policy>> policy)
    { Exact[path] = (expected, policy); return this; }

    internal Gen<Policy> PolicyFor(string path, Type t)
    {
        if (Exact.TryGetValue(path, out var rule)) return rule.Policy(t);
        if (VaryUnlisted || Subtrees.Any(p => path == p || path.StartsWith(p + ".") || path.StartsWith(p + "[]")))
            return SwarmGen.FullPolicy(t);
        return Gen.Constant(SwarmGen.PinnedDefault(t));
    }

    /// Fail fast on typos and type mismatches.
    internal void Validate(IReadOnlyDictionary<string, Type> paths)
    {
        var errors = new List<string>();
        foreach (var (path, rule) in Exact)
        {
            if (!paths.TryGetValue(path, out var actual)) errors.Add($"unknown path '{path}'");
            else if (rule.Expected is { } e && !e.IsAssignableFrom(actual)) errors.Add($"'{path}' is {actual.Name}, rule expects {e.Name}");
        }
        foreach (var p in Subtrees.Where(p => !paths.ContainsKey(p))) errors.Add($"unknown subtree '{p}'");
        if (errors.Count > 0)
            throw new ArgumentException(string.Join("\n", errors) + "\nValid paths:\n  " + string.Join("\n  ", paths.Keys));
    }
}

public static class SwarmGen
{
    public static Gen<T> For<T>(Scope? scope = null) => ForWithPlan<T>(scope).Select(x => x.Value);

    public static Gen<(T Value, ImmutableSortedDictionary<string, Policy> Plan)> ForWithPlan<T>(Scope? scope = null)
    {
        scope ??= Scope.VaryByDefault();
        scope.Validate(Paths(typeof(T), "$"));
        return from plan in SamplePlan(typeof(T), "$", scope)
               from value in Build(typeof(T), "$", plan, scope)
               select ((T)value, plan);
    }

    /// All field paths under a type, with their types.
    public static IReadOnlyDictionary<string, Type> Paths(Type t, string path)
    {
        var result = new SortedDictionary<string, Type> { [path] = t };
        if (IsList(t, out var elem))
            foreach (var kv in Paths(elem, path + "[]")) result[kv.Key] = kv.Value;
        else if (!IsLeaf(t))
            foreach (var p in Ctor(t).GetParameters())
                foreach (var kv in Paths(p.ParameterType, path + "." + p.Name)) result[kv.Key] = kv.Value;
        return result;
    }

    // ---------- Policy generators ----------
    internal static Gen<Policy> FullPolicy(Type t)
    {
        if (IsList(t, out _)) return CountPolicy;
        if (t == typeof(bool)) return FinitePolicy([false, true]);
        if (t.IsEnum) return FinitePolicy(Enum.GetValues(t).Cast<object>().ToArray());
        if (t == typeof(int)) return IntPolicy;
        if (t == typeof(string)) return StringPolicy;
        throw new NotSupportedException(t.Name);
    }

    internal static Gen<Policy> RestrictedPolicy(object[] allowed)
    {
        var t = allowed[0].GetType();
        if (t == typeof(bool) || t.IsEnum) return FinitePolicy(allowed);
        var values = Gen.Elements(allowed);
        return Gen.OneOf(
            from v in values select (Policy)new Fixed(v),
            Gen.Constant((Policy)new Free(values, $"one of {allowed.Length}")));
    }

    internal static Policy PinnedDefault(Type t)
    {
        if (IsList(t, out _)) return new Count(1, 1, false);
        if (t == typeof(bool)) return new Fixed(false);
        if (t.IsEnum) return new Fixed(Enum.GetValues(t).GetValue(0)!);
        if (t == typeof(int)) return new Fixed(0);
        if (t == typeof(string)) return new Fixed("a");
        throw new NotSupportedException(t.Name);
    }

    static Gen<Policy> FinitePolicy(object[] domain) =>
        from mask in Gen.Elements(true, false).ArrayOf(domain.Length)
        where mask.Any(b => b)
        select (Policy)new PickFrom(domain.Where((_, i) => mask[i]).ToArray());

    static readonly int[] IntEdges = [0, 1, -1, int.MinValue, int.MaxValue];
    static readonly Gen<object> SmallInt = Gen.Choose(-100, 100).Select(x => (object)x);
    static readonly Gen<object> EdgeInt = Gen.Elements(IntEdges).Select(x => (object)x);
    static readonly Gen<Policy> IntPolicy = Gen.Frequency(
        (1, from v in Gen.OneOf(EdgeInt, SmallInt) select (Policy)new Fixed(v)),
        (1, Gen.Constant((Policy)new Free(EdgeInt, "edges"))),
        (2, Gen.Constant((Policy)new Free(SmallInt, "-100..100"))));

    static readonly Gen<object> RandomString =
        from n in Gen.Choose(1, 6)
        from cs in Gen.Elements("abcxyz".ToCharArray()).ArrayOf(n)
        select (object)new string(cs);
    static readonly Gen<Policy> StringPolicy = Gen.Frequency(
        (1, Gen.Constant((Policy)new Fixed(""))),
        (1, from s in RandomString select (Policy)new Fixed(s)),
        (2, Gen.Constant((Policy)new Free(RandomString, "random"))));

    static readonly Gen<Policy> CountPolicy =
        from range in Gen.Frequency(
            (1, Gen.Constant((0, 0))),
            (2, Gen.Constant((1, 1))),
            (7, Gen.Constant((2, 4))))
        from resample in Gen.Elements(false, true)
        select (Policy)new Count(range.Item1, range.Item2, resample);

    // ---------- Phase 1: plan ----------
    static Gen<ImmutableSortedDictionary<string, Policy>> SamplePlan(Type t, string path, Scope scope)
    {
        if (IsList(t, out var elem))
            return Merge([Single(path, scope.PolicyFor(path, t)), SamplePlan(elem, path + "[]", scope)]);
        if (IsLeaf(t))
            return Single(path, scope.PolicyFor(path, t));
        return Merge(Ctor(t).GetParameters().Select(p => SamplePlan(p.ParameterType, path + "." + p.Name, scope)));
    }

    // ---------- Phase 2: build ----------
    static Gen<object> Build(Type t, string path, ImmutableSortedDictionary<string, Policy> plan, Scope scope)
    {
        if (IsList(t, out var elem))
        {
            var c = (Count)plan[path];
            var elemPath = path + "[]";
            var subPlan = c.Resample ? SamplePlan(elem, elemPath, scope) : Gen.Constant(plan);
            return from sub in subPlan
                   from n in Gen.Choose(c.Min, c.Max)
                   from items in Build(elem, elemPath, plan.SetItems(sub), scope).ListOf(n)
                   select MakeList(elem, items);
        }
        if (IsLeaf(t))
            return plan[path] switch
            {
                PickFrom p => Gen.Elements(p.Allowed),
                Fixed f => Gen.Constant(f.Value),
                Free f => f.Values,
                var p => throw new InvalidOperationException($"{path}: {p}")
            };

        var ctor = Ctor(t);
        var args = ctor.GetParameters()
            .Aggregate(Gen.Constant(ImmutableList<object>.Empty),
                (acc, p) => from xs in acc
                            from x in Build(p.ParameterType, path + "." + p.Name, plan, scope)
                            select xs.Add(x));
        return args.Select(a => ctor.Invoke(a.ToArray()));
    }

    // ---------- Helpers ----------
    static bool IsLeaf(Type t) => t == typeof(bool) || t.IsEnum || t == typeof(int) || t == typeof(string);

    static Gen<ImmutableSortedDictionary<string, Policy>> Single(string path, Gen<Policy> g) =>
        g.Select(p => ImmutableSortedDictionary<string, Policy>.Empty.Add(path, p));

    static Gen<ImmutableSortedDictionary<string, Policy>> Merge(IEnumerable<Gen<ImmutableSortedDictionary<string, Policy>>> gens) =>
        gens.Aggregate(Gen.Constant(ImmutableSortedDictionary<string, Policy>.Empty),
            (acc, g) => from a in acc from b in g select a.SetItems(b));

    static bool IsList(Type t, out Type elem)
    {
        var ok = t.IsGenericType && t.GetGenericTypeDefinition() == typeof(List<>);
        elem = ok ? t.GetGenericArguments()[0] : typeof(void);
        return ok;
    }

    static System.Reflection.ConstructorInfo Ctor(Type t) =>
        t.GetConstructors().OrderByDescending(c => c.GetParameters().Length).First();

    static object MakeList(Type elem, List<object> items)
    {
        var list = (IList)Activator.CreateInstance(typeof(List<>).MakeGenericType(elem))!;
        foreach (var x in items) list.Add(x);
        return list;
    }
}
