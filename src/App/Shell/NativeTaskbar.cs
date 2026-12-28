namespace LiquidWindows.Shell;

/// Masque la barre de Windows par un simple appel d'affichage : aucun fichier ni reglage n'est touche.
sealed class NativeTaskbar : IDisposable {
    static nint Tray => Shell.Tray.Native_();
    public static bool IsVisible => Tray is var h && h != 0 && Native.IsWindowVisible(h);
    public static readonly uint TaskbarCreated = Native.RegisterWindowMessageW("TaskbarCreated");
    readonly Native.WinEventProc onShow; nint hook; DateTime peekUntil; bool hidden;
    /// Vrai pendant que l'utilisateur consulte la barre d'origine.
    public bool Peeking => DateTime.UtcNow < peekUntil;

    public NativeTaskbar() => onShow = (_, _, h, obj, _, _, _) => { if (obj == 0 && h == Tray) Enforce(); };
    /// Sans regarder si elle est visible : un ordre de masquage peut etre encore en attente, et celui-ci doit passer apres.
    public static void RestoreNow() { if (Tray is var h && h != 0) Native.ShowWindowAsync(h, 8); }
    public void Hide() { hidden = true; Rehook(); Enforce(); }
    public void Restore() { hidden = false; Unhook(); RestoreNow(); }
    public void ShowFor(TimeSpan t) { peekUntil = DateTime.UtcNow + t; RestoreNow(); }
    /// A appeler chaque seconde, et a chaque reapparition de la barre.
    public void Enforce() { if (hidden && !Peeking && IsVisible) Native.ShowWindowAsync(Tray, 0); }
    /// L'Explorateur a redemarre : sa barre est une nouvelle fenetre.
    public void OnExplorerRestart() { if (hidden) { Rehook(); Enforce(); } }
    void Rehook() {
        Unhook(); Native.GetWindowThreadProcessId(Tray, out var pid);
        if (pid != 0) hook = Native.SetWinEventHook(0x8002, 0x8002, 0, onShow, pid, 0, 0); // EVENT_OBJECT_SHOW
    }
    void Unhook() { if (hook != 0) Native.UnhookWinEvent(hook); hook = 0; }
    public void Dispose() => Restore();
}
