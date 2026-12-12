using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Security.Cryptography;
using System.Threading;

namespace VerificationGlue.Data;

/// <summary>The entry point of generated data.</summary>
public static class Generate
{
    internal const string SeedVariable = "VG_DATA_SEED";

    private static readonly AsyncLocal<GenerateScope?> s_current = new();

    private static readonly Lazy<GenerateScope> s_process = new(
        () => new GenerateScope(ProcessSeed(Environment.GetEnvironmentVariable(SeedVariable)), previous: null, culture: null));

    /// <summary>
    /// A value of <typeparamref name="T"/> from its plan. Each value has its own stream of the current scope, keyed by
    /// the type and by how many values of the type the scope gave before. When a <c>[Generate(Shared = true)]</c>
    /// parameter made a value of <typeparamref name="T"/> in the scope, it is that value.
    /// </summary>
    /// <param name="validity">
    /// <see cref="Validity.Invalid"/> for a value that breaks exactly one declared rule of one member, chosen by a
    /// recorded draw. It is never the shared value.
    /// </param>
    /// <param name="file">The file of the call, for the failure record. The compiler sets it.</param>
    /// <param name="line">The line of the call, for the failure record. The compiler sets it.</param>
    /// <example><c>var order = Generate.A&lt;Order&gt;();</c></example>
    /// <exception cref="InvalidOperationException">
    /// <typeparamref name="T"/> has no plan, or <paramref name="validity"/> is <see cref="Validity.Invalid"/> and its
    /// plan has no declared rule that the generator can break.
    /// </exception>
    // RS0026 flags the two A overloads because both have optional parameters. The optional parameters are the validity
    // and the caller information, and a call with arguments binds the overload with overrides by its first argument.
#pragma warning disable RS0026
    public static T A<T>(Validity validity = Validity.Valid, [CallerFilePath] string file = "", [CallerLineNumber] int line = 0)
#pragma warning restore RS0026
    {
        ThrowIfUndefined(validity);
        var name = TypeNames.CSharp(typeof(T));
        if (validity == Validity.Invalid)
        {
            var invalid = $"Generate.A<{name}>(Validity.Invalid)";
            return Invalid(invalid, file, line, PlanFor<T>(invalid, file, line), OverrideTable.Empty());
        }

        var call = $"Generate.A<{name}>()";
        var plan = PlanFor<T>(call, file, line);
        return Current.TryShared<T>(out var shared) ? shared : plan.Create(Start(call, file, line, plan, instance: null));
    }

    /// <summary>
    /// A value of <typeparamref name="T"/> from its plan, with the overrides that <paramref name="overrides"/> sets.
    /// Each <c>Where</c> names a member by its path, and the plan applies each override before it constructs the value,
    /// so a constructor parameter or an <c>init</c> member can be overridden. Every other member is generated as
    /// usual, from the same stream that <see cref="A{T}(Validity, string, int)"/> would use.
    /// </summary>
    /// <param name="overrides">Sets the overrides. It runs once, before the value is made.</param>
    /// <param name="validity">
    /// <see cref="Validity.Invalid"/> for a value that breaks exactly one declared rule of one member, chosen by a
    /// recorded draw among the rules that no override sets. <c>Invalid()</c> or <c>Breaks(rule)</c> on a member chooses
    /// the rule, and makes the value invalid with no need for this argument.
    /// </param>
    /// <param name="file">The file of the call, for the failure record. The compiler sets it.</param>
    /// <param name="line">The line of the call, for the failure record. The compiler sets it.</param>
    /// <example><c>var order = Generate.A&lt;Order&gt;(o =&gt; o.Where(t =&gt; t.Total).Is(30m));</c></example>
    /// <exception cref="ArgumentException">A selector is not a member path.</exception>
    /// <exception cref="InvalidOperationException">
    /// <typeparamref name="T"/> has no plan, no plan made a value at the path of an override, or the value is invalid
    /// and the plan has no rule that the generator can break where the call asks.
    /// </exception>
#pragma warning disable RS0026
    public static T A<T>(Action<Overrides<T>> overrides, Validity validity = Validity.Valid, [CallerFilePath] string file = "", [CallerLineNumber] int line = 0)
#pragma warning restore RS0026
    {
        ArgumentNullException.ThrowIfNull(overrides);
        ThrowIfUndefined(validity);
        var name = TypeNames.CSharp(typeof(T));
        var call = validity == Validity.Invalid ? $"Generate.A<{name}>(overrides, Validity.Invalid)" : $"Generate.A<{name}>(overrides)";
        var plan = PlanFor<T>(call, file, line);
        var set = new Overrides<T>();
        overrides(set);
        var table = set.Table();
        if (validity == Validity.Invalid || table?.Marks().Count > 0)
        {
            return Invalid(call, file, line, plan, table ?? OverrideTable.Empty());
        }

        var value = plan.Create(Start(call, file, line, plan, instance: null, table));
        table?.ThrowIfUnread(call + At(file, line));
        return value;
    }

    /// <summary>
    /// <paramref name="count"/> values of <typeparamref name="T"/> from its plan. Each draws from the stream that a call
    /// of <see cref="A{T}(Validity, string, int)"/> would use, so each is the shared value of a
    /// <c>[Generate(Shared = true)]</c> parameter of <typeparamref name="T"/> when the scope has one. The values share
    /// their parents: a member of a value whose type is a class with a key and is not <typeparamref name="T"/>, such as
    /// <c>Order.Customer</c>, is a new value or the value of the same member of a value made before in the call, with a
    /// draw for which. With <c>k</c> such values before it, a new one is one draw in <c>k + 1</c>, so ten orders share a
    /// few customers. <see cref="GeneratePlan{T}.HasKey"/> says which types have a key.
    /// </summary>
    /// <param name="count">How many values to make.</param>
    /// <param name="file">The file of the call, for the failure record. The compiler sets it.</param>
    /// <param name="line">The line of the call, for the failure record. The compiler sets it.</param>
    /// <example><c>var orders = Generate.Many&lt;Order&gt;(3);</c></example>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="count"/> is negative.</exception>
    /// <exception cref="InvalidOperationException"><typeparamref name="T"/> has no plan.</exception>
    public static List<T> Many<T>(int count, [CallerFilePath] string file = "", [CallerLineNumber] int line = 0)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(count);
        var call = $"Generate.Many<{TypeNames.CSharp(typeof(T))}>({count.ToString(CultureInfo.InvariantCulture)})";
        var plan = PlanFor<T>(call, file, line);
        var values = new List<T>(count);
        var parents = new ParentPool();
        for (var i = 0; i < count; i++)
        {
            values.Add(Current.TryShared<T>(out var shared) ? shared : plan.Create(Start(call, file, line, plan, instance: null, parents: parents)));
        }

        return values;
    }

    /// <summary>
    /// A fake value for <paramref name="input"/>, the same for the same input in every run, scope and process. An input
    /// that has the form of an email gives an email under a reserved domain, such as <c>jane.smith@example.com</c>, with
    /// a name of the data language of the current scope. Any other input keeps its form: each letter becomes a letter
    /// of the same case, each digit a digit, and every other character stays, so <c>(212) 555-7123</c> gives a number
    /// of the same form. Use it to replace real values in captured data, such as a snapshot, that must not hold them.
    /// </summary>
    /// <param name="input">The real value.</param>
    /// <example><c>var email = Generate.From("someone@contoso.com");</c></example>
    public static string From(string input)
    {
        ArgumentNullException.ThrowIfNull(input);
        var source = new GenerateSource(GenerateSeed.ForInput(input));
        var at = input.IndexOf('@', StringComparison.Ordinal);
        if (at > 0 && at < input.Length - 1 && input.IndexOf('@', at + 1) < 0 && !input.Contains(' ', StringComparison.Ordinal))
        {
            var data = Locales.For(Current.Culture);
            var first = data.FirstNames.Pick(source);
            return data.Email(source, first, data.LastNames.Pick(source));
        }

        var text = input.ToCharArray();
        for (var i = 0; i < text.Length; i++)
        {
            var c = text[i];
            text[i] = c switch
            {
                >= 'a' and <= 'z' => (char)('a' + source.Int(0, 25)),
                >= 'A' and <= 'Z' => (char)('A' + source.Int(0, 25)),
                >= '0' and <= '9' => (char)('0' + source.Int(0, 9)),
                _ when char.IsLetter(c) => char.IsUpper(c) ? (char)('A' + source.Int(0, 25)) : (char)('a' + source.Int(0, 25)),
                _ => c,
            };
        }

        return new string(text);
    }

    /// <summary>
    /// A value of <typeparamref name="T"/> from its plan, the same for the same <paramref name="input"/> in every run,
    /// scope and process: its stream's seed is a hash of the input and the type, not of the scope's seed. It is made in
    /// a scope of its own, under <see cref="Profiles.Typical"/> at <see cref="GenerateScope.MaxSize"/>, with the data
    /// language and the clock of the current scope. So a key or a unique member does not draw again for a value of the
    /// current scope, the value is never a <c>[Generate(Shared = true)]</c> value, and the current scope keeps nothing
    /// of it. Use it to replace a real record in captured data with a fake one that stays the same each time the data
    /// is captured.
    /// </summary>
    /// <param name="input">The real value that keys the fake one, such as a real customer's ID.</param>
    /// <param name="file">The file of the call, for the failure record. The compiler sets it.</param>
    /// <param name="line">The line of the call, for the failure record. The compiler sets it.</param>
    /// <example><c>var customer = Generate.From&lt;Customer&gt;(real.Id.ToString());</c></example>
    /// <exception cref="InvalidOperationException"><typeparamref name="T"/> has no plan.</exception>
    public static T From<T>(string input, [CallerFilePath] string file = "", [CallerLineNumber] int line = 0)
    {
        ArgumentNullException.ThrowIfNull(input);
        var call = $"Generate.From<{TypeNames.CSharp(typeof(T))}>(input)";
        var plan = PlanFor<T>(call, file, line);
        var seed = GenerateSeed.ForInput(input, TypeOf<T>.Key);
        var current = Current;
        var scope = new GenerateScope(seed, s_current.Value, current.Culture, Profiles.Typical, current.Time, GenerateScope.MaxSize);
        s_current.Value = scope;
        try
        {
            var listener = GenerateReports.Listener;
            var context = GenerateContext.Start(new GenerateSource(seed), TypeOf<T>.Root, instance: null, scope, log: Log(listener, scope));
            listener?.Generated(new GeneratedValue(call, typeof(T), parameter: null, file, line, seed, context, made => plan.Create(made), instance: null));
            return plan.Create(context);
        }
        finally
        {
            scope.Dispose();
        }
    }

    /// <summary>
    /// Fills the settable members of <paramref name="instance"/>, which the caller made, from the plan of the static
    /// type <typeparamref name="T"/>. The type that <c>GetType()</c> gives is not read. It draws from a stream of
    /// its own, as <see cref="A{T}(Validity, string, int)"/> does.
    /// </summary>
    /// <param name="instance">The value to fill.</param>
    /// <param name="file">The file of the call, for the failure record. The compiler sets it.</param>
    /// <param name="line">The line of the call, for the failure record. The compiler sets it.</param>
    /// <example><c>var order = new Order(customer); Generate.Populate(order);</c></example>
    /// <exception cref="InvalidOperationException"><typeparamref name="T"/> has no plan.</exception>
    public static void Populate<T>(T instance, [CallerFilePath] string file = "", [CallerLineNumber] int line = 0)
        where T : class
    {
        ArgumentNullException.ThrowIfNull(instance);
        var call = $"Generate.Populate<{TypeNames.CSharp(typeof(T))}>()";
        var plan = PlanFor<T>(call, file, line);
        plan.Populate(instance, Start(call, file, line, plan, instance));
    }

    /// <summary>
    /// One case for each rule of <typeparamref name="T"/> and of the types its plan reaches that a value can break, in
    /// the order of the plan, which the generator fixes at build time. Each case has the key <c>Path:Rule</c>, such as
    /// <c>Customer.Email:EmailAddress</c>, so as the rows of a <c>[RowSource]</c> each case is a test whose ID does
    /// not change when a rule is added. A second rule of the same rule at the same path adds what gives it, as in
    /// <c>Total:Range:OrderValidator.InclusiveBetween</c>.
    /// </summary>
    /// <remarks>
    /// A rule that construction cannot reach is left out: a rule that a guard clause of the type checks, because the
    /// constructor would throw, a key or a unique index, which needs a value made before in the scope, and a rule
    /// below a back reference, a member that a generator makes or a cycle. Each case makes its
    /// <see cref="InvalidCase{T}.Value"/> when it is read, so listing the cases draws nothing.
    /// </remarks>
    /// <param name="inferred">True to add a case for each rule that the generator inferred, such as an end at or after its start.</param>
    /// <param name="file">The file of the call, for the failure record. The compiler sets it.</param>
    /// <param name="line">The line of the call, for the failure record. The compiler sets it.</param>
    /// <example><c>public static IEnumerable&lt;InvalidCase&lt;CreateOrder&gt;&gt; Rejected() =&gt; Generate.EachInvalid&lt;CreateOrder&gt;();</c></example>
    /// <exception cref="InvalidOperationException"><typeparamref name="T"/> has no plan, or its plan has no rule that a value can break.</exception>
    public static IReadOnlyList<InvalidCase<T>> EachInvalid<T>(bool inferred = false, [CallerFilePath] string file = "", [CallerLineNumber] int line = 0)
    {
        var name = TypeNames.CSharp(typeof(T));
        var call = $"Generate.EachInvalid<{name}>({(inferred ? "inferred: true" : "")})";
        var plan = PlanFor<T>(call, file, line);
        var rules = plan.Rules;
        var cases = new List<InvalidCase<T>>();
        var keys = new HashSet<string>(StringComparer.Ordinal);
        foreach (var rule in rules)
        {
            if ((rule.IsInferred && !inferred) || rule.Rule is Rule.Key or Rule.Unique)
            {
                continue;
            }

            var key = rule.Path + ":" + rule.Rule.ToString();
            if (!keys.Add(key) && !keys.Add(key += ":" + rule.From))
            {
                continue;
            }

            var each = rule;
            var caseKey = key;
            cases.Add(new InvalidCase<T>(rule.Path, rule.Rule, key, scope => Case(call, file, line, plan, each, caseKey, scope)));
        }

        if (cases.Count == 0)
        {
            var reason = rules.Any(rule => rule.Rule is Rule.Key or Rule.Unique)
                ? " A key or a unique index is broken by a copy of a value made before in the scope, so a case of its own cannot break it."
                : !inferred && rules.Count > 0
                ? " Its rules are inferred, and EachInvalid<T>(inferred: true) lists them."
                : " A nullable annotation alone is not a rule. Add a validation attribute or a validator to a member.";
            throw new InvalidOperationException(
                $"{call}{At(file, line)} found no rule of {name} or of the types its plan reaches that a value can break.{reason}");
        }

        return cases.AsReadOnly();
    }

    /// <summary>
    /// A small fixed set of values of <typeparamref name="T"/> that gives each pair of value classes of two members in
    /// some case, by the method of Microsoft's PICT. A member's classes are the edges that
    /// <see cref="Profiles.Boundary"/> draws for it and <see cref="ValueClass.Typical"/>: the lowest and the highest value
    /// of a range, empty or the shortest and the longest text that a length allows, empty or the fewest and the most
    /// items of a collection, and null for a nullable member. The members are those of <typeparamref name="T"/> and of
    /// the types its plan reaches, with index 0 for an item of a collection, and a member with one class is left out.
    /// Each case has a <see cref="PairwiseCase{T}.Key"/>, such as <c>Quantity:Minimum Note:Null</c>, so as the rows of a
    /// <c>[RowSource]</c> each case is a test whose ID is the same in every run.
    /// </summary>
    /// <remarks>
    /// The classes come from one value of the plan, made in a scope of its own from a fixed seed, which records the
    /// classes that each draw of <see cref="ProfileValues"/> and <see cref="GenerateContext.Count(int, int, int)"/> has
    /// at each path. So the cases depend on the plan and not on the seed of the scope, and listing them makes no value
    /// that a listener receives. Each case makes its <see cref="PairwiseCase{T}.Value"/> when it is read.
    /// </remarks>
    /// <param name="file">The file of the call, for the failure record. The compiler sets it.</param>
    /// <param name="line">The line of the call, for the failure record. The compiler sets it.</param>
    /// <example><c>public static IEnumerable&lt;PairwiseCase&lt;Order&gt;&gt; Orders() =&gt; Generate.Pairwise&lt;Order&gt;();</c></example>
    /// <exception cref="InvalidOperationException"><typeparamref name="T"/> has no plan, or no member of its plan has two classes.</exception>
    public static IReadOnlyList<PairwiseCase<T>> Pairwise<T>([CallerFilePath] string file = "", [CallerLineNumber] int line = 0)
    {
        var name = TypeNames.CSharp(typeof(T));
        var call = $"Generate.Pairwise<{name}>()";
        var plan = PlanFor<T>(call, file, line);
        var members = Classes(plan);
        if (members.Count == 0)
        {
            throw new InvalidOperationException(
                $"{call}{At(file, line)} found no member of {name} or of the types its plan reaches with two value classes. A number, a date or a time with a range, a text with a length, a collection and a nullable member have classes. A member whose pattern gives a form, such as an email, a bool or an enum has none.");
        }

        var rows = members.Count == 1
            ? [.. members[0].Classes.Select(each => new List<KeyValuePair<string, ValueClass>> { new(members[0].Path, each) })]
            : PairwiseCover.Rows(members);
        var cases = new List<PairwiseCase<T>>(rows.Count);
        foreach (var row in rows)
        {
            var key = string.Join(" ", row.Where(each => each.Value != ValueClass.Typical).Select(each => each.Key + ":" + each.Value.ToString()));
            var caseKey = key.Length == 0 ? nameof(ValueClass.Typical) : key;
            var classes = new Dictionary<string, ValueClass>(row, StringComparer.OrdinalIgnoreCase).AsReadOnly();
            cases.Add(new PairwiseCase<T>(caseKey, classes, scope => Pair(call, file, line, plan, classes, caseKey, scope)));
        }

        return cases.AsReadOnly();
    }

    /// <summary>
    /// Sets the seed of every value generated in this flow until the scope is disposed. A test that opens a scope
    /// with the same seed gets the same values in every run and on every operating system. Under
    /// VerificationGlue.Tests the runner opens one for each attempt of a test.
    /// </summary>
    /// <param name="seed">The seed of the values.</param>
    /// <param name="profile">
    /// The profile of the values, one of <see cref="Profiles.All"/> ignoring case, such as <c>boundary</c>, which
    /// <see cref="GenerateContext.Profile"/> gives. Null keeps the profile of the scope open before this one, or
    /// <see cref="Profiles.Default"/>.
    /// </param>
    /// <param name="culture">
    /// The language of the data, such as <c>fr</c> or <c>fr-CA</c>, which <see cref="GenerateContext.Culture"/> gives.
    /// Null keeps the language of the scope open before this one, or <c>en</c>. The machine's culture never sets it.
    /// </param>
    /// <param name="time">
    /// The clock that generated dates are relative to, such as a test's <c>FakeTimeProvider</c>. Each value reads it
    /// once, when it begins, into <see cref="GenerateContext.Reference"/>. Null keeps the clock of the scope open
    /// before this one, or <see cref="Dates.Reference"/>. The machine's clock is never read.
    /// </param>
    /// <param name="size">
    /// The size of the values, from 0 to <see cref="GenerateScope.MaxSize"/>, which <see cref="GenerateScope.Size"/>
    /// gives. A search grows it over its cases, so early cases are small. Null keeps the size of the scope open before
    /// this one, or <see cref="GenerateScope.MaxSize"/>.
    /// </param>
    /// <example><c>using var scope = Generate.Scope(81723, culture: "fr");</c></example>
    /// <exception cref="ArgumentException"><paramref name="profile"/> is not one of <see cref="Profiles.All"/>, or <paramref name="culture"/> is empty or white space.</exception>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="size"/> is not from 0 to <see cref="GenerateScope.MaxSize"/>.</exception>
    public static GenerateScope Scope(long seed, string? profile = null, string? culture = null, TimeProvider? time = null, int? size = null)
    {
        if (profile is not null)
        {
            profile = Profiles.Name(profile, nameof(profile));
        }

        if (culture is not null)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(culture);
        }

        if (size is { } sized)
        {
            ArgumentOutOfRangeException.ThrowIfNegative(sized, nameof(size));
            ArgumentOutOfRangeException.ThrowIfGreaterThan(sized, GenerateScope.MaxSize, nameof(size));
        }

        var scope = new GenerateScope(seed, s_current.Value, culture, profile, time, size);
        s_current.Value = scope;
        return scope;
    }

    /// <summary>
    /// The seed of the scope open in this flow. With no scope it is the seed of the process: the value of
    /// <c>VG_DATA_SEED</c> when it is set, or a random number chosen once.
    /// </summary>
    /// <exception cref="InvalidOperationException"><c>VG_DATA_SEED</c> is set to something other than a whole number.</exception>
    public static long CurrentSeed => Current.Seed;

    /// <summary>
    /// The language of the data in this flow, such as <c>en</c> or <c>fr-CA</c>: the culture of the scope open in this
    /// flow, or <c>en</c>. Generated plans read it to pick the lists that <see cref="GenerateForAttribute"/> providers
    /// replace for a culture.
    /// </summary>
    public static string CurrentCulture => Current.Culture;

    /// <summary>
    /// The value of a <c>[Generate]</c> parameter, from the plan that the generator wrote for it. A test framework
    /// calls it for each such parameter. The value draws from a stream of the current scope keyed by
    /// <paramref name="name"/>, so it does not depend on the other values of the test or on their order. When a
    /// <c>[Generate(Shared = true)]</c> parameter made a value of <typeparamref name="T"/> in the scope, it is that
    /// value, and when <paramref name="attribute"/> sets <see cref="GenerateAttribute.Shared"/>, the value becomes the
    /// shared value of <typeparamref name="T"/>.
    /// </summary>
    /// <param name="key">
    /// The parameter's key: the documentation ID of the method or constructor that declares it, <c>#</c> and its name,
    /// such as <c>M:Shop.Tests.OrderTests.Ships(Shop.Order)#order</c>.
    /// </param>
    /// <param name="name">The parameter's name, which keys its stream.</param>
    /// <param name="attribute">The parameter's <see cref="GenerateAttribute"/>, or null for its defaults.</param>
    /// <exception cref="ArgumentException">The <see cref="GenerateAttribute.Profile"/> of <paramref name="attribute"/> is not one of <see cref="Profiles.All"/>.</exception>
    /// <exception cref="InvalidOperationException">The generator wrote no plan for the parameter.</exception>
    public static T Parameter<T>(string key, string name, GenerateAttribute? attribute = null)
    {
        ArgumentNullException.ThrowIfNull(key);
        ArgumentNullException.ThrowIfNull(name);
        var profile = attribute?.Profile is { } named ? Profiles.Name(named, nameof(attribute)) : null;
        var scope = Current;
        var invalid = attribute?.Validity == Validity.Invalid;
        if (!invalid && scope.TryShared<T>(out var shared))
        {
            return shared;
        }

        var entry = ParameterPlans.Find<T>(key) ?? throw new InvalidOperationException(
            $"The [Generate] parameter '{name}' of type {TypeNames.CSharp(typeof(T))} has no plan. The VerificationGlue.Data generator writes one for each [Generate] parameter of the project that declares it, and it did not run for {key}. Reference the VerificationGlue.Data package, which adds the generator, from that project.");
        var call = "[Generate] " + name;
        var table = invalid ? OverrideTable.Empty() : null;
        Func<GenerateContext, T> make = entry.Plan.Create;
        if (table is not null)
        {
            var candidates = Breaking.Candidates(entry.Plan.Rules, table, scope, $"[Generate(Validity = Validity.Invalid)] {name} of {key}", typeof(T));
            make = made =>
            {
                Breaking.Break(made, candidates, table);
                return entry.Plan.Create(made);
            };
        }

        var seed = GenerateSeed.ForParameter(scope.Seed, name);
        var listener = GenerateReports.Listener;
        var context = GenerateContext.Start(new GenerateSource(seed), entry.Member, instance: null, scope, table, profile: profile, log: Log(listener, scope));
        listener?.Generated(new GeneratedValue(call, typeof(T), name, "", 0, seed, context, made => make(made), instance: null));
        var value = make(context);
        table?.ThrowIfUnread($"[Generate(Validity = Validity.Invalid)] {name} of {key}");
        if (attribute?.Shared == true)
        {
            scope.Share(typeof(T), value);
        }

        return value;
    }

    internal static GenerateScope Current => s_current.Value ?? s_process.Value;

    /// <summary>The scope open in this flow, or null when none is.</summary>
    internal static GenerateScope? Open => s_current.Value;

    internal static void Restore(GenerateScope? previous) => s_current.Value = previous;

    private static GeneratePlan<T> PlanFor<T>(string call, string file, int line)
    {
        if (Plans<T>.Instance is { } plan)
        {
            return plan;
        }

        throw Plans.Missing(typeof(T), call + At(file, line));
    }

    private static string At(string file, int line) =>
        file.Length == 0 ? "" : $" at {Path.GetFileName(file)}:{line.ToString(CultureInfo.InvariantCulture)}";

    /// <summary>
    /// The root context of the next value of <typeparamref name="T"/>. A listener of the flow receives the value with
    /// what a replay needs: the plan for a value the plan makes, or the instance that <see cref="Populate{T}"/> fills.
    /// </summary>
    private static GenerateContext Start<T>(string call, string file, int line, GeneratePlan<T> plan, object? instance, OverrideTable? overrides = null, Func<GenerateContext, T>? make = null, ParentPool? parents = null)
    {
        var scope = Current;
        var (source, seed) = scope.NextSource(TypeOf<T>.Key);
        var listener = GenerateReports.Listener;
        var context = GenerateContext.Start(source, TypeOf<T>.Root, instance, scope, overrides, log: Log(listener, scope), parents: parents);
        make ??= plan.Create;
        listener?.Generated(new GeneratedValue(call, typeof(T), parameter: null, file, line, seed, context, instance is null ? made => make(made) : null, instance));
        return context;
    }

    /// <summary>
    /// A value of <paramref name="plan"/> that breaks one of its rules. The rules that the call may break are fixed
    /// first, and the value's first draw after the swarm draws picks one, so a replay of the value breaks the same rule.
    /// </summary>
    private static T Invalid<T>(string call, string file, int line, GeneratePlan<T> plan, OverrideTable table)
    {
        var candidates = Breaking.Candidates(plan.Rules, table, Current, call + At(file, line), typeof(T));
        T Make(GenerateContext made)
        {
            Breaking.Break(made, candidates, table);
            return plan.Create(made);
        }

        var value = Make(Start(call, file, line, plan, instance: null, table, Make));
        table.ThrowIfUnread(call + At(file, line));
        return value;
    }

    /// <summary>
    /// The value of one case of <see cref="EachInvalid{T}"/> in <paramref name="scope"/>: a value of
    /// <paramref name="plan"/> that breaks <paramref name="rule"/>, from a stream keyed by the case.
    /// </summary>
    private static T Case<T>(string call, string file, int line, GeneratePlan<T> plan, GenerateRule rule, string key, GenerateScope scope)
    {
        var at = call + At(file, line);
        var entry = rule.Entry(scope) ?? throw new InvalidOperationException($"{at} cannot break {rule.Display} at '{rule.Path}' in this scope.");
        var table = OverrideTable.Empty();
        List<(GenerateRule Rule, Override Entry)> candidates = [(rule, entry)];
        T Make(GenerateContext made)
        {
            Breaking.Break(made, candidates, table);
            return plan.Create(made);
        }

        var seed = GenerateSeed.ForCase(scope.Seed, TypeOf<T>.Key, key);
        var listener = GenerateReports.Listener;
        var context = GenerateContext.Start(new GenerateSource(seed), TypeOf<T>.Root, instance: null, scope, table, log: Log(listener, scope));
        listener?.Generated(new GeneratedValue(call, typeof(T), parameter: null, file, line, seed, context, made => Make(made), instance: null));
        var value = Make(context);
        table.ThrowIfUnread(at);
        return value;
    }

    /// <summary>
    /// The path and the classes of each member of <paramref name="plan"/> with two classes or more, in the order a value
    /// first reaches them. One value of the plan finds them, made from a fixed seed in a scope of its own under
    /// <see cref="Profiles.Typical"/>, with no null and one item in each collection where its rules allow, so it reaches
    /// the members below. The current scope keeps nothing of it.
    /// </summary>
    private static List<(string Path, ValueClass[] Classes)> Classes<T>(GeneratePlan<T> plan)
    {
        var probe = new ClassProbe();
        var seed = GenerateSeed.ForPair(0, TypeOf<T>.Key, "");
        var current = Current;
        var scope = new GenerateScope(seed, s_current.Value, current.Culture, Profiles.Typical, current.Time, GenerateScope.MaxSize);
        s_current.Value = scope;
        try
        {
            plan.Create(GenerateContext.Start(new GenerateSource(seed), TypeOf<T>.Root, instance: null, scope, OverrideTable.ForProbe(probe)));
        }
        finally
        {
            scope.Dispose();
        }

        return probe.Paths
            .Select(each => (each.Path, Classes: ValueClasses.Of(each.Classes)))
            .Where(each => each.Classes.Length > 1)
            .ToList();
    }

    /// <summary>
    /// The value of one case of <see cref="Pairwise{T}"/> in <paramref name="scope"/>: a value of <paramref name="plan"/>
    /// whose members have <paramref name="classes"/>, from a stream keyed by the case.
    /// </summary>
    private static T Pair<T>(string call, string file, int line, GeneratePlan<T> plan, IReadOnlyDictionary<string, ValueClass> classes, string key, GenerateScope scope)
    {
        var seed = GenerateSeed.ForPair(scope.Seed, TypeOf<T>.Key, key);
        var listener = GenerateReports.Listener;
        var context = GenerateContext.Start(new GenerateSource(seed), TypeOf<T>.Root, instance: null, scope, OverrideTable.ForClasses(classes), log: Log(listener, scope));
        listener?.Generated(new GeneratedValue(call, typeof(T), parameter: null, file, line, seed, context, made => plan.Create(made), instance: null));
        return plan.Create(context);
    }

    private static void ThrowIfUndefined(Validity validity)
    {
        if (validity is not (Validity.Valid or Validity.Invalid))
        {
            throw new ArgumentOutOfRangeException(nameof(validity), validity, "Validity is Valid or Invalid.");
        }
    }

    /// <summary>A log for a value that <paramref name="listener"/> receives, or null when no listener receives it.</summary>
    private static ValueLog? Log(IGenerateListener? listener, GenerateScope scope) => listener is null ? null : new ValueLog(scope.SharedCount);

    /// <summary>The seed of the process: <paramref name="variable"/> when it is set, or a random number.</summary>
    internal static long ProcessSeed(string? variable)
    {
        if (string.IsNullOrWhiteSpace(variable))
        {
            return RandomNumberGenerator.GetInt32(int.MaxValue);
        }

        if (long.TryParse(variable.Trim(), NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var seed))
        {
            return seed;
        }

        throw new InvalidOperationException($"{SeedVariable} is '{variable}', which is not a whole number. Set it to a seed such as 81723, or unset it for a random seed.");
    }
}
