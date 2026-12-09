using System.Collections.Immutable;
using System.Reflection;
using System.Runtime.Loader;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Text;
using VerificationGlue.Mocks.Generator;

namespace VerificationGlue.Tests.Generator.Specs;

/// <summary>
/// The registration shape sweep that docs/design/tests-shape-sweep.md describes. It compiles the classes of
/// <see cref="ShapeSweep"/>, and checks that the registration of each combination compiles with no warning, registers
/// its tests, and runs each with its attributes and arguments. It writes one line for each combination it tried.
/// </summary>
public class ShapeSweepSpecs
{
    private const string SharedPath = "/repo/Tests/Shared.cs";

    [VerifyTest]
    public void Combines_each_class_feature_with_each_return_type_data_kind_parameter_and_attribute()
    {
        var classes = ShapeSweep.Classes;
        var methods = classes.SelectMany(sweepClass => sweepClass.Methods.Select(method => (sweepClass.Features, Method: method))).ToList();

        Assert.Equal(32, classes.Select(sweepClass => sweepClass.Features).Distinct().Count());
        Assert.Equal(800, methods.Count);
        Assert.Equal(150, methods.Select(entry => entry.Method).Distinct().Count());
        Assert.Equal(800, methods.Select(entry => (entry.Features, entry.Method.Return, entry.Method.Data)).Distinct().Count());
        Assert.Equal(192, methods.Select(entry => (entry.Features, entry.Method.Parameter, entry.Method.Attributes)).Distinct().Count());
    }

    [VerifyTest]
    public async Task Compiles_each_combination_with_no_warning_and_runs_each_test_with_its_attributes_and_arguments()
    {
        var build = await Build();

        var problems = new Dictionary<string, List<string>>(StringComparer.Ordinal);
        void Add(string key, string problem)
        {
            if (!problems.TryGetValue(key, out var list))
            {
                problems.Add(key, list = []);
            }

            list.Add(problem);
        }

        foreach (var (key, diagnostic) in build.Errors.Concat(build.Warnings))
        {
            Add(key, diagnostic);
        }

        var descriptors = build.Assembly is null ? [] : Registrations.Descriptors(build.Assembly);
        var displayNames = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var descriptor in descriptors)
        {
            var uid = Read(descriptor, "Uid");
            displayNames.Add(uid, Read(descriptor, "DisplayName"));
            foreach (var (field, value) in DescriptorFields.Of(descriptor).Where(field => field.Value.StartsWith("throws ", StringComparison.Ordinal)))
            {
                Add(KeyOfTest(uid), $"{uid}: {field} {value}");
            }
        }

        var written = new Dictionary<string, List<string>>(StringComparer.Ordinal);
        if (build.Assembly is not null)
        {
            foreach (var (uid, run) in Registrations.LoadOutcomes(build.Assembly))
            {
                var key = KeyOfTest(uid);
                var outcome = await run();
                var line = outcome.Output.ReplaceLineEndings("\n").TrimEnd('\n');
                var prefix = displayNames[uid] + " | ";
                if (outcome.Failures.Count > 0)
                {
                    Add(key, $"{uid}: fails with {Outcome(outcome)}");
                }
                else if (!line.StartsWith(prefix, StringComparison.Ordinal))
                {
                    Add(key, $"{uid}: writes \"{line}\", which does not start with its display name \"{displayNames[uid]}\"");
                }
                else
                {
                    if (!written.TryGetValue(key, out var lines))
                    {
                        written.Add(key, lines = []);
                    }

                    lines.Add(line[prefix.Length..]);
                }
            }
        }

        var registered = displayNames.Keys.GroupBy(KeyOfTest, StringComparer.Ordinal).ToDictionary(group => group.Key, group => group.Count(), StringComparer.Ordinal);
        var output = TestContext.Current!.Output;
        output.WriteLine("| Class features | Method | Tests | Result |");
        output.WriteLine("|---|---|---:|---|");
        var failed = new List<string>();
        foreach (var sweepClass in ShapeSweep.Classes)
        {
            foreach (var method in sweepClass.Methods)
            {
                var key = sweepClass.Name + "." + method.Name;
                var tests = registered.GetValueOrDefault(key);
                var wanted = method.Tests * (sweepClass.Features.HasFlag(ClassFeatures.ClassRows) ? 2 : 1);
                var found = problems.GetValueOrDefault(key, []).Concat(problems.GetValueOrDefault(sweepClass.Name, [])).ToList();
                if (tests != wanted)
                {
                    found.Add($"registers {tests} tests and not {wanted}");
                }

                var lines = written.GetValueOrDefault(key, []).Order(StringComparer.Ordinal).ToList();
                var expected = ShapeSweep.Lines(sweepClass, method).Order(StringComparer.Ordinal).ToList();
                if (found.Count == 0 && !lines.SequenceEqual(expected))
                {
                    found.Add($"writes [{string.Join("; ", lines)}] and not [{string.Join("; ", expected)}]");
                }

                output.WriteLine($"| {sweepClass.Describe()} | {method.Describe()} | {tests} | {(found.Count == 0 ? "compiles with no warning and runs as written" : string.Join("; ", found))} |");
                if (found.Count > 0)
                {
                    failed.Add(key + ": " + string.Join("\n    ", found));
                }
            }
        }

        failed.AddRange(problems.Where(problem => problem.Key == "").SelectMany(problem => problem.Value));
        output.WriteLine($"{ShapeSweep.Classes.Sum(sweepClass => sweepClass.Methods.Count)} combinations, {descriptors.Length} tests, {failed.Count} failed.");
        Assert.True(failed.Count == 0, $"{failed.Count} combinations or shared files fail. The first 40:\n" + string.Join("\n", failed.Take(40)));
        Assert.Equal(ShapeSweep.Classes.Sum(sweepClass => sweepClass.Tests), descriptors.Length);

        GC.KeepAlive(build.Context);
    }

    /// <summary>
    /// The sweep compiled with the test and mock generators, and loaded when it compiles. The files of the test
    /// generator are compiled without their <c>#pragma warning disable</c>, and the analyzers of the test generator run.
    /// Each error and warning is keyed by the combination or class it belongs to, or by an empty key.
    /// </summary>
    private static async Task<SweepBuild> Build()
    {
        var input = GeneratorHarness.Compilation(
            [(SharedPath, ShapeSweep.Shared), .. ShapeSweep.Classes.Select(sweepClass => (ShapeSweep.Path(sweepClass), ShapeSweep.Source(sweepClass)))]);
        var driver = GeneratorHarness.Driver(new TestGenerator(), new MockGenerator())
            .RunGeneratorsAndUpdateCompilation(input, out var compilation, out var generatorDiagnostics, CancellationToken.None);

        var testTrees = driver.GetRunResult().Results
            .Where(result => result.Generator.GetGeneratorType() == typeof(TestGenerator))
            .SelectMany(result => result.GeneratedSources)
            .Select(source => source.SyntaxTree.FilePath)
            .ToHashSet(StringComparer.Ordinal);
        foreach (var tree in compilation.SyntaxTrees.Where(tree => testTrees.Contains(tree.FilePath)).ToList())
        {
            var text = tree.GetText().ToString();
            Assert.Contains("#pragma warning disable\n", text, StringComparison.Ordinal);
            compilation = compilation.ReplaceSyntaxTree(tree, tree.WithChangedText(SourceText.From(text.Replace("#pragma warning disable\n", "", StringComparison.Ordinal))));
        }

        ImmutableArray<DiagnosticAnalyzer> analyzers = [new TestAnalyzer(), new NoCheckAnalyzer()];
        var diagnostics = generatorDiagnostics.AddRange(await compilation.WithAnalyzers(analyzers).GetAllDiagnosticsAsync());
        var errors = new List<(string, string)>();
        var warnings = new List<(string, string)>();
        foreach (var diagnostic in diagnostics.Where(diagnostic => !diagnostic.IsSuppressed))
        {
            var entry = (KeyOfLocation(diagnostic.Location), Describe(diagnostic));
            if (diagnostic.Severity == DiagnosticSeverity.Error)
            {
                errors.Add(entry);
            }
            else if (diagnostic.Severity == DiagnosticSeverity.Warning)
            {
                warnings.Add(entry);
            }
        }

        if (errors.Count > 0)
        {
            return new SweepBuild(null, null, errors, warnings);
        }

        using var stream = new MemoryStream();
        var emitted = compilation.Emit(stream, cancellationToken: CancellationToken.None);
        Assert.True(emitted.Success, string.Join("\n", emitted.Diagnostics.Where(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error)));
        stream.Position = 0;
        var context = new AssemblyLoadContext("ShapeSweep", isCollectible: true);
        return new SweepBuild(context.LoadFromStream(stream), context, errors, warnings);
    }

    /// <summary>
    /// The combination whose method holds <paramref name="location"/>, the class whose file holds it, or an empty key
    /// for the shared types and the files of the mock generator.
    /// </summary>
    private static string KeyOfLocation(Location location)
    {
        if (location.SourceTree is not { } tree)
        {
            return "";
        }

        var file = Path.GetFileName(tree.FilePath);
        var sweepClass = ShapeSweep.Classes.FirstOrDefault(sweepClass =>
            file == sweepClass.Name + ".cs" || file.StartsWith(ShapeSweep.Namespace + "." + sweepClass.Name + ".", StringComparison.Ordinal));
        if (sweepClass is null)
        {
            return "";
        }

        var method = tree.GetRoot().FindNode(location.SourceSpan).AncestorsAndSelf().OfType<MethodDeclarationSyntax>().FirstOrDefault();
        return method is not null && sweepClass.Methods.Any(sweepMethod => sweepMethod.Name == method.Identifier.Text)
            ? sweepClass.Name + "." + method.Identifier.Text
            : sweepClass.Name;
    }

    /// <summary>The combination of the test that <paramref name="line"/> starts with, or an empty key.</summary>
    private static string KeyOfTest(string line)
    {
        var prefix = ShapeSweep.Namespace + ".";
        if (!line.StartsWith(prefix, StringComparison.Ordinal))
        {
            return "";
        }

        var end = line.IndexOfAny(['(', '<'], prefix.Length);
        return end < 0 ? "" : line[prefix.Length..end];
    }

    private static string Read(object descriptor, string property) =>
        (string)descriptor.GetType().GetProperty(property, BindingFlags.Public | BindingFlags.Instance)!.GetValue(descriptor)!;

    private static string Describe(Diagnostic diagnostic) =>
        $"{diagnostic.Id} at {Path.GetFileName(diagnostic.Location.SourceTree?.FilePath)}:{diagnostic.Location.GetLineSpan().StartLinePosition.Line + 1}: {diagnostic.GetMessage()}";

    private static string Outcome((IReadOnlyList<Exception> Failures, string Output) outcome) =>
        string.Join("\n", outcome.Failures.Select(failure => failure.GetType().FullName + ": " + failure.Message)) + "\n" + outcome.Output;

    private sealed record SweepBuild(Assembly? Assembly, AssemblyLoadContext? Context, List<(string Key, string Diagnostic)> Errors, List<(string Key, string Diagnostic)> Warnings);
}
