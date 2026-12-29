using System.ComponentModel;
using LiquidWindows.Glass;
using Vortice.Direct3D11;
using Vortice.DirectComposition;
using Vortice.DXGI;

namespace LiquidWindows.Cine;

/// Fenetre ordinaire, opaque, qui couvre tout l'ecran. `hidden` : jamais montree, pour les essais.
sealed class CinemaWindow : IDisposable {
    const string Class = "LiquidWindowsCinema"; static readonly object gate = new(); static readonly System.Collections.Concurrent.ConcurrentDictionary<nint, CinemaWindow> all = new(); static bool registered;
    static readonly Native.WndProc proc = (h, m, w, l) => all.TryGetValue(h, out var win) && win.Message?.Invoke(m, w, l) is { } r ? r : Native.DefWindowProcW(h, m, w, l);
    public readonly nint Handle; public readonly Rectangle Bounds; public Func<uint, nint, nint, nint?>? Message; readonly bool hidden; readonly nint ready;
    readonly IDXGISwapChain1 chain; readonly IDCompositionDevice comp; readonly IDCompositionTarget target; readonly IDCompositionVisual visual; readonly IDCompositionEffectGroup effect; float opacity = -1;
    public ID3D11Texture2D Buffer { get; }
    /// `top` : reste devant tout, meme si Windows refuse de lui donner la main (ecran de veille).
    readonly bool top;
    public CinemaWindow(ID3D11Device dev, Rectangle bounds, bool hidden, bool top = false) {
        Bounds = bounds; this.hidden = hidden; this.top = top;
        lock (gate) if (!registered) { var c = new Native.WNDCLASS { proc = proc, name = Class }; if (Native.RegisterClassW(ref c) == 0) throw new Win32Exception(); registered = true; }
        Handle = Native.CreateWindowExW(0x200000 | (hidden ? 0x80u : 0x40000u) | (top && !hidden ? 8u : 0), Class, "Liquid Windows", 0x80000000, bounds.X, bounds.Y, bounds.Width, bounds.Height, 0, 0, 0, 0); if (Handle == 0) throw new Win32Exception(); all[Handle] = this;
        using var dxgi = dev.QueryInterface<IDXGIDevice>(); using var adapter = dxgi.GetAdapter(); using var factory = adapter.GetParent<IDXGIFactory2>();
        chain = factory.CreateSwapChainForComposition(dev, new SwapChainDescription1 { Width = (uint)bounds.Width, Height = (uint)bounds.Height, Format = Format.B8G8R8A8_UNorm, BufferCount = 2, BufferUsage = Usage.RenderTargetOutput, SampleDescription = new(1, 0), SwapEffect = SwapEffect.FlipSequential, Scaling = Scaling.Stretch, AlphaMode = AlphaMode.Ignore, Flags = SwapChainFlags.FrameLatencyWaitableObject });
        using (var c2 = chain.QueryInterface<IDXGISwapChain2>()) { c2.MaximumFrameLatency = 1; ready = c2.FrameLatencyWaitableObject; }
        Buffer = chain.GetBuffer<ID3D11Texture2D>(0); comp = DComp.DCompositionCreateDevice<IDCompositionDevice>(dxgi); comp.CreateTargetForHwnd(Handle, true, out target).CheckError();
        visual = comp.CreateVisual(); visual.SetContent(chain); effect = comp.CreateEffectGroup(); visual.SetEffect(effect); target.SetRoot(visual); Fade(0);
    }
    public void Fade(float v) { if (v == opacity) return; opacity = v; effect.SetOpacity(v); comp.Commit(); }
    public bool WaitFrame() { if (hidden) { Thread.Sleep(15); return true; } return Native.WaitForSingleObject(ready, 100) == 0; }
    public void Show() { if (hidden) return; Native.ShowWindow(Handle, 5); Native.SetForegroundWindow(Handle); }
    /// Windows refuse souvent le clavier a une fenetre ouverte sans geste de l'utilisateur : la touche du reveil partirait alors dans l'appli de derriere.
    public void Take() {
        if (hidden || Native.GetForegroundWindow() is var f && f == Handle) return; if (Native.SetForegroundWindow(Handle) && Native.GetForegroundWindow() == Handle || f == 0 || Native.IsHungAppWindow(f)) return;
        uint mine = Native.GetCurrentThreadId(), theirs = Native.GetWindowThreadProcessId(f, out _); if (theirs == 0 || theirs == mine || !Native.AttachThreadInput(mine, theirs, true)) return;
        try { Native.SetForegroundWindow(Handle); } finally { Native.AttachThreadInput(mine, theirs, false); }
    }
    public bool Front => hidden || top || Native.GetForegroundWindow() == Handle;
    public void Present() { if (hidden) return; var r = chain.Present(1, PresentFlags.DoNotWait); if (r.Code != unchecked((int)0x887A000A)) r.CheckError(); }
    public void Dispose() { visual.Dispose(); effect.Dispose(); target.Dispose(); comp.Dispose(); Buffer.Dispose(); chain.Dispose(); Native.CloseHandle(ready); all.TryRemove(Handle, out _); Native.DestroyWindow(Handle); }
}
