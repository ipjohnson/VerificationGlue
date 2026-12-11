using System;

namespace VerificationGlue.Data;

/// <summary>
/// Makes a class that derives from <see cref="EnglishData"/> the language pack of a culture, such as
/// <c>[LanguagePack("de")]</c>. The generator registers it in <see cref="Locales"/> from the registration of its
/// assembly, which each project that references the assembly calls, so a test under <c>[Culture("de-DE")]</c> or
/// <c>Generate.Scope(culture: "de-DE")</c> gets its data.
/// </summary>
/// <remarks>
/// The class must be public or internal, not abstract and not generic, and have a constructor with no parameters that
/// its assembly can call. Otherwise the build reports VGD0017 and the pack is not registered.
/// </remarks>
/// <param name="culture">The culture of the pack, such as <c>de</c> or <c>de-AT</c>.</param>
[AttributeUsage(AttributeTargets.Class, Inherited = false)]
public sealed class LanguagePackAttribute(string culture) : Attribute
{
    /// <summary>The culture of the pack, such as <c>de</c> or <c>de-AT</c>.</summary>
    public string Culture { get; } = culture;
}
