using System.Runtime.InteropServices;

namespace LiquidWindows.Shell;

/// Noms, identites et icones fournis par l'Explorateur.
static unsafe class ShellItems {
    [StructLayout(LayoutKind.Sequential)] struct Key(Guid g, uint id) { public Guid G = g; public uint Id = id; }
    [StructLayout(LayoutKind.Explicit, Size = 24)] struct Variant { [FieldOffset(0)] public ushort Type; [FieldOffset(8)] public nint Ptr; }
    [ComImport, Guid("886d8eeb-8cf2-4446-8d02-cdba1dbdcf99"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IPropertyStore { void GetCount(out uint n); void GetAt(uint i, out Key k); [PreserveSig] int GetValue(in Key k, out Variant v); }
    [ComImport, Guid("43826d1e-e718-42ee-bc55-a1e261c37bfe"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IShellItem { void BindToHandler(); void GetParent(); [PreserveSig] int GetDisplayName(uint kind, out nint name); }
    [ComImport, Guid("bcc18b79-ba16-442f-80c4-8a59c30c463b"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IImageFactory { [PreserveSig] int GetImage(Size s, uint flags, out nint bmp); }
    [DllImport("shell32")] static extern int SHGetPropertyStoreForWindow(nint h, in Guid iid, [MarshalAs(UnmanagedType.Interface)] out IPropertyStore? ps);
    [DllImport("shell32", CharSet = CharSet.Unicode)] static extern int SHGetPropertyStoreFromParsingName(string p, nint ctx, uint f, in Guid iid, [MarshalAs(UnmanagedType.Interface)] out IPropertyStore? ps);
    [DllImport("shell32", CharSet = CharSet.Unicode)] static extern int SHCreateItemFromParsingName(string p, nint ctx, in Guid iid, [MarshalAs(UnmanagedType.IUnknown)] out object? o);
    [DllImport("ole32")] static extern int PropVariantClear(ref Variant v);
    static readonly Key AppId = new(new("9F4C2855-9F79-4B39-A8D0-E1D42DE1D5F3"), 5), Target = new(new("B9B4B3FC-2B51-4A42-B5D8-324146AFCF25"), 2);

    static string? Read(IPropertyStore? ps, in Key k) {
        if (ps is null) return null;
        try { if (ps.GetValue(k, out var v) != 0) return null; var s = v.Type == 31 ? Marshal.PtrToStringUni(v.Ptr) : null; PropVariantClear(ref v); return string.IsNullOrWhiteSpace(s) ? null : s; }
        finally { Marshal.ReleaseComObject(ps); }
    }
    public static string? WindowAppId(nint h) => SHGetPropertyStoreForWindow(h, typeof(IPropertyStore).GUID, out var ps) == 0 ? Read(ps, AppId) : null;
    public static (string? AppId, string? Target) Shortcut(string lnk) {
        IPropertyStore? Open() => SHGetPropertyStoreFromParsingName(lnk, 0, 0, typeof(IPropertyStore).GUID, out var ps) == 0 ? ps : null;
        return (Read(Open(), AppId), Read(Open(), Target));
    }
    public static string? DisplayName(string parsing) {
        if (SHCreateItemFromParsingName(parsing, 0, typeof(IShellItem).GUID, out var o) != 0 || o is null) return null;
        try { if (((IShellItem)o).GetDisplayName(0, out var p) != 0) return null; var s = Marshal.PtrToStringUni(p); Marshal.FreeCoTaskMem(p); return s; }
        finally { Marshal.ReleaseComObject(o); }
    }
    /// Icone carree en BGRA premultiplie, ou null.
    public static byte[]? Icon(string parsing, int size) => Raw(parsing) is { } d ? Core.IconPixels.Prepare(d, Px, size) : null;
    public const int Px = 256;
    /// L'image de Windows, telle quelle, en `Px` par `Px`.
    public static byte[]? Raw(string parsing) {
        const int px = Px;
        if (SHCreateItemFromParsingName(parsing, 0, typeof(IImageFactory).GUID, out var o) != 0 || o is null) return null;
        nint h = 0;
        try {
            if (((IImageFactory)o).GetImage(new(px, px), 0x4, out h) != 0) return null; // ICONONLY
            var bi = new BITMAPINFO { Size = 40, W = px, H = -px, Planes = 1, Bits = 32 }; var data = new byte[px * px * 4];
            nint dc = GetDC(0); int got; fixed (byte* d = data) got = GetDIBits(dc, h, 0, (uint)px, d, ref bi, 0); ReleaseDC(0, dc);
            return got == px && data.Any(b => b != 0) ? data : null;
        } finally { if (h != 0) Native.DeleteObject(h); Marshal.ReleaseComObject(o); }
    }
    [StructLayout(LayoutKind.Sequential)] struct BITMAPINFO { public uint Size; public int W, H; public ushort Planes, Bits; public uint Comp, Img; public int X, Y; public uint Used, Imp; public uint Color; }
    [DllImport("gdi32")] static extern int GetDIBits(nint dc, nint bmp, uint start, uint n, byte* bits, ref BITMAPINFO bi, uint use);
    [DllImport("user32")] static extern nint GetDC(nint h);
    [DllImport("user32")] static extern int ReleaseDC(nint h, nint dc);
}
