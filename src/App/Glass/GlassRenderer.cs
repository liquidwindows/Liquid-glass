using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using LiquidWindows.Core;
using Vortice.D3DCompiler;
using Vortice.Direct3D;
using Vortice.Direct3D11;
using Vortice.DXGI;
using Color4 = Vortice.Mathematics.Color4;

namespace LiquidWindows.Glass;

/// Reglages du verre valides sur le prototype (ecran a 125 %).
record struct GlassLook(float Strength, float Bezel, float Blur, float Tint, float Highlight, float Contrast = 1, float Shadow = 0.3f, float Unit = 1.25f) {
    public static readonly GlassLook Default = new(36, 28, 2.5f, 0.08f, 0.8f);
}

readonly record struct RimLight(Rgb A0, Rgb B0, Rgb A1, Rgb B1, float Force, float Phase, float Front, float From);

sealed unsafe class GlassRenderer : IDisposable {
    public const int MaxShapes = 12;
    [StructLayout(LayoutKind.Sequential)]
    struct Params {
        public float W, H, SrcW, SrcH, OffX, OffY, Strength, Bezel, Blur, Tint, Highlight, HasSource, Merge, Count, Theme, Contrast;
        public float Shadow, Unit, WaveTop, WaveFrom;
        public fixed float Rects[MaxShapes * 4];
        public fixed float Radii[MaxShapes * 4];
        public fixed float Waves[16];
        public float RippleLift, RippleFreq, RipplePhase, Unused;
        public float TintR, TintG, TintB, TintA, GlowR, GlowG, GlowB, GlowA;
        public System.Numerics.Vector4 RimA0, RimB0, RimA1, RimB1, Track, Done, Shine, Fluid, Dye, Matter;
    }
    readonly ID3D11Device dev; readonly ID3D11DeviceContext ctx;
    readonly ID3D11VertexShader vs; readonly ID3D11PixelShader ps, lumPs;
    readonly ID3D11RasterizerState crop; readonly ID3D11Buffer cb; readonly ID3D11SamplerState smp;
    readonly ID3D11Texture2D lumTex, lumRead; readonly ID3D11RenderTargetView lumRtv;
    ID3D11Texture2D? lastSrc; ID3D11ShaderResourceView? srv; int lumFrame;
    public GlassLook Look = GlassLook.Default;
    /// 0 : textes blancs, 1 : textes noirs.
    public float Theme;
    /// Vagues des basses : distance, hauteur et largeur, en pixels, depuis `WaveFrom`.
    public readonly (float X, float Lift, float Width)[] Waves = new (float, float, float)[4]; public float WaveTop, WaveFrom;
    public GlassColors Colors = Themes.Colors("verre", 0, 0);
    /// Contours a la couleur de la pochette : couleurs d'avant et d'apres le passage de la vague, force, phase du degrade, distance et origine de la vague.
    public RimLight Rim; public (GlassShape Shape, float Part, float Force) Progress;
    /// Reflet de la souris : place, rayon et force.
    public (float X, float Y, float Radius, float Force) Shine;
    /// Liquide de charge dans la barre : niveau, force, temps et couleur. Matiere : 0 verre, 1 metal liquide, 2 bulle de savon.
    public (float Level, float Force, float Time, Rgb Color) Fluid; public (int Kind, float Force, float Time) Matter;
    /// Ondulation continue : hauteur, frequence, phase.
    public (float Lift, float Freq, float Phase) Ripple;
    /// Luminosite derriere la barre, de 0 a 1.
    public float Luminance { get; private set; }

    public GlassRenderer(ID3D11Device device, bool reference = false) {
        dev = device; ctx = device.ImmediateContext;
        using var r = new StreamReader(typeof(GlassRenderer).Assembly.GetManifestResourceStream("Glass.hlsl")!);
        var code = (reference ? "#define REFERENCE\n" : "") + r.ReadToEnd();
        vs = dev.CreateVertexShader(Compiler.Compile(code, "VS", "Glass.hlsl", "vs_5_0").Span);
        ps = dev.CreatePixelShader(Compiler.Compile(code, "PS", "Glass.hlsl", "ps_5_0").Span);
        lumPs = dev.CreatePixelShader(Compiler.Compile(code, "LumPS", "Glass.hlsl", "ps_5_0").Span);
        cb = dev.CreateBuffer(new BufferDescription((uint)sizeof(Params), BindFlags.ConstantBuffer));
        crop = dev.CreateRasterizerState(new RasterizerDescription(CullMode.None, FillMode.Solid) { ScissorEnable = true });
        smp = dev.CreateSamplerState(new SamplerDescription(Filter.MinMagMipLinear, TextureAddressMode.Clamp, TextureAddressMode.Clamp, TextureAddressMode.Clamp));
        var d = Gpu.Desc(1, 1, BindFlags.RenderTarget);
        lumTex = dev.CreateTexture2D(d); lumRtv = dev.CreateRenderTargetView(lumTex);
        d.BindFlags = BindFlags.None; d.Usage = ResourceUsage.Staging; d.CPUAccessFlags = CpuAccessFlags.Read;
        lumRead = dev.CreateTexture2D(d);
    }

    public void Render(ID3D11Texture2D? source, ID3D11RenderTargetView target, Size size, ReadOnlySpan<GlassShape> shapes,
                       float merge, Point offset = default) {
        if (!ReferenceEquals(source, lastSrc)) {
            srv?.Dispose(); srv = source is null ? null : dev.CreateShaderResourceView(source); lastSrc = source;
        }
        var p = new Params { W = size.Width, H = size.Height, OffX = offset.X, OffY = offset.Y, Strength = Look.Strength, Bezel = Look.Bezel,
            Blur = Look.Blur, Tint = Look.Tint, Highlight = Look.Highlight, HasSource = source is null ? 0 : 1, Merge = merge,
            Count = Math.Min(shapes.Length, MaxShapes),
            Theme = Theme, Contrast = Look.Contrast, Shadow = Look.Shadow, Unit = Look.Unit, WaveTop = WaveTop, WaveFrom = WaveFrom, RippleLift = Ripple.Lift, RippleFreq = Ripple.Freq, RipplePhase = Ripple.Phase,
            TintR = Colors.Tint.R, TintG = Colors.Tint.G, TintB = Colors.Tint.B, TintA = Colors.TintAmount, GlowR = Colors.Glow.R, GlowG = Colors.Glow.G, GlowB = Colors.Glow.B, GlowA = Colors.GlowAmount,
            RimA0 = V(Rim.A0, Rim.Force), RimB0 = V(Rim.B0, Rim.Phase), RimA1 = V(Rim.A1, Rim.Front), RimB1 = V(Rim.B1, Rim.From), Track = new(Progress.Shape.X, Progress.Shape.Y, Progress.Shape.W, Progress.Shape.H), Done = new(Progress.Part, Progress.Force, 0, 0), Shine = new(Shine.X, Shine.Y, MathF.Max(1, Shine.Radius), Shine.Force) };
        p.Fluid = new(Fluid.Level, Fluid.Force, Fluid.Time, 0); p.Dye = V(Fluid.Color, 0.62f); p.Matter = new(Matter.Kind, Matter.Force, Matter.Time, 0);
        for (int i = 0; i < 4; i++) { p.Waves[i * 4] = Waves[i].X; p.Waves[i * 4 + 1] = Waves[i].Lift; p.Waves[i * 4 + 2] = Math.Max(1, Waves[i].Width); }
        if (source is not null) { var d = source.Description; p.SrcW = d.Width; p.SrcH = d.Height; }
        for (int i = 0; i < (int)p.Count; i++) {
            var s = shapes[i]; var k = i * 4;
            p.Rects[k] = s.X; p.Rects[k + 1] = s.Y; p.Rects[k + 2] = s.W; p.Rects[k + 3] = s.H;
            p.Radii[k] = Math.Min(s.Radius, Math.Min(s.W, s.H) / 2); p.Radii[k + 1] = s.Melt >= 0 ? s.Melt : merge; p.Radii[k + 2] = s.Taper;
        }
        ctx.UpdateSubresource(in p, cb);
        ctx.ClearRenderTargetView(target, new Color4(0, 0, 0, 0));
        ctx.IASetPrimitiveTopology(PrimitiveTopology.TriangleList);
        ctx.VSSetShader(vs); ctx.PSSetConstantBuffer(0, cb); ctx.PSSetSampler(0, smp);
        if (srv is not null) {
            ctx.PSSetShaderResource(0, srv);
            if (p.Count > 0) SampleLuminance();
        }
        ctx.OMSetRenderTargets(target); ctx.RSSetViewport(0, 0, size.Width, size.Height);
        ctx.PSSetShader(ps);
        // Rien a calculer loin du verre : seule sa zone et son ombre passent par la carte graphique.
        const int around = 28; ctx.RSSetState(crop); Span<Rectangle> zones = stackalloc Rectangle[MaxShapes]; int zs = 0;
        // Les formes proches partagent une zone ; un lecteur pose loin de la barre a la sienne.
        for (int i = 0; i < (int)p.Count; i++) {
            var s = shapes[i]; var z = Rectangle.FromLTRB((int)s.X - around, (int)s.Y - around, (int)s.Right + around, (int)s.Bottom + around);
            for (int j = 0; j < zs; j++) if (zones[j].IntersectsWith(z)) { z = Rectangle.Union(z, zones[j]); zones[j] = zones[--zs]; j = -1; }
            zones[zs++] = z;
        }
        for (int i = 0; i < zs; i++) { var z = Rectangle.Intersect(zones[i], new(Point.Empty, size)); if (z.Width <= 0 || z.Height <= 0) continue; ctx.RSSetScissorRect(z.X, z.Y, z.Width, z.Height); ctx.Draw(3, 0); }
        ctx.RSSetState(null); ctx.PSUnsetShaderResource(0);
        ctx.OMSetRenderTargets((ID3D11RenderTargetView?)null!);
    }
    static System.Numerics.Vector4 V(Rgb c, float a) => new(c.R, c.G, c.B, a);
    // Une image sur dix : on lance le calcul, et on lit le resultat cinq images plus tard pour ne jamais attendre la carte.
    void SampleLuminance() {
        int f = lumFrame++ % 10;
        if (f == 0) {
            ctx.OMSetRenderTargets(lumRtv); ctx.RSSetViewport(0, 0, 1, 1);
            ctx.PSSetShader(lumPs); ctx.Draw(3, 0); ctx.OMSetRenderTargets((ID3D11RenderTargetView?)null!); ctx.CopyResource(lumRead, lumTex);
        } else if (f == 5) {
            var m = ctx.Map(lumRead, 0, MapMode.Read); Luminance = Marshal.ReadByte(m.DataPointer) / 255f; ctx.Unmap(lumRead, 0);
        }
    }
    public void Dispose() { srv?.Dispose(); cb.Dispose(); crop.Dispose(); smp.Dispose(); vs.Dispose(); ps.Dispose(); lumPs.Dispose(); lumRtv.Dispose(); lumTex.Dispose(); lumRead.Dispose(); }
}
