using System;
using System.Buffers.Binary;
using System.Net;

namespace VerificationGlue.Data;

/// <summary>
/// Values that a rule makes from draws, with no list: addresses in the ranges reserved for documentation, and codes
/// with check digits. They pass format checks and reach no real system. Every language uses the same rules.
/// </summary>
public static class Computed
{
    private static readonly byte[][] s_documentationIPv4 = [[192, 0, 2], [198, 51, 100], [203, 0, 113]];

    /// <summary>
    /// An IPv4 address in one of the ranges reserved for documentation, 192.0.2.0/24, 198.51.100.0/24 and
    /// 203.0.113.0/24, such as <c>192.0.2.14</c>. The range is drawn first, then the host from 1 to 254.
    /// </summary>
    public static IPAddress DocumentationIPv4(GenerateSource source)
    {
        ArgumentNullException.ThrowIfNull(source);
        var block = source.Pick(s_documentationIPv4);
        var host = (byte)source.Int(1, 254);
        return new IPAddress(new[] { block[0], block[1], block[2], host });
    }

    /// <summary>
    /// An IPv6 address in 2001:db8::/32, the range reserved for documentation. Its other 96 bits are a draw of 32
    /// bits, then one of 64 bits.
    /// </summary>
    public static IPAddress DocumentationIPv6(GenerateSource source)
    {
        ArgumentNullException.ThrowIfNull(source);
        var bytes = new byte[16];
        BinaryPrimitives.WriteUInt32BigEndian(bytes, 0x20010db8);
        BinaryPrimitives.WriteUInt32BigEndian(bytes.AsSpan(4), (uint)source.Draw(uint.MaxValue));
        BinaryPrimitives.WriteUInt64BigEndian(bytes.AsSpan(8), source.Draw(ulong.MaxValue));
        return new IPAddress(bytes);
    }
}
