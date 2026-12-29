using System.Runtime.InteropServices;

namespace LiquidWindows.Shell;

/// Fichiers recents d'une appli, tels que Windows les garde pour sa propre barre. Rien n'est copie ni enregistre.
static class Recents {
    const int Max = 6; static readonly Guid Item = new("43826d1e-e718-42ee-bc55-a1e261c37bfe"), Array = new("92CA9DCD-5622-4bba-A805-5E9F541BD8C9");
    /// `then` est appele depuis un autre thread. L'existence des fichiers n'est pas verifiee : un dossier reseau absent bloquerait.
    public static void Read(string appId, Action<IReadOnlyList<(string Name, string Path)>> then) {
        var t = new Thread(() => {
            var list = new List<(string, string)>(); object? o = null, a = null;
            try {
                o = Activator.CreateInstance(Type.GetTypeFromCLSID(new("86bec222-30f2-47e0-9f25-60d11cd75c28"))!); var docs = (IDocs)o!; docs.SetAppID(appId);
                if (docs.GetList(0, Max, Array, out a) == 0 && a is IArray all) { all.GetCount(out uint n); for (uint i = 0; i < n && i < Max; i++) if (all.GetAt(i, Item, out var x) == 0 && x is IItem it) { try { if (it.GetName(0x80058000, out var path) == 0 && it.GetName(0, out var name) == 0) list.Add((name, path)); } finally { Marshal.ReleaseComObject(x); } } }
            } catch (Exception e) { Console.Error.WriteLine($"fichiers recents : 0x{e.HResult:X8}"); } finally { if (a is not null) Marshal.ReleaseComObject(a); if (o is not null) Marshal.ReleaseComObject(o); }
            then(list);
        }) { IsBackground = true }; t.SetApartmentState(ApartmentState.STA); t.Start();
    }
    [ComImport, Guid("3c594f9f-9f30-47a1-979a-c9e83d3d0a06"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] interface IDocs { void SetAppID([MarshalAs(UnmanagedType.LPWStr)] string id); [PreserveSig] int GetList(int type, uint max, in Guid iid, [MarshalAs(UnmanagedType.IUnknown)] out object o); }
    [ComImport, Guid("92CA9DCD-5622-4bba-A805-5E9F541BD8C9"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] interface IArray { void GetCount(out uint n); [PreserveSig] int GetAt(uint i, in Guid iid, [MarshalAs(UnmanagedType.IUnknown)] out object o); }
    [ComImport, Guid("43826d1e-e718-42ee-bc55-a1e261c37bfe"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] interface IItem { void A(); void B(); [PreserveSig] int GetName(uint kind, [MarshalAs(UnmanagedType.LPWStr)] out string s); }
}
