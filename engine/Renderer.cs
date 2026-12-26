using System.Numerics;
using OpenTK.Graphics.OpenGL4;
namespace Bostin;

public struct Light { public Vector3 Pos; public float Range; public Vector3 Color; public Vector3 Dir; public float Cone; }

/// Everything about the look of the current moment: sun, sky, fog, wetness.
public sealed class Sky
{
    public float Hour = 15, Cloud = .35f, Rain, Wet; /// Snow lying, and how much of the electricity is off.
    public float Snow, Out;
    public Vector3 SunDir, SunColor, Zenith, Horizon, Ambient; public float Night, FogDensity;
    public void Update()
    {
        float a = (Hour - 6) / 12 * M.Pi, el = MathF.Sin(a) * .95f;                      // simple arc, highest at noon to the south
        SunDir = Vector3.Normalize(new(MathF.Cos(a), el, .55f)); float s = SunDir.Y;
        Night = 1 - M.Smooth(-.08f, .16f, s); float day = 1 - Night, low = 1 - M.Smooth(.05f, .5f, s), cl = M.Smooth(.45f, .95f, Cloud);
        var sun = Vector3.Lerp(new(1f, .90f, .70f), new(1f, .55f, .28f), low) * 3.4f * M.Smooth(-.02f, .15f, s) * (1 - cl * .93f);
        var moon = new Vector3(.32f, .42f, .7f) * .16f * (1 - cl * .8f);
        if (s < .0f) { SunDir = Vector3.Normalize(new(-SunDir.X * .5f, .7f, .35f)); SunColor = moon * M.Smooth(0, .15f, -s); } else SunColor = sun;
        Zenith = Vector3.Lerp(Vector3.Lerp(new(.030f, .27f, .78f), new(.38f, .46f, .55f), cl), new(.012f, .024f, .085f), Night);
        Horizon = Vector3.Lerp(Vector3.Lerp(Vector3.Lerp(new(.62f, .86f, .88f), new(1.0f, .56f, .26f), low * .85f * day), new(.68f, .72f, .72f), cl), new(.045f, .085f, .19f), Night);
        Ambient = Vector3.Lerp(Vector3.Lerp(new(.50f, .52f, .80f), new(.62f, .65f, .71f), cl), new(.035f, .044f, .082f), Night);
        FogDensity = M.Lerp(.00038f, .0010f, cl) + Rain * .0018f;
    }
}

/// Painted cel renderer: flat two-tone light, ink outlines from depth/normal/id buffers, 3 shadow cascades, MSAA, reversed-Z.
public sealed class Renderer
{
    public const int Cascades = 3; static readonly float[] Range = [22, 80, 300];
    public int ShadowSize = 2048, Msaa = 4; public float BloomAmount = 1;
    public readonly Shader SceneSkin, DepthSkin; public readonly Skeletons Skeletons = new(); readonly Shader scene, sceneInst, depth, depthInst, pre, sky, post, blur; readonly int emptyVao, shadowTex, shadowFbo;
    int w, h, msFbo, msColor, msNormal, msDepth, fbo, color, normal, depthTex; public float Ink = 1, Rush; public int Look; public bool Frame; public bool Dry; readonly int[] bFbo = new int[2], bTex = new int[2];
    public readonly Matrix4x4[] ShadowMat = new Matrix4x4[Cascades]; public Matrix4x4 View, Proj, ViewProj; public Vector3 Eye; public float Time, Scale = 1; /// Called as each part of a frame begins, when something is timing them.
    public Action<string>? Mark;
    public readonly List<Light> Lights = new(); public Font Font = null!; public int SignTexture;

    public Renderer()
    {
        scene = new("scene.vert", "scene.frag"); sceneInst = new("scene.vert", "scene.frag", "#define INSTANCED"); depth = new("depth.vert", "depth.frag"); depthInst = new("depth.vert", "depth.frag", "#define INSTANCED");
        SceneSkin = new("scene.vert", "scene.frag", "#define SKINNED"); DepthSkin = new("depth.vert", "depth.frag", "#define SKINNED"); pre = new("depth.vert", "depth.frag", "#define NEAR"); sky = new("full.vert", "sky.frag"); post = new("full.vert", "post.frag"); smooth = new("full.vert", "smooth.frag"); blur = new("full.vert", "blur.frag"); emptyVao = GL.GenVertexArray();
        shadowTex = GL.GenTexture(); GL.BindTexture(TextureTarget.Texture2DArray, shadowTex);
        GL.TexImage3D(TextureTarget.Texture2DArray, 0, PixelInternalFormat.DepthComponent32f, ShadowSize, ShadowSize, Cascades, 0, PixelFormat.DepthComponent, PixelType.Float, 0);
        P(TextureTarget.Texture2DArray, All.Linear, All.ClampToBorder); GL.TexParameter(TextureTarget.Texture2DArray, TextureParameterName.TextureCompareMode, (int)All.CompareRefToTexture);
        GL.TexParameter(TextureTarget.Texture2DArray, TextureParameterName.TextureCompareFunc, (int)All.Lequal); GL.TexParameter(TextureTarget.Texture2DArray, TextureParameterName.TextureBorderColor, [1f, 1f, 1f, 1f]);
        shadowFbo = GL.GenFramebuffer(); GL.BindFramebuffer(FramebufferTarget.Framebuffer, shadowFbo); GL.DrawBuffer(DrawBufferMode.None); GL.ReadBuffer(ReadBufferMode.None);
        GL.ClipControl(ClipOrigin.LowerLeft, ClipDepthMode.ZeroToOne);
    }
    static void P(TextureTarget t, All filter, All wrap)
    {
        GL.TexParameter(t, TextureParameterName.TextureMinFilter, (int)filter); GL.TexParameter(t, TextureParameterName.TextureMagFilter, (int)filter);
        GL.TexParameter(t, TextureParameterName.TextureWrapS, (int)wrap); GL.TexParameter(t, TextureParameterName.TextureWrapT, (int)wrap);
    }
    static int Tex(int w, int h) { int t = GL.GenTexture(); GL.BindTexture(TextureTarget.Texture2D, t); GL.TexImage2D(TextureTarget.Texture2D, 0, PixelInternalFormat.R11fG11fB10f, w, h, 0, PixelFormat.Rgb, PixelType.Float, 0); P(TextureTarget.Texture2D, All.Linear, All.ClampToEdge); return t; }
    static int Fbo(int tex) { int f = GL.GenFramebuffer(); GL.BindFramebuffer(FramebufferTarget.Framebuffer, f); GL.FramebufferTexture2D(FramebufferTarget.Framebuffer, FramebufferAttachment.ColorAttachment0, TextureTarget.Texture2D, tex, 0); return f; }

    // ---- holding a frame rate
    public bool Auto; public float Target = 100, GpuMs; int level, slow, quick; readonly int[] timer = new int[4]; int tick; static readonly (float scale, int msaa)[] Steps = [(1, 4), (1, 2), (.9f, 2), (.8f, 2), (.7f, 2), (.6f, 2)]; public int Msaas => Steps[level].msaa;
    /// Starts a frame for a window of this size, at whatever internal resolution the graphics card can keep up with.
    public void Begin(int ow, int oh)
    {
        if (timer[0] == 0) GL.GenQueries(4, timer); int q = timer[tick % 4];
        if (tick >= 4)
        {
            GL.GetQueryObject(q, GetQueryObjectParam.QueryResult, out long ns); float ms = ns / 1e6f; GpuMs += (ms - GpuMs) * .08f; float want = 1000 / Target * .93f;
            if (Auto && tick > 60)
            {
                slow = ms > want ? slow + 1 : Math.Max(0, slow - 1); if (slow > 24 && level < Steps.Length - 1) { level++; slow = quick = 0; }
                if (level > 0) { float up = Steps[level - 1].scale / Steps[level].scale; quick = GpuMs * up * up * (Steps[level - 1].msaa / (float)Steps[level].msaa * .35f + .65f) < want * .85f ? quick + 1 : 0; if (quick > 300) { level--; quick = 0; } }
            }
        }
        if (!Auto) level = 0; Scale = Steps[level].scale; if (Msaa != Steps[level].msaa) { Msaa = Steps[level].msaa; if (w > 0) force = true; } Resize((int)MathF.Round(ow * Scale), (int)MathF.Round(oh * Scale)); GL.BeginQuery(QueryTarget.TimeElapsed, q);
    }
    public void Finish() { GL.EndQuery(QueryTarget.TimeElapsed); tick++; }
    bool force; int done, doneFbo; readonly Shader smooth;
    public void Resize(int nw, int nh)
    {
        nw = Math.Max(nw, 16); nh = Math.Max(nh, 16); if (nw == w && nh == h && !force) return; force = false;
        if (w > 0) { GL.DeleteFramebuffer(doneFbo); GL.DeleteTexture(done); GL.DeleteFramebuffer(msFbo); GL.DeleteFramebuffer(fbo); GL.DeleteRenderbuffer(msColor); GL.DeleteRenderbuffer(msDepth); GL.DeleteRenderbuffer(msNormal); GL.DeleteTexture(color); GL.DeleteTexture(normal); GL.DeleteTexture(depthTex); for (int i = 0; i < 2; i++) { GL.DeleteFramebuffer(bFbo[i]); GL.DeleteTexture(bTex[i]); } }
        w = nw; h = nh; int samples = Math.Min(Msaa, GL.GetInteger(GetPName.MaxSamples));
        msFbo = GL.GenFramebuffer(); GL.BindFramebuffer(FramebufferTarget.Framebuffer, msFbo); msColor = GL.GenRenderbuffer(); msDepth = GL.GenRenderbuffer(); msNormal = GL.GenRenderbuffer(); GL.BindRenderbuffer(RenderbufferTarget.Renderbuffer, msNormal); GL.RenderbufferStorageMultisample(RenderbufferTarget.Renderbuffer, samples, RenderbufferStorage.Rgba8, w, h); GL.FramebufferRenderbuffer(FramebufferTarget.Framebuffer, FramebufferAttachment.ColorAttachment1, RenderbufferTarget.Renderbuffer, msNormal);
        GL.BindRenderbuffer(RenderbufferTarget.Renderbuffer, msColor); GL.RenderbufferStorageMultisample(RenderbufferTarget.Renderbuffer, samples, RenderbufferStorage.R11fG11fB10f, w, h);
        GL.BindRenderbuffer(RenderbufferTarget.Renderbuffer, msDepth); GL.RenderbufferStorageMultisample(RenderbufferTarget.Renderbuffer, samples, RenderbufferStorage.DepthComponent32f, w, h);
        GL.FramebufferRenderbuffer(FramebufferTarget.Framebuffer, FramebufferAttachment.ColorAttachment0, RenderbufferTarget.Renderbuffer, msColor); GL.FramebufferRenderbuffer(FramebufferTarget.Framebuffer, FramebufferAttachment.DepthAttachment, RenderbufferTarget.Renderbuffer, msDepth);
        var st = GL.CheckFramebufferStatus(FramebufferTarget.Framebuffer); if (st != FramebufferErrorCode.FramebufferComplete) throw new Exception("Framebuffer: " + st);
        GL.DrawBuffers(2, [DrawBuffersEnum.ColorAttachment0, DrawBuffersEnum.ColorAttachment1]);
        normal = GL.GenTexture(); GL.BindTexture(TextureTarget.Texture2D, normal); GL.TexImage2D(TextureTarget.Texture2D, 0, PixelInternalFormat.Rgba8, w, h, 0, PixelFormat.Rgba, PixelType.UnsignedByte, 0); P(TextureTarget.Texture2D, All.Linear, All.ClampToEdge);
        depthTex = GL.GenTexture(); GL.BindTexture(TextureTarget.Texture2D, depthTex); GL.TexImage2D(TextureTarget.Texture2D, 0, PixelInternalFormat.DepthComponent32f, w, h, 0, PixelFormat.DepthComponent, PixelType.Float, 0); P(TextureTarget.Texture2D, All.Nearest, All.ClampToEdge);
        done = GL.GenTexture(); GL.BindTexture(TextureTarget.Texture2D, done); GL.TexImage2D(TextureTarget.Texture2D, 0, PixelInternalFormat.Rgba8, w, h, 0, PixelFormat.Rgba, PixelType.UnsignedByte, 0); P(TextureTarget.Texture2D, All.Linear, All.ClampToEdge); doneFbo = Fbo(done);
        color = Tex(w, h); fbo = Fbo(color); GL.FramebufferTexture2D(FramebufferTarget.Framebuffer, FramebufferAttachment.ColorAttachment1, TextureTarget.Texture2D, normal, 0); GL.FramebufferTexture2D(FramebufferTarget.Framebuffer, FramebufferAttachment.DepthAttachment, TextureTarget.Texture2D, depthTex, 0); for (int i = 0; i < 2; i++) { bTex[i] = Tex(Math.Max(w / 4, 1), Math.Max(h / 4, 1)); bFbo[i] = Fbo(bTex[i]); }
    }

    public void SetCamera(Vector3 eye, Matrix4x4 view, float fovY)
    {
        Eye = eye; View = view; float f = 1 / MathF.Tan(fovY / 2);
        Proj = new(f * h / w, 0, 0, 0, 0, f, 0, 0, 0, 0, 0, -1, 0, 0, .12f, 0);          // infinite far plane, reversed depth
        ViewProj = View * Proj;
    }

    /// Fits each cascade around the camera, snapped to texels so shadows don't shimmer.
    public void Shadows(Sky s, Action<int, Frustum, Shader, Shader> draw)
    {
        Mark?.Invoke("shadows"); GL.BindFramebuffer(FramebufferTarget.Framebuffer, shadowFbo); GL.Viewport(0, 0, ShadowSize, ShadowSize); GL.Enable(EnableCap.DepthTest); GL.DepthFunc(DepthFunction.Lequal); GL.ClearDepth(1); GL.Enable(EnableCap.DepthClamp);
        Matrix4x4.Invert(View, out var inv); var fwd = -new Vector3(inv.M31, inv.M32, inv.M33);
        for (int i = 0; i < Cascades; i++)
        {
            if (frame > 3 && i > 0 && frame % (i == 1 ? 2 : 6) != i - 1 && Vector3.Dot(s.SunDir, shadowSun) > .99995f && Vector3.DistanceSquared(Eye, shadowEye[i]) < Range[i] * Range[i] * .04f && Vector3.Dot(fwd, shadowFwd[i]) > .97f) continue; shadowEye[i] = Eye; shadowFwd[i] = fwd;          // far shadows change slowly: share them over several frames
            float r = Range[i]; var c = Eye + fwd * r * .75f; var lv = Matrix4x4.CreateLookAt(Vector3.Zero, -s.SunDir, Vector3.UnitZ); var lc = Vector3.Transform(c, lv);
            float px = 2 * r / ShadowSize; lc.X = MathF.Floor(lc.X / px) * px; lc.Y = MathF.Floor(lc.Y / px) * px;
            var lp = Matrix4x4.CreateOrthographicOffCenter(lc.X - r, lc.X + r, lc.Y - r, lc.Y + r, -lc.Z - 400, -lc.Z + 400);
            ShadowMat[i] = lv * lp; GL.FramebufferTextureLayer(FramebufferTarget.Framebuffer, FramebufferAttachment.DepthAttachment, shadowTex, 0, i); GL.Clear(ClearBufferMask.DepthBufferBit);
            DepthSkin.Use().Set("uVP", ShadowMat[i]); depthInst.Use().Set("uVP", ShadowMat[i]); depth.Use().Set("uVP", ShadowMat[i]); draw(i, new Frustum(ShadowMat[i]), depth, depthInst);
        }
        shadowSun = s.SunDir; GL.Disable(EnableCap.DepthClamp);
    }
    Vector3 shadowSun; readonly Vector3[] shadowEye = new Vector3[Cascades], shadowFwd = new Vector3[Cascades]; int frame;
    /// Lays down depth only, so the costly shading runs once per pixel.
    public void Prepass(Action<Shader> draw) { pre.Use().Set("uVP", ViewProj); pre.Set("uTime", Time); GL.ColorMask(false, false, false, false); draw(pre); GL.ColorMask(true, true, true, true); }

    readonly Vector4[] lp = new Vector4[MaxLights], lc = new Vector4[MaxLights], ld = new Vector4[MaxLights]; public const int MaxLights = 28;
    void Common(Shader s, Sky k)
    {
        s.Use(); s.Set("uVP", ViewProj); s.Set("uEye", Eye); s.Set("uTime", Time); s.Set("uShadow", 0); s.Set("uFont", 1); s.Set("uFont2", 7); s.Set("uAlb", 4); s.Set("uTexOn", 0); s.Set("uSM", ShadowMat);
        s.Set("uSunDir", k.SunDir); s.Set("uSunCol", k.SunColor); s.Set("uZenith", k.Zenith); s.Set("uHorizon", k.Horizon); s.Set("uAmbient", k.Ambient); s.Set("uNight", k.Night); s.Set("uFog", k.FogDensity); s.Set("uWet", k.Wet); s.Set("uSnow", k.Snow); s.Set("uOut", k.Out); s.Set("uCloud", k.Cloud);
        s.Set("uIndoor", 0f); s.Set("uCutN", 0); s.Set("uPolyN", 0); s.Set("uNL", n); s.Set("uLP", lp, n); s.Set("uLC", lc, n); s.Set("uLD", ld, n);
    }
    int n;
    public void Scene(Sky k, Action<Frustum, Shader, Shader> draw)
    {
        frame++; Lights.Sort((a, b) => Vector3.DistanceSquared(a.Pos, Eye).CompareTo(Vector3.DistanceSquared(b.Pos, Eye))); n = Math.Min(Lights.Count, MaxLights); float fade = Lights.Count > MaxLights ? Vector3.Distance(Lights[MaxLights].Pos, Eye) : 1e9f; // the furthest fade out before they give way to nearer ones
        for (int i = 0; i < n; i++) { var l = Lights[i]; lp[i] = new(l.Pos, l.Range); lc[i] = new(l.Color, fade < 1e8f ? 1 - M.Smooth(fade * .75f, fade, Vector3.Distance(l.Pos, Eye)) : 1); ld[i] = new(l.Dir, l.Cone); }
        GL.BindFramebuffer(FramebufferTarget.Framebuffer, msFbo); GL.Viewport(0, 0, w, h); GL.ClearDepth(0); GL.ClearColor(0, 0, 0, 1); GL.Clear(ClearBufferMask.ColorBufferBit | ClearBufferMask.DepthBufferBit); GL.DepthFunc(DepthFunction.Gequal);
        GL.ActiveTexture(TextureUnit.Texture0); GL.BindTexture(TextureTarget.Texture2DArray, shadowTex); GL.ActiveTexture(TextureUnit.Texture1); GL.BindTexture(TextureTarget.Texture2D, Font.Texture); if (SignTexture != 0) { GL.ActiveTexture(TextureUnit.Texture7); GL.BindTexture(TextureTarget.Texture2D, SignTexture); } GL.ActiveTexture(TextureUnit.Texture0);
        GL.Enable(EnableCap.SampleAlphaToCoverage); Common(scene, k); Common(sceneInst, k); Common(SceneSkin, k); draw(new Frustum(ViewProj), scene, sceneInst);
        GL.Disable(EnableCap.SampleAlphaToCoverage);
        // sky fills whatever is still at the far plane
        Mark?.Invoke("sky"); GL.DepthFunc(DepthFunction.Equal); GL.DepthMask(false); Common(sky, k); Matrix4x4.Invert(ViewProj, out var inv); sky.Set("uInv", inv); Full(); GL.DepthMask(true);
    }
    void Full() { GL.BindVertexArray(emptyVao); GL.DrawArrays(PrimitiveType.Triangles, 0, 3); }

    public void Post(int target, Sky k, int ow, int oh)
    {
        Mark?.Invoke("finish"); GL.BindFramebuffer(FramebufferTarget.ReadFramebuffer, msFbo); GL.BindFramebuffer(FramebufferTarget.DrawFramebuffer, fbo); GL.ReadBuffer(ReadBufferMode.ColorAttachment0); GL.DrawBuffer(DrawBufferMode.ColorAttachment0); GL.BlitFramebuffer(0, 0, w, h, 0, 0, w, h, ClearBufferMask.ColorBufferBit | ClearBufferMask.DepthBufferBit, BlitFramebufferFilter.Nearest);
        GL.ReadBuffer(ReadBufferMode.ColorAttachment1); GL.DrawBuffer(DrawBufferMode.ColorAttachment1); GL.BlitFramebuffer(0, 0, w, h, 0, 0, w, h, ClearBufferMask.ColorBufferBit, BlitFramebufferFilter.Nearest); GL.ReadBuffer(ReadBufferMode.ColorAttachment0);
        GL.Disable(EnableCap.DepthTest); blur.Use(); blur.Set("uTex", 0); GL.Viewport(0, 0, Math.Max(w / 4, 1), Math.Max(h / 4, 1));
        for (int i = 0; i < 5; i++)
        {
            GL.BindFramebuffer(FramebufferTarget.Framebuffer, bFbo[i % 2]); GL.BindTexture(TextureTarget.Texture2D, i == 0 ? color : bTex[1 - i % 2]); blur.Set("uFirst", i == 0 ? 1 : 0);
            float s = i > 2 ? 2.6f : 1; blur.Set("uStep", i == 0 ? new Vector2(1f / w, 1f / h) : i % 2 == 1 ? new Vector2(s * 4 / w, 0) : new Vector2(0, s * 4 / h)); Full();
        }
        GL.BindFramebuffer(FramebufferTarget.Framebuffer, doneFbo); GL.Viewport(0, 0, w, h); post.Use(); post.Set("uTex", 0); post.Set("uLook", Look); post.Set("uFrame", Frame ? 1 : 0); post.Set("uBloom", 1); post.Set("uAmt", BloomAmount); post.Set("uExposure", 1f); post.Set("uTime", Time); post.Set("uRain", Dry ? 0 : k.Rain); post.Set("uAspect", (float)w / h); post.Set("uG", 2); post.Set("uDepth", 3); post.Set("uSize", new Vector2(w, h)); post.Set("uInk", Ink); post.Set("uRush", Rush); post.Set("uNight", k.Night); GL.ActiveTexture(TextureUnit.Texture2); GL.BindTexture(TextureTarget.Texture2D, normal); GL.ActiveTexture(TextureUnit.Texture3); GL.BindTexture(TextureTarget.Texture2D, depthTex);
        GL.ActiveTexture(TextureUnit.Texture1); GL.BindTexture(TextureTarget.Texture2D, bTex[0]); GL.ActiveTexture(TextureUnit.Texture0); GL.BindTexture(TextureTarget.Texture2D, color); Full();
        GL.BindFramebuffer(FramebufferTarget.Framebuffer, target); GL.Viewport(0, 0, ow, oh); smooth.Use(); smooth.Set("uTex", 0); smooth.Set("uSize", new Vector2(w, h)); GL.BindTexture(TextureTarget.Texture2D, done); Full();
    }
}
