using System;
using System.ComponentModel;
using System.Threading.Tasks;

namespace VerificationGlue;

/// <summary>Measures one run of a body for a runner, the way <see cref="VerifySyntax.AllocatedAsync"/> measures each of its runs.</summary>
[EditorBrowsable(EditorBrowsableState.Never)]
public static class AllocationRun
{
    /// <summary>
    /// Calls <paramref name="body"/> once and returns the bytes its async flow allocates on every thread it runs on,
    /// sync or async. It counts work such as <c>Task.Run</c> that carries the execution context.
    /// </summary>
    /// <param name="body">The code to measure.</param>
    /// <exception cref="InvalidOperationException">
    /// The execution context does not flow, or work that <paramref name="body"/> started still runs in its flow
    /// <see cref="VerifySyntax.AllocatedAsyncWaitSeconds"/> seconds after the body's task completed.
    /// </exception>
    public static Task<long> MeasureAsync(Func<Task> body)
    {
        ArgumentNullException.ThrowIfNull(body);
        return AllocationFlow.MeasureAsync(body, TimeSpan.FromSeconds(VerifySyntax.AllocatedAsyncWaitSeconds));
    }
}
