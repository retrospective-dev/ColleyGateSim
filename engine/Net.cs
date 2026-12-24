using System.Buffers.Binary;
using System.Net;
using System.Net.Sockets;
using System.Numerics;
using System.Security.Cryptography;
using System.Text;
namespace Phyrexian;

/// Little-endian message writer.
public sealed class Writer
{
    byte[] b = new byte[256]; public int Length { get; private set; } Span<byte> Take(int n) { if (Length + n > b.Length) Array.Resize(ref b, Math.Max(b.Length * 2, Length + n)); var s = b.AsSpan(Length, n); Length += n; return s; }
    public ReadOnlySpan<byte> Span => b.AsSpan(0, Length); public byte[] ToArray() => Span.ToArray(); public Writer Clear() { Length = 0; return this; }
    public Writer U8(int v) { Take(1)[0] = (byte)v; return this; } public Writer U16(int v) { BinaryPrimitives.WriteUInt16LittleEndian(Take(2), (ushort)v); return this; } public Writer U32(uint v) { BinaryPrimitives.WriteUInt32LittleEndian(Take(4), v); return this; }
    public Writer U64(ulong v) { BinaryPrimitives.WriteUInt64LittleEndian(Take(8), v); return this; } public Writer F(float v) { BinaryPrimitives.WriteSingleLittleEndian(Take(4), v); return this; } public Writer V2(Vector2 v) => F(v.X).F(v.Y);
    /// Angle in two bytes.
    public Writer Angle(float a) => U16((int)MathF.Round((M.Wrap(a) + M.Pi) / M.Tau * 65535)); public Writer Bytes(ReadOnlySpan<byte> s) { s.CopyTo(Take(s.Length)); return this; }
    public Writer Str(string s) { var q = Encoding.UTF8.GetBytes(s); int n = Math.Min(q.Length, 255); return U8(n).Bytes(q.AsSpan(0, n)); }
}
/// Reader that throws on a short message; callers drop the packet.
public ref struct Reader(ReadOnlySpan<byte> s)
{
    ReadOnlySpan<byte> b = s; public readonly int Left => b.Length; public ReadOnlySpan<byte> Bytes(int n) { if (n < 0 || n > b.Length) throw new InvalidDataException("short message"); var q = b[..n]; b = b[n..]; return q; }
    public byte U8() => Bytes(1)[0]; public ushort U16() => BinaryPrimitives.ReadUInt16LittleEndian(Bytes(2)); public uint U32() => BinaryPrimitives.ReadUInt32LittleEndian(Bytes(4)); public ulong U64() => BinaryPrimitives.ReadUInt64LittleEndian(Bytes(8));
    public float F() { float f = BinaryPrimitives.ReadSingleLittleEndian(Bytes(4)); return float.IsFinite(f) ? f : throw new InvalidDataException("bad number"); } public Vector2 V2() { float x = F(); return new(x, F()); } public float Angle() => U16() / 65535f * M.Tau - M.Pi; public string Str() => Encoding.UTF8.GetString(Bytes(U8()));
}

public enum LinkState { Connecting, Connected, Closed }
/// One end of a connection: ordered reliable messages plus unreliable ones where only the newest matters.
public sealed class Link
{
    internal IPEndPoint To = null!; internal uint Token; public int Id; public LinkState State; public string Reason = ""; public float Rtt = .1f; public object? User; internal ulong User2;
    uint outSeq = 1, inNext = 1, packet = 1, lastPacket, echo; readonly LinkedList<(uint seq, byte[] data)> pending = new(); readonly Dictionary<uint, double> sentAt = new(); readonly List<byte[]> loose = new(); internal double Heard, NextSend;
    internal const int Mtu = 1200, MaxPending = 2048;
    /// Arrives exactly once and in order.
    public void Reliable(ReadOnlySpan<byte> d) { if (State == LinkState.Closed) return; if (d.Length > Mtu - 64) throw new ArgumentException("message too long"); if (pending.Count >= MaxPending) { State = LinkState.Closed; Reason = "Connection too slow"; return; } pending.AddLast((outSeq++, d.ToArray())); }
    /// May be lost; never arrives after a newer one.
    public void Unreliable(ReadOnlySpan<byte> d) { if (d.Length > Mtu - 64) throw new ArgumentException("message too long"); loose.Add(d.ToArray()); }
    internal void Flush(Socketed s, double now)
    {
        uint ms = (uint)(now * 1000); int l = 0; bool first = true;
        while (first || l < loose.Count)
        {
            var w = new Writer().U32(Token).U32(packet++).U32(ms).U32(echo).U32(inNext - 1); var part = new Writer(); int n = 0;
            if (first) foreach (var (seq, d) in pending) { if (sentAt.TryGetValue(seq, out double t) && now - t < Math.Max(.05, Rtt * 1.3)) continue; if (part.Length + d.Length > Mtu - 80 || n == 255) break; part.U32(seq).U16(d.Length).Bytes(d); sentAt[seq] = now; n++; }
            w.U8(n).Bytes(part.Span); first = false; while (l < loose.Count && w.Length + loose[l].Length + 2 < Mtu) { w.U16(loose[l].Length).Bytes(loose[l]); l++; } s.Send(To, Kind.Data, w.Span);
        }
        loose.Clear();
    }
    internal void Receive(ReadOnlySpan<byte> data, double now, List<byte[]> outbox)
    {
        var r = new Reader(data); uint no = r.U32(), ms = r.U32(), ec = r.U32(), ack = r.U32(); int n = r.U8(); Heard = now; bool newer = (int)(no - lastPacket) > 0; if (newer) { lastPacket = no; echo = ms; if (ec != 0) { float t = ((uint)(now * 1000) - ec) / 1000f; if (t is >= 0 and < 5) Rtt += (t - Rtt) * .1f; } }
        while (pending.First is { } f && f.Value.seq <= ack) { sentAt.Remove(f.Value.seq); pending.RemoveFirst(); }
        for (int i = 0; i < n; i++) { uint seq = r.U32(); var d = r.Bytes(r.U16()); if (seq != inNext) continue; inNext++; outbox.Add(d.ToArray()); }
        while (r.Left > 0) { var d = r.Bytes(r.U16()); if (newer) outbox.Add(d.ToArray()); }
    }
    public int Unacked => pending.Count;
}
enum Kind : byte { Hello = 1, Challenge, Answer, Accept, Refuse, Data, Bye }

/// Non-blocking UDP socket with the engine's packet header. Loss can be simulated for tests.
sealed class Socketed : IDisposable
{
    static readonly byte[] Magic = "PHX1"u8.ToArray(); readonly Socket s = new(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp) { Blocking = false }; readonly byte[] buf = new byte[2048]; public double Loss; readonly Random rng = new(5);
    public Socketed(int port) { if (OperatingSystem.IsWindows()) s.IOControl(-1744830452, [0], null); /* stop "port unreachable" replies raising errors */ s.ReceiveBufferSize = 1 << 19; s.Bind(new IPEndPoint(IPAddress.Any, port)); }
    public int Port => ((IPEndPoint)s.LocalEndPoint!).Port;
    public void Send(IPEndPoint to, Kind k, ReadOnlySpan<byte> d) { if (Loss > 0 && rng.NextDouble() < Loss) return; Span<byte> p = stackalloc byte[d.Length + 5]; Magic.CopyTo(p); p[4] = (byte)k; d.CopyTo(p[5..]); try { s.SendTo(p, to); } catch (SocketException) { } }
    public bool Next(out IPEndPoint from, out Kind k, out byte[] d)
    {
        while (true)
        {
            EndPoint e = new IPEndPoint(IPAddress.Any, 0); from = null!; k = 0; d = []; int n; try { if (s.Available == 0) return false; n = s.ReceiveFrom(buf, ref e); } catch (SocketException x) when (x.SocketErrorCode is SocketError.WouldBlock) { return false; } catch (SocketException) { continue; }
            if (n < 5 || n > 1400 || !buf.AsSpan(0, 4).SequenceEqual(Magic)) continue; from = (IPEndPoint)e; k = (Kind)buf[4]; d = buf[5..n]; return true;
        }
    }
    public void Dispose() => s.Dispose();
}

/// Accepts players. Nothing is remembered about a caller until they prove they own their address.
public sealed class NetHost : IDisposable
{
    readonly Socketed s; readonly uint version; readonly byte[] secret = RandomNumberGenerator.GetBytes(32); readonly Dictionary<IPEndPoint, Link> links = new(); public readonly int MaxPlayers; public const double Timeout = 8, Interval = 1 / 30.0;
    /// Called with the caller's greeting; return a reason to turn them away, or null to let them in.
    public Func<byte[], string?> Admit = _ => null; public Action<Link, byte[]> Joined = (_, _) => { }; public Action<Link> Gone = _ => { }; public Action<Link, byte[]> Message = (_, _) => { };
    public IReadOnlyCollection<Link> Links => links.Values; public int Port => s.Port; public double Loss { set => s.Loss = value; }
    public NetHost(int port, uint version, int maxPlayers = 16) { s = new(port); this.version = version; MaxPlayers = maxPlayers; }
    ulong Cookie(IPEndPoint e, ulong salt) { Span<byte> m = stackalloc byte[32]; m.Clear(); e.Address.TryWriteBytes(m, out _); BinaryPrimitives.WriteUInt16LittleEndian(m[16..], (ushort)e.Port); BinaryPrimitives.WriteUInt64LittleEndian(m[18..], salt); return BinaryPrimitives.ReadUInt64LittleEndian(HMACSHA256.HashData(secret, m)); }
    public void Poll(double now)
    {
        var box = new List<byte[]>(); for (int budget = 4000; budget > 0 && s.Next(out var from, out var k, out var d); budget--)
            try
            {
                var r = new Reader(d); links.TryGetValue(from, out var l);
                switch (k)
                {
                    case Kind.Hello: { uint v = r.U32(); ulong salt = r.U64(); if (r.Left < 16) break; /* a reply is never bigger than the question */ if (v != version) s.Send(from, Kind.Refuse, new Writer().U64(salt).Str("Different version").Span); else s.Send(from, Kind.Challenge, new Writer().U64(salt).U64(Cookie(from, salt)).Span); break; }
                    case Kind.Answer:
                        {
                            ulong salt = r.U64(), c = r.U64(); if (c != Cookie(from, salt)) break; var hi = r.Bytes(r.Left).ToArray(); if (l != null) { if (l.User2 == salt) { s.Send(from, Kind.Accept, new Writer().U64(salt).U32(l.Token).U8(l.Id).Span); break; } Drop(l, "Reconnected"); }
                            string? no = links.Count + 1 >= MaxPlayers ? "The game is full" : Admit(hi); if (no != null) { s.Send(from, Kind.Refuse, new Writer().U64(salt).Str(no).Span); break; }
                            int id = 1; while (links.Values.Any(q => q.Id == id)) id++; l = new Link { To = from, Id = id, Token = BinaryPrimitives.ReadUInt32LittleEndian(RandomNumberGenerator.GetBytes(4)), State = LinkState.Connected, Heard = now, User2 = salt }; links[from] = l; s.Send(from, Kind.Accept, new Writer().U64(salt).U32(l.Token).U8(id).Span); Joined(l, hi); break;
                        }
                    case Kind.Data: if (l == null || r.U32() != l.Token) break; box.Clear(); l.Receive(r.Bytes(r.Left), now, box); foreach (var m in box) { if (l.State != LinkState.Connected) break; Message(l, m); } break;
                    case Kind.Bye: if (l != null && r.U32() == l.Token) Drop(l, "Left"); break;
                }
            }
            catch (InvalidDataException) { } // damaged or hostile packet
        foreach (var l in links.Values.ToArray()) { if (now - l.Heard > Timeout) Drop(l, "Lost connection"); else if (l.State == LinkState.Closed) Drop(l, l.Reason); else if (now >= l.NextSend) { l.NextSend = now + Interval; l.Flush(s, now); } }
    }
    public void Drop(Link l, string why) { if (!links.Remove(l.To)) return; for (int i = 0; i < 3; i++) s.Send(l.To, Kind.Bye, new Writer().U32(l.Token).Str(why).Span); l.State = LinkState.Closed; l.Reason = why; Gone(l); }
    public void Dispose() { foreach (var l in links.Values.ToArray()) { for (int i = 0; i < 3; i++) s.Send(l.To, Kind.Bye, new Writer().U32(l.Token).Str("The host closed the game").Span); } links.Clear(); s.Dispose(); }
}

/// Joins a host.
public sealed class NetClient : IDisposable
{
    readonly Socketed s = new(0); readonly uint version; readonly byte[] hello; readonly ulong salt = BinaryPrimitives.ReadUInt64LittleEndian(RandomNumberGenerator.GetBytes(8)); ulong cookie; double next, began = -1; IPEndPoint? to; readonly Task<IPAddress[]> lookup; readonly int port;
    public readonly Link Link = new() { State = LinkState.Connecting }; public Action<byte[]> Message = _ => { }; public double Loss { set => s.Loss = value; }
    public NetClient(string host, int port, uint version, byte[] hello) { this.version = version; this.hello = hello; this.port = port; lookup = IPAddress.TryParse(host, out var ip) ? Task.FromResult(new[] { ip }) : Dns.GetHostAddressesAsync(host); }
    void Close(string why) { if (Link.State == LinkState.Closed) return; Link.State = LinkState.Closed; Link.Reason = why; }
    public void Poll(double now)
    {
        if (Link.State == LinkState.Closed) return; if (began < 0) began = now;
        if (to == null) { if (!lookup.IsCompleted) { if (now - began > 10) Close("Could not find that address"); return; } var a = lookup.IsCompletedSuccessfully ? lookup.Result.FirstOrDefault(x => x.AddressFamily == AddressFamily.InterNetwork) : null; if (a == null) { Close("Could not find that address"); return; } to = new(a, port); Link.To = to; }
        var box = new List<byte[]>(); while (s.Next(out var from, out var k, out var d))
        {
            if (!from.Equals(to)) continue;
            try
            {
                var r = new Reader(d); if (Link.State == LinkState.Connecting)
                {
                    if (r.Left < 8 || k is not (Kind.Challenge or Kind.Accept or Kind.Refuse) || r.U64() != salt) continue; if (k == Kind.Challenge) { cookie = r.U64(); next = 0; } else if (k == Kind.Refuse) { Close(r.Str()); return; } else { Link.Token = r.U32(); Link.Id = r.U8(); Link.State = LinkState.Connected; Link.Heard = now; }
                }
                else if (k is Kind.Data or Kind.Bye) { if (r.U32() != Link.Token) continue; if (k == Kind.Bye) { Close(r.Str()); return; } box.Clear(); Link.Receive(r.Bytes(r.Left), now, box); foreach (var m in box) Message(m); }
            }
            catch (InvalidDataException) { }
        }
        if (Link.State == LinkState.Connecting) { if (now - began > 8) { Close("No answer from that address"); return; } if (now >= next) { next = now + .25; if (cookie == 0) s.Send(to, Kind.Hello, new Writer().U32(version).U64(salt).Bytes(new byte[24]).Span); else s.Send(to, Kind.Answer, new Writer().U64(salt).U64(cookie).Bytes(hello).Span); } }
        else if (Link.State == LinkState.Connected) { if (now - Link.Heard > NetHost.Timeout) Close("Lost connection to the host"); else if (now >= Link.NextSend) { Link.NextSend = now + NetHost.Interval; Link.Flush(s, now); } }
    }
    public void Dispose() { if (Link.State == LinkState.Connected) for (int i = 0; i < 3; i++) s.Send(to!, Kind.Bye, new Writer().U32(Link.Token).Span); if (Link.State != LinkState.Closed) { Link.State = LinkState.Closed; Link.Reason = "Left"; } s.Dispose(); }
}
