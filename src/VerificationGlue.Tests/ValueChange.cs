namespace VerificationGlue.Tests;

/// <summary>
/// One path whose value <c>DiffValue</c> found changed since <c>CaptureValue</c>. Both values are JSON text, written
/// with the limits of the record's JSON file.
/// </summary>
/// <param name="Path">
/// The path in the value, such as <c>Total</c> or <c>Lines[0].Sku</c>. It is empty when the value itself is a
/// single JSON value, such as a number.
/// </param>
/// <param name="Captured">
/// The JSON at the capture. It is <c>(none)</c> when the capture has no value at the path. A member that the writer
/// left out because it was null or default holds that default.
/// </param>
/// <param name="Current">The JSON at the <c>DiffValue</c> call, by the same rules as <paramref name="Captured"/>.</param>
public sealed record ValueChange(string Path, string Captured, string Current);
