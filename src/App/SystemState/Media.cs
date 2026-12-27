using Windows.Graphics.Imaging;
using Windows.Media.Control;
using Session = Windows.Media.Control.GlobalSystemMediaTransportControlsSession;

namespace LiquidWindows.SystemState;

sealed record Track(string Title, string Artist, bool Playing, bool CanPrev, bool CanNext, byte[]? Cover, int CoverId, double Position = 0, double Duration = 0, bool CanSeek = false, long ReadAt = 0) {
    public double Now => Core.Timeline.At(Position, (Environment.TickCount64 - ReadAt) / 1000.0, Playing, Duration);
    public const int CoverPx = 128; }

/// Lit le morceau en cours par les commandes multimedia de Windows : ni compte ni mot de passe Spotify. Actif seulement quand la barre est visible.
sealed class MediaWatcher : IDisposable {
    readonly AutoResetEvent wake = new(false); readonly string app; volatile bool active, stop; volatile string? command; string coverKey = ""; byte[]? cover; int coverId, tries;
    public volatile Track? Now;
    public MediaWatcher(string appName = "spotify") { app = appName; new Thread(Loop) { IsBackground = true, Name = "media" }.Start(); }
    public bool Active { set { if (active == value) return; active = value; if (value) wake.Set(); } }
    public void Toggle() { if (Now is { } t) Now = t with { Playing = !t.Playing, Position = t.Now, ReadAt = Environment.TickCount64 }; Send("toggle"); }
    public void Seek(double s) { if (Now is { } t) Now = t with { Position = s, ReadAt = Environment.TickCount64 }; Send("seek:" + (long)(s * 1e7)); }
    public void Next() => Send("next"); public void Previous() => Send("prev");
    void Send(string c) { command = c; wake.Set(); }
    static T Wait<T>(Windows.Foundation.IAsyncOperation<T> op) { var t = op.AsTask(); if (!t.Wait(3000)) { op.Cancel(); throw new TimeoutException("commandes multimedia"); } return t.Result; }
    void Loop() {
        GlobalSystemMediaTransportControlsSessionManager? m = null;
        while (!stop) {
            wake.WaitOne(active ? 700 : -1); if (stop) return;
            try {
                m ??= Wait(GlobalSystemMediaTransportControlsSessionManager.RequestAsync());
                var s = m.GetSessions().FirstOrDefault(x => x.SourceAppUserModelId.Contains(app, StringComparison.OrdinalIgnoreCase));
                if (Interlocked.Exchange(ref command, null) is { } c && s is not null) { if (!Wait(c.StartsWith("seek:") ? s.TryChangePlaybackPositionAsync(long.Parse(c[5..])) : c == "next" ? s.TrySkipNextAsync() : c == "prev" ? s.TrySkipPreviousAsync() : s.TryTogglePlayPauseAsync())) Console.Error.WriteLine($"lecteur : commande {c} refusee"); Thread.Sleep(250); }
                Now = s is null ? null : Read(s);
            } catch (Exception e) { Console.Error.WriteLine($"lecteur : {e.Message}"); m = null; Now = null; if (!stop) Thread.Sleep(500); }
        }
    }
    Track? Read(Session s) {
        var p = Wait(s.TryGetMediaPropertiesAsync()); if (string.IsNullOrWhiteSpace(p.Title)) return null; var i = s.GetPlaybackInfo(); string key = p.Title + "\n" + p.Artist + "\n" + p.AlbumTitle;
        if (key != coverKey) { coverKey = key; cover = null; coverId++; tries = 0; }
        // La pochette arrive parfois apres le titre.
        if (cover is null && tries < 6 && p.Thumbnail is { } th) { tries++; try { cover = Decode(th); if (cover is not null) coverId++; } catch (Exception e) { Console.Error.WriteLine($"pochette : {e.Message}"); } }
        var tl = s.GetTimelineProperties(); bool on = i.PlaybackStatus == GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing; double old = Math.Clamp((DateTimeOffset.Now - tl.LastUpdatedTime).TotalSeconds, 0, 86400), len = (tl.EndTime - tl.StartTime).TotalSeconds;
        return new(p.Title, p.Artist, i.PlaybackStatus == GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing, i.Controls.IsPreviousEnabled, i.Controls.IsNextEnabled, cover, coverId, len > 1 ? Core.Timeline.At(tl.Position.TotalSeconds, tl.LastUpdatedTime.Year < 2000 ? 0 : old, on, len) : 0, len > 1 ? len : 0, len > 1 && i.Controls.IsPlaybackPositionEnabled, Environment.TickCount64);
    }
    static byte[]? Decode(Windows.Storage.Streams.IRandomAccessStreamReference r) {
        using var st = Wait(r.OpenReadAsync()); var d = Wait(BitmapDecoder.CreateAsync(st)); if (d.PixelWidth == 0 || d.PixelHeight == 0) return null;
        const uint n = Track.CoverPx; double k = (double)n / Math.Min(d.PixelWidth, d.PixelHeight); uint w = Math.Max(n, (uint)Math.Round(d.PixelWidth * k)), h = Math.Max(n, (uint)Math.Round(d.PixelHeight * k));
        var t = new BitmapTransform { ScaledWidth = w, ScaledHeight = h, InterpolationMode = BitmapInterpolationMode.Fant, Bounds = new BitmapBounds { X = (w - n) / 2, Y = (h - n) / 2, Width = n, Height = n } };
        return Wait(d.GetPixelDataAsync(BitmapPixelFormat.Bgra8, BitmapAlphaMode.Premultiplied, t, ExifOrientationMode.IgnoreExifOrientation, ColorManagementMode.ColorManageToSRgb)).DetachPixelData();
    }
    public void Dispose() { stop = true; wake.Set(); }
}
