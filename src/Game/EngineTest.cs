using System.Buffers.Binary;
using System.Net;
using System.Net.Sockets;
using System.Numerics;
using System.Text;
using Phyrexian;
namespace ColleyGate.Game;

/// Checks of importing, scenes and networking, run by --selftest.
public static class EngineTest
{
    /// Builds a small .glb: a 2 x 1 x 4 box in a scaled, moved node, with a colour and optionally a 2 x 2 PNG.
    public static byte[] SampleGlb(bool texture, bool normals = true)
    {
        var b = new MeshBuilder(); b.Box(new(3, 5, 1), Vector2.UnitX, .5f, .25f, 1, ~0u, Mat.Plain, true); var bin = new MemoryStream(); void F(float f) { Span<byte> q = stackalloc byte[4]; BinaryPrimitives.WriteSingleLittleEndian(q, f); bin.Write(q); }
        foreach (var v in b.V) { F(v.P.X); F(v.P.Y); F(v.P.Z); } int on = (int)bin.Length; foreach (var v in b.V) { F(v.N.X); F(v.N.Y); F(v.N.Z); } int ou = (int)bin.Length; foreach (var v in b.V) { F(v.UV.X); F(v.UV.Y); } int oi = (int)bin.Length; foreach (uint i in b.I) { bin.WriteByte((byte)i); bin.WriteByte((byte)(i >> 8)); } int op = (int)bin.Length;
        string tmp = System.IO.Path.GetTempFileName(); Png.Save(tmp, 2, 2, [255, 0, 0, 0, 255, 0, 0, 0, 255, 255, 255, 0]); var png = File.ReadAllBytes(tmp); File.Delete(tmp); if (texture) bin.Write(png); while (bin.Length % 4 != 0) bin.WriteByte(0); int nv = b.V.Count;
        string js = """{"asset":{"version":"2.0"},"scene":0,"scenes":[{"nodes":[0]}],"nodes":[{"children":[1],"translation":[10,0,0]},{"mesh":0,"scale":[2,2,2]}],"materials":[{"pbrMetallicRoughness":{"baseColorFactor":[1,0.2140411,0,1]@BT}}],@TEX"meshes":[{"primitives":[{"material":0,"indices":3,"attributes":{"POSITION":0,@NOR"TEXCOORD_0":2}}]}],"accessors":[{"bufferView":0,"componentType":5126,"count":@NV,"type":"VEC3"},{"bufferView":1,"componentType":5126,"count":@NV,"type":"VEC3"},{"bufferView":2,"componentType":5126,"count":@NV,"type":"VEC2"},{"bufferView":3,"componentType":5123,"count":@NI,"type":"SCALAR"}],"bufferViews":[{"buffer":0,"byteOffset":0,"byteLength":@ON},{"buffer":0,"byteOffset":@ON,"byteLength":@LN},{"buffer":0,"byteOffset":@OU,"byteLength":@LU},{"buffer":0,"byteOffset":@OI,"byteLength":@LI}@PV],"buffers":[{"byteLength":@BL}]}"""
            .Replace("@BT", texture ? ",\"baseColorTexture\":{\"index\":0}" : "").Replace("@TEX", texture ? "\"textures\":[{\"source\":0}],\"images\":[{\"bufferView\":4,\"mimeType\":\"image/png\"}]," : "").Replace("@NOR", normals ? "\"NORMAL\":1," : "").Replace("@NV", $"{nv}").Replace("@NI", $"{b.I.Count}").Replace("@ON", $"{on}").Replace("@LN", $"{ou - on}").Replace("@OU", $"{ou}").Replace("@LU", $"{oi - ou}").Replace("@OI", $"{oi}").Replace("@LI", $"{op - oi}").Replace("@BL", $"{bin.Length}").Replace("@PV", texture ? ",{\"buffer\":0,\"byteOffset\":" + op + ",\"byteLength\":" + png.Length + "}" : "");
        var t = Encoding.UTF8.GetBytes(js); int pad = (4 - t.Length % 4) % 4; var o = new MemoryStream(); void U(uint v) { Span<byte> q = stackalloc byte[4]; BinaryPrimitives.WriteUInt32LittleEndian(q, v); o.Write(q); } int tl = t.Length + pad; U(0x46546C67); U(2); U((uint)(12 + 8 + tl + 8 + bin.Length)); U((uint)tl); U(0x4E4F534A); o.Write(t); for (int i = 0; i < pad; i++) o.WriteByte(32); U((uint)bin.Length); U(0x004E4942); bin.WriteTo(o); return o.ToArray();
    }
    static bool Throws(Action a) { try { a(); return false; } catch (Exception e) when (e is InvalidDataException or System.Text.Json.JsonException or FileNotFoundException) { return true; } }
    public static void Run(Action<string, bool, string> check)
    {
        string dir = Directory.CreateTempSubdirectory("phyrexian").FullName;
        try
        {
            string f = System.IO.Path.Combine(dir, "crate.glb"); File.WriteAllBytes(f, SampleGlb(true)); var m = Gltf.Load(f); var c = m.Parts[0].Mesh.V[0].C;
            check("import: size and place", Vector3.Distance(m.Size, new(2, 1, 4)) < .001f && MathF.Abs(m.Min.X - 15) < .001f && m.Triangles == 12, $"{m.Size} from {m.Min}, {m.Triangles} triangles"); check("import: colour and picture", (c & 0xffffff) is var q && (q & 255) == 255 && Math.Abs((int)(q >> 8 & 255) - 127) < 4 && m.Parts[0].Image is { W: 2, H: 2 }, $"{q:x6}, picture {m.Parts[0].Image?.W}x{m.Parts[0].Image?.H}");
            File.WriteAllBytes(f, SampleGlb(false, false)); m = Gltf.Load(f); check("import: works out missing shading", m.Parts[0].Mesh.V.All(v => MathF.Abs(v.N.Length() - 1) < .01f && MathF.Max(MathF.Abs(v.N.X), MathF.Max(MathF.Abs(v.N.Y), MathF.Abs(v.N.Z))) > .99f), $"{m.Parts[0].Mesh.V.Count} points");
            var rng = new Random(2); int handled = 0; var good = SampleGlb(true); for (int i = 0; i < 400; i++) { var bad = (byte[])good.Clone(); for (int k = 0; k < 1 + i % 6; k++) bad[rng.Next(bad.Length)] = (byte)rng.Next(256); if (i % 3 == 0) bad = bad[..rng.Next(bad.Length)]; File.WriteAllBytes(f, bad); try { Gltf.Load(f); handled++; } catch (Exception x) when (x is not (OutOfMemoryException or StackOverflowException)) { handled++; } } check("import: damaged files are refused cleanly", handled == 400, $"{handled}/400");
            check("import: stays in its folder", Throws(() => Gltf.Inside(dir, "../secret")) && Throws(() => Gltf.Inside(dir, "/etc/passwd")) && Gltf.Inside(dir, "a/b.bin").StartsWith(dir), "paths outside are refused");
            File.WriteAllBytes(f, SampleGlb(false)); var p = Project.Open(System.IO.Path.Combine(dir, "content")); var d1 = p.Import(f, out _); var d2 = p.Import(f, out _); p.Scene.Entities.Add(new() { Id = 1, Model = d1.Name, X = 4, Z = -7, Yaw = 90, Scale = 2 }); p.Save(); var back = Project.Open(p.Root); var e = back.Scene.Entities[0];
            check("scene: saves and loads", d2.Name != d1.Name && back.Scene.Models.Count == 2 && e is { X: 4, Z: -7, Yaw: 90, Scale: 2 } && File.Exists(back.PathOf(back.Scene.Models[1])), $"{back.Scene.Models[0].Name}, {back.Scene.Models[1].Name}");
            var s = new Sim(new Font(false), p.Root); var at = s.Start; for (float x = 0; x < 200; x += 1) { var t = new Vector2(at.X + x, at.Y + 260); if (s.Map.Push(t, 9) == Vector2.Zero && s.Map.Push(t + new Vector2(0, 9), 9) == Vector2.Zero) { at = t; break; } } s.Project.Scene.Entities[0] = new() { Id = 1, Model = d1.Name, X = at.X, Z = at.Y + 8, Scale = 2 }; s.ApplyScene();
            s.Pos = at; s.Y = s.Map.Ground(at); s.LookYaw = M.Pi; float far = 0; for (int i = 0; i < 240; i++) { s.Update(1 / 60f, new() { Move = new(0, 1) }, false); far = MathF.Max(far, s.Pos.Y - at.Y); } check("scene: placed models are solid", far is > 3 and < 4.2f, $"stopped after {far:0.00} m, box starts at 4 m"); s.Project.Scene.Entities.Clear(); s.ApplyScene(); check("scene: and gone when deleted", s.Map.Push(at + new Vector2(0, 8 - 4.1f), .35f) == Vector2.Zero, "no wall left");
            Net(check, s, p.Root);
        }
        finally { Directory.Delete(dir, true); }
    }
    static void Net(Action<string, bool, string> check, Sim A, string content)
    {
        // transport alone, one packet in three lost each way
        using (var h = new NetHost(0, 7)) using (var c = new NetClient("127.0.0.1", h.Port, 7, [1, 2, 3])) using (var old = new NetClient("127.0.0.1", h.Port, 6, []))
        {
            h.Loss = c.Loss = .33; int got = 0, wrong = 0, fresh = 0, back = 0; uint lastU = 0; h.Message = (l, d) => { var r = new Reader(d); if (r.U8() == 1) { if (r.U32() != got) wrong++; got++; } else { uint u = r.U32(); if (u <= lastU) back++; lastU = u; fresh++; } }; double t = 0; uint n = 0, k = 0;
            for (int i = 0; i < 60 * 30; i++) { t += 1 / 60.0; h.Poll(t); c.Poll(t); old.Poll(t); if (c.Link.State == LinkState.Connected) { if (n < 1000 && i % 2 == 0) for (int q = 0; q < 2; q++) c.Link.Reliable(new Writer().U8(1).U32(n++).Bytes(new byte[40]).Span); c.Link.Unreliable(new Writer().U8(2).U32(++k).Span); } Thread.Sleep(i % 8 == 0 ? 1 : 0); }
            check("net: nothing lost or shuffled at 33% packet loss", got == 1000 && wrong == 0 && back == 0 && fresh > 200, $"{got}/1000 in order, {wrong} wrong, {fresh} live updates, {back} stale"); check("net: other versions are turned away", old.Link.State == LinkState.Closed, old.Link.Reason);
            using var u = new UdpClient(); var rng = new Random(9); for (int i = 0; i < 3000; i++) { var junk = new byte[rng.Next(1, 300)]; rng.NextBytes(junk); if (i % 2 == 0 && junk.Length > 5) { "PHX1"u8.CopyTo(junk); junk[4] = (byte)rng.Next(1, 8); } u.Send(junk, new IPEndPoint(IPAddress.Loopback, h.Port)); if (i % 100 == 0) h.Poll(t += .01); } h.Poll(t); check("net: junk packets are ignored", h.Links.Count == 1, $"{h.Links.Count} player still connected"); c.Dispose(); h.Loss = 0; for (int i = 0; i < 700 && h.Links.Count > 0; i++) h.Poll(t += 1 / 60.0); check("net: leavers are noticed", h.Links.Count == 0, "gone");
        }
        // two whole games talking over the loopback
        var B = new Sim(new Font(false), content); A.MoveTo(A.Start); A.Project.Load(); A.ApplyScene(); using var ha = Online.Host(A, "Ann", 0); using var cb = Online.Join(B, "Bob", $"127.0.0.1:{ha.BoundPort}"); ha.Loss = cb.Loss = .1; const float dt = 1 / 60f;
        void Go(float sec, Controls a = default, Controls b = default) { var w = System.Diagnostics.Stopwatch.StartNew(); while (w.Elapsed.TotalSeconds < sec) { ha.Update(); cb.Update(); A.Update(dt, a, false); B.Update(dt, b, false); int ms = 14 - (int)(w.ElapsedMilliseconds % 16); Thread.Sleep(Math.Max(1, ms)); } }
        var C = new Sim(new Font(false), content); C.Project.Scene.Entities.Clear(); using (var cc = Online.Join(C, "Cat", $"127.0.0.1:{ha.BoundPort}")) { for (int i = 0; i < 200 && cc.Ended == null; i++) { ha.Update(); cc.Update(); Thread.Sleep(10); } check("online: a different world is turned away", cc.Ended?.Contains("content folder") == true, cc.Ended ?? "let in"); }
        Go(1.5f); check("online: both see each other", ha.Others.Values.Any(o => o.Name == "Bob" && o.Seen) && cb.Others.Values.Any(o => o.Name == "Ann" && o.Seen), $"{ha.Others.Count} and {cb.Others.Count}, ping {cb.Ping} ms"); if (ha.Others.Count == 0 || cb.Others.Count == 0) return;
        B.LookYaw = M.Yaw(M.Norm(new(1, 1))); Go(1.5f, default, new() { Move = new(0, 1) }); Go(.4f); var seen = ha.Others.Values.First(); check("online: movement matches", Vector2.Distance(seen.Now.Pos, B.Pos) < .05f && cb.Corrections == 0, $"{Vector2.Distance(seen.Now.Pos, B.Pos) * 100:0.0} cm apart");
        var car = B.Parked.OrderBy(v => Vector2.Distance(v.Pos, B.Pos)).First(); int id = car.Id; B.Enter(car); Go(.6f); bool taken = A.Parked.All(v => v.Id != id) && seen.Car != null; Go(2, default, new() { Move = new(0, 1) }); for (int i = 0; i < 60 && B.Car is { Speed: > 1 }; i++) Go(.1f, default, new() { Hand = true }); B.Exit(); Go(.6f); var ca = A.Parked.Find(v => v.Id == id); check("online: cars are taken and left for everyone", taken && B.Car == null && ca != null && Vector2.Distance(ca.Pos, car.Pos) < .1f && A.Parked.Count == B.Parked.Count, $"car {id} {(ca == null ? "missing" : $"{Vector2.Distance(ca.Pos, car.Pos) * 100:0} cm apart")}");
        A.Enter(A.Parked.First(v => v.Id == id)); B.Enter(B.Parked.First(v => v.Id == id)); Go(.8f); check("online: two people can't have one car", A.Car != null && B.Car == null, "the host's claim wins"); A.Exit(); Go(.3f);
        var honest = B.Pos; for (int i = 0; i < 6; i++) { B.Pos = honest + new Vector2(300, 0); B.Y = B.Map.Ground(B.Pos); Go(.15f); } check("online: teleporting is undone", cb.Corrections > 0 && Vector2.Distance(seen.Now.Pos, honest) < 5, $"{cb.Corrections} corrections"); cb.Dispose(); Go(.4f); check("online: leaving is tidy", ha.Others.Count == 0, A.Toast);
    }
}
