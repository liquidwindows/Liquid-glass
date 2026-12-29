using Windows.Graphics.Imaging;
using Windows.Media.Control;
using Session = Windows.Media.Control.GlobalSystemMediaTransportControlsSession;

namespace LiquidWindows.SystemState;

sealed record Track(string Title, string Artist, bool Playing, bool CanPrev, bool CanNext, byte[]? Cover, int CoverId, double Position = 0, double Duration = 0, bool CanSeek = false, long ReadAt = 0, string App = "", bool Shuffle = false, int Repeat = 0, bool CanShuffle = false, bool CanRepeat = false, string Album = "", byte[]? Big = null, int BigPx = 0, bool Video = false) {
    public bool Web { get; } = Core.Players.IsWeb(App);
    public double Now => Core.Timeline.At(Position, (Environment.TickCount64 - ReadAt) / 1000.0, Playing, Duration);
    public const int CoverPx = 256; }

/// Lit le morceau en cours par les commandes multimedia de Windows : ni compte ni mot de passe. `Slow` : barre cachee, on regarde rarement.
sealed class MediaWatcher : IDisposable {
    readonly AutoResetEvent wake = new(false); readonly string app; volatile bool active, stop; volatile string? command; string coverKey = ""; byte[]? cover, big; int coverId, tries, bigPx;
    public volatile Track? Now; volatile bool slow; string? current;
    /// Tous les lecteurs, ou seulement le prefere. `Chosen` : celui que l'utilisateur impose.
    public volatile bool All; public volatile string? Chosen; public volatile IReadOnlyList<(string Id, bool Playing)> Sources = []; readonly bool real;
    public bool Slow { set { if (slow == value) return; slow = value; if (!value && active) wake.Set(); } }
    public bool Real => real; public void Choose(string? id) { Chosen = id; wake.Set(); }
    public void Pause() { if (Now is { } t) Now = t with { Playing = false, Position = t.Now, ReadAt = Environment.TickCount64 }; Send("pause"); }
    public void Shuffle(bool on) { if (Now is { } t) Now = t with { Shuffle = on }; Send(on ? "shuffle:1" : "shuffle:0"); }
    /// 0 : non ; 1 : ce morceau ; 2 : toute la liste.
    public void SetRepeat(int r) { if (Now is { } t) Now = t with { Repeat = r }; Send("repeat:" + r); }
    public MediaWatcher(string appName = "spotify") { app = appName; real = appName == "spotify"; new Thread(Loop) { IsBackground = true, Name = "media" }.Start(); }
    public bool Active { set { if (active == value) return; active = value; if (value) wake.Set(); } }
    public void Toggle() { if (Now is { } t) Now = t with { Playing = !t.Playing, Position = t.Now, ReadAt = Environment.TickCount64 }; Send("toggle"); }
    sealed record Jump(string Song, double To, long Tick, DateTimeOffset At); volatile Jump? jump; DateTimeOffset told;
    /// Apres un saut, le lecteur annonce encore l'ancienne position un moment : on garde la nouvelle jusqu'a sa prochaine annonce, 8 s au plus.
    Track? Settle(Track? t) {
        if (t is null || jump is not { } j) return t; long since = Environment.TickCount64 - j.Tick; if (since > 8000 || told > j.At || t.Title + "\n" + t.Artist != j.Song) { jump = null; return t; }
        return t with { Position = Math.Min(t.Duration, j.To + (t.Playing ? since / 1000.0 : 0)) };
    }
    public void Seek(double s) { if (Now is { } t) jump = new(t.Title + "\n" + t.Artist, s, Environment.TickCount64, DateTimeOffset.Now); if (Now is { } t2) Now = t2 with { Position = s, ReadAt = Environment.TickCount64 }; Send("seek:" + (long)(s * 1e7)); }
    public void Next() => Send("next"); public void Previous() => Send("prev");
    void Send(string c) { command = c; wake.Set(); }
    static T Wait<T>(Windows.Foundation.IAsyncOperation<T> op) { var t = op.AsTask(); if (!t.Wait(3000)) { op.Cancel(); throw new TimeoutException("commandes multimedia"); } return t.Result; }
    void Loop() {
        GlobalSystemMediaTransportControlsSessionManager? m = null;
        while (!stop) {
            wake.WaitOne(active ? slow ? 2500 : 700 : -1); if (stop) return;
            try {
                m ??= Wait(GlobalSystemMediaTransportControlsSessionManager.RequestAsync());
                var found = m.GetSessions().Where(x => All || x.SourceAppUserModelId.Contains(app, StringComparison.OrdinalIgnoreCase)).ToList(); var list = found.Select(x => (Id: x.SourceAppUserModelId, Playing: x.GetPlaybackInfo().PlaybackStatus == GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing)).ToList(); Sources = list;
                int pick = Core.Players.Pick(list, app, Chosen, current); var s = pick < 0 ? null : found[pick]; if (s is not null) current = list[pick].Id;
                if (Interlocked.Exchange(ref command, null) is { } c && s is not null) { if (!Wait(c == "pause" ? s.TryPauseAsync() : c.StartsWith("shuffle:") ? s.TryChangeShuffleActiveAsync(c[8] == '1') : c.StartsWith("repeat:") ? s.TryChangeAutoRepeatModeAsync((Windows.Media.MediaPlaybackAutoRepeatMode)(c[7] - '0')) : c.StartsWith("seek:") ? s.TryChangePlaybackPositionAsync(long.Parse(c[5..])) : c == "next" ? s.TrySkipNextAsync() : c == "prev" ? s.TrySkipPreviousAsync() : s.TryTogglePlayPauseAsync())) { Console.Error.WriteLine($"lecteur : commande {c} refusee"); if (c.StartsWith("seek:")) jump = null; } Thread.Sleep(250); }
                Now = s is null ? null : Settle(Read(s));
            } catch (Exception e) { Console.Error.WriteLine($"lecteur : {e.Message}"); m = null; Now = null; if (!stop) Thread.Sleep(500); }
        }
    }
    Track? Read(Session s) {
        var p = Wait(s.TryGetMediaPropertiesAsync()); if (string.IsNullOrWhiteSpace(p.Title)) return null; var i = s.GetPlaybackInfo(); string key = s.SourceAppUserModelId + "\n" + p.Title + "\n" + p.Artist + "\n" + p.AlbumTitle;
        if (key != coverKey) { coverKey = key; cover = big = null; coverId++; tries = 0; }
        // La pochette arrive parfois apres le titre.
        if (cover is null && tries < 6 && p.Thumbnail is { } th) { tries++; try { (big, bigPx) = Decode(th, 0); cover = Decode(th, Track.CoverPx).Pixels; if (cover is not null) coverId++; } catch (Exception e) { Console.Error.WriteLine($"pochette : {e.Message}"); } }
        var tl = s.GetTimelineProperties(); told = tl.LastUpdatedTime; bool on = i.PlaybackStatus == GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing; double old = Math.Clamp((DateTimeOffset.Now - tl.LastUpdatedTime).TotalSeconds, 0, 86400), len = (tl.EndTime - tl.StartTime).TotalSeconds;
        return new(p.Title, p.Artist, i.PlaybackStatus == GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing, i.Controls.IsPreviousEnabled, i.Controls.IsNextEnabled, cover, coverId, len > 1 ? Core.Timeline.At(tl.Position.TotalSeconds, tl.LastUpdatedTime.Year < 2000 ? 0 : old, on, len) : 0, len > 1 ? len : 0, len > 1 && i.Controls.IsPlaybackPositionEnabled, Environment.TickCount64, s.SourceAppUserModelId, i.IsShuffleActive == true, (int)(i.AutoRepeatMode ?? 0), i.Controls.IsShuffleEnabled, i.Controls.IsRepeatEnabled, p.AlbumTitle ?? "", big, bigPx, Video: i.PlaybackType == Windows.Media.MediaPlaybackType.Video);
    }
    /// `size` : cote voulu ; 0 pour la taille d'origine, 640 au plus.
    static (byte[]? Pixels, int Size) Decode(Windows.Storage.Streams.IRandomAccessStreamReference r, int size) {
        using var st = Wait(r.OpenReadAsync()); var d = Wait(BitmapDecoder.CreateAsync(st)); if (d.PixelWidth == 0 || d.PixelHeight == 0) return default;
        uint n = size > 0 ? (uint)size : Math.Min(640, Math.Min(d.PixelWidth, d.PixelHeight)); double k = (double)n / Math.Min(d.PixelWidth, d.PixelHeight); uint w = Math.Max(n, (uint)Math.Round(d.PixelWidth * k)), h = Math.Max(n, (uint)Math.Round(d.PixelHeight * k));
        var t = new BitmapTransform { ScaledWidth = w, ScaledHeight = h, InterpolationMode = BitmapInterpolationMode.Fant, Bounds = new BitmapBounds { X = (w - n) / 2, Y = (h - n) / 2, Width = n, Height = n } };
        return Wait(d.GetPixelDataAsync(BitmapPixelFormat.Bgra8, BitmapAlphaMode.Premultiplied, t, ExifOrientationMode.IgnoreExifOrientation, ColorManagementMode.ColorManageToSRgb)).DetachPixelData() is { } px ? (px, (int)n) : default;
    }
    public void Dispose() { stop = true; wake.Set(); }
}
