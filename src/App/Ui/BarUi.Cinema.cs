using LiquidWindows.Cine;
using LiquidWindows.Core;
using LiquidWindows.SystemState;

namespace LiquidWindows.Ui;

/// Lien entre la barre et le lecteur en plein ecran.
sealed partial class BarUi {
    CinemaScreen? cinema; bool InCinema => cinema is { Alive: true }; public CinemaScreen? CinemaNow => cinema;
    internal void OpenCinema() => OpenCinema(false);
    void OpenCinema(bool saver) {
        ClosePanel(); if (InCinema) { cinema!.Focus(); return; } announceUntil = 0;
        cinema = new(settings, new() { Track = () => TestTrack ?? media.Now, Media = media, Lyrics = lyrics, Sound = bass, Changed = () => st.Post(() => dirtySettings = true), Volume = d => st.Post(() => { if (PlayerSound is not { } s) return; PlayerVolume(s.Volume + d); cinema?.Say("Volume " + L.Percent(Math.Clamp(s.Volume + d, 0, 1) * 100)); }), Closed = () => st.Post(CinemaClosed), Share = ShareFromCinema, Away = () => away.View, OpenNote = (app, ids) => st.Post(() => OpenApp(app, ids)) }, st.Screen, TestPointer is not null, saver);
        KeepForCinema(); Watch(st.Shown);
    }
    /// La musique, le son et le volume restent suivis meme quand la barre est cachee.
    void KeepForCinema() { if (!InCinema) return; bass.Active = true; sys.MixerOn = true; media.Slow = false; }
    void CinemaClosed() { SaveIfNeeded(true); Watch(st.Shown); if (!st.Live) { bass.Active = false; if (sleep.End is null) sys.MixerOn = false; } }
    Row CinemaRow() => new() { Text = L.T("Plein écran"), Glyph = "\uE740", Click = OpenCinema };
}
