using System.Runtime.InteropServices;
using IDataObject = System.Runtime.InteropServices.ComTypes.IDataObject;

namespace LiquidWindows.Tools;

/// Fichiers deposes sur la barre, et fichiers glisses hors d'elle. Toujours une copie : rien n'est deplace ni supprime.
static class DragFiles {
    [ComImport, Guid("00000122-0000-0000-C000-000000000046"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IDropTarget {
        [PreserveSig] int DragEnter(IDataObject data, uint keys, long at, ref uint effect); [PreserveSig] int DragOver(uint keys, long at, ref uint effect); [PreserveSig] int DragLeave(); [PreserveSig] int Drop(IDataObject data, uint keys, long at, ref uint effect);
    }
    [ComImport, Guid("00000121-0000-0000-C000-000000000046"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IDropSource { [PreserveSig] int QueryContinueDrag(int escape, uint keys); [PreserveSig] int GiveFeedback(uint effect); }
    [DllImport("ole32")] static extern int OleInitialize(nint r);
    [DllImport("ole32")] static extern int RegisterDragDrop(nint h, IDropTarget t);
    [DllImport("ole32")] static extern int RevokeDragDrop(nint h);
    [DllImport("ole32")] static extern int DoDragDrop(IDataObject data, IDropSource src, uint allowed, out uint effect);
    const uint Copy = 1;

    /// `over` : un fichier passe au-dessus (vrai) ou s'en va ; `dropped` : chemins deposes.
    sealed class Target(Action<bool> over, Action<string[]> dropped) : IDropTarget {
        bool files;
        static string[] Paths(IDataObject d) { try { return new DataObject(d).GetData(DataFormats.FileDrop) as string[] ?? []; } catch (Exception e) when (e is COMException or InvalidOperationException) { return []; } }
        public int DragEnter(IDataObject d, uint k, long at, ref uint e) { files = Paths(d).Length > 0; e = files ? e & Copy : 0; if (files) over(true); return 0; }
        public int DragOver(uint k, long at, ref uint e) { e = files ? e & Copy : 0; return 0; }
        public int DragLeave() { if (files) over(false); files = false; return 0; }
        public int Drop(IDataObject d, uint k, long at, ref uint e) { var p = Paths(d); e = p.Length > 0 ? e & Copy : 0; files = false; over(false); if (e != 0) dropped(p); return 0; }
    }
    sealed class Source : IDropSource {
        public int QueryContinueDrag(int esc, uint keys) => esc != 0 ? 0x40101 : (keys & 1) == 0 ? 0x40100 : 0; public int GiveFeedback(uint e) => 0x40102;
    }
    static readonly Dictionary<nint, IDropTarget> targets = new();
    public static void Accept(nint window, Action<bool> over, Action<string[]> dropped) {
        OleInitialize(0); if (targets.Remove(window)) RevokeDragDrop(window); var t = new Target(over, dropped); if (RegisterDragDrop(window, t) == 0) targets[window] = t;
    }
    public static void Refuse(nint window) { if (targets.Remove(window)) RevokeDragDrop(window); }
    /// Vrai si le fichier a ete pose quelque part. Bloque jusqu'au lacher : la boucle de dessin continue par une minuterie.
    public static bool Out(params string[] files) { OleInitialize(0); var d = new DataObject(DataFormats.FileDrop, files); return DoDragDrop(d, new Source(), Copy, out uint e) == 0x40100 && e != 0; }
}
