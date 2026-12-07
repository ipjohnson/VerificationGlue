using System.Diagnostics;
using System.Reflection;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

var root = args[0];           // repo root
var variants = args[1];       // folder of variant folders
var refDir = Directory.GetDirectories("/usr/local/share/dotnet/packs/Microsoft.NETCore.App.Ref").Where(d => Path.GetFileName(d).StartsWith("10.0")).Max()! + "/ref/net10.0";
var refs = Directory.GetFiles(refDir, "*.dll").Select(p => (MetadataReference)MetadataReference.CreateFromFile(p)).ToList();
foreach (var p in new[] { "VerificationGlue.Tests", "VerificationGlue", "VerificationGlue.Mocks" })
    refs.Add(MetadataReference.CreateFromFile($"{root}/src/{p}/bin/Release/net10.0/{p}.dll"));
var parse = new CSharpParseOptions(LanguageVersion.Latest);
var usings = File.ReadAllText(Path.Combine(variants, "GlobalUsings.cs"));
var generator = (IIncrementalGenerator)Activator.CreateInstance(
    Assembly.LoadFrom($"{root}/src/VerificationGlue.Tests.Generator/bin/Release/netstandard2.0/VerificationGlue.Tests.Generator.dll")
        .GetType("VerificationGlue.Tests.Generator.TestGenerator")!)!;

foreach (var dir in Directory.GetDirectories(variants).OrderBy(d => d))
{
    var name = Path.GetFileName(dir);
    var texts = Directory.GetFiles(dir, "*.cs").Select(f => (f, File.ReadAllText(f))).Append(("usings.cs", usings)).ToList();
    var userOnly = texts.Where(t => !t.Item1.EndsWith(".g.cs")).ToList();
    long Compile(IEnumerable<(string, string)> files, bool concurrent)
    {
        var cpu = Process.GetCurrentProcess().TotalProcessorTime;
        var trees = files.Select(t => CSharpSyntaxTree.ParseText(t.Item2, parse, t.Item1)).ToList();
        var c = CSharpCompilation.Create("GenSize", trees, refs, new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary, optimizationLevel: OptimizationLevel.Release, nullableContextOptions: NullableContextOptions.Enable, concurrentBuild: concurrent));
        using var ms = new MemoryStream();
        var r = c.Emit(ms);
        if (!r.Success) throw new Exception(name + ": " + string.Join("\n", r.Diagnostics.Where(d => d.Severity == DiagnosticSeverity.Error).Take(3)));
        return (long)(Process.GetCurrentProcess().TotalProcessorTime - cpu).TotalMilliseconds;
    }
    long Generate()
    {
        var trees = userOnly.Select(t => CSharpSyntaxTree.ParseText(t.Item2, parse, t.Item1)).ToList();
        var c = CSharpCompilation.Create("GenSize", trees, refs, new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));
        var sw = Stopwatch.StartNew();
        CSharpGeneratorDriver.Create(generator).RunGenerators(c);
        return sw.ElapsedMilliseconds;
    }
    string Stats(Func<long> f) { f(); f(); var t = Enumerable.Range(0, 7).Select(_ => f()).OrderBy(x => x).ToList(); return $"min {t[0],5} median {t[3],5}"; }
    Console.WriteLine($"{name,-14} cpu ms, 1 thread {Stats(() => Compile(texts, false))}");
}
