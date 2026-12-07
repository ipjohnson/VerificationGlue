import sys, os
variant, shape = sys.argv[1], sys.argv[2]   # variant: plain|current|meta ; shape: none|rows
CLASSES, METHODS = 10, 100
ROWS = [(1, 2), (3, 4), (5, 6)]
for f in os.listdir('.'):
    if f.startswith('Bulk') and f.endswith('.cs'): os.remove(f)
for c in range(CLASSES):
    cls = f"Bulk{c:02}"
    L = ["using VerificationGlue.Tests;", "namespace GenSize;", f"public sealed class {cls}", "{"]
    for m in range(METHODS):
        attr = "[VerifyTest] " if variant == "current" else ""
        if shape == "rows":
            rows = "".join(f"[Row({a}, {b})] " for a, b in ROWS) if variant == "current" else ""
            L.append(f"    {attr}{rows}public void T{m:03}(int a, int b) {{ }}")
        else:
            L.append(f"    {attr}public void T{m:03}() {{ }}")
    L.append("}")
    if variant == "meta":
        # One metadata literal and one hook class per test class.
        meta = []
        for m in range(METHODS):
            if shape == "rows":
                rows = ";".join(f"{a},{b}" for a, b in ROWS)
                meta.append(f"T{m:03}|System.Void|{10+m}|a:0,b:0|{rows}")
            else:
                meta.append(f"T{m:03}|System.Void|{10+m}||")
        L += [
            "file static class Registration",
            "{",
            "    [global::System.Runtime.CompilerServices.ModuleInitializer]",
            f"    internal static void Register() => global::Spike.Registry.AddClass(typeof(global::GenSize.{cls}), \"GenSize\", \"{cls}\", \"/Users/someone/src/Tests/{cls}.cs\", Types, Metadata, new Hooks());",
            "    private static readonly global::System.Type[] Types = [typeof(int)];",
            "    private static global::System.ReadOnlySpan<byte> Metadata => \"" + "\\n".join(meta) + "\"u8;",
            "}",
            "file sealed class Hooks : global::Spike.ITestClassHooks",
            "{",
            f"    public object Create(global::VerificationGlue.Tests.TestContext context) => new global::GenSize.{cls}();",
            "    public global::System.Threading.Tasks.ValueTask Invoke(int method, global::VerificationGlue.Tests.TestContext context, object? instance)",
            "    {",
            f"        var self = (global::GenSize.{cls})instance!;",
            "        switch (method)",
            "        {",
        ]
        for m in range(METHODS):
            if shape == "rows":
                L.append(f"            case {m}: self.T{m:03}((int)global::VerificationGlue.Tests.TestRuntime.Argument(context, 0)!, (int)global::VerificationGlue.Tests.TestRuntime.Argument(context, 1)!); return default;")
            else:
                L.append(f"            case {m}: self.T{m:03}(); return default;")
        L += [
            "        }",
            "        throw new global::System.ArgumentOutOfRangeException(nameof(method));",
            "    }",
            "    public global::System.Collections.Generic.IReadOnlyList<global::System.Attribute> MethodAttributes(int method) => [];",
            "}",
        ]
    open(f"{cls}.cs", "w").write("\n".join(L) + "\n")
