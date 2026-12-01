using VerificationGlue;

namespace VerificationGlue.Specs;

public class VerifyExceptionSpecs
{
    // xunit v3 makes this check in ExceptionUtility.GetFailureCause. Without the interface it reports an error.
    [VerifyTest]
    public void VerifyException_has_the_interface_name_xunit_reports_as_an_assertion_failure()
    {
        var names = typeof(VerifyException).GetInterfaces().Select(type => type.Name);

        Assert.True(names.Contains("IAssertionException"), "VerifyException implements: " + string.Join(", ", names));
    }
}
