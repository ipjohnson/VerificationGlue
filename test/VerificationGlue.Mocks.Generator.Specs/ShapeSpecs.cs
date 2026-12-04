using MockSweep;

namespace VerificationGlue.Mocks.Generator.Specs;

public class ShapeSpecs
{
    public static IEnumerable<string> Cases => ShapeCase.Files();

    [VerifyTest]
    [RowSource(nameof(Cases))]
    public void Mocks_compile_and_report_the_expected_diagnostics(string file)
    {
        var shape = ShapeCase.Load(file);

        var result = shape.Compile();

        Assert.True(result.Errors.Count == 0, string.Join("\n", result.Errors));
        Assert.Equal(shape.Expected, result.DiagnosticIds);
    }

    [VerifyTest]
    public void A_type_nested_in_a_generic_type_with_extern_aliased_type_arguments_is_refused_with_its_own_reason()
    {
        var outcomes = ShapeCase.Load("ExternAliasNested.cs").Compile().Outcomes.ToDictionary(o => o.TypeName);

        const string Reason = "is nested in a generic type whose type arguments come from an extern-aliased assembly, and the generator cannot write its name";
        Assert.Equal(
            $"'Shapes.ExternAliasNested.IReadsNested' cannot be mocked: 'Vendor.Ledger<Vendor.Payment>.Line' {Reason}",
            Assert.Single(outcomes["Shapes.ExternAliasNested.IReadsNested"].Diagnostics, d => d.Id == "VGM0001").Message);
        Assert.Equal(
            $"'Shapes.ExternAliasNested.IEnumeratesAliased' cannot be mocked: 'System.Collections.Generic.List<Vendor.Payment>.Enumerator' {Reason}",
            Assert.Single(outcomes["Shapes.ExternAliasNested.IEnumeratesAliased"].Diagnostics, d => d.Id == "VGM0001").Message);
        Assert.Equal(
            $"'Vendor.Ledger<Vendor.Payment>.IEntry' cannot be mocked: 'Vendor.Ledger<Vendor.Payment>.IEntry' {Reason}",
            Assert.Single(outcomes["Vendor.Ledger<Vendor.Payment>.IEntry"].Diagnostics, d => d.Id == "VGM0001").Message);

        var local = outcomes["Vendor.Ledger<Shapes.ExternAliasNested.Local>.IEntry"];
        Assert.False(local.Refused);
        Assert.Empty(local.Diagnostics);
    }

    [VerifyTest]
    public void A_class_that_cannot_be_mocked_is_refused_with_its_own_reason()
    {
        var outcomes = ShapeCase.Load("ClassRefusals.cs").Compile().Outcomes.ToDictionary(o => o.TypeName);

        const string NoConstructor = "it has no constructor that a class in this assembly can call with arguments from Mock.Of<T>()";
        Assert.Equal("it is a record, and only a record can derive from a record", Reason(outcomes, "Shapes.ClassRefusals.Record"));
        Assert.Equal(NoConstructor, Reason(outcomes, "Shapes.ClassRefusals.PrivateConstructor"));
        Assert.Equal(NoConstructor, Reason(outcomes, "Shapes.ClassRefusals.RefConstructor"));
        Assert.Equal(NoConstructor, Reason(outcomes, "Stranger.InternalConstructorOnly"));
        Assert.Equal("only interfaces, classes and delegates can be mocked", Reason(outcomes, "System.DayOfWeek"));
        Assert.Equal("'Hidden' is abstract and cannot be overridden from this assembly", Reason(outcomes, "Stranger.HiddenAbstract"));

        var hiddenVirtual = outcomes["Stranger.HiddenVirtual"];
        Assert.Empty(hiddenVirtual.Diagnostics);
        Assert.Contains("public override int Visible()", hiddenVirtual.Source);
        Assert.Contains("protected override int Shared()", hiddenVirtual.Source);
        Assert.DoesNotContain("Hidden()", hiddenVirtual.Source);
        Assert.DoesNotContain("set_Mixed", hiddenVirtual.Source);
        Assert.DoesNotContain("(int seed)", hiddenVirtual.Source);
    }

    [VerifyTest]
    public void A_delegate_mock_has_a_public_Invoke_and_a_Create_method_that_binds_a_delegate_to_it()
    {
        var outcomes = ShapeCase.Load("Delegates.cs").Compile().Outcomes.ToDictionary(o => o.TypeName);

        Assert.DoesNotContain(outcomes.Values.SelectMany(o => o.Diagnostics), d => d.Id == "VGM0001");

        var format = outcomes["System.Func<int, string>"].Source!;
        Assert.Contains("class System_Func_2_System_Int32_System_String_Mock : global::VerificationGlue.Mocks.IMock", format);
        Assert.Contains("public string Invoke(int arg)", format);
        Assert.Contains("internal static global::System.Func<int,string> Create()", format);
        Assert.Contains("return new System_Func_2_System_Int32_System_String_Mock().Invoke;", format);
        Assert.Contains("Setup(this global::System.Func<int,string> mock)", format);

        Assert.Contains("public bool Invoke(string text, ref int position, out int value, in global::System.DateTime at)", outcomes["Shapes.Delegates.TryRead"].Source);
        Assert.Contains("CallMock<global::Shapes.Delegates.IService?>", outcomes["Shapes.Delegates.Resolve"].Source);
        Assert.Empty(outcomes["Shapes.Delegates.SpanHandler"].Diagnostics);
        Assert.Contains("new object?[] { text.ToArray() }", outcomes["Shapes.Delegates.SpanHandler"].Source);
    }

    [VerifyTest]
    public void Span_members_pass_copies_and_other_ref_structs_report_VGM0003()
    {
        var outcomes = ShapeCase.Load("RefStruct.cs").Compile().Outcomes.ToDictionary(o => o.TypeName);

        foreach (var name in new[] { "Shapes.RefStruct.ISpans", "Shapes.RefStruct.ISpansOf<T>", "Shapes.RefStruct.ISpansOf<int>", "Shapes.RefStruct.SpanHandler", "Shapes.RefStruct.BufferHandler" })
        {
            Assert.Empty(outcomes[name].Diagnostics);
        }

        var spans = outcomes["Shapes.RefStruct.ISpans"].Source!;
        Assert.Contains("var __args = new object?[] { destination.ToArray(), default(int) };", spans);
        Assert.Contains("global::VerificationGlue.Mocks.MockAdapter.CopyBack(__args[0], destination);", spans);
        Assert.Contains("return this._adapter.Call<byte[]>(1, \"Buffer\", null, __args);", spans);
        Assert.Contains("global::VerificationGlue.Mocks.MockAdapter.CopyBack(__args[1], numbers);", spans);
        Assert.Contains("window = (int[])__args[2]!;", spans);
        Assert.Contains("name = (char[])__args[3]!;", spans);
        Assert.Contains("SetProperty(5, 6, \"set_Window\", global::System.Array.Empty<object?>(), value.ToArray())", spans);
        Assert.Contains("global::System.ReadOnlySpan<char> __a0 = (char[])__raise[0]!;", spans);
        Assert.Contains("public global::VerificationGlue.Mocks.MockSetup<int> Parse(global::VerificationGlue.Mocks.SpanArg<char> text)", spans);
        Assert.Contains("public global::VerificationGlue.Mocks.MockSetup<byte[]> Buffer(global::VerificationGlue.Mocks.Arg<int> size)", spans);
        Assert.Contains("public global::VerificationGlue.Mocks.CallCount First<T>(global::VerificationGlue.Mocks.SpanArg<T> items)", spans);

        Assert.Equal(
            [
                "'Shapes.RefStruct.IRefStructs.Read' cannot be mocked: parameter 'cursor' is the ref struct 'Shapes.RefStruct.Cursor'. The generated member throws NotSupportedException.",
                "'Shapes.RefStruct.IRefStructs.Current' cannot be mocked: its type is the ref struct 'Shapes.RefStruct.Cursor'. The generated member throws NotSupportedException.",
                "'Shapes.RefStruct.IRefStructs.Slot' cannot be mocked: it returns the ref struct 'System.Span<int>' by reference. The generated member throws NotSupportedException.",
            ],
            outcomes["Shapes.RefStruct.IRefStructs"].Diagnostics.Select(d => d.Message));
    }

    [VerifyTest]
    public void A_class_mock_overrides_each_member_it_can_and_keeps_the_members_of_object()
    {
        var outcomes = ShapeCase.Load("Classes.cs").Compile().Outcomes.ToDictionary(o => o.TypeName);

        var everything = outcomes["Shapes.Classes.Everything"].Source!;
        Assert.Contains("protected override int ProtectedAbstract(int value)", everything);
        Assert.Contains("protected internal override int ProtectedInternal()", everything);
        Assert.Contains("private protected override int PrivateProtected()", everything);
        Assert.Contains("internal override int Internal()", everything);
        Assert.Contains("protected set", everything);
        Assert.DoesNotContain("set_PrivateSetter", everything);
        Assert.DoesNotContain("ToString", everything);
        Assert.DoesNotContain("Equals", everything);
        Assert.DoesNotContain("GetHashCode", everything);
        Assert.DoesNotContain("NotVirtual", everything);
        Assert.DoesNotContain("Static", everything);
        Assert.DoesNotContain("(ref int counter)", everything);
        Assert.Contains("public Shapes_Classes_Everything_Mock(in global::System.DateTime when, ref readonly int count)", everything);
        Assert.Empty(outcomes["Shapes.Classes.Everything"].Diagnostics);
        Assert.Contains("public override int Parse(global::System.ReadOnlySpan<char> text)", everything);
        Assert.Contains("return base.Parse(text);", everything);

        var middle = outcomes["Shapes.Classes.Middle"].Source!;
        Assert.Contains("public override int Overridden()", middle);
        Assert.Contains("public override int Generic<T>(T value)", middle);
        Assert.Single(middle.Split("public override int Hidden()").Skip(1));
        Assert.DoesNotContain("SealedLater", middle);
        Assert.DoesNotContain("NameHidden", middle);

        var withRequired = outcomes["Shapes.Classes.WithRequired"].Source!;
        Assert.Contains("SetsRequiredMembers", withRequired);
        Assert.Contains("public override required int Size", withRequired);

        Assert.DoesNotContain("(int value)", outcomes["Shapes.Classes.ObsoleteConstructor"].Source);
        Assert.DoesNotContain("Token token", outcomes["Shapes.Classes.WithProtectedTypes"].Source);
    }

    [VerifyTest]
    public void The_typed_surface_of_a_class_mock_has_its_protected_members_unless_their_types_are_protected()
    {
        var outcomes = ShapeCase.Load("Classes.cs").Compile().Outcomes.ToDictionary(o => o.TypeName);

        var everything = outcomes["Shapes.Classes.Everything"].Source!;
        foreach (var name in new[] { "ProtectedAbstract", "ProtectedVirtual", "ProtectedInternal", "PrivateProtected" })
        {
            var parameters = name == "ProtectedAbstract" ? "(global::VerificationGlue.Mocks.Arg<int> value)" : "()";
            Assert.Contains($"public global::VerificationGlue.Mocks.MockSetup<int> {name}{parameters}", everything);
            Assert.Contains($"public global::VerificationGlue.Mocks.CallCount {name}{parameters}", everything);
        }

        Assert.Contains("public global::VerificationGlue.Mocks.MockSetup<int> ProtectedGetter", everything);

        var handler = outcomes["System.Net.Http.HttpMessageHandler"].Source!;
        Assert.Contains(
            "public global::VerificationGlue.Mocks.MockSetup<global::System.Threading.Tasks.Task<global::System.Net.Http.HttpResponseMessage>> SendAsync(" +
            "global::VerificationGlue.Mocks.Arg<global::System.Net.Http.HttpRequestMessage> request, " +
            "global::VerificationGlue.Mocks.Arg<global::System.Threading.CancellationToken> cancellationToken)",
            handler);
        Assert.Contains("public global::VerificationGlue.Mocks.CallCount Send(", handler);

        var withProtectedTypes = outcomes["Shapes.Classes.WithProtectedTypes"].Source!;
        Assert.Contains("protected override global::Shapes.Classes.WithProtectedTypes.Token Make(", withProtectedTypes);
        Assert.DoesNotContain("Arg<global::Shapes.Classes.WithProtectedTypes.Token>", withProtectedTypes);
        Assert.DoesNotContain("MockSetup<global::Shapes.Classes.WithProtectedTypes.Token>", withProtectedTypes);
    }

    private static string Reason(Dictionary<string, MockOutcome> outcomes, string typeName)
    {
        var message = Assert.Single(outcomes[typeName].Diagnostics, d => d.Id == "VGM0001").Message;
        var prefix = $"'{typeName}' cannot be mocked: ";
        Assert.StartsWith(prefix, message);
        return message[prefix.Length..];
    }

    [VerifyTest]
    public void Every_case_mocks_at_least_one_type()
    {
        var empty = ShapeCase.Files().Where(file => ShapeCase.Load(file).Compile().Outcomes.Count == 0).ToList();

        Assert.Empty(empty);
    }
}
