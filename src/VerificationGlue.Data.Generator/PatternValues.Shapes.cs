using System;

namespace VerificationGlue.Data.Generator;

/// <summary>
/// The <c>Values</c> members of the shapes of a type and of the path from the root. A value that a shape draws once
/// for the whole value, such as a person's names or an address, is kept in a <c>ConditionalWeakTable</c> keyed by the
/// context of the value, which every member of the value has as its parent.
/// </summary>
internal static partial class PatternValues
{
    private const string Table = "global::System.Runtime.CompilerServices.ConditionalWeakTable";

    private static void Shapes(Action<string, string, string[]> add)
    {
        void Add(string name, string text, params string[] uses) => add(name, text, uses);

        Add(
            "BirthDate",
            "private static global::System.DateTime BirthDate(GenerateContext context)\n" +
            "{\n" +
            "    for (var at = context; at is not null; at = at.Parent)\n" +
            "    {\n" +
            "        foreach (var name in new[] { at.Member.Name, at.Member.DeclaringType?.Name, at.Member.Type.Name })\n" +
            "        {\n" +
            "            if (name is not null && name.Contains(\"Patient\", global::System.StringComparison.OrdinalIgnoreCase))\n" +
            "            {\n" +
            $"                return Dates.BirthDate({Source}, 0, 100, context.Reference);\n" +
            "            }\n\n" +
            "            if (name is not null && name.Contains(\"Child\", global::System.StringComparison.OrdinalIgnoreCase))\n" +
            "            {\n" +
            $"                return Dates.BirthDate({Source}, 0, 17, context.Reference);\n" +
            "            }\n" +
            "        }\n" +
            "    }\n\n" +
            $"    return Dates.BirthDate({Source}, reference: context.Reference);\n" +
            "}");

        Add(
            "NamespaceDomain",
            "private static string NamespaceDomain(GenerateContext context)\n" +
            "{\n" +
            "    var root = context;\n" +
            "    while (root.Parent is not null)\n" +
            "    {\n" +
            "        root = root.Parent;\n" +
            "    }\n\n" +
            "    foreach (var name in new[] { root.Member.Type.Namespace, context.Member.DeclaringType?.Namespace })\n" +
            "    {\n" +
            "        foreach (var part in (name ?? \"\").Split('.'))\n" +
            "        {\n" +
            "            switch (part.ToLowerInvariant())\n" +
            "            {\n" +
            "                case \"payroll\" or \"hr\" or \"humanresources\" or \"wages\" or \"timesheets\":\n" +
            "                    return \"payroll\";\n" +
            "                case \"billing\" or \"invoicing\" or \"payments\" or \"finance\" or \"accounting\":\n" +
            "                    return \"billing\";\n" +
            "            }\n" +
            "        }\n" +
            "    }\n\n" +
            "    return \"\";\n" +
            "}");
        Add(
            "Rate_Decimal",
            "public static decimal Rate_Decimal(GenerateContext context) => NamespaceDomain(context) switch\n" +
            "{\n" +
            $"    \"payroll\" => ProfileValues.Decimal(context, 15m, 80m, 2),\n" +
            $"    \"billing\" => ProfileValues.Decimal(context, 1m, 1000m, 2),\n" +
            $"    _ => ProfileValues.Decimal(context, 0m, 100m, 2),\n" +
            "};",
            "NamespaceDomain");
        Add("Rate_Double", "public static double Rate_Double(GenerateContext context) => (double)Rate_Decimal(context);", "Rate_Decimal");

        Add("People", $"private static readonly {Table}<GenerateContext, string[]> People = new();");
        Add(
            "Person",
            "private static string[] Person(GenerateContext context) =>\n" +
            "    People.GetValue(context.Parent ?? context, static at => new[] { English(at).FirstNames.Pick(at.Source), English(at).LastNames.Pick(at.Source) });",
            "People", "English");
        Add("Person_FirstName", "public static string Person_FirstName(GenerateContext context) => Person(context)[0];", "Person");
        Add("Person_LastName", "public static string Person_LastName(GenerateContext context) => Person(context)[1];", "Person");
        Add(
            "Person_FullName",
            "public static string Person_FullName(GenerateContext context)\n{\n    var names = Person(context);\n    return names[0] + \" \" + names[1];\n}",
            "Person");
        Add(
            "Person_Email",
            $"public static string Person_Email(GenerateContext context)\n{{\n    var names = Person(context);\n    return English(context).Email({Source}, names[0], names[1]);\n}}",
            "Person");
        Add(
            "Person_CompanyEmail",
            $"public static string Person_CompanyEmail(GenerateContext context)\n{{\n    var names = Person(context);\n    return English(context).Email({Source}, names[0], names[1], CompanyDomain(context));\n}}",
            "Person", "CompanyDomain");
        Add(
            "Person_Username",
            $"public static string Person_Username(GenerateContext context)\n{{\n    var names = Person(context);\n    return English(context).Username({Source}, names[0], names[1]);\n}}",
            "Person");
        Add("Domains", $"private static readonly {Table}<GenerateContext, string> Domains = new();");
        Add(
            "CompanyDomain",
            "private static string CompanyDomain(GenerateContext context)\n" +
            "{\n" +
            "    var type = context.Member.DeclaringType;\n" +
            "    var top = context.Parent ?? context;\n" +
            "    for (var at = context.Parent; at is not null; at = at.Parent)\n" +
            "    {\n" +
            "        if (type is not null && type.IsAssignableFrom(global::System.Nullable.GetUnderlyingType(at.Member.Type) ?? at.Member.Type))\n" +
            "        {\n" +
            "            top = at;\n" +
            "        }\n" +
            "    }\n\n" +
            "    return Domains.GetValue(top, static at => English(at).CompanyDomain(at.Source));\n" +
            "}",
            "Domains", "English");

        Add("Places", $"private static readonly {Table}<GenerateContext, PostalAddress> Places = new();");
        Add("PlacesBeside", $"private static readonly {Table}<GenerateContext, PostalAddress> PlacesBeside = new();");
        Add(
            "Place",
            "private static PostalAddress Place(GenerateContext context) =>\n" +
            "    Places.GetValue(context.Parent ?? context, static at =>\n" +
            "    {\n" +
            "        if (at.Parent is not { } holder || !SharesAddress(at.Member.Name))\n" +
            "        {\n" +
            "            return English(at).Address(at.Source);\n" +
            "        }\n\n" +
            "        if (PlacesBeside.TryGetValue(holder, out var beside))\n" +
            "        {\n" +
            "            return at.Source.Int(0, 4) != 0 ? beside : English(at).Address(at.Source);\n" +
            "        }\n\n" +
            "        var made = English(at).Address(at.Source);\n" +
            "        PlacesBeside.Add(holder, made);\n" +
            "        return made;\n" +
            "    });",
            "Places", "PlacesBeside", "SharesAddress", "English");
        Add(
            "SharesAddress",
            "private static bool SharesAddress(string name)\n" +
            "{\n" +
            "    foreach (var role in new[] { \"Shipping\", \"Billing\", \"Mailing\", \"Delivery\" })\n" +
            "    {\n" +
            "        if (name.Contains(role, global::System.StringComparison.OrdinalIgnoreCase))\n" +
            "        {\n" +
            "            return true;\n" +
            "        }\n" +
            "    }\n\n" +
            "    return false;\n" +
            "}");
        foreach (var part in new[] { "Street", "City", "StateCode", "PostalCode", "Country", "CountryCode" })
        {
            Add($"Address_{part}", $"public static string Address_{part}(GenerateContext context) => Place(context).{part};", "Place");
        }

        foreach (var (plain, type) in new[] { ("Double", "double"), ("Single", "float"), ("Decimal", "decimal") })
        {
            foreach (var part in new[] { "Latitude", "Longitude" })
            {
                Add($"Address_{part}_{plain}", $"public static {type} Address_{part}_{plain}(GenerateContext context) => ({type})Place(context).{part};", "Place");
            }
        }

        Add("MoneyCurrencies", $"private static readonly {Table}<GenerateContext, string> MoneyCurrencies = new();");
        Add(
            "Money_Currency",
            "public static string Money_Currency(GenerateContext context) =>\n" +
            "    MoneyCurrencies.GetValue(context.Parent ?? context, static at => English(at).Currencies.Pick(at.Source));",
            "MoneyCurrencies", "English");
        Add(
            "CurrencyDigits",
            "private static int CurrencyDigits(GenerateContext context, decimal min, decimal max, int scale)\n" +
            "{\n" +
            "    var code = Money_Currency(context);\n" +
            "    var digits = scale;\n" +
            "    var currencies = English(context).Currencies;\n" +
            "    for (var i = 0; i < currencies.Count; i++)\n" +
            "    {\n" +
            "        if (currencies[i] == code)\n" +
            "        {\n" +
            $"            digits = int.Parse(currencies.Field(i, 3), {Invariant});\n" +
            "        }\n" +
            "    }\n\n" +
            "    var factor = 1m;\n" +
            "    for (var i = 0; i < digits; i++)\n" +
            "    {\n" +
            "        factor *= 10m;\n" +
            "    }\n\n" +
            "    return decimal.Ceiling(min * factor) > decimal.Floor(max * factor) ? scale : digits;\n" +
            "}",
            "Money_Currency", "English");
        Add(
            "Money_Decimal",
            $"public static decimal Money_Decimal(GenerateContext context, decimal min, decimal max, int scale) => ProfileValues.Decimal(context, min, max, CurrencyDigits(context, min, max, scale));",
            "CurrencyDigits");
        Add(
            "Money_Double",
            "public static double Money_Double(GenerateContext context, double min, double max, int scale)\n" +
            "{\n" +
            "    var digits = CurrencyDigits(context, (decimal)min, (decimal)max, scale);\n" +
            $"    return global::System.Math.Clamp(global::System.Math.Round(ProfileValues.Double(context, min, max), digits), min, max);\n" +
            "}",
            "CurrencyDigits");

        Add(
            "Later",
            "private static global::System.DateTime Later(GenerateContext context, global::System.DateTime start)\n" +
            "{\n" +
            "    var end = start < context.Reference ? context.Reference\n" +
            "        : global::System.DateTime.MaxValue - start < global::System.TimeSpan.FromDays(365) ? global::System.DateTime.MaxValue\n" +
            "        : start.AddDays(365);\n" +
            $"    return start.AddTicks(ProfileValues.Long(context, 0, (end - start).Ticks / global::System.TimeSpan.TicksPerSecond) * global::System.TimeSpan.TicksPerSecond);\n" +
            "}");
        Add("After_DateTime", "public static global::System.DateTime After_DateTime(GenerateContext context, global::System.DateTime start) => Later(context, start);", "Later");
        Add(
            "After_DateTimeOffset",
            "public static global::System.DateTimeOffset After_DateTimeOffset(GenerateContext context, global::System.DateTimeOffset start) =>\n" +
            "    start.AddTicks((Later(context, start.UtcDateTime) - start.UtcDateTime).Ticks);",
            "Later");
        Add(
            "After_DateOnly",
            "public static global::System.DateOnly After_DateOnly(GenerateContext context, global::System.DateOnly start)\n" +
            "{\n" +
            "    var reference = global::System.DateOnly.FromDateTime(context.Reference);\n" +
            "    var end = start < reference ? reference\n" +
            "        : global::System.DateOnly.MaxValue.DayNumber - start.DayNumber < 365 ? global::System.DateOnly.MaxValue\n" +
            "        : start.AddDays(365);\n" +
            $"    return start.AddDays((int)ProfileValues.Long(context, 0, end.DayNumber - start.DayNumber));\n" +
            "}");
        Add(
            "After_TimeOnly",
            "public static global::System.TimeOnly After_TimeOnly(GenerateContext context, global::System.TimeOnly start) =>\n" +
            $"    new(start.Ticks + ProfileValues.Long(context, 0, (global::System.TimeOnly.MaxValue.Ticks - start.Ticks) / global::System.TimeSpan.TicksPerSecond) * global::System.TimeSpan.TicksPerSecond);");
        Add(
            "AtLeast_Decimal",
            "public static decimal AtLeast_Decimal(GenerateContext context, decimal start, decimal min, decimal max, int scale)\n" +
            "{\n" +
            "    var low = global::System.Math.Max(start, min);\n" +
            "    var high = global::System.Math.Max(low, max);\n" +
            "    var factor = 1m;\n" +
            "    for (var i = 0; i < scale; i++)\n" +
            "    {\n" +
            "        factor *= 10m;\n" +
            "    }\n\n" +
            $"    return decimal.Ceiling(low * factor) > decimal.Floor(high * factor) ? low : ProfileValues.Decimal(context, low, high, scale);\n" +
            "}");
        foreach (var (plain, type) in new[] { ("Double", "double"), ("Single", "float") })
        {
            Add(
                $"AtLeast_{plain}",
                $"public static {type} AtLeast_{plain}(GenerateContext context, {type} start, double min, double max, int scale)\n" +
                "{\n" +
                "    var low = global::System.Math.Max(start, min);\n" +
                "    var high = global::System.Math.Max(low, max);\n" +
                $"    return ({type})global::System.Math.Clamp(global::System.Math.Round(ProfileValues.Double(context, low, high), scale), low, high);\n" +
                "}");
        }
    }
}
