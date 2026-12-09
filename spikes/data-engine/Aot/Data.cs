using System.IO.Compression;
using System.Text;

namespace DataEngine;

/// <summary>The data of the design: one Brotli blob compiled into the assembly, expanded once on first use.</summary>
internal static partial class Data
{
    private static string[]? s_words;

    public static string[] Words => s_words ??= Expand();

    public static string[] Expand()
    {
        var text = new byte[Length];
        if (!BrotliDecoder.TryDecompress(Blob, text, out var written) || written != Length)
        {
            throw new InvalidOperationException("The data blob did not expand to its length.");
        }

        return Encoding.UTF8.GetString(text).Split('\n', StringSplitOptions.RemoveEmptyEntries);
    }
}
