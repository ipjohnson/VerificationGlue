using VerificationGlue.Tests;

namespace TestsSkipping;

// These classes show how a test skips, so their tests have empty bodies.
[AllowNoChecks]
public partial class AttributeTests
{
}

[AllowNoChecks]
public partial class SandboxTests
{
}

[AllowNoChecks]
public partial class ContainerTests
{
}

[AllowNoChecks]
public partial class LocalTests
{
}

[AllowNoChecks]
public partial class ReportTests
{
}

[AllowNoChecks]
public partial class ExportTests
{
}

[AllowNoChecks]
public partial class FileTests
{
}
