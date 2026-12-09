using System.Runtime.CompilerServices;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.FSharp.Core;

namespace FsCheckExamples.Tests;

/// <summary>
/// Assertion collector for one generated input. Properties are static methods (Checks c, inputs...)
/// run via Run(...): each failing check is recorded with the property name, file:line, expression,
/// and a detail string; exceptions are caught per property so the others still run.
/// </summary>
public sealed class Checks
{
    static readonly JsonSerializerOptions Json = new() { IncludeFields = true };

    readonly List<string> failures = [];
    readonly HashSet<string> seenSites = [];
    string? current;

    public bool Failed => failures.Count > 0;

    // ---- Running properties ----
    public void Run<T1>(Action<Checks, T1> property, T1 a1) => Run(property.Method.Name, () => property(this, a1));
    public void Run<T1, T2>(Action<Checks, T1, T2> property, T1 a1, T2 a2) => Run(property.Method.Name, () => property(this, a1, a2));
    public void Run<T1, T2, T3>(Action<Checks, T1, T2, T3> property, T1 a1, T2 a2, T3 a3) => Run(property.Method.Name, () => property(this, a1, a2, a3));

    void Run(string name, Action body)
    {
        current = name;
        try { body(); }
        catch (Exception e)
        {
            var frame = new System.Diagnostics.StackTrace(e, true).GetFrames().FirstOrDefault(f => f.GetFileName() is not null);
            var site = frame is null ? "?" : $"{Path.GetFileName(frame.GetFileName())}:{frame.GetFileLineNumber()}";
            failures.Add($"- {name} at {site}: threw  | {e.GetType().Name}: {e.Message}");
        }
        finally { current = null; }
    }

    // ---- Assertions ----
    public bool That(bool condition, string? detail = null,
        [CallerArgumentExpression(nameof(condition))] string expression = "",
        [CallerMemberName] string member = "",
        [CallerFilePath] string file = "",
        [CallerLineNumber] int line = 0)
    {
        if (condition) return true;
        var site = $"{Path.GetFileName(file)}:{line}";
        if (seenSites.Add(site))   // same check failing repeatedly in a loop: first one only
            failures.Add($"- {current ?? member} at {site}: {expression}" + (detail is null ? "" : $"  | {detail}"));
        return false;
    }

    public bool Equal<T>(T expected, T actual,
        [CallerArgumentExpression(nameof(expected))] string expectedExpr = "",
        [CallerArgumentExpression(nameof(actual))] string actualExpr = "",
        [CallerMemberName] string member = "",
        [CallerFilePath] string file = "",
        [CallerLineNumber] int line = 0) =>
        That(EqualityComparer<T>.Default.Equals(expected, actual),
             $"expected {Show(expected)}, actual {Show(actual)}", $"{expectedExpr} == {actualExpr}", member, file, line);

    public bool SequenceEqual<T>(IEnumerable<T> expected, IEnumerable<T> actual,
        [CallerArgumentExpression(nameof(expected))] string expectedExpr = "",
        [CallerArgumentExpression(nameof(actual))] string actualExpr = "",
        [CallerMemberName] string member = "",
        [CallerFilePath] string file = "",
        [CallerLineNumber] int line = 0) =>
        That(expected.SequenceEqual(actual),
             $"expected {Show(expected)}, actual {Show(actual)}", $"{expectedExpr} ≡ {actualExpr}", member, file, line);

    /// Compact value formatting for detail strings (arrays, records).
    public static string Show<T>(T value) => JsonSerializer.Serialize(value, Json);

    public string Report() => $"{failures.Count} check(s) failed:\n" + string.Join("\n", failures);
}

public sealed class PropertyFailedException(string message) : Exception(message);

public static class Properties
{
    /// Set to the "seed,gamma,size" from a failure report to rerun exactly that case.
    public const string ReplayVariable = "FSCHECK_REPLAY";

    /// <summary>
    /// Runs body over generated inputs. On failure throws the Checks report plus a replay command
    /// (no input dump). With FSCHECK_REPLAY set, runs only that one case.
    /// </summary>
    public static void ForAll<T>(Arbitrary<T> arb, Action<Checks, T> body, [CallerMemberName] string test = "")
    {
        var config = Config.QuickThrowOnFailure;
        if (Environment.GetEnvironmentVariable(ReplayVariable) is { Length: > 0 } replay)
        {
            var parts = replay.Trim('(', ')', ' ').Split(',').Select(x => x.Trim()).ToArray();
            config = config
                .WithReplay(FSharpOption<Replay>.Some(new Replay(
                    new Rnd(ulong.Parse(parts[0]), ulong.Parse(parts[1])),
                    FSharpOption<int>.Some(int.Parse(parts[2])))))
                .WithMaxTest(1);
        }

        string? report = null;
        try
        {
            Check.One(config, Prop.ForAll(arb, (T x) =>
            {
                var c = new Checks();
                body(c, x);
                if (c.Failed) { report = c.Report(); throw new PropertyFailedException(report); }
            }));
        }
        catch (Exception e) when (report is not null && e is not PropertyFailedException)
        {
            var m = Regex.Match(e.Message, @"Replay directly at failing step with \((\d+),\s*(\d+),\s*(\d+)\)");
            var rerun = m.Success
                ? $"Replay: {ReplayVariable}={m.Groups[1]},{m.Groups[2]},{m.Groups[3]} dotnet test --filter \"FullyQualifiedName~{test}\""
                : "Replay: (seed not found in FsCheck output)";
            throw new PropertyFailedException(report + "\n" + rerun);
        }
    }
}
