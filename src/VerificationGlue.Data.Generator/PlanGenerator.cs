using Microsoft.CodeAnalysis;

namespace VerificationGlue.Data.Generator;

/// <summary>
/// The generator of <c>VerificationGlue.Data</c>. It writes nothing yet. Step 3 of the delivery in
/// docs/design/generated-data.md gives it the plan for each type.
/// </summary>
[Generator(LanguageNames.CSharp)]
public sealed class PlanGenerator : IIncrementalGenerator
{
    public void Initialize(IncrementalGeneratorInitializationContext context)
    {
    }
}
