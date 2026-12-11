using System.Buffers.Binary;
using System.Text;

namespace Ferrydpi.Core.Dns;

/// <summary>Just enough DNS wire format (RFC 1035) for a forwarder: header, first question, TTLs, error replies.</summary>
public static class DnsMessage
{
    public const int HeaderLength = 12;
    public const int MaxUdpLength = 4096;

    public static ushort Id(ReadOnlySpan<byte> m) => BinaryPrimitives.ReadUInt16BigEndian(m);

    public static byte[] WithId(ReadOnlySpan<byte> m, ushort id)
    {
        var copy = m.ToArray();
        BinaryPrimitives.WriteUInt16BigEndian(copy, id);
        return copy;
    }

    public static bool IsQuery(ReadOnlySpan<byte> m) =>
        m.Length >= HeaderLength && (m[2] & 0x80) == 0 && BinaryPrimitives.ReadUInt16BigEndian(m[4..]) >= 1;

    /// <summary>Cache key: lower-case name + type + class of the first question. Null when the message is malformed.</summary>
    public static string? QuestionKey(ReadOnlySpan<byte> m)
    {
        if (m.Length < HeaderLength || BinaryPrimitives.ReadUInt16BigEndian(m[4..]) < 1) return null;
        var sb = new StringBuilder();
        var pos = HeaderLength;
        while (true)
        {
            if (pos >= m.Length) return null;
            int len = m[pos++];
            if (len == 0) break;
            if (len > 63 || pos + len > m.Length) return null; // no compression in questions
            if (sb.Length > 0) sb.Append('.');
            sb.Append(Encoding.ASCII.GetString(m.Slice(pos, len)).ToLowerInvariant());
            pos += len;
        }

        if (pos + 4 > m.Length) return null;
        return $"{sb}|{BinaryPrimitives.ReadUInt16BigEndian(m[pos..])}|{BinaryPrimitives.ReadUInt16BigEndian(m[(pos + 2)..])}";
    }

    /// <summary>Reply with the query's id and question and the given response code (2 = SERVFAIL).</summary>
    public static byte[] Error(ReadOnlySpan<byte> query, int rcode = 2)
    {
        var end = QuestionEnd(query);
        var reply = query[..(end > 0 ? end : Math.Min(query.Length, HeaderLength))].ToArray();
        if (reply.Length < HeaderLength) Array.Resize(ref reply, HeaderLength);
        reply[2] = (byte)(0x80 | (query.Length > 2 ? query[2] & 0x79 : 0)); // QR=1, keep opcode and RD
        reply[3] = (byte)(0x80 | (rcode & 0x0F)); // RA=1
        BinaryPrimitives.WriteUInt16BigEndian(reply.AsSpan(4), (ushort)(end > 0 ? 1 : 0));
        reply.AsSpan(6, 6).Clear();
        return reply;
    }

    public static int ResponseCode(ReadOnlySpan<byte> m) => m.Length >= 4 ? m[3] & 0x0F : -1;

    /// <summary>Smallest TTL among answer/authority records, or null when there are none or the message is malformed.</summary>
    public static uint? MinTtl(ReadOnlySpan<byte> m)
    {
        if (m.Length < HeaderLength) return null;
        var qd = BinaryPrimitives.ReadUInt16BigEndian(m[4..]);
        var records = BinaryPrimitives.ReadUInt16BigEndian(m[6..]) + BinaryPrimitives.ReadUInt16BigEndian(m[8..]);
        var pos = HeaderLength;
        for (var i = 0; i < qd; i++)
        {
            pos = SkipName(m, pos);
            if (pos < 0 || pos + 4 > m.Length) return null;
            pos += 4;
        }

        uint? min = null;
        for (var i = 0; i < records; i++)
        {
            pos = SkipName(m, pos);
            if (pos < 0 || pos + 10 > m.Length) return null;
            var ttl = BinaryPrimitives.ReadUInt32BigEndian(m[(pos + 4)..]);
            var rdLength = BinaryPrimitives.ReadUInt16BigEndian(m[(pos + 8)..]);
            pos += 10 + rdLength;
            if (pos > m.Length) return null;
            min = min is null ? ttl : Math.Min(min.Value, ttl);
        }

        return min;
    }

    /// <summary>A and AAAA addresses in the answer section.</summary>
    public static List<System.Net.IPAddress> Addresses(ReadOnlySpan<byte> m)
    {
        var list = new List<System.Net.IPAddress>();
        if (m.Length < HeaderLength) return list;
        var qd = BinaryPrimitives.ReadUInt16BigEndian(m[4..]);
        var an = BinaryPrimitives.ReadUInt16BigEndian(m[6..]);
        var pos = HeaderLength;
        for (var i = 0; i < qd; i++)
        {
            pos = SkipName(m, pos);
            if (pos < 0 || pos + 4 > m.Length) return list;
            pos += 4;
        }

        for (var i = 0; i < an; i++)
        {
            pos = SkipName(m, pos);
            if (pos < 0 || pos + 10 > m.Length) return list;
            var type = BinaryPrimitives.ReadUInt16BigEndian(m[pos..]);
            var rdLength = BinaryPrimitives.ReadUInt16BigEndian(m[(pos + 8)..]);
            pos += 10;
            if (pos + rdLength > m.Length) return list;
            if ((type == 1 && rdLength == 4) || (type == 28 && rdLength == 16)) list.Add(new System.Net.IPAddress(m.Slice(pos, rdLength)));
            pos += rdLength;
        }

        return list;
    }

    private static int QuestionEnd(ReadOnlySpan<byte> m)
    {
        if (m.Length < HeaderLength || BinaryPrimitives.ReadUInt16BigEndian(m[4..]) < 1) return -1;
        var pos = SkipName(m, HeaderLength);
        return pos < 0 || pos + 4 > m.Length ? -1 : pos + 4;
    }

    private static int SkipName(ReadOnlySpan<byte> m, int pos)
    {
        while (pos < m.Length)
        {
            int len = m[pos];
            if (len == 0) return pos + 1;
            if ((len & 0xC0) == 0xC0) return pos + 2 <= m.Length ? pos + 2 : -1; // compression pointer ends the name
            pos += 1 + len;
        }

        return -1;
    }

    /// <summary>Builds a standard query (RD=1). Used by tests and the poisoning check.</summary>
    public static byte[] Query(ushort id, string name, ushort type = 1)
    {
        var body = new List<byte>();
        foreach (var label in name.TrimEnd('.').Split('.'))
        {
            body.Add((byte)label.Length);
            body.AddRange(Encoding.ASCII.GetBytes(label));
        }

        body.Add(0);
        var m = new byte[HeaderLength + body.Count + 4];
        BinaryPrimitives.WriteUInt16BigEndian(m, id);
        m[2] = 0x01;
        BinaryPrimitives.WriteUInt16BigEndian(m.AsSpan(4), 1);
        body.CopyTo(m, HeaderLength);
        BinaryPrimitives.WriteUInt16BigEndian(m.AsSpan(HeaderLength + body.Count), type);
        BinaryPrimitives.WriteUInt16BigEndian(m.AsSpan(HeaderLength + body.Count + 2), 1);
        return m;
    }
}
