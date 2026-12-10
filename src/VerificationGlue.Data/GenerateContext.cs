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

    private GenerateContext(GenerateSource source, GenerateMember member, GenerateContext? parent, object? instance, string path, int depth, GenerateScope? scope)
    {
        _scope = scope;
        Source = source;
        Member = member;
        Parent = parent;
        Instance = instance;
        Path = path;
        Depth = depth;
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

        return new GenerateContext(Source, member, this, instance, path, Depth + 1, _scope);
    }

    /// <summary>The value of <paramref name="member"/> from <paramref name="plan"/>, made in the member's context.</summary>
    public T Value<T>(GenerateMember member, GeneratePlan<T> plan, object? instance = null)
    {
        ArgumentNullException.ThrowIfNull(plan);
        return plan.Create(ForMember(member, instance));
    }

    /// <summary>A value of <typeparamref name="T"/> from its plan, drawn from this context's source.</summary>
    /// <exception cref="InvalidOperationException"><typeparamref name="T"/> has no plan.</exception>
    public T A<T>()
    {
        var plan = Plans<T>.Instance
            ?? throw Plans.Missing(typeof(T), $"GenerateContext.A<{TypeNames.CSharp(typeof(T))}>() at '{Path}'");
        return plan.Create(ForMember(TypeOf<T>.Root));
    }

    /// <summary>
    /// A value from <paramref name="make"/> that equals no value of the same member made before in the scope that was
    /// current when the value of the <see cref="Generate"/> call began, comparing strings ignoring case. A plan calls it
    /// for a member that a key or a unique index names. It draws again up to 99 times, from the same source, so a seed
    /// replays the same values. A null value is not kept, so a nullable member may be null more than once.
    /// </summary>
    /// <exception cref="InvalidOperationException">100 draws in a row each equal a value made before.</exception>
    public T Unique<T>(Func<GenerateContext, T> make)
    {
        ArgumentNullException.ThrowIfNull(make);
        var scope = _scope ?? Generate.Current;
        for (var draw = 0; draw < MaxUniqueDraws; draw++)
        {
            var value = make(this);
            if (value is null || scope.Keep(Member, value))
            {
                return value;
            }
        }

        throw new InvalidOperationException(
            $"Generating {TypeNames.CSharp(Root.Member.Type)} drew {MaxUniqueDraws} values of '{Path}' that each equal a value made before in this scope. A key or a unique index names the member, and its pattern gives too few values for the values this test makes. Make fewer values, or give the member a pattern with more values.");
    }

    /// <summary>
    /// A value from <paramref name="make"/>, made again while it throws <see cref="ArgumentException"/>, up to 99 more
    /// times, from the same source, so a seed replays the same values. A plan calls it for a type whose constructor or
    /// setters may reject a value that the generator cannot see, such as a type of another assembly. The scope that
    /// was current when the value of the <see cref="Generate"/> call began counts each value made again in
    /// <see cref="GenerateScope.Retries"/>.
    /// </summary>
    /// <exception cref="InvalidOperationException">100 values in a row each threw <see cref="ArgumentException"/>. The last one is the inner exception.</exception>
    public T Construct<T>(Func<GenerateContext, T> make)
    {
        ArgumentNullException.ThrowIfNull(make);
        var scope = _scope ?? Generate.Current;
        for (var draw = 1; ; draw++)
        {
            try
            {
                return make(this);
            }
            catch (ArgumentException exception)
            {
                if (draw == MaxConstructDraws)
                {
                    throw new InvalidOperationException(
                        $"Generating {TypeNames.CSharp(Root.Member.Type)} made {MaxConstructDraws} values of {TypeNames.CSharp(typeof(T))} at '{Path}', and each threw {exception.GetType().Name}. The last said: {exception.Message} Its constructor or a setter rejects most values that its plan draws. Give the member a rule that the generator reads, such as [Range] or [StringLength], or a guard clause in the same compilation.",
                        exception);
                }

                scope.Retried(typeof(T));
            }
        }
    }

    internal static GenerateContext Start(GenerateSource source, GenerateMember member, object? instance, GenerateScope? scope = null) =>
        new(source, member, parent: null, instance, path: "", depth: 0, scope);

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
