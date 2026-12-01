namespace VerificationGlue.Tests.AspNetCore.Specs;

/// <summary>
/// <c>[AppUser]</c>, checked through the TRX results of the tests in
/// test/VerificationGlue.Tests.AspNetCore.Fixture/AppUserTests.cs. Their app, AuthApp, has a default scheme
/// that answers 401 and an endpoint that requires the role admin.
/// </summary>
public class AppUserSpecs
{
    private static readonly string[] s_sharedClassTests =
    [
        "A_test_of_a_shared_app_runs_as_its_user",
        "Another_test_of_the_shared_app_runs_as_its_own_user",
        "A_test_of_the_shared_app_without_a_user_gets_401",
    ];

    private static readonly string[] s_sharedClassUserTests =
        ["A_test_of_a_shared_app_runs_as_the_class_user", "A_test_of_a_shared_app_replaces_the_class_user"];

    /// <summary>The fixture tests whose app is shared, so their outputs do not each hold a start line.</summary>
    internal static IEnumerable<string> SharedTests => [.. s_sharedClassTests, .. s_sharedClassUserTests];

    [VerifyTest]
    public void A_test_with_AppUser_reaches_an_endpoint_that_requires_a_role_and_the_endpoint_sees_the_name_and_the_roles()
    {
        AssertPassed("A_user_with_the_role_reaches_the_endpoint");
    }

    [VerifyTest]
    public void A_test_without_AppUser_gets_401_from_the_same_endpoint()
    {
        AssertPassed("Without_a_user_the_endpoint_answers_401");
    }

    [VerifyTest]
    public void A_user_without_the_role_gets_403()
    {
        AssertPassed("A_user_without_the_role_gets_403");
    }

    [VerifyTest]
    public void Without_a_user_the_app_s_own_scheme_still_authenticates_the_request()
    {
        AssertPassed("Without_a_user_the_app_s_own_scheme_reads_the_request");
    }

    [VerifyTest]
    public void A_user_key_that_the_app_does_not_hold_leaves_the_request_anonymous()
    {
        AssertPassed("A_user_key_that_the_app_does_not_hold_leaves_the_request_anonymous");
    }

    [VerifyTest]
    public void The_narrowest_AppUser_of_the_class_and_the_method_wins()
    {
        AssertPassed("The_class_user_applies_to_a_test_without_its_own");
        AssertPassed("The_method_user_replaces_the_class_user");
    }

    [VerifyTest]
    public void Each_test_of_a_class_scoped_app_runs_as_its_own_user_or_as_no_user()
    {
        foreach (var test in s_sharedClassTests)
        {
            AssertPassed(test);
        }

        Assert.Single(s_sharedClassTests, test => Fixture.Results[test].Output.Contains("AuthApp started in ", StringComparison.Ordinal));
    }

    [VerifyTest]
    public void A_class_scoped_app_reads_AppUser_from_the_class_and_from_each_test()
    {
        foreach (var test in s_sharedClassUserTests)
        {
            AssertPassed(test);
        }

        Assert.Single(s_sharedClassUserTests, test => Fixture.Results[test].Output.Contains("AuthApp started in ", StringComparison.Ordinal));
    }

    [VerifyTest]
    [Row("Fails_because_the_app_registers_no_authentication")]
    [Row("Fails_because_the_shared_app_registers_no_authentication")]
    public void A_test_that_states_a_user_of_an_app_without_authentication_fails(string test)
    {
        var result = Fixture.Results[test];

        Assert.Equal("Failed", result.Outcome);
        Assert.Equal("The test states a user with [AppUser], but VoidApp registers no authentication.", result.Message);
    }

    private static void AssertPassed(string test)
    {
        var result = Fixture.Results[test];
        Assert.True(result.Outcome == "Passed", $"{test}: {result.Outcome}\n{result.Message}\n{result.Output}");
    }
}
