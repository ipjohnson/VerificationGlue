using System;

namespace VerificationGlue.Data;

/// <summary>
/// The shape of a value such as a phone number. <see cref="Fill"/> replaces each <c>#</c> of
/// <see cref="Pattern"/> with a digit and each <c>?</c> with an uppercase letter, and keeps every other character.
/// </summary>
public sealed class Template
{
    /// <summary>A template of <paramref name="pattern"/>, such as <c>(###) 555-01##</c>.</summary>
    public Template(string pattern)
    {
        ArgumentNullException.ThrowIfNull(pattern);
        Pattern = pattern;
    }

    /// <summary>The pattern, such as <c>(###) 555-01##</c>.</summary>
    public string Pattern { get; }

    /// <summary>A template of <paramref name="pattern"/>.</summary>
    public static implicit operator Template(string pattern) => new(pattern);

    /// <summary>
    /// The pattern with each <c>#</c> replaced by a digit and each <c>?</c> by an uppercase letter, each one draw
    /// from <paramref name="source"/>, from left to right. A draw of 0 gives <c>0</c> or <c>A</c>.
    /// </summary>
    public string Fill(GenerateSource source)
    {
        ArgumentNullException.ThrowIfNull(source);
        var text = Pattern.ToCharArray();
        for (var i = 0; i < text.Length; i++)
        {
            text[i] = text[i] switch
            {
                '#' => (char)('0' + source.Int(0, 9)),
                '?' => (char)('A' + source.Int(0, 25)),
                var other => other,
            };
        }

        return new string(text);
    }

    /// <inheritdoc/>
    public override string ToString() => Pattern;
}
