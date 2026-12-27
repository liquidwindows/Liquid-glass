using System.Runtime.InteropServices;
using Vortice.Direct3D;
using Vortice.Direct3D11;
using Vortice.DXGI;

namespace LiquidWindows.Glass;

static class Gpu {
    public static ID3D11Device Create() {
        var dev = D3D11.D3D11CreateDevice(DriverType.Hardware, DeviceCreationFlags.BgraSupport, FeatureLevel.Level_11_0);
        // La capture Windows utilise ce peripherique depuis ses propres threads.
        using var mt = dev.QueryInterface<ID3D11Multithread>(); mt.SetMultithreadProtected(true);
        return dev;
    }
    public static Texture2DDescription Desc(int w, int h, BindFlags bind) =>
        new(Format.B8G8R8A8_UNorm, (uint)w, (uint)h, 1, 1, bind);
    public static int[] Read(ID3D11Device dev, ID3D11Texture2D tex) {
        var d = tex.Description; int w = (int)d.Width, h = (int)d.Height;
        d.BindFlags = BindFlags.None; d.Usage = ResourceUsage.Staging; d.CPUAccessFlags = CpuAccessFlags.Read; d.MiscFlags = ResourceOptionFlags.None;
        using var st = dev.CreateTexture2D(d);
        var ctx = dev.ImmediateContext; ctx.CopyResource(st, tex);
        var map = ctx.Map(st, 0, MapMode.Read); var px = new int[w * h];
        for (int y = 0; y < h; y++) Marshal.Copy(map.DataPointer + y * (int)map.RowPitch, px, y * w, w);
        ctx.Unmap(st, 0); return px;
    }
}
