using System.Text;

namespace VerificationGlue.Tests.Generator.Specs;

/// <summary>The features of a sweep class, which apply to every test of the class.</summary>
[Flags]
internal enum ClassFeatures
{
    None = 0,
    ClassRows = 1,
    Inherited = 2,
    Container = 4,
    SkipCondition = 8,
    ClassAttribute = 16,
    All = 31,
}

internal enum SweepReturn
{
    Void,
    Task,
    TaskOfInt,
    ValueTask,
    ValueTaskOfInt,
}

internal enum SweepData
{
    None,
    Rows,
    Values,
    RowSource,
    GenericRows,
}

internal enum SweepParameter
{
    None,
    Mock,
    Fake,
}

/// <summary>One test method of the sweep: its return type, where its data comes from, its service parameter and whether it has user attributes.</summary>
internal sealed record SweepMethod(SweepReturn Return, SweepData Data, SweepParameter Parameter, bool Attributes)
{
    public string Name => $"{Return}_{Data}_{Parameter}_{(Attributes ? "Noted" : "Plain")}";

    /// <summary>The tests one class row of the method registers.</summary>
    public int Tests => Data == SweepData.None ? 1 : 2;

    public string Describe() =>
        $"{Return}, {Data}, {Parameter}{(Attributes ? ", method and parameter attributes" : "")}";
}

/// <summary>One test class of the sweep, with a method for each return type and each data kind.</summary>
internal sealed record SweepClass(ClassFeatures Features, IReadOnlyList<SweepMethod> Methods)
{
    public string Name => Features == ClassFeatures.None ? "Plain" : Features.ToString().Replace(", ", "_", StringComparison.Ordinal);

    public int Tests => Methods.Sum(method => method.Tests) * (Features.HasFlag(ClassFeatures.ClassRows) ? 2 : 1);

    public string Describe() => Features == ClassFeatures.None ? "none" : Features.ToString();
}

/// <summary>
/// The test classes of the registration shape sweep. Each of the 32 sets of <see cref="ClassFeatures"/> is a class.
/// Each class has a method for each of the 25 pairs of <see cref="SweepReturn"/> and <see cref="SweepData"/>, and
/// the method's <see cref="SweepParameter"/> and attributes turn with the class and the pair, so each class has each
/// of the 6 parameter and attribute forms and each return type and data kind meets each of them in some class.
/// </summary>
internal static class ShapeSweep
{
    public const string Namespace = "Sweep";

    public static IReadOnlyList<SweepClass> Classes { get; } = Enumerable.Range(0, (int)ClassFeatures.All + 1)
        .Select(features => new SweepClass(
            (ClassFeatures)features,
            [
                .. from @return in Enum.GetValues<SweepReturn>()
                   from data in Enum.GetValues<SweepData>()
                   let turn = (features + (int)@return + (int)data) % 6
                   select new SweepMethod(@return, data, (SweepParameter)(turn % 3), turn >= 3),
            ]))
        .ToList();

    /// <summary>The types the sweep classes share.</summary>
    public const string Shared = """
        using VerificationGlue.Fluent;
        using VerificationGlue.Mocks;
        using VerificationGlue.Tests;

        namespace Sweep
        {
            public interface IClock { bool Offline { get; } }

            public sealed class Clock : IClock { public bool Offline => false; }

            public sealed class FixedClock : IClock { public bool Offline => false; }

            public sealed class SweepContainer : ITestContainer, IServiceProvider
            {
                public IServiceProvider Services => this;

                public object? GetService(Type type) => type == typeof(IClock) ? new Clock() : null;

                public bool TryResolve(TestParameter parameter, out object? value)
                {
                    value = GetService(parameter.Type);
                    return value is not null;
                }

                public ValueTask<ITestContainer> CreateChildAsync(TestContainerContext context) => new(new SweepContainer());

                public ValueTask DisposeAsync() => default;
            }

            public sealed class Boot : ITestContainerBootstrap
            {
                public static ValueTask<ITestContainer> BuildAsync(TestContainerContext context) => new(new SweepContainer());
            }

            public sealed class Never { public static bool Skip => false; }

            public sealed class Offline(IClock clock) { public bool Skip => clock.Offline; }

            [AttributeUsage(AttributeTargets.All, AllowMultiple = true)]
            public sealed class NoteAttribute(string text) : Attribute
            {
                public string Text { get; } = text;
            }

            public static class Cases
            {
                public static IEnumerable<int> Numbers => [1, 2];
            }

            public static class Report
            {
                public static int Write(params object?[] values)
                {
                    var context = TestContext.Current!;
                    var notes = string.Join(",", context.Attributes.OfType<NoteAttribute>().Select(note => note.Text));
                    var parameters = string.Join(" ", context.Parameters.Select(parameter =>
                        parameter.Name + "[" + string.Join(",", parameter.Attributes.OfType<NoteAttribute>().Select(note => note.Text)) + "]"));
                    var text = string.Join(" ", values.Select(value => value switch
                    {
                        null => "null",
                        FixedClock => "fake",
                        IClock => "mock",
                        _ => value + ":" + value.GetType().Name,
                    }));
                    context.Output.WriteLine(context.DisplayName + " | " + notes + " | " + parameters + " | " + text);
                    values.Should().NotContain((object?)null);
                    return values.Length;
                }
            }
        }

        """;

    /// <summary>
    /// What each test of <paramref name="method"/> in <paramref name="sweepClass"/> writes after its display name, in
    /// any order: the notes of the test, each method parameter with its notes, and the value of each argument.
    /// </summary>
    public static IEnumerable<string> Lines(SweepClass sweepClass, SweepMethod method)
    {
        string?[] notes = [sweepClass.Features.HasFlag(ClassFeatures.ClassAttribute) ? "class" : null, method.Attributes ? "method" : null];
        var note = method.Attributes ? "parameter" : "";
        string?[] parameters = [method.Data == SweepData.None ? null : $"value[{note}]", method.Parameter == SweepParameter.None ? null : $"clock[{note}]"];
        string?[] labels = sweepClass.Features.HasFlag(ClassFeatures.ClassRows) ? ["a:String", "b:String"] : [null];
        string?[] values = method.Data switch
        {
            SweepData.None => [null],
            SweepData.GenericRows => ["1:Int32", "x:String"],
            _ => ["1:Int32", "2:Int32"],
        };
        var service = method.Parameter switch
        {
            SweepParameter.Mock => "mock",
            SweepParameter.Fake => "fake",
            _ => null,
        };

        return from label in labels
               from value in values
               select string.Join(",", notes.OfType<string>()) + " | " + string.Join(" ", parameters.OfType<string>()) + " | " +
                   string.Join(" ", new[] { label, value, service }.OfType<string>());
    }

    /// <summary>The path of the source file of <paramref name="sweepClass"/>.</summary>
    public static string Path(SweepClass sweepClass) => "/repo/Tests/" + sweepClass.Name + ".cs";

    /// <summary>The source file of <paramref name="sweepClass"/>.</summary>
    public static string Source(SweepClass sweepClass)
    {
        var features = sweepClass.Features;
        var classRows = features.HasFlag(ClassFeatures.ClassRows);
        var text = new StringBuilder();
        text.Append("using VerificationGlue.Mocks;\nusing VerificationGlue.Tests;\n\nnamespace Sweep\n{\n");

        var attributes = new StringBuilder();
        if (classRows)
        {
            attributes.Append("    [Row(\"a\")]\n    [Row(\"b\")]\n");
        }

        if (features.HasFlag(ClassFeatures.Container))
        {
            attributes.Append("    [Container<Boot>]\n");
        }

        if (features.HasFlag(ClassFeatures.SkipCondition))
        {
            // A condition that needs a service is asked at the Services level, and one without at the None level.
            attributes.Append(features.HasFlag(ClassFeatures.Container) ? "    [SkipWhen<Offline>]\n" : "    [SkipWhen<Never>]\n");
        }

        if (features.HasFlag(ClassFeatures.ClassAttribute))
        {
            attributes.Append("    [Note(\"class\")]\n");
        }

        var constructor = classRows ? "(string label)" : "";
        if (features.HasFlag(ClassFeatures.Inherited))
        {
            text.Append($"    public abstract partial class {sweepClass.Name}_Base{constructor}\n    {{\n");
            Methods(text, sweepClass);
            text.Append("    }\n\n");
            text.Append(attributes);
            text.Append($"    public partial class {sweepClass.Name}{constructor} : {sweepClass.Name}_Base{(classRows ? "(label)" : "")};\n");
        }
        else
        {
            text.Append(attributes);
            text.Append($"    public partial class {sweepClass.Name}{constructor}\n    {{\n");
            Methods(text, sweepClass);
            text.Append("    }\n");
        }

        return text.Append("}\n").ToString();
    }

    private static void Methods(StringBuilder text, SweepClass sweepClass)
    {
        var first = true;
        foreach (var method in sweepClass.Methods)
        {
            if (!first)
            {
                text.Append('\n');
            }

            first = false;
            Method(text, method, sweepClass.Features.HasFlag(ClassFeatures.ClassRows));
        }
    }

    private static void Method(StringBuilder text, SweepMethod method, bool classRows)
    {
        const string Indent = "        ";
        var note = method.Attributes ? "Note(\"parameter\"), " : "";
        var parameters = new List<string>();
        var arguments = new List<string>();
        if (classRows)
        {
            arguments.Add("label");
        }

        text.Append(Indent).Append("[VerifyTest]\n");
        if (method.Attributes)
        {
            text.Append(Indent).Append("[Note(\"method\")]\n");
        }

        switch (method.Data)
        {
            case SweepData.Rows:
                text.Append(Indent).Append("[Row(1)]\n").Append(Indent).Append("[Row(2)]\n");
                break;
            case SweepData.RowSource:
                text.Append(Indent).Append("[RowSource(nameof(Cases.Numbers), MemberType = typeof(Cases))]\n");
                break;
            case SweepData.GenericRows:
                text.Append(Indent).Append("[Row(1)]\n").Append(Indent).Append("[Row(\"x\")]\n");
                break;
        }

        switch (method.Data)
        {
            case SweepData.Rows or SweepData.RowSource:
                parameters.Add(method.Attributes ? "[Note(\"parameter\")] int value" : "int value");
                arguments.Add("value");
                break;
            case SweepData.Values:
                parameters.Add($"[{note}Values(1, 2)] int value");
                arguments.Add("value");
                break;
            case SweepData.GenericRows:
                parameters.Add(method.Attributes ? "[Note(\"parameter\")] T value" : "T value");
                arguments.Add("value");
                break;
        }

        switch (method.Parameter)
        {
            case SweepParameter.Mock:
                parameters.Add($"[{note}Mock] IClock clock");
                arguments.Add("clock");
                break;
            case SweepParameter.Fake:
                parameters.Add($"[{note}Fake<IClock>] FixedClock clock");
                arguments.Add("clock");
                break;
        }

        var name = method.Name + (method.Data == SweepData.GenericRows ? "<T>" : "");
        var signature = name + "(" + string.Join(", ", parameters) + ")";
        var write = "Report.Write(" + string.Join(", ", arguments) + ")";
        text.Append(Indent).Append(method.Return switch
        {
            SweepReturn.Void => $"public void {signature} => {write};\n",
            SweepReturn.Task => $"public async Task {signature}\n{Indent}{{\n{Indent}    await Task.Yield();\n{Indent}    {write};\n{Indent}}}\n",
            SweepReturn.TaskOfInt => $"public Task<int> {signature} => Task.FromResult({write});\n",
            SweepReturn.ValueTask => $"public async ValueTask {signature}\n{Indent}{{\n{Indent}    await Task.Yield();\n{Indent}    {write};\n{Indent}}}\n",
            _ => $"public ValueTask<int> {signature} => new({write});\n",
        });
    }
}
