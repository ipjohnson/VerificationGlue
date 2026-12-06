using System.Buffers;
using System.Text.Json;
using System.Threading.Tasks;

namespace VerificationGlue.Tests;

/// <summary>
/// Writes the values of one failure record with the value writers of <c>VerificationGlue</c> and the limits of
/// one form of the record. The values of one record share one <see cref="ValueWriteContext"/>, so an object
/// written twice is a <c>$ref</c> the second time.
/// </summary>
internal sealed class RecordValues(ValueWriteLimits limits)
{
    private readonly ValueWriteContext _context = new(limits);

    /// <summary>True once a value was cut by a limit.</summary>
    public bool Cut => _context.Cut;

    /// <summary>
    /// The value as the writers write it. A value written as its bare type name, because nothing else applies
    /// to it, is <c>{ "$type": "&lt;name&gt;" }</c>, which the console shows without quotes. A writer for
    /// <typeparamref name="T"/> applies when none exists for the value's run-time type.
    /// </summary>
    /// <param name="value">The value.</param>
    /// <param name="path">The name of the value, which a later <c>$ref</c> to an object inside it names.</param>
    public RecordNode Write<T>(T value, string path = "value")
    {
        var buffer = new ArrayBufferWriter<byte>();
        using (var writer = new Utf8JsonWriter(buffer, ValueWriters.WriterOptions))
        {
            _context.WriteRoot(writer, path, value);
        }

        var node = RecordNode.Parse(buffer.WrittenMemory);
        if (value is not null and not string && node.Kind == JsonValueKind.String && node.Text == ValueWriteContext.ShortName(value.GetType()))
        {
            return RecordNode.Object().Add("$type", node.Text);
        }

        return node;
    }

    /// <summary>A completed task's status and result, as a mock's call list writes it.</summary>
    public RecordNode Task(object task, bool hasResult, object? result)
    {
        var status = task switch
        {
            Task plain => plain.Status.ToString(),
            ValueTask plain => Status(plain),
            _ => hasResult ? "RanToCompletion" : "Pending",
        };
        var node = RecordNode.Object().Add("Status", status);
        return hasResult ? node.Add("Result", Write(result, "Result")) : node;
    }

    private static string Status(ValueTask task) =>
        task.IsCompletedSuccessfully ? "RanToCompletion" : task.IsFaulted ? "Faulted" : task.IsCanceled ? "Canceled" : "Pending";
}
