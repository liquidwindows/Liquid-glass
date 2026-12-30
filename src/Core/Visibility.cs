namespace LiquidWindows.Core;

public readonly record struct VisibilityInput(bool EdgeTouched, bool PointerInside, bool PanelOpen, bool Fullscreen, bool Always = false);

public sealed class Visibility {
    public static readonly TimeSpan Delay = TimeSpan.FromSeconds(0.5);
    bool visible; TimeSpan kept;
    public bool Update(VisibilityInput i, TimeSpan now) {
        if (i.Fullscreen) return visible = false;
        if (i.EdgeTouched || i.Always) visible = true;
        if (i.EdgeTouched || i.PointerInside || i.PanelOpen || i.Always) kept = now;
        else if (now - kept >= Delay) visible = false;
        return visible;
    }
}
