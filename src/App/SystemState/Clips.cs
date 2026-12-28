using System.Runtime.InteropServices;

namespace LiquidWindows.SystemState;

/// Derniers textes copies, seulement si l'utilisateur l'active. Gardes en memoire : rien n'est ecrit sur le disque ni envoye.
sealed unsafe class Clips(Func<nint> window) {
    [DllImport("user32")] static extern bool AddClipboardFormatListener(nint h);
    [DllImport("user32")] static extern bool RemoveClipboardFormatListener(nint h);
    [DllImport("user32")] static extern bool OpenClipboard(nint h);
    [DllImport("user32")] static extern bool CloseClipboard();
    [DllImport("user32")] static extern bool EmptyClipboard();
    [DllImport("user32")] static extern nint GetClipboardData(uint f);
    [DllImport("user32")] static extern nint SetClipboardData(uint f, nint h);
    [DllImport("user32")] static extern bool IsClipboardFormatAvailable(uint f);
    [DllImport("user32", CharSet = CharSet.Unicode)] static extern uint RegisterClipboardFormatW(string s);
    [DllImport("kernel32")] static extern nint GlobalAlloc(uint f, nuint n);
    [DllImport("kernel32")] static extern void* GlobalLock(nint h);
    [DllImport("kernel32")] static extern bool GlobalUnlock(nint h);
    [DllImport("kernel32")] static extern nuint GlobalSize(nint h);
    const int Max = 15, MaxChars = 20000;
    // Les gestionnaires de mots de passe posent ces marques : on ne lit alors rien.
    static readonly uint hidden = RegisterClipboardFormatW("ExcludeClipboardContentFromMonitorProcessing"), ignore = RegisterClipboardFormatW("Clipboard Viewer Ignore"), history = RegisterClipboardFormatW("CanIncludeInClipboardHistory");
    readonly List<string> items = new(); public IReadOnlyList<string> Items => items; nint on;
    public void Watch(bool want) { nint h = window(); if (on != 0 && (!want || on != h)) { RemoveClipboardFormatListener(on); on = 0; } if (want && on == 0 && AddClipboardFormatListener(h)) on = h; if (!want) items.Clear(); }
    public void Changed() { if (on != 0 && Read() is { } t) Add(t); }
    public void Add(string t) { if (string.IsNullOrWhiteSpace(t) || t.Length > MaxChars) return; items.Remove(t); items.Insert(0, t); if (items.Count > Max) items.RemoveAt(Max); }
    public void Clear() => items.Clear();
    string? Read() {
        if (IsClipboardFormatAvailable(hidden) || IsClipboardFormatAvailable(ignore) || !IsClipboardFormatAvailable(13) || !Open()) return null;
        try {
            if (IsClipboardFormatAvailable(history) && GetClipboardData(history) is var f and not 0 && GlobalLock(f) is var q && q is not null) { bool no = *(int*)q == 0; GlobalUnlock(f); if (no) return null; }
            nint h = GetClipboardData(13); if (h == 0) return null; var p = (char*)GlobalLock(h); if (p is null) return null;
            try { int n = (int)Math.Min(GlobalSize(h) / 2, MaxChars + 1), k = 0; while (k < n && p[k] != 0) k++; return new(p, 0, k); } finally { GlobalUnlock(h); }
        } finally { CloseClipboard(); }
    }
    bool Open() { for (int i = 0; i < 5; i++) { if (OpenClipboard(window())) return true; Thread.Sleep(5); } return false; }
    public bool Put(string t) {
        if (!Open()) return false;
        try { EmptyClipboard(); nint h = GlobalAlloc(2, (nuint)(t.Length + 1) * 2); var p = (char*)GlobalLock(h); if (p is null) return false; t.CopyTo(new Span<char>(p, t.Length)); p[t.Length] = '\0'; GlobalUnlock(h); return SetClipboardData(13, h) != 0; } finally { CloseClipboard(); }
    }
}
