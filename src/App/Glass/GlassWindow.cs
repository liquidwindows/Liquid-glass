using System.ComponentModel;
using Vortice.Direct3D11;
using Vortice.DirectComposition;
using Vortice.DXGI;

namespace LiquidWindows.Glass;

/// Fenetre transparente toujours au-dessus, sans focus, exclue de la capture.
sealed class GlassWindow : IDisposable {
    const string Class = "LiquidWindowsGlass";
    const int ExStyle = -20, Transparent = 0x20;
    public readonly Rectangle Bounds; public readonly nint Handle;
    /// Message recu : renvoyer une valeur pour le traiter, null pour laisser Windows faire.
    public Func<uint, nint, nint, nint?>? Message;
    static readonly Dictionary<nint, GlassWindow> all = new();
    static readonly Native.WndProc proc = (h, m, w, l) =>
        all.TryGetValue(h, out var win) && win.Message?.Invoke(m, w, l) is { } r ? r : Native.DefWindowProcW(h, m, w, l);
    static bool registered;
    readonly IDXGISwapChain1 chain; readonly IDCompositionDevice comp; readonly IDCompositionTarget target; readonly IDCompositionVisual visual;
    public ID3D11Texture2D Buffer { get; } public ID3D11RenderTargetView Target { get; }
    public bool Visible { get; private set; } public bool ClickThrough { get; private set; } = true;
    Rectangle clip; readonly nint frameReady;
    /// Attend que Windows soit pret pour une nouvelle image, 100 ms au plus (ecran eteint, session verrouillee...).
    public bool WaitFrame() => Native.WaitForSingleObject(frameReady, 100) == 0;

    public GlassWindow(ID3D11Device dev, Rectangle bounds) {
        Bounds = bounds;
        if (!registered) {
            var c = new Native.WNDCLASS { proc = proc, name = Class };
            if (Native.RegisterClassW(ref c) == 0) throw new Win32Exception(); registered = true;
        }
        // TOPMOST | TRANSPARENT | TOOLWINDOW | LAYERED | NOREDIRECTIONBITMAP | NOACTIVATE
        Handle = Native.CreateWindowExW(0x8 | Transparent | 0x80 | 0x80000 | 0x200000 | 0x8000000, Class, "Liquid Windows",
            0x80000000, bounds.X, bounds.Y, bounds.Width, bounds.Height, 0, 0, 0, 0);
        if (Handle == 0) throw new Win32Exception();
        all[Handle] = this;
        Native.SetLayeredWindowAttributes(Handle, 0, 255, 2);
        if (Environment.GetEnvironmentVariable("GLASS_NO_EXCLUDE") is null && !Native.SetWindowDisplayAffinity(Handle, 0x11)) throw new Win32Exception();
        using var dxgi = dev.QueryInterface<IDXGIDevice>();
        using var adapter = dxgi.GetAdapter(); using var factory = adapter.GetParent<IDXGIFactory2>();
        chain = factory.CreateSwapChainForComposition(dev, new SwapChainDescription1 {
            Width = (uint)bounds.Width, Height = (uint)bounds.Height, Format = Format.B8G8R8A8_UNorm, BufferCount = 2,
            BufferUsage = Usage.RenderTargetOutput, SampleDescription = new(1, 0), SwapEffect = SwapEffect.FlipSequential,
            Scaling = Scaling.Stretch, AlphaMode = AlphaMode.Premultiplied, Flags = SwapChainFlags.FrameLatencyWaitableObject });
        using (var c2 = chain.QueryInterface<IDXGISwapChain2>()) { c2.MaximumFrameLatency = 1; frameReady = c2.FrameLatencyWaitableObject; }
        Buffer = chain.GetBuffer<ID3D11Texture2D>(0); Target = dev.CreateRenderTargetView(Buffer);
        comp = DComp.DCompositionCreateDevice<IDCompositionDevice>(dxgi);
        comp.CreateTargetForHwnd(Handle, true, out target).CheckError();
        visual = comp.CreateVisual(); visual.SetContent(chain); target.SetRoot(visual); comp.Commit();
    }
    /// Cachee des captures, la notre comprise ; sinon, visible dans les enregistrements et les partages d'ecran.
    public bool Excluded { get; private set; } = true;
    public void Exclude(bool on) { if (on == Excluded || Environment.GetEnvironmentVariable("GLASS_NO_EXCLUDE") is not null) return; if (Native.SetWindowDisplayAffinity(Handle, on ? 0x11u : 0)) Excluded = on; }
    /// Limite la zone que Windows recompose, pour ne pas payer toute la fenetre quand seule la barre est visible.
    public void SetClip(Rectangle r) {
        if (r == clip) return; clip = r;
        visual.SetClip(new Vortice.RawRectF(r.Left, r.Top, r.Right, r.Bottom)); comp.Commit();
    }
    public void SetClickThrough(bool on) {
        if (on == ClickThrough) return; ClickThrough = on;
        nint s = Native.GetWindowLongPtrW(Handle, ExStyle);
        Native.SetWindowLongPtrW(Handle, ExStyle, on ? s | Transparent : s & ~(nint)Transparent);
    }
    public void Show() { Visible = true; Native.ShowWindow(Handle, 8); Native.SetWindowPos(Handle, -1, 0, 0, 0, 0, 0x13); }
    public void Raise() { if (Visible) Native.SetWindowPos(Handle, -1, 0, 0, 0, 0, 0x13); }
    public void Hide() { Visible = false; SetClickThrough(true); Native.ShowWindow(Handle, 0); }
    public void Present() { var r = chain.Present(1, PresentFlags.DoNotWait); if (r.Code != unchecked((int)0x887A000A)) r.CheckError(); } // WAS_STILL_DRAWING : image sautee
    public void Dispose() { visual.Dispose(); target.Dispose(); comp.Dispose(); Target.Dispose(); Buffer.Dispose(); chain.Dispose(); Native.CloseHandle(frameReady); all.Remove(Handle); Native.DestroyWindow(Handle); }
}
