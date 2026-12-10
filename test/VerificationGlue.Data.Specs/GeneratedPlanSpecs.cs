using System.ComponentModel.DataAnnotations;
using System.Runtime.CompilerServices;

namespace VerificationGlue.Data.Specs;

public sealed class Account(Profile profile, int number, Probe origin)
{
    public Profile Profile { get; } = profile;
    public int Number { get; } = number;
    public Probe Origin { get; } = origin;
    public required Guid Id { get; init; }
    public string Reference { get; init; } = "";
    public string Name { get; set; } = "";
    public string? Nickname { get; set; }
    public int? Age { get; set; }
    public decimal Balance;
    public Size Size { get; set; }

    [EmailAddress, StringLength(20)]
    public Probe Contact { get; set; } = null!;
}

public sealed class Profile
{
    public required string Handle { get; init; }
    public string? Bio { get; set; }
    public Profile? Parent { get; set; }
}

public sealed class Manager(Manager? boss)
{
    public Manager? Boss { get; } = boss;
    public string Name { get; set; } = "";
}

public sealed record Chain(Chain? Previous, int Length);

public struct Size
{
    public int Width { get; set; }
    public int Height;
}

/// <summary>Keeps the context its plan was given. Its plan is written by hand, so the generator writes none.</summary>
public sealed class Probe(GenerateContext context)
{
    public GenerateContext Context { get; } = context;
}

internal sealed class ProbePlan : GeneratePlan<Probe>
{
    [ModuleInitializer]
    internal static void Register() => Plans<Probe>.Instance = new ProbePlan();

    public override Probe Create(GenerateContext context) => new(context);
}

/// <summary>The plans that the generator writes for the types above, run on the JIT.</summary>
public class GeneratedPlanSpecs
{
    private const long Seed = 81723;

    [VerifyTest]
    public void A_generated_plan_passes_the_constructor_and_fills_init_required_and_settable_members_and_fields()
    {
        using var scope = Generate.Scope(Seed);

        var account = Generate.A<Account>();

        Assert.NotEmpty(account.Profile.Handle);
        Assert.All(account.Profile.Handle, character => Assert.True(char.IsAsciiLetterLower(character) || character == ' '));
        Assert.NotEqual(Guid.Empty, account.Id);
        Assert.NotEmpty(account.Reference);
        Assert.NotEmpty(account.Name);
        Assert.NotEqual(0m, account.Balance);
        Assert.NotEqual(default, account.Size);
        Assert.Same(account, account.Contact.Context.Instance);
    }

    [VerifyTest]
    public void A_member_that_is_not_nullable_is_never_null_and_a_nullable_one_is_null_about_one_time_in_ten()
    {
        using var scope = Generate.Scope(Seed);

        var accounts = Generate.Many<Account>(1000);

        Assert.All(accounts, account => Assert.NotNull(account.Name));
        Assert.All(accounts, account => Assert.NotNull(account.Contact));
        Assert.InRange(accounts.Count(account => account.Nickname is null), 60, 140);
        Assert.InRange(accounts.Count(account => account.Age is null), 60, 140);
        Assert.InRange(accounts.Count(account => account.Profile.Bio is null), 60, 140);
    }

    [VerifyTest]
    public void Each_member_has_a_descriptor_with_its_name_type_kind_declaring_type_and_attributes()
    {
        var account = Generate.A<Account>();

        var contact = account.Contact.Context;
        Assert.Equal("Contact", contact.Member.Name);
        Assert.Equal("Contact", contact.Path);
        Assert.Equal(typeof(Probe), contact.Member.Type);
        Assert.Equal(GenerateMemberKind.Property, contact.Member.Kind);
        Assert.Equal(typeof(Account), contact.Member.DeclaringType);
        Assert.False(contact.Member.IsNullable);
        Assert.IsType<EmailAddressAttribute>(contact.Member.Attributes[0]);
        Assert.Equal(20, Assert.IsType<StringLengthAttribute>(contact.Member.Attributes[1]).MaximumLength);

        var origin = account.Origin.Context;
        Assert.Equal("origin", origin.Member.Name);
        Assert.Equal(GenerateMemberKind.ConstructorParameter, origin.Member.Kind);
        Assert.Null(origin.Instance);
        Assert.Empty(origin.Member.Attributes);
    }

    [VerifyTest]
    public void A_seed_gives_the_same_values_and_another_seed_gives_others()
    {
        Assert.Equal(Describe(AccountWithSeed(Seed)), Describe(AccountWithSeed(Seed)));
        Assert.NotEqual(Describe(AccountWithSeed(Seed)), Describe(AccountWithSeed(Seed + 1)));
    }

    [VerifyTest]
    public void Populate_fills_the_settable_members_and_leaves_the_constructor_and_init_members()
    {
        var profile = new Profile { Handle = "ava" };
        var id = Guid.NewGuid();
        var account = new Account(profile, 7, new Probe(Generate.A<Account>().Origin.Context)) { Id = id, Reference = "kept" };

        Generate.Populate(account);

        Assert.Same(profile, account.Profile);
        Assert.Equal(7, account.Number);
        Assert.Equal(id, account.Id);
        Assert.Equal("kept", account.Reference);
        Assert.NotEmpty(account.Name);
        Assert.Same(account, account.Contact.Context.Instance);
    }

    [VerifyTest]
    public void A_member_of_the_type_that_holds_it_is_made_one_level_down_and_stops_at_the_second_visit()
    {
        using var scope = Generate.Scope(Seed);

        var profiles = Generate.Many<Profile>(50);
        var accounts = Generate.Many<Account>(50);

        Assert.All(profiles, profile => Assert.Null(profile.Parent?.Parent));
        Assert.Contains(profiles, profile => profile.Parent is not null);
        Assert.All(accounts, account => Assert.Null(account.Profile.Parent?.Parent));
        Assert.Contains(accounts, account => account.Profile.Parent is not null);
    }

    [VerifyTest]
    public void A_constructor_whose_one_parameter_is_its_own_nullable_type_gets_a_plan_that_passes_null_at_the_second_visit()
    {
        using var scope = Generate.Scope(Seed);

        var managers = Generate.Many<Manager>(20);
        var chains = Generate.Many<Chain>(20);

        Assert.All(managers, manager => Assert.Null(manager.Boss?.Boss));
        Assert.Contains(managers, manager => manager.Boss is not null);
        Assert.All(managers, manager => Assert.NotEmpty(manager.Name));
        Assert.All(chains, chain => Assert.Null(chain.Previous?.Previous));
        Assert.Equal(20, chains.Select(chain => chain.Length).Distinct().Count());
    }

    [VerifyTest]
    public void The_module_initializer_registers_each_generated_plan_and_leaves_plans_written_by_hand()
    {
        Assert.NotNull(Plans<Account>.Instance);
        Assert.NotNull(Plans<Profile>.Instance);
        Assert.NotNull(Plans<Size>.Instance);
        Assert.IsType<ProbePlan>(Plans<Probe>.Instance);
        Assert.Equal("OrderPlan", Plans<Order>.Instance!.GetType().Name);
        Assert.Equal("CustomerPlan", Plans<Customer>.Instance!.GetType().Name);
    }

    private static Account AccountWithSeed(long seed)
    {
        using var scope = Generate.Scope(seed);
        return Generate.A<Account>();
    }

    private static string Describe(Account account) =>
        $"{account.Profile.Handle}|{account.Profile.Bio}|{account.Number}|{account.Id}|{account.Reference}|{account.Name}|{account.Nickname}|{account.Age}|{account.Balance}|{account.Size.Width},{account.Size.Height}";
}
