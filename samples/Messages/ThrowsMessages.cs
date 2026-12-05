using static VerificationGlue.VerifySyntax;

namespace Messages;

/// <summary><c>Throws</c> and <c>ThrowsExactly</c>, which return the exception they checked.</summary>
public static class ThrowsMessages
{
    public static void Throws()
    {
        #region message-throws
        Throws<InvalidOperationException>(() => new Cart().Add(1));
        #endregion
    }

    public static void ThrowsExactly()
    {
        #region message-throws-exactly
        ThrowsExactly<ArgumentException>(() => throw new ArgumentNullException("item"));
        #endregion
    }
}
