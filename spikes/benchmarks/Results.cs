using System.Runtime.CompilerServices;
using VerificationGlue.Tests;

namespace BenchmarkSpike;

/// <summary>
/// Writes each line to the test's output and to results/&lt;name&gt;.&lt;configuration&gt;.txt beside this file,
/// because the terminal does not show the output of a test that passes.
/// </summary>
public sealed class Results(ITestOutput output, string name, [CallerFilePath] string source = "") : IDisposable
{
#if DEBUG
    public const string Configuration = "Debug";
#else
    public const string Configuration = "Release";
#endif

    private readonly StreamWriter _file = Open(source, name);

    public static string Folder(string source) => Path.Combine(Path.GetDirectoryName(source)!, "results");

    public void Line(string line)
    {
        output.WriteLine(line);
        _file.WriteLine(line);
    }

    public void Dispose() => _file.Dispose();

    private static StreamWriter Open(string source, string name)
    {
        Directory.CreateDirectory(Folder(source));
        return new StreamWriter(Path.Combine(Folder(source), $"{name}.{Configuration}.txt"));
    }
}
