namespace Spike;

public interface ITestClassHooks
{
    object Create(global::VerificationGlue.Tests.TestContext context);
    System.Threading.Tasks.ValueTask Invoke(int method, global::VerificationGlue.Tests.TestContext context, object? instance);
    System.Collections.Generic.IReadOnlyList<System.Attribute> MethodAttributes(int method);
}

public static class Registry
{
    public static void AddClass(System.Type type, string ns, string name, string file, System.Type[] types, System.ReadOnlySpan<byte> metadata, ITestClassHooks hooks) { }
}
