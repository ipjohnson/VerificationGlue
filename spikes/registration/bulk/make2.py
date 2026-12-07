# Variants of the hook form, all with 2 int params and 3 [Row] per method, written into argv[1].
#   rowscode: u8 metadata without row values, row values as C# in a RowValues hook
#   csharp:   metadata as C# object creation (no lambdas), row values as C# in the same hook
import sys, os
out, variant = sys.argv[1], sys.argv[2]
os.makedirs(out, exist_ok=True)
CLASSES, METHODS = 10, 100
ROWS = [(1, 2), (3, 4), (5, 6)]
for c in range(CLASSES):
    cls = f"Bulk{c:02}"
    L = ["using VerificationGlue.Tests;", "namespace GenSize;", f"public sealed class {cls}", "{"]
    for m in range(METHODS):
        L.append(f"    public void T{m:03}(int a, int b) {{ }}")
    L += ["}", "file static class Registration", "{",
          "    [global::System.Runtime.CompilerServices.ModuleInitializer]"]
    if variant == "rowscode":
        meta = "\\n".join(f"T{m:03}|System.Void|{10+m}|a:0,b:0|rows=3" for m in range(METHODS))
        L += [f"    internal static void Register() => global::Spike.Registry.AddClass(typeof(global::GenSize.{cls}), \"GenSize\", \"{cls}\", \"/Users/someone/src/Tests/{cls}.cs\", Types, Metadata, new Hooks());",
              "    private static readonly global::System.Type[] Types = [typeof(int)];",
              "    private static global::System.ReadOnlySpan<byte> Metadata => \"" + meta + "\"u8;", "}"]
    else:
        L += [f"    internal static void Register() => global::Spike.Registry.AddClass(new global::Spike.TestClassMetadata(typeof(global::GenSize.{cls}), \"GenSize\", \"{cls}\", \"/Users/someone/src/Tests/{cls}.cs\",",
              "        [], [", ]
        for m in range(METHODS):
            L.append(f"            new(\"T{m:03}\", global::Spike.ReturnKind.Void, {10+m}, [new(\"a\", typeof(int)), new(\"b\", typeof(int))], rows: 3),")
        L += ["        ]), new Hooks());", "}"]
    L += ["file sealed class Hooks : global::Spike.ITestClassHooks2", "{",
          f"    public object Create(global::VerificationGlue.Tests.TestContext context) => new global::GenSize.{cls}();",
          "    public global::System.Threading.Tasks.ValueTask Invoke(int method, global::VerificationGlue.Tests.TestContext context, object? instance)",
          "    {", f"        var self = (global::GenSize.{cls})instance!;", "        switch (method)", "        {"]
    for m in range(METHODS):
        L.append(f"            case {m}: self.T{m:03}((int)global::VerificationGlue.Tests.TestRuntime.Argument(context, 0)!, (int)global::VerificationGlue.Tests.TestRuntime.Argument(context, 1)!); return default;")
    L += ["        }", "        throw new global::System.ArgumentOutOfRangeException(nameof(method));", "    }",
          "    public object?[] RowValues(int method, int row)", "    {", "        switch (method)", "        {"]
    for m in range(METHODS):
        arms = " ".join(f"{i} => [{a}, {b}]," for i, (a, b) in enumerate(ROWS))
        L.append(f"            case {m}: return row switch {{ {arms} _ => throw new global::System.ArgumentOutOfRangeException(nameof(row)) }};")
    L += ["        }", "        throw new global::System.ArgumentOutOfRangeException(nameof(method));", "    }", "}"]
    open(os.path.join(out, f"{cls}.cs"), "w").write("\n".join(L) + "\n")
open(os.path.join(out, "Stubs.cs"), "w").write('''
namespace Spike;
public interface ITestClassHooks
{
    object Create(global::VerificationGlue.Tests.TestContext context);
    System.Threading.Tasks.ValueTask Invoke(int method, global::VerificationGlue.Tests.TestContext context, object? instance);
}
public interface ITestClassHooks2 : ITestClassHooks { object?[] RowValues(int method, int row); }
public enum ReturnKind { Void, Task, ValueTask }
public sealed record TestParameterMetadata(string Name, System.Type Type);
public sealed record TestMethodMetadata(string Name, ReturnKind Returns, int Line, TestParameterMetadata[] Parameters, int rows = 0, string[]? traits = null, int timeLimit = 0);
public sealed record TestClassMetadata(System.Type Type, string Namespace, string Name, string File, TestParameterMetadata[] ConstructorParameters, TestMethodMetadata[] Methods);
public static class Registry
{
    public static void AddClass(System.Type type, string ns, string name, string file, System.Type[] types, System.ReadOnlySpan<byte> metadata, ITestClassHooks hooks) { }
    public static void AddClass(TestClassMetadata metadata, ITestClassHooks hooks) { }
}
''')
