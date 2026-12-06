using System;
using System.Collections.Generic;

namespace VerificationGlue;

/// <summary>Thrown when a fluent check or a <c>VerifySyntax</c> call such as <c>Throws</c> fails, and by <c>Fail</c>.</summary>
public sealed class VerifyException : Exception, IAssertionException
{
    /// <summary>Creates the exception with the failure message.</summary>
    /// <param name="message">The failure message.</param>
    public VerifyException(string message)
        : base(message)
    {
    }

    /// <summary>Creates the exception with the failure message and the exception that caused it.</summary>
    /// <param name="message">The failure message.</param>
    /// <param name="innerException">The exception that caused the failure.</param>
    public VerifyException(string message, Exception? innerException)
        : base(message, innerException)
    {
    }

    internal VerifyException(string message, CheckFailure check, Exception? innerException = null)
        : base(message, innerException)
    {
        Check = check;
    }

    internal VerifyException(string message, IReadOnlyList<VerifyException> failures, Exception? innerException)
        : base(message, innerException)
    {
        Failures = failures;
    }

    /// <summary>The failed check, or null for an exception that a check did not throw, such as the one a <see cref="VerifyScope"/> throws.</summary>
    public CheckFailure? Check { get; }

    /// <summary>
    /// The failures a <see cref="VerifyScope"/> recorded, in the order they happened, when the scope
    /// threw this exception. Empty otherwise.
    /// </summary>
    public IReadOnlyList<VerifyException> Failures { get; } = Array.Empty<VerifyException>();
}
