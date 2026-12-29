using LiquidWindows.Core;
using Windows.UI.Notifications;
using Windows.UI.Notifications.Management;

namespace LiquidWindows.Shell;

enum ReaderState { Off, Starting, Ok, Denied, Down }
/// Lit les notifications de Windows avec l'API prevue pour cela. Ne change aucun reglage de Windows et n'ecrit rien sur le disque.
/// Windows ne previent pas une appli non installee par le Store : la liste est donc relue chaque seconde, et seul le texte des nouvelles est ouvert.
sealed class NoticeReader(Action<List<Notice>> arrived) : IDisposable {
    CancellationTokenSource? stop; volatile ReaderState state; public ReaderState State => state;
    public bool On { get => stop is not null; set { if (value == On) return; if (value) { stop = new(); state = ReaderState.Starting; var t = stop.Token; Task.Run(() => Loop(t)); } else { stop!.Cancel(); stop = null; state = ReaderState.Off; } } }
    async Task Loop(CancellationToken c) {
        var seen = new Seen(); int wait = 1000;
        while (!c.IsCancellationRequested) {
            try {
                var l = UserNotificationListener.Current; var access = l.GetAccessStatus();
                if (access == UserNotificationListenerAccessStatus.Unspecified) access = await l.RequestAccessAsync().AsTask(c).WaitAsync(TimeSpan.FromMinutes(2), c);
                if (access != UserNotificationListenerAccessStatus.Allowed) { Set(ReaderState.Denied, c); wait = 5000; }
                else {
                    var all = await l.GetNotificationsAsync(NotificationKinds.Toast).AsTask(c).WaitAsync(TimeSpan.FromSeconds(10), c);
                    var fresh = seen.Step(all.Select(n => (n.Id, n.CreationTime)).ToList(), DateTimeOffset.Now); Set(ReaderState.Ok, c); wait = 1000;
                    if (fresh.Count > 0) { var list = fresh.Select(id => Read(all.First(n => n.Id == id))).ToList(); if (!c.IsCancellationRequested) arrived(list); }
                }
            } catch (OperationCanceledException) when (c.IsCancellationRequested) { return; }
            // Le service de Windows peut s'arreter a tout moment : on attend de plus en plus longtemps, sans jamais le relancer nous-memes.
            catch (Exception e) { if (state != ReaderState.Down) Console.Error.WriteLine($"notifications : {e.GetType().Name} 0x{e.HResult:X8}"); Set(ReaderState.Down, c); wait = Math.Min(wait * 2, 30000); }
            try { await Task.Delay(wait, c); } catch (OperationCanceledException) { return; }
        }
    }
    void Set(ReaderState s, CancellationToken c) { if (!c.IsCancellationRequested) state = s; }
    static Notice Read(UserNotification n) {
        string app = "", name = ""; string[] text = [];
        try { app = n.AppInfo.AppUserModelId ?? ""; name = n.AppInfo.DisplayInfo.DisplayName ?? ""; } catch (Exception e) { Console.Error.WriteLine($"notification sans appli : 0x{e.HResult:X8}"); }
        try { text = n.Notification.Visual.GetBinding(KnownNotificationBindings.ToastGeneric)?.GetTextElements().Select(t => t.Text).ToArray() ?? []; } catch (Exception e) { Console.Error.WriteLine($"notification sans texte : 0x{e.HResult:X8}"); }
        return new(n.Id, app, Notice.Clean(name, 60), Notice.Clean(text.ElementAtOrDefault(0), 80), Notice.Clean(string.Join(" ", text.Skip(1)), 200));
    }
    /// Comme un clic sur la bulle : la notification ouverte quitte la liste de Windows.
    public static void Remove(IEnumerable<uint> ids) { var list = ids.ToList(); Task.Run(() => { foreach (var id in list) try { UserNotificationListener.Current.RemoveNotification(id); } catch (Exception e) { Console.Error.WriteLine($"notification deja partie : 0x{e.HResult:X8}"); } }); }
    public void Dispose() => On = false;
}
