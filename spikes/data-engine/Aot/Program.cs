using System.Diagnostics;
using System.Globalization;
using System.IO.Compression;
using System.Runtime.InteropServices;
using System.Text;
using DataEngine;

if (args is ["--make-blob", var input, var output])
{
    MakeBlob(input, output);
    return 0;
}

Console.WriteLine($"{RuntimeInformation.OSDescription.Trim()}, {RuntimeInformation.ProcessArchitecture}");
var failures = 0;

Console.WriteLine();
Console.WriteLine("== The Where chain");
var source = new ChoiceSource(new SplitMix64(81723));
var order = Generate.A<Order>(source, o => o
    .Where(t => t.Total).Is(30m)
    .Where(t => t.Customer.Email).Uses(_ => "vip@example.com")
    .Where( x =>  x.Lines[0].Price ).Is(7.49m));
Console.WriteLine($"Total {order.Total}, Email {order.Customer.Email}, Lines[0].Price {order.Lines[0].Price}, {order.Lines.Count} lines, FirstName {order.Customer.FirstName}");
failures += order is { Total: 30m, Customer.Email: "vip@example.com" } && order.Lines[0].Price == 7.49m ? 0 : 1;

var overrides = new Overrides<Order>();
foreach (var path in new[]
{
    overrides.Where(t => t.Total).Path,
    overrides.Where(t => t.Customer.Email).Path,
    overrides.Where( x =>  x.Lines[0].Price ).Path,
    overrides.Where((Order t) => t.Customer.FirstName).Path,
})
{
    Console.WriteLine($"path {path}");
}

try
{
    overrides.Where(t => t.Lines.Count());
    Console.WriteLine("A method call was read as a path.");
    failures++;
}
catch (ArgumentException exception)
{
    Console.WriteLine($"ArgumentException: {exception.Message}");
}

var again = Generate.A<Order>(new ChoiceSource(new SplitMix64(81723)), o => o.Where(t => t.Total).Is(30m));
Console.WriteLine($"The same seed gives FirstName {again.Customer.FirstName} and Sku {again.Lines[0].Sku}");

Console.WriteLine();
Console.WriteLine("== The Brotli blob");
var clock = Stopwatch.StartNew();
var words = Data.Words;
var expandMicroseconds = clock.Elapsed.TotalMicroseconds;
Console.WriteLine($"{Data.Blob.Length:N0} bytes expand to {Data.Length:N0} bytes and {words.Length:N0} words, from {words[0]} to {words[^1]}, hash {Hash(string.Join('\n', words)):x16}");
clock.Restart();
Data.Expand();
Console.WriteLine($"The first use took {expandMicroseconds:F0} microseconds, and a second expansion {clock.Elapsed.TotalMicroseconds:F0}.");
failures += words.Length > 0 ? 0 : 1;

Console.WriteLine();
Console.WriteLine("== Our recorded source");
foreach (var (name, bits) in new (string, Func<ulong, IBits>)[] { ("SplitMix64", seed => new SplitMix64(seed)), ("PCG32", seed => new Pcg32(seed)) })
{
    var hash = 14695981039346656037UL;
    for (var seed = 1UL; seed <= 1000; seed++)
    {
        var drawn = new ChoiceSource(bits(seed));
        Lists.Build(drawn.Draw);
        hash = Hash(string.Join(',', drawn.Choices), hash);
    }

    Console.WriteLine($"{name}: the draws of seeds 1 to 1,000 hash to {hash:x16}");

    for (var seed = 1UL; seed <= 1000; seed++)
    {
        var drawn = new ChoiceSource(bits(seed));
        if (!Lists.Fails(Lists.Build(drawn.Draw)))
        {
            continue;
        }

        var reduction = Reducer.Reduce(drawn, candidate => Lists.Fails(Lists.Build(candidate.Draw)));
        var minimal = Lists.Build(new ChoiceSource(reduction.Choices).Draw);
        Console.WriteLine($"{name}: seed {seed} fails, and {reduction.Runs} runs reduce it to {Lists.Show(minimal)}, choices {string.Join(',', reduction.Choices)}");
        failures += Lists.Show(minimal) == "[10, 10]" ? 0 : 1;
        break;
    }
}

Console.WriteLine();
Console.WriteLine(failures == 0 ? "All checks passed." : $"{failures} checks failed.");
return failures == 0 ? 0 : 1;

static ulong Hash(string text, ulong hash = 14695981039346656037UL)
{
    foreach (var b in Encoding.UTF8.GetBytes(text))
    {
        hash = (hash ^ b) * 1099511628211UL;
    }

    return hash;
}

static void MakeBlob(string input, string output)
{
    var text = File.ReadAllBytes(input);
    var compressed = new byte[BrotliEncoder.GetMaxCompressedLength(text.Length)];
    if (!BrotliEncoder.TryCompress(text, compressed, out var written, quality: 11, window: 22))
    {
        throw new InvalidOperationException("Brotli failed.");
    }

    var code = new StringBuilder();
    code.AppendLine("// Written by `dotnet run --project Aot -- --make-blob data/words.txt Aot/Blob.g.cs`.");
    code.AppendLine("namespace DataEngine;");
    code.AppendLine();
    code.AppendLine("internal static partial class Data");
    code.AppendLine("{");
    code.AppendLine(CultureInfo.InvariantCulture, $"    public const int Length = {text.Length};");
    code.AppendLine();
    code.AppendLine("    public static ReadOnlySpan<byte> Blob =>");
    code.AppendLine("    [");
    foreach (var row in compressed.Take(written).Chunk(24))
    {
        code.AppendLine("        " + string.Join(", ", row.Select(b => "0x" + b.ToString("X2", CultureInfo.InvariantCulture))) + ",");
    }

    code.AppendLine("    ];");
    code.AppendLine("}");
    File.WriteAllText(output, code.ToString());
    Console.WriteLine($"{text.Length:N0} bytes compressed to {written:N0}.");
}
