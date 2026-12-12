using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Threading;

namespace VerificationGlue.Data;

/// <summary>
/// The language packs of the process, by culture. The plans that the generator writes read the data of a value from
/// <see cref="For(string)"/> with the culture of its scope, which <see cref="Generate.Scope"/> or the runner's <c>[Culture]</c>
/// sets. The machine's culture is never read.
/// </summary>
/// <remarks>
/// The generator registers each class with <see cref="LanguagePackAttribute"/> from the registration of its assembly,
/// and an assembly that references it calls that registration first, so a pack is in place before the first value is
/// made. A pack registered later for the same culture replaces the earlier one, so the pack of the assembly nearest
/// the test wins.
/// </remarks>
public static class Locales
{
    private static readonly object s_lock = new();
    private static Dictionary<string, EnglishData> s_packs = new(StringComparer.OrdinalIgnoreCase);
    private static ConcurrentDictionary<string, EnglishData> s_found = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>The built-in English data, which <see cref="For(string)"/> gives for a culture with no pack.</summary>
    public static EnglishData English { get; } = new();

    /// <summary>The cultures that have a pack, in no order.</summary>
    public static IReadOnlyCollection<string> Cultures => Volatile.Read(ref s_packs).Keys;

    /// <summary>
    /// Registers <paramref name="data"/> as the pack of <paramref name="culture"/>, such as <c>de</c> or <c>de-AT</c>, in
    /// place of a pack registered for it before. The culture is compared ignoring case.
    /// </summary>
    /// <exception cref="ArgumentException"><paramref name="culture"/> is empty or white space.</exception>
    public static void Add(string culture, EnglishData data)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(culture);
        ArgumentNullException.ThrowIfNull(data);
        lock (s_lock)
        {
            var packs = new Dictionary<string, EnglishData>(s_packs, StringComparer.OrdinalIgnoreCase) { [culture] = data };
            Volatile.Write(ref s_packs, packs);
            Volatile.Write(ref s_found, new ConcurrentDictionary<string, EnglishData>(StringComparer.OrdinalIgnoreCase));
        }
    }

    /// <summary>
    /// The data of <paramref name="culture"/>: its pack, or else the pack of each culture above it with the last
    /// subtag dropped, so <c>de-AT</c> falls back to <c>de</c>, or else the pack of <c>en</c>, or else
    /// <see cref="English"/>. Within a pack, a list it does not hold comes from the class it derives from.
    /// </summary>
    public static EnglishData For(string culture)
    {
        ArgumentNullException.ThrowIfNull(culture);
        var packs = Volatile.Read(ref s_packs);
        if (packs.Count == 0)
        {
            return English;
        }

        var found = Volatile.Read(ref s_found);
        return found.TryGetValue(culture, out var data) ? data : found.GetOrAdd(culture, Find(packs, culture));
    }

    /// <summary>
    /// The data of the value of <paramref name="context"/>: the data of its <see cref="GenerateContext.Culture"/>, as
    /// <see cref="For(string)"/> gives it, and under <see cref="Profiles.Realistic"/> a copy of that data whose emails,
    /// domains and phone numbers use its <see cref="EnglishData.RealisticEmailDomains"/> and
    /// <see cref="EnglishData.RealisticPhoneFormats"/>. The plans that the generator writes read their data from it.
    /// </summary>
    public static EnglishData For(GenerateContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        var data = For(context.Culture);
        return context.Is(Profiles.Realistic) ? data.Realistic : data;
    }

    private static EnglishData Find(Dictionary<string, EnglishData> packs, string culture)
    {
        for (var name = culture; name.Length > 0;)
        {
            if (packs.TryGetValue(name, out var data))
            {
                return data;
            }

            var dash = name.LastIndexOf('-');
            if (dash < 0)
            {
                break;
            }

            name = name[..dash];
        }

        return packs.TryGetValue("en", out var english) ? english : English;
    }
}
