namespace VerificationGlue.Data.Specs;

public class GenerateContextSpecs
{
    [VerifyTest]
    public void The_value_of_a_Generate_call_is_the_root()
    {
        var root = Generate.A<Node>().Context;

        Assert.Null(root.Parent);
        Assert.Null(root.Instance);
        Assert.Equal("", root.Path);
        Assert.Equal(0, root.Depth);
        Assert.Equal(GenerateMemberKind.Root, root.Member.Kind);
        Assert.Equal("Node", root.Member.Name);
        Assert.Equal(typeof(Node), root.Member.Type);
        Assert.Null(root.Member.DeclaringType);
    }

    [VerifyTest]
    public void A_member_context_points_at_the_member_the_object_being_filled_and_the_context_above()
    {
        var node = Generate.A<Node>();
        var child = node.Child!.Context;

        Assert.Same(ShopPlans.NodeChild, child.Member);
        Assert.Same(node, child.Instance);
        Assert.Same(node.Context, child.Parent);
        Assert.Same(node.Context.Source, child.Source);
        Assert.Equal("Child", child.Path);
        Assert.Equal(1, child.Depth);

        var grandchild = node.Child.Child!.Context;
        Assert.Equal("Child.Child", grandchild.Path);
        Assert.Equal(2, grandchild.Depth);
        Assert.Same(node.Child, grandchild.Instance);
    }

    [VerifyTest]
    public void A_constructor_argument_has_no_instance()
    {
        var inner = Generate.A<Node>().Inner!.Context;

        Assert.Null(inner.Instance);
        Assert.Equal("inner", inner.Path);
        Assert.Equal(GenerateMemberKind.ConstructorParameter, inner.Member.Kind);
    }

    [VerifyTest]
    public void A_of_another_type_takes_the_plan_of_that_type_at_the_same_path()
    {
        var node = Generate.A<Node>();
        var other = node.Other!.Context;

        Assert.Equal(GenerateMemberKind.Root, other.Member.Kind);
        Assert.Equal(typeof(Node), other.Member.Type);
        Assert.Equal("Other", other.Path);
        Assert.Equal(2, other.Depth);
        Assert.Same(ShopPlans.NodeOther, other.Parent!.Member);
        Assert.Same(node, other.Parent.Instance);
    }

    [VerifyTest]
    public void A_of_a_type_with_no_plan_names_the_path_it_was_asked_at()
    {
        var context = Generate.A<Node>().Child!.Context;

        var exception = Assert.Throws<InvalidOperationException>(() => context.A<Unplanned>());

        Assert.StartsWith("GenerateContext.A<VerificationGlue.Data.Specs.Unplanned>() at 'Child' found no plan for VerificationGlue.Data.Specs.Unplanned. ", exception.Message, StringComparison.Ordinal);
        Assert.Contains("[assembly: GenerateType(typeof(VerificationGlue.Data.Specs.Unplanned))]", exception.Message, StringComparison.Ordinal);
    }

    [VerifyTest]
    public void A_plan_that_never_stops_throws_at_64_members_deep()
    {
        var exception = Assert.Throws<InvalidOperationException>(() => Generate.A<Loop>());

        var path = string.Join(".", Enumerable.Repeat("Next", 65));
        Assert.Equal(
            $"Generating VerificationGlue.Data.Specs.Loop went more than 64 members deep, at '{path}'. A plan that makes a new value of a type that holds it never stops. Point the member back at the value that holds it, or leave it null.",
            exception.Message);
    }

    [VerifyTest]
    public void An_item_context_has_the_index_in_its_path_and_no_instance()
    {
        var node = Generate.A<Node>();
        var item = new GenerateMember("Child", typeof(Node), GenerateMemberKind.Element, typeof(Node));

        var third = node.Child!.Context.ForItem(item, 2);

        Assert.Same(item, third.Member);
        Assert.Null(third.Instance);
        Assert.Same(node.Child.Context, third.Parent);
        Assert.Equal("Child[2]", third.Path);
        Assert.Equal(2, third.Depth);
        Assert.Equal("Child[2][0]", third.ForItem(item, 0).Path);
        Assert.Equal("[4]", node.Context.ForItem(item, 4).Path);
    }

    [VerifyTest]
    public void An_item_needs_a_member_and_an_index_that_is_not_negative_and_stops_at_64_deep()
    {
        var context = Generate.A<Node>().Context;
        var item = new GenerateMember("Child", typeof(Node), GenerateMemberKind.Element);

        Assert.Throws<ArgumentNullException>(() => context.ForItem(null!, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => context.ForItem(item, -1));

        for (var depth = 0; depth < 64; depth++)
        {
            context = context.ForItem(item, 0);
        }

        var exception = Assert.Throws<InvalidOperationException>(() => context.ForItem(item, 0));
        Assert.Contains($"at '{string.Concat(Enumerable.Repeat("[0]", 65))}'", exception.Message, StringComparison.Ordinal);
    }

    [VerifyTest]
    public void A_plan_and_a_member_are_both_needed()
    {
        var context = Generate.A<Node>().Context;

        Assert.Throws<ArgumentNullException>(() => context.ForMember(null!));
        Assert.Throws<ArgumentNullException>(() => context.Value<Node>(ShopPlans.NodeChild, null!));
    }

    [VerifyTest]
    public void Unique_draws_again_until_the_value_is_new_in_the_scope_comparing_strings_ignoring_case()
    {
        using var scope = Generate.Scope(31);
        var context = Generate.A<Node>().Context.ForMember(Handle);
        var names = new Queue<string>(["Ava", "AVA", "ava", "Bo"]);

        Assert.Equal("Ava", context.Unique(_ => names.Dequeue()));
        Assert.Equal("Bo", context.Unique(_ => names.Dequeue()));
        Assert.Empty(names);
    }

    [VerifyTest]
    public void Unique_keeps_no_null_and_shares_values_with_the_member_of_the_same_name_ignoring_case()
    {
        using var scope = Generate.Scope(32);
        var node = Generate.A<Node>().Context;

        Assert.Null(node.ForMember(Handle).Unique(_ => (string?)null));
        Assert.Null(node.ForMember(Handle).Unique(_ => (string?)null));

        var parameter = new GenerateMember("handle", typeof(string), GenerateMemberKind.ConstructorParameter, typeof(Node));
        var other = new GenerateMember("Handle", typeof(string), GenerateMemberKind.Property, typeof(Unplanned));
        Assert.Equal("one", node.ForMember(Handle).Unique(_ => "one"));
        Assert.Equal("one", node.ForMember(other).Unique(_ => "one"));
        var draws = 0;
        Assert.Equal("two", node.ForMember(parameter).Unique(_ => ++draws == 1 ? "one" : "two"));
    }

    [VerifyTest]
    public void Unique_keeps_values_for_the_scope_of_the_value_and_a_new_scope_starts_empty()
    {
        GenerateContext Coin()
        {
            return Generate.A<Node>().Context.ForMember(Side);
        }

        using (Generate.Scope(33))
        {
            var context = Coin();
            Assert.True(context.Unique(_ => true));
            using (Generate.Scope(34))
            {
                Assert.False(context.Unique(source => source.Source.Bool()));
                Assert.True(Coin().Unique(_ => true));
            }

            var exception = Assert.Throws<InvalidOperationException>(() => Coin().Unique(source => source.Source.Bool()));
            Assert.Equal(
                "Generating VerificationGlue.Data.Specs.Node drew 100 values of 'Side' that each equal a value made before in this scope. A key or a unique index names the member, and its pattern gives too few values for the values this test makes. Make fewer values, or give the member a pattern with more values.",
                exception.Message);
            Assert.Throws<ArgumentNullException>(() => context.Unique<int>(null!));
        }
    }

    private static readonly GenerateMember Handle = new("Handle", typeof(string), GenerateMemberKind.Property, typeof(Node));

    private static readonly GenerateMember Side = new("Side", typeof(bool), GenerateMemberKind.Property, typeof(Node));
}
