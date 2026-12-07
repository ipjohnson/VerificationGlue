namespace Spike;

/// <summary>What the runtime calls for one test class. Each method takes the index of the test method in the class's metadata.</summary>
public interface ITestClassHooks
{
    object Create(global::VerificationGlue.Tests.TestContext context);
    System.Threading.Tasks.ValueTask Invoke(int method, global::VerificationGlue.Tests.TestContext context, object? instance);
    object CreateMock(int type);
    System.Collections.Generic.IReadOnlyList<System.Attribute> ClassAttributes();
    System.Collections.Generic.IReadOnlyList<System.Attribute> MethodAttributes(int method);
    System.Collections.Generic.IReadOnlyList<global::VerificationGlue.Tests.ITestDataSource> DataSources(int method, global::VerificationGlue.Tests.TestDescriptor test);
}

public static class Registry
{
    public static void AddClass(System.Type type, System.Type[] types, System.ReadOnlySpan<byte> metadata, ITestClassHooks hooks) { }
}
