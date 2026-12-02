using System.Runtime.Loader;

namespace VerificationGlue.Tests.Generator.Specs;

/// <summary>The load context that <see cref="Registrations"/> loads a compiled spec input into.</summary>
public class RegistrationsSpecs
{
    [VerifyTest]
    public void The_load_context_stays_open_after_a_collection_while_its_assembly_is_in_use()
    {
        var assembly = Registrations.Assembly("""
            using VerificationGlue.Tests;

            namespace Shop.Tests;

            public partial class OrderTests
            {
                [VerifyTest]
                public void Pays() { }
            }
            """);

        GC.Collect();
        GC.WaitForPendingFinalizers();
        GC.Collect();

        var context = AssemblyLoadContext.GetLoadContext(assembly)!;
        var library = Library.Compile("Shop", "namespace Shop { public sealed class OrderService { } }");
        context.LoadFromStream(new MemoryStream(library.Image));
    }
}
