using System.Text.RegularExpressions;
using VerificationGlue;
using static VerificationGlue.VerifySyntax;

namespace Messages;

/// <summary>Tier 3: <c>==</c> or <c>string.Equals</c> on two strings shows where they first differ.</summary>
public static partial class StringMessages
{
    public static void Lines() => VerifySvg(Svg("80"), Svg("82"));

    public static void SingleLine() => VerifyTitle(
        "Order 7 for Ada Lovelace, shipped standard on 2026-11-18",
        "Order 7 for Ada Lovelace, shipped express on 2026-11-18");

    public static void Case() => VerifyHeaders("Order-Id: 7\nShipping: EXPRESS", "order-id: 7\nshipping: standard");

    public static void LineEndings() => VerifyCsv("id,total\r\n7,40\r\n8,35", "id,total\n7,40\n8,30");

    public static void WhiteSpace() => VerifyReceipt("Total:   40\nShipping:\texpress", "Total: 40\nShipping: standard");

    #region message-tier3-string-case
    [Verify]
    public static void VerifyHeaders(string headers, string expected)
    {
        Verify(string.Equals(headers, expected, StringComparison.OrdinalIgnoreCase));
    }
    #endregion

    #region message-tier3-string-line-endings
    [Verify]
    public static void VerifyCsv(string written, string expected)
    {
        Verify(written.ReplaceLineEndings("\n") == expected.ReplaceLineEndings("\n"));
    }
    #endregion

    #region message-tier3-string-white-space
    [Verify]
    public static void VerifyReceipt(string printed, string expected)
    {
        Verify(Regex.Replace(printed, "[ \t]+", " ") == Regex.Replace(expected, "[ \t]+", " "));
    }
    #endregion

    #region message-tier3-string-lines
    [Verify]
    public static void VerifySvg(string written, string expected)
    {
        Verify(written == expected);
    }
    #endregion

    #region message-tier3-string-index
    [Verify]
    public static void VerifyTitle(string title, string expected)
    {
        Verify(title == expected);
    }
    #endregion

    private static string Svg(string width) => $"""
        <svg>
          <g class="title">
            <text>Order 7</text>
          </g>
          <g class="node">
            <rect width="{width}">
          </g>
        </svg>
        """;
}
