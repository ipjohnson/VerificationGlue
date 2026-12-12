using System;
using System.Globalization;

namespace VerificationGlue.Data;

/// <summary>
/// Where a generated value goes: the member it fills, the object being filled and the contexts above it. A plan
/// receives one for the value it makes, and makes one for each member with <see cref="ForMember"/>.
/// </summary>
public sealed class GenerateContext
{
    internal const int MaxDepth = 64;

    internal const int MaxUniqueDraws = 100;

    internal const int MaxConstructDraws = 100;

    private readonly GenerateScope? _scope;

    private readonly OverrideTable? _overrides;

    private Override? _override;

    private readonly bool _inGenerator;

    private readonly Delegate? _default;

    private readonly string? _profile;

    private readonly ValueLog? _log;

    private GenerateContext(GenerateSource source, GenerateMember member, GenerateContext? parent, object? instance, string path, int depth, GenerateScope? scope, OverrideTable? overrides, string? profile, DateTime reference, ValueLog? log)
    {
        _scope = scope;
        _overrides = overrides;
        _override = overrides?.Find(path);
        _profile = profile;
        _log = log;
        Reference = reference;
        Source = source;
        Member = member;
        Parent = parent;
        Instance = instance;
        Path = path;
        Depth = depth;
    }

    private GenerateContext(GenerateContext context, Delegate? plan)
        : this(context, context._profile)
    {
        _inGenerator = true;
        _default = plan;
    }

    private GenerateContext(GenerateContext context, string? profile)
    {
        _scope = context._scope;
        _overrides = context._overrides;
        _override = context._override;
        _inGenerator = context._inGenerator;
        _default = context._default;
        _profile = profile;
        _log = context._log;
        Reference = context.Reference;
        Source = context.Source;
        Member = context.Member;
        Parent = context.Parent;
        Instance = context.Instance;
        Path = context.Path;
        Depth = context.Depth;
    }

    /// <summary>
    /// The recorded source that every draw of this value goes through. A plan or a generator that draws from
    /// anything else gives values that a seed does not replay.
    /// </summary>
    public GenerateSource Source { get; }

    /// <summary>The member this value fills.</summary>
    public GenerateMember Member { get; }

    /// <summary>The context of the value that holds this one, or null for the value a <see cref="Generate"/> call returns.</summary>
    public GenerateContext? Parent { get; }

    /// <summary>The object being filled, or null for a constructor argument.</summary>
    public object? Instance { get; }

    /// <summary>
    /// The path of the member from the value a <see cref="Generate"/> call returns, such as <c>Customer.Email</c>.
    /// It is empty for that value itself.
    /// </summary>
    public string Path { get; }

    /// <summary>How many members below the value of the <see cref="Generate"/> call this one is. That value is at 0.</summary>
    public int Depth { get; }

    /// <summary>
    /// The language of the data, such as <c>en</c> or <c>fr-CA</c>, from the scope that was current when the value of
    /// the <see cref="Generate"/> call began. A list that a <see cref="GenerateForAttribute"/> provider replaces for a
    /// culture is used when this is that culture or one under it.
    /// </summary>
    public string Culture => (_scope ?? Generate.Current).Culture;

    /// <summary>
    /// The profile of the value, one of <see cref="Profiles.All"/>: the <c>Profile</c> of the
    /// <see cref="GenerateAttribute"/> of a parameter, or else the profile of the scope that was current when the value
    /// of the <see cref="Generate"/> call began. The plans that the generator writes are the same for every profile, and
    /// draw through <see cref="ProfileValues"/>, which reads it.
    /// </summary>
    public string Profile => _profile ?? (_scope ?? Generate.Current).Profile;

    /// <summary>
    /// The date that the dates of this value are relative to, read once when the value of the <see cref="Generate"/>
    /// call began: the time of the scope's <see cref="GenerateScope.Time"/>, such as the test's
    /// <c>FakeTimeProvider</c>, or <see cref="Dates.Reference"/>. A generator passes it to <see cref="Dates"/>, so a
    /// seed gives the same dates on any day.
    /// </summary>
    public DateTime Reference { get; }

    /// <summary>
    /// The context of <paramref name="member"/> of the value of this context. Pass the object being filled as
    /// <paramref name="instance"/>, or null for a constructor argument.
    /// </summary>
    /// <exception cref="InvalidOperationException">The member is more than 64 members deep.</exception>
    public GenerateContext ForMember(GenerateMember member, object? instance = null)
    {
        ArgumentNullException.ThrowIfNull(member);
        var path = member.Kind == GenerateMemberKind.Root ? Path
            : Path.Length == 0 ? member.Name
            : $"{Path}.{member.Name}";

        return Child(member, instance, path);
    }

    /// <summary>
    /// The context of item <paramref name="index"/> of the collection of this context, at the path
    /// <c>Lines[2]</c>. <paramref name="item"/> describes every item of the collection, with the
    /// <see cref="GenerateMemberKind.Element"/> kind. The item has no instance.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="index"/> is negative.</exception>
    /// <exception cref="InvalidOperationException">The item is more than 64 members deep.</exception>
    public GenerateContext ForItem(GenerateMember item, int index)
    {
        ArgumentNullException.ThrowIfNull(item);
        ArgumentOutOfRangeException.ThrowIfNegative(index);
        return Child(item, instance: null, string.Create(CultureInfo.InvariantCulture, $"{Path}[{index}]"));
    }

    private GenerateContext Child(GenerateMember member, object? instance, string path)
    {
        if (Depth >= MaxDepth)
        {
            throw new InvalidOperationException(
                $"Generating {TypeNames.CSharp(Root.Member.Type)} went more than {MaxDepth} members deep, at '{path}'. A plan that makes a new value of a type that holds it never stops. Point the member back at the value that holds it, or leave it null.");
        }

        var child = new GenerateContext(Source, member, this, instance, path, Depth + 1, _scope, _overrides, _profile, Reference, _log);
        child.Logged();
        return child;
    }

    /// <summary>In a replay, lists this context's member when a rule of the plan fills it and no override sets it.</summary>
    private void Logged()
    {
        if (_log?.Members is { } members && Member.Pattern is { } pattern && _override is not ValueOverride)
        {
            members.Add(new ReplayedMember(Path, pattern, Member.Reason));
        }
    }

    /// <summary>
    /// The value of <paramref name="member"/> from <paramref name="plan"/>, made in the member's context. An override
    /// of the member's path gives the value in place of the plan.
    /// </summary>
    public T Value<T>(GenerateMember member, GeneratePlan<T> plan, object? instance = null)
    {
        ArgumentNullException.ThrowIfNull(plan);
        var context = ForMember(member, instance);
        return context.HasOverride ? context.Override<T>() : context.Create(plan);
    }

    /// <summary>
    /// The value of <typeparamref name="T"/> in this context: the value that a <c>[Generate(Shared = true)]</c>
    /// parameter made of <typeparamref name="T"/> in the scope that was current when the value of the
    /// <see cref="Generate"/> call began, or else the value that <paramref name="plan"/> makes. A generated plan calls
    /// it for each member whose type has a plan.
    /// </summary>
    public T Create<T>(GeneratePlan<T> plan)
    {
        ArgumentNullException.ThrowIfNull(plan);
        return (_scope ?? Generate.Current).TryShared<T>(out var shared, _log?.SharedLimit ?? int.MaxValue) ? shared : plan.Create(this);
    }

    /// <summary>
    /// Whether a <see cref="Overrides{T}.Where{TValue}"/> override of the <see cref="Generate"/> call sets the value at
    /// <see cref="Path"/>. A plan checks it before it draws, and takes the value from <see cref="Override{T}"/>.
    /// </summary>
    public bool HasOverride => _override is ValueOverride;

    /// <summary>
    /// Whether an override of the <see cref="Generate"/> call names a path below <see cref="Path"/>, or sets the number
    /// of items at it. A plan does not make such a value null, so the override has a value to reach.
    /// </summary>
    public bool HasOverrideBelow => _overrides?.IsBelow(Path) == true;

    /// <summary>
    /// The value that the override of <see cref="Path"/> gives. <c>Is</c> takes no draw, and <c>Uses</c>,
    /// <c>IsOneOf</c> and <c>Between</c> draw from this context's <see cref="Source"/>.
    /// </summary>
    /// <exception cref="InvalidOperationException">No override sets the value at this path, or its value is not a <typeparamref name="T"/>.</exception>
    public T Override<T>()
    {
        if (_override is not ValueOverride entry)
        {
            throw new InvalidOperationException($"No override sets the value at '{Path}'. Read {nameof(HasOverride)} before {nameof(Override)}.");
        }

        entry.Read = true;
        if (entry is ValueOverride<T> typed)
        {
            return typed.Make(this);
        }

        var value = entry.MakeObject(this);
        if (value is T same)
        {
            return same;
        }

        if (value is null && default(T) is null)
        {
            return default!;
        }

        throw new InvalidOperationException(
            $"The override of '{Path}' gives {(value is null ? "null" : TypeNames.CSharp(value.GetType()))}, and the plan of {TypeNames.CSharp(Root.Member.Type)} needs {TypeNames.CSharp(typeof(T))} there.");
    }

    /// <summary>
    /// Whether a <see cref="Validity.Invalid"/> value breaks, at <see cref="Path"/>, an inferred rule that the plan keeps
    /// by making the value from another member's value, such as an end at or after its start. A plan checks it after
    /// <see cref="HasOverride"/>, and then makes a value that breaks the rule.
    /// </summary>
    public bool BreaksRule
    {
        get
        {
            if (_override is not PlannedBreak entry)
            {
                return false;
            }

            entry.Read = true;
            return true;
        }
    }

    /// <summary>
    /// The number of items of the collection at <see cref="Path"/>. A <c>Count</c> override gives it. Otherwise it is
    /// drawn from <see cref="Source"/> from <paramref name="min"/> to <paramref name="max"/>, both raised to hold the
    /// highest index that an override below this path names. Under <see cref="Profiles.Boundary"/> it is one of the
    /// two bounds.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="min"/> is negative, or <paramref name="max"/> is less than <paramref name="min"/>.</exception>
    public int Count(int min, int max) => Count(min, max, min);

    /// <summary>
    /// The number of items of the collection at <see cref="Path"/>, as <see cref="Count(int, int)"/> gives it, where
    /// <paramref name="least"/> is the fewest items that the member's rules allow. Under <see cref="Profiles.Boundary"/>
    /// it is <paramref name="least"/> or <paramref name="max"/>, so a collection with no rule on its count can be empty.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">
    /// <paramref name="min"/> or <paramref name="least"/> is negative, <paramref name="max"/> is less than
    /// <paramref name="min"/>, or <paramref name="least"/> is more than <paramref name="min"/>.
    /// </exception>
    public int Count(int min, int max, int least)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(min);
        ArgumentOutOfRangeException.ThrowIfLessThan(max, min);
        ArgumentOutOfRangeException.ThrowIfNegative(least);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(least, min);
        if (_override is CountOverride count)
        {
            count.Read = true;
            return count.Draw(Source);
        }

        var needs = _overrides?.Needs(Path) ?? 0;
        if (Is(Profiles.Boundary))
        {
            var high = Math.Max(max, needs);
            return Source.Bool() ? high : Math.Max(least, needs);
        }

        return Source.Count(Math.Max(min, needs), Math.Max(max, needs));
    }

    /// <summary>
    /// A value of <typeparamref name="T"/> from its plan, drawn from this context's source. In the generator of a type,
    /// ask for a value of that type with <see cref="Default{T}"/>, because its plan calls the generator again.
    /// </summary>
    /// <exception cref="InvalidOperationException"><typeparamref name="T"/> has no plan.</exception>
    public T A<T>()
    {
        var plan = Plans<T>.Instance
            ?? throw Plans.Missing(typeof(T), $"GenerateContext.A<{TypeNames.CSharp(typeof(T))}>() at '{Path}'");
        return ForMember(TypeOf<T>.Root).Create(plan);
    }

    /// <summary>
    /// The value that <paramref name="generator"/> makes in this context. A plan calls it for a member, a parameter or a
    /// type that a generator attribute is on. In the generator, <see cref="Default{T}"/> gives the value of
    /// <paramref name="plan"/>, which makes what the plan would make without the generator, or throws when it is null.
    /// </summary>
    public T Use<T>(IGenerator<T> generator, Func<GenerateContext, T>? plan = null)
    {
        ArgumentNullException.ThrowIfNull(generator);
        return generator.Generate(new GenerateContext(this, plan));
    }

    /// <summary>
    /// In an <see cref="IGenerator{T}"/>, the value that the plan would make here without the generator. A generator on
    /// a type asks for it and changes it, to keep a rule across members. Each call makes a new value from the same source.
    /// </summary>
    /// <example><c>var order = context.Default&lt;Order&gt;(); order.Total = order.Lines.Sum(line =&gt; line.Price);</c></example>
    /// <exception cref="InvalidOperationException">
    /// The context was not passed to a generator by a plan, the plan has no value here without the generator, or
    /// <typeparamref name="T"/> is not the type of the value here.
    /// </exception>
    public T Default<T>()
    {
        if (_default is Func<GenerateContext, T> make)
        {
            return make(this);
        }

        var asked = $"Default<{TypeNames.CSharp(typeof(T))}>() at '{Path}'";
        if (!_inGenerator)
        {
            throw new InvalidOperationException(
                $"{asked} was called on a context that no plan passed to a generator. Call it from IGenerator<T>.Generate, on the context the plan passes.");
        }

        if (_default is null)
        {
            throw new InvalidOperationException(
                $"{asked} has no value, because the plan makes no {TypeNames.CSharp(Member.Type)} here without the generator. The type has no plan of its own, or the generator comes from Uses<TGenerator>(), which replaces the plan's value. Make the value in the generator, or call A<T>() for a value of another type.");
        }

        throw new InvalidOperationException(
            $"{asked} asks for {TypeNames.CSharp(typeof(T))}, and the plan makes {TypeNames.CSharp(Member.Type)} here. Call Default<{TypeNames.CSharp(Member.Type)}>().");
    }

    /// <summary>
    /// A value from <paramref name="make"/> that equals no value of the same member made before in the scope that was
    /// current when the value of the <see cref="Generate"/> call began, comparing strings ignoring case. A plan calls it
    /// for a member that a key or a unique index names. It draws again up to 99 times, from the same source, so a seed
    /// replays the same values. A draw again is under <see cref="Profiles.Typical"/>, because another profile can give
    /// few values, such as the two edges of <see cref="Profiles.Boundary"/>. A null value is not kept, so a nullable
    /// member may be null more than once.
    /// </summary>
    /// <exception cref="InvalidOperationException">100 draws in a row each equal a value made before.</exception>
    public T Unique<T>(Func<GenerateContext, T> make)
    {
        ArgumentNullException.ThrowIfNull(make);
        var scope = _scope ?? Generate.Current;
        var context = this;
        for (var draw = 0; draw < MaxUniqueDraws; draw++)
        {
            var value = make(context);
            if (value is null || (_log is { } log ? log.Keep(scope, Member, value) : scope.Keep(Member, value)))
            {
                return value;
            }

            context = Typical();
        }

        throw new InvalidOperationException(
            $"Generating {TypeNames.CSharp(Root.Member.Type)} drew {MaxUniqueDraws} values of '{Path}' that each equal a value made before in this scope. A key or a unique index names the member, and its pattern gives too few values for the values this test makes. Make fewer values, or give the member a pattern with more values.");
    }

    /// <summary>
    /// A value from <paramref name="make"/>, made again while it throws <see cref="ArgumentException"/>, up to 99 more
    /// times, from the same source, so a seed replays the same values. A value made again is under
    /// <see cref="Profiles.Typical"/>, because a constructor may reject an edge that <see cref="Profiles.Boundary"/>
    /// draws. A plan calls it for a type whose constructor or setters may reject a value that the generator cannot see,
    /// such as a type of another assembly. The scope that was current when the value of the <see cref="Generate"/> call
    /// began counts each value made again in <see cref="GenerateScope.Retries"/>.
    /// </summary>
    /// <exception cref="InvalidOperationException">100 values in a row each threw <see cref="ArgumentException"/>. The last one is the inner exception.</exception>
    public T Construct<T>(Func<GenerateContext, T> make)
    {
        ArgumentNullException.ThrowIfNull(make);
        var scope = _scope ?? Generate.Current;
        var context = this;
        for (var draw = 1; ; draw++)
        {
            try
            {
                return make(context);
            }
            catch (ArgumentException exception)
            {
                if (draw == MaxConstructDraws)
                {
                    throw new InvalidOperationException(
                        $"Generating {TypeNames.CSharp(Root.Member.Type)} made {MaxConstructDraws} values of {TypeNames.CSharp(typeof(T))} at '{Path}', and each threw {exception.GetType().Name}. The last said: {exception.Message} Its constructor or a setter rejects most values that its plan draws. Give the member a rule that the generator reads, such as [Range] or [StringLength], or a guard clause in the same compilation.",
                        exception);
                }

                if (_log is not { Replaying: true })
                {
                    scope.Retried(typeof(T));
                }

                context = Typical();
            }
        }
    }

    internal static GenerateContext Start(GenerateSource source, GenerateMember member, object? instance, GenerateScope? scope = null, OverrideTable? overrides = null, string? profile = null, ValueLog? log = null) =>
        new(source, member, parent: null, instance, path: "", depth: 0, scope, overrides, profile, (scope ?? Generate.Current).Reference(), log);

    /// <summary>The scope that was current when the value of this context began, or null.</summary>
    internal GenerateScope? Scope => _scope;

    /// <summary>True when <see cref="Profile"/> is <paramref name="profile"/>, one of the constants of <see cref="Profiles"/>.</summary>
    internal bool Is(string profile) => string.Equals(Profile, profile, StringComparison.Ordinal);

    /// <summary>This context under <see cref="Profiles.Typical"/>, or this context when it is typical already.</summary>
    private GenerateContext Typical() => Is(Profiles.Typical) ? this : new GenerateContext(this, Profiles.Typical);

    /// <summary>The overrides of the <see cref="Generate"/> call, or null.</summary>
    internal OverrideTable? Overrides => _overrides;

    /// <summary>Finds the entry of this context's path again, after the table took the entry of a broken rule.</summary>
    internal void Refind() => _override = _overrides?.Find(Path);

    /// <summary>The log of a value that a listener receives, or null.</summary>
    internal ValueLog? Log => _log;

    /// <summary>
    /// The root context of a replay of this root context's value: a source that reads its choice sequence, and the same
    /// member, scope, overrides, profile and reference date, with a log that replays this one's.
    /// </summary>
    internal GenerateContext ForReplay()
    {
        var log = _log?.ForReplay() ?? new ValueLog(int.MaxValue).ForReplay();
        var context = new GenerateContext(GenerateSource.Replay(Source.Choices), Member, parent: null, instance: null, path: "", depth: 0, _scope, _overrides, _profile, Reference, log);
        context.Logged();
        return context;
    }

    private GenerateContext Root
    {
        get
        {
            var context = this;
            while (context.Parent is not null)
            {
                context = context.Parent;
            }

            return context;
        }
    }
}
