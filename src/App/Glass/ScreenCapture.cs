using System.Runtime.InteropServices;
using Vortice.Direct3D11;
using Vortice.DXGI;
using Windows.Graphics.Capture;
using Windows.Graphics.DirectX;
using Windows.Graphics.DirectX.Direct3D11;
using WinRT;

namespace LiquidWindows.Glass;

/// Copie en direct une bande de l'ecran principal, sans quitter la carte graphique.
sealed unsafe class ScreenCapture : IDisposable {
    readonly ID3D11Device dev; readonly IDirect3DDevice rtDev;
    GraphicsCaptureItem? item; Direct3D11CaptureFramePool? pool; GraphicsCaptureSession? session;
    ID3D11Texture2D? strip; Rectangle area; bool fresh; volatile bool closed;
    public long Frames;
    /// Partie utile de la bande, relative a celle-ci.
    public Rectangle Region;
    public event Action<string>? Lost;

    public ScreenCapture(ID3D11Device d) {
        dev = d;
        using var dxgi = d.QueryInterface<IDXGIDevice>();
        Marshal.ThrowExceptionForHR(Native.CreateDirect3D11DeviceFromDXGIDevice(dxgi.NativePointer, out var insp));
        rtDev = MarshalInterface<IDirect3DDevice>.FromAbi(insp); Marshal.Release(insp);
    }
    internal static GraphicsCaptureItem PrimaryMonitor() {
        const string cls = "Windows.Graphics.Capture.GraphicsCaptureItem";
        Marshal.ThrowExceptionForHR(Native.WindowsCreateString(cls, cls.Length, out var hs));
        try {
            Marshal.ThrowExceptionForHR(Native.RoGetActivationFactory(hs, new Guid("3628E81B-3CAC-4C60-B7F4-23CE0E0C3356"), out var f));
            var iid = new Guid("79C3F95B-31F7-4EC2-A464-632EF5D30760"); nint res;
            var create = (delegate* unmanaged[Stdcall]<nint, nint, Guid*, nint*, int>)(*(nint**)f)[4]; // CreateForMonitor
            int hr = create(f, Native.MonitorFromPoint(default, 1), &iid, &res);
            Marshal.Release(f); Marshal.ThrowExceptionForHR(hr);
            var it = GraphicsCaptureItem.FromAbi(res); Marshal.Release(res); return it;
        } finally { Native.WindowsDeleteString(hs); }
    }
    public bool Start(Rectangle stripArea) {
        Stop();
        try {
            area = stripArea; closed = false; fresh = false;
            strip = dev.CreateTexture2D(Gpu.Desc(area.Width, area.Height, BindFlags.ShaderResource));
            Open(); return true;
        } catch (Exception e) { Fail(e.Message); return false; }
    }
    void Open() {
            closed = false; item = PrimaryMonitor(); item.Closed += (_, _) => closed = true;
            pool = Direct3D11CaptureFramePool.CreateFreeThreaded(rtDev, DirectXPixelFormat.B8G8R8A8UIntNormalized, 2, item.Size);
            session = pool.CreateCaptureSession(item);
            session.IsCursorCaptureEnabled = false; session.IsBorderRequired = false;
            if (slow) Pace(); session.StartCapture();
    }
    /// Moins d'images par seconde quand seul le lecteur est affiche. Sans effet sur les Windows qui ne le permettent pas.
    public int SlowMs { get => slowMs; set { if (slowMs == value) return; slowMs = value; Pace(); } } int slowMs = 60;
    public bool Slow { set { if (slow == value) return; slow = value; Pace(); } } bool slow;
    void Pace() { try { if (session is not null) session.MinUpdateInterval = TimeSpan.FromMilliseconds(slow ? SlowMs : 1); } catch (Exception) { } }
    public bool Running => session is not null || Held;
    /// Garde la derniere image et arrete de filmer. `Resume` reprend sans perdre l'image gardee ; `Waiting` : la nouvelle n'est pas encore la.
    public bool Held { get; private set; } public bool Waiting { get; private set; } public bool Whole;
    public void Hold() { session?.Dispose(); pool?.Dispose(); session = null; pool = null; item = null; Held = true; Waiting = false; }
    public void Resume() { Held = false; Waiting = true; try { Open(); } catch (Exception e) { Fail(e.Message); } }
    public void Fail(string why) { Stop(); Lost?.Invoke(why); }
    /// Vrai des qu'une image recue depuis Start est disponible (la derniere reste valable si l'ecran est immobile).
    public bool TryGetLatest(out ID3D11Texture2D? tex) {
        tex = null; if (Held) { tex = strip; return fresh; } if (pool is null) return false;
        try {
            if (closed) throw new InvalidOperationException("ecran deconnecte");
            Direct3D11CaptureFrame? last = null;
            while (pool.TryGetNextFrame() is { } f) { last?.Dispose(); last = f; Frames++; }
            if (last is not null) using (last) {
                using var t = Texture(last.Surface);
                var r = Rectangle.Intersect(Region, new(0, 0, area.Width, area.Height)); if (r.IsEmpty || Whole) r = new(0, 0, area.Width, area.Height);
                dev.ImmediateContext.CopySubresourceRegion(strip!, 0, (uint)r.X, (uint)r.Y, 0, t, 0,
                    new Vortice.Mathematics.Box(area.Left + r.Left, area.Top + r.Top, 0, area.Left + r.Right, area.Top + r.Bottom, 1));
                fresh = true; Waiting = false;
            }
        } catch (Exception e) { Fail(e.Message); return false; }
        tex = strip; return fresh;
    }
    static ID3D11Texture2D Texture(IDirect3DSurface s) {
        nint p = MarshalInterface<IDirect3DSurface>.FromManaged(s);
        try {
            Marshal.ThrowExceptionForHR(Marshal.QueryInterface(p, new Guid("A9B3D012-3DF2-4EE3-B8D1-8695F457D3C1"), out var acc));
            var iid = typeof(ID3D11Texture2D).GUID; nint tex;
            int hr = ((delegate* unmanaged[Stdcall]<nint, Guid*, nint*, int>)(*(nint**)acc)[3])(acc, &iid, &tex);
            Marshal.Release(acc); Marshal.ThrowExceptionForHR(hr);
            return new ID3D11Texture2D(tex);
        } finally { Marshal.Release(p); }
    }
    public void Stop() {
        session?.Dispose(); pool?.Dispose(); strip?.Dispose();
        session = null; pool = null; strip = null; item = null; fresh = Held = Waiting = false;
    }
    public void Dispose() => Stop();
}
