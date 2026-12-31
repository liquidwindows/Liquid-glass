using LiquidWindows.Core;
using LiquidWindows.Glass;
using LiquidWindows.Shell;
using LiquidWindows.SystemState;
using LiquidWindows.Tools;
using LiquidWindows.Voice;
using Color4 = LiquidWindows.Ui.Ink;

namespace LiquidWindows.Ui;

/// Assistant vocal : ce qu'il entend, ce qu'il fait et ce qu'il repond. L'ecoute et la voix sont dans Voice/, son dessin dans BarUi.Orb.cs.
sealed partial class BarUi {
    VoicePack? pack; VoiceEngine? voiceBox; Replay? replay; string replayWhy = ""; bool voiceQuiet; double voiceTry; public VoiceEngine? VoiceBox => voiceBox;
    public VoicePack Pack => pack ??= new(Environment.GetEnvironmentVariable("LIQUID_VOICE") ?? Path.Combine(dataDir, "voix"));
    /// Pour les essais : reponses dites, sans moteur.
    public Action<string>? TestSay; bool VoiceOn => settings.Assistant && voiceBox is { State: not VoiceState.Broken }; static string V(string fr, string en) => L.English ? en : fr;
    static readonly HttpClient voiceWeb = MakeWeb(); static HttpClient MakeWeb() { var h = new HttpClient(Net.Handler()) { Timeout = TimeSpan.FromSeconds(8) }; h.DefaultRequestHeaders.UserAgent.ParseAdd("LiquidWindows"); return h; }

    // --- Une fois par seconde ------------------------------------------------------------------
    void StepVoice() {
        bool real = TestPointer is null, want = settings.Assistant && real && Pack.Ready && !(settings.VoiceGames is false && Full);
        if (want && voiceBox is null && Stage.Now > voiceTry) { voiceTry = Stage.Now + 60; voiceBox = new(Pack, h => st.Post(() => OnHeard(h)), () => st.Post(OnVoiceState)); ApplyVoice(); Catalog.Refresh(() => { }); }
        else if (!want && voiceBox is not null && real) StopVoice();
        if (voiceBox is { } b) { b.Deaf = settings.VoiceMute || locked; } bool clip = settings.Clips && real && !suspended;
        if (clip && replay is null && replayWhy.Length == 0) replay = new(Math.Max(30, settings.ClipSeconds), settings.ClipFps, settings.ClipMic, why => st.Post(() => { replay?.Dispose(); replay = null; replayWhy = why; replayAt = Stage.Now + 20; })); else if (!clip && replay is not null) StopReplay(); else if (replayWhy.Length > 0 && Stage.Now > replayAt) replayWhy = "";
        if (panel is { Id: "voice" or "voice-train" or "clips-set" } p && !closing && (Pack.Busy || p.Id == "voice-train")) p.Update(); StepDuck();
    }
    double replayAt; void StopReplay() { var r = replay; replay = null; if (r is not null) Task.Run(r.Dispose); } void RestartReplay() { StopReplay(); replayWhy = ""; }
    void StopVoice() { training = null; var b = voiceBox; voiceBox = null; Unduck(); if (b is not null) Task.Run(b.Dispose); }
    void CloseVoice() { training = null; Pack.Cancel(); voiceBox?.Dispose(); voiceBox = null; replay?.Dispose(); replay = null; Unduck(true); }
    void ApplyVoice() { if (voiceBox is not { } b) return; b.Wake = new(settings.VoiceName, settings.VoiceHeard, settings.VoiceEase); b.Voice = settings.VoiceId; b.Pace = settings.VoicePace; b.Loud = settings.VoiceLoud; b.Print = settings.VoicePrint is { Length: > 0 } p ? p : null; b.OnlyMine = settings.VoiceMine; }
    void SaveVoice() { settings.Clamp(); dirtySettings = true; ApplyVoice(); }
    [System.Runtime.InteropServices.DllImport("user32")] static extern bool RegisterHotKey(nint h, int id, uint mods, uint key); [System.Runtime.InteropServices.DllImport("user32")] static extern bool UnregisterHotKey(nint h, int id);
    /// Ctrl + Alt + J : il ecoute sans qu'on dise son nom. Raccourci declare a Windows, rien d'autre du clavier n'est lu.
    void VoiceKeys() { if (TestPointer is not null) return; UnregisterHotKey(st.Win.Handle, 0x57); UnregisterHotKey(st.Win.Handle, 0x58); if (settings.Assistant && settings.VoiceKey) RegisterHotKey(st.Win.Handle, 0x57, 0x4003, 0x4A); if (settings.Clips && settings.VoiceKey) RegisterHotKey(st.Win.Handle, 0x58, 0x4003, 0x4B); }
    void OnHotKey(int id) { if (id == 0x58) Do(new("clip")); else if (id == 0x57) CallVoice(); }
    void CallVoice() { if (voiceBox is not { } b || settings.VoiceMute) { Tell(settings.VoiceMute ? V("Le micro de l'assistant est coupé", "The assistant's microphone is off") : V("L'assistant n'est pas prêt", "The assistant is not ready")); return; } b.Hush(); b.Expect(8); (orbSaid, orbHeard) = ("", ""); OrbStay(8); }

    // --- Baisser la musique pendant qu'on lui parle ---------------------------------------------------
    (string Key, float V)? ducked; readonly object duckGate = new();
    void StepDuck() { bool on = settings.VoiceDuck && voiceBox is { State: VoiceState.Listening or VoiceState.Thinking or VoiceState.Speaking } && track is { Playing: true }; if (!on && ducked is not null) Unduck(); }
    void Duck() { if (!settings.VoiceDuck || ducked is not null || TestPointer is not null || track is not { Playing: true, App: var app }) return; Task.Run(() => { lock (duckGate) { if (ducked is not null) return; if (Mixer.Read().FirstOrDefault(m => m.Path is { } p && Players.Owns(app, p)) is { Volume: > 0.05f } s) { ducked = (s.Key, s.Volume); Mixer.Set(s.Key, s.Volume * 0.3f, null); } } }); }
    void Unduck(bool now = false) { void Go() { lock (duckGate) { if (ducked is { } d) { ducked = null; Mixer.Set(d.Key, d.V, null); } } } if (now) Go(); else if (ducked is not null) Task.Run(Go); }

    // --- Ce qu'il entend ----------------------------------------------------------------------------
    VoiceOrder? pending; double pendingUntil; string lastSaid = "";
    void OnVoiceState() { if (voiceBox is not { } b) return; if (b.State is VoiceState.Listening or VoiceState.Thinking or VoiceState.Speaking) { OrbStay(b.State == VoiceState.Speaking ? 3 : 6); if (b.State == VoiceState.Listening) Duck(); } if (panel is { Id: "voice" or "voice-train" } p && !closing) p.Update(); StepDuck(); }
    public void OnHeard(Heard h) {
        if (training is not null) { if (!h.Partial) TrainHeard(h); return; }
        orbHeard = h.Text; if (orbSaid.Length > 0 && !h.Partial) orbSaid = ""; OrbStay(6); if (h.Partial) { Duck(); return; }
        if (h.Rest.Length == 0) { bool again = pending is not null && Stage.Now < pendingUntil; Answer(again ? V("Oui ou non ?", "Yes or no?") : Some(V("Oui ?", "Yes?"), V("Je t'écoute.", "I'm listening."), V("À ton service.", "At your service.")), 8); return; }
        if (pending is { } w && Stage.Now < pendingUntil) { var r = VoiceOrders.Parse(h.Rest); pending = null; if (r is { Id: "oui" }) { Do(w, true); return; } if (r is null or { Id: "non" }) { Answer(V("D'accord, je ne fais rien.", "All right, I won't do anything.")); return; } }
        // Une phrase a soi d'abord, puis plusieurs ordres a la suite : « ouvre Discord puis monte le son ».
        orbBig = 0; string said = Words.Clean(h.Rest); if (settings.VoicePhrases.FirstOrDefault(p => p.Heard.Length > 0 && Words.Like(Words.Clean(p.Heard), said) > 0.84f) is { } mine) said = Words.Clean(mine.Means);
        var parts = System.Text.RegularExpressions.Regex.Split(said, @" (?:et )?(?:puis|ensuite|apres ca|and then|then) "); if (parts.Length == 1) { var two = said.Split(" et "); if (two.Length == 2 && VoiceOrders.Parse(two[0], settings.VoiceFixes) is { Id: not ("ecrire" or "noter" or "question" or "calcul" or "chercher" or "youtube" or "spotify") } && VoiceOrders.Parse(two[1], settings.VoiceFixes) is not null) parts = two; }
        var list = parts.Take(5).Select(p => VoiceOrders.Parse(p, settings.VoiceFixes)).ToList(); if (list.All(o => o is null)) { Answer(Some(V("Je n'ai pas compris.", "I didn't get that."), V("Tu peux répéter ?", "Could you say that again?"), V("Je ne sais pas encore faire ça.", "I can't do that yet.")), 7); return; }
        foreach (var o in list) if (o is not null) Do(o);
    }
    int someAt; string Some(params string[] s) => s[someAt++ % s.Length];
    string Dear => settings.VoiceDear.Trim() is { Length: > 0 } d ? d : "";
    /// Repond, a l'ecran et a voix haute ; `wait` : secondes pendant lesquelles on peut enchainer sans redire son nom.
    void Answer(string text, double wait = -1, bool dear = false) {
        if (dear && Dear.Length > 0 && text.EndsWith('.')) text = text[..^1] + ", " + Dear + "."; lastSaid = text; orbSaid = text; OrbStay(3 + text.Length * 0.07); TestSay?.Invoke(text); if (voiceBox is not { } b) return;
        double open = wait >= 0 ? wait : settings.VoiceFollow ? 5 : 0; if (settings.VoiceSpeak && calmVoice is false) b.Say(text, L.Code); if (open > 0) b.Expect(open + (settings.VoiceSpeak ? 1.5 + text.Length * 0.075 : 0)); else b.Close();
    }
    /// En « Ne pas deranger » pose par l'utilisateur, il repond quand meme : c'est lui qui a demande.
    bool calmVoice = false;
    void Done(params string[] s) => Answer(settings.VoiceShort ? V("Fait.", "Done.") : Some(s), dear: true);

    // --- Ce qu'il fait ------------------------------------------------------------------------------
    static readonly (string Name, string Url)[] Sites = [("youtube", "https://www.youtube.com"), ("google", "https://www.google.com"), ("netflix", "https://www.netflix.com"), ("twitch", "https://www.twitch.tv"), ("gmail", "https://mail.google.com"), ("tiktok", "https://www.tiktok.com"), ("instagram", "https://www.instagram.com"), ("chat gpt", "https://chatgpt.com"), ("claude", "https://claude.ai"), ("le bon coin", "https://www.leboncoin.fr"), ("amazon", "https://www.amazon.fr"), ("github", "https://github.com"), ("wikipedia", "https://fr.wikipedia.org"), ("twitter", "https://x.com"), ("reddit", "https://www.reddit.com"), ("disney plus", "https://www.disneyplus.com"), ("prime video", "https://www.primevideo.com"), ("maps", "https://www.google.com/maps")];
    static readonly (string[] Names, string What)[] Places = [(["telechargements", "downloads"], "shell:Downloads"), (["documents", "mes documents"], "shell:Personal"), (["images", "photos", "pictures"], "shell:My Pictures"), (["videos", "mes videos"], "shell:My Video"), (["dossier musique", "music folder"], "shell:My Music"), (["corbeille", "recycle bin", "trash"], "shell:RecycleBinFolder"), (["explorateur", "explorateur de fichiers", "fichiers", "file explorer", "files"], "explorer.exe"), (["parametres", "parametres de windows", "reglages", "settings"], "ms-settings:"), (["gestionnaire des taches", "task manager"], "taskmgr.exe"), (["bluetooth"], "ms-settings:bluetooth"), (["parametres du son"], "ms-settings:sound"), (["terminal"], "wt.exe")];
    void Keys(string name, params byte[] k) => Real(name, () => Desktop.Keys(st.Win.Handle, k)); void Go(string what) => Real("ouvre " + what, () => Apps.Open(what)); static string Url(string s) => Uri.EscapeDataString(s);
    static string Say(TimeSpan t) { var l = new List<string>(); int h = (int)t.TotalHours; void A(int n, string fr, string en) { if (n > 0) l.Add($"{n} {V(fr, en)}{(n > 1 ? "s" : "")}"); } A(h, "heure", "hour"); A(t.Minutes, "minute", "minute"); if (h == 0) A(t.Seconds, "seconde", "second"); return l.Count == 0 ? V("un instant", "a moment") : string.Join(V(" et ", " and "), l); }
    static string SayClock(DateTime t) => L.English ? t.ToString("h:mm tt", System.Globalization.CultureInfo.InvariantCulture) : t.Minute == 0 ? $"{t.Hour} heure{(t.Hour > 1 ? "s" : "")}" : $"{t.Hour} heure{(t.Hour > 1 ? "s" : "")} {t.Minute}";
    static string Many(int n, string fr, string frs, string en, string ens) => $"{n} {(n > 1 || L.English && n == 0 ? V(frs, ens) : V(fr, en))}";
    public void Do(VoiceOrder o, bool sure = false) {
        if (o.Confirm && !sure) { pending = o; pendingUntil = Stage.Now + 14; Answer(o.Id switch { "eteindre" => V("J'éteins le PC, tu confirmes ?", "Shut down the PC, are you sure?"), "redemarrer" => V("Je redémarre le PC, tu confirmes ?", "Restart the PC, are you sure?"), "deconnecter" => V("Je ferme ta session, tu confirmes ?", "Sign out, are you sure?"), _ => V("Je ferme toutes les fenêtres, tu confirmes ?", "Close every window, are you sure?") }, 9); return; }
        var now = DateTime.UtcNow; int n = o.HasValue ? (int)Math.Round(o.Value) : 0; float vol = sys.Now.Volume;
        switch (o.Id) {
            case "oui" or "non": Answer(o.Id == "oui" ? V("Oui à quoi ?", "Yes to what?") : V("D'accord.", "Okay.")); break;
            case "merci": Answer(Some(V("Avec plaisir.", "My pleasure."), V("Je t'en prie.", "You're welcome."), V("Toujours là.", "Always here.")), dear: true); break;
            case "silence": voiceBox?.Hush(); voiceBox?.Close(); orbUntil = 0; if (Ringing) StopRing(); break;
            case "bonjour": { int h = DateTime.Now.Hour; Answer((h is < 18 and >= 5 ? V("Bonjour.", "Hello.") : V("Bonsoir.", "Good evening.")), 7, true); break; }
            case "ca-va": Answer(Some(V("Tous les systèmes sont opérationnels.", "All systems are operational."), V("Très bien, prêt à travailler.", "Very well, ready to work.")), dear: true); break;
            case "qui": Answer(V($"Je suis {settings.VoiceName}, l'assistant de Liquid Windows. Ma voix est créée par une IA, et tout se passe sur ton PC.", $"I'm {settings.VoiceName}, the Liquid Windows assistant. My voice is made by an AI, and everything stays on your PC.")); break;
            case "aide": OpenVoice(true); Answer(V("Voici ce que je sais faire. Tu peux me parler normalement.", "Here is what I can do. Just talk to me normally.")); break;
            case "repete": Answer(lastSaid.Length > 0 ? lastSaid : V("Je n'ai encore rien dit.", "I haven't said anything yet.")); break;
            case "blague": Answer(Some(V("Pourquoi les plongeurs plongent-ils en arrière ? Parce que sinon, ils tomberaient dans le bateau.", "Why do divers fall backwards? Because if they fell forwards, they'd still be in the boat."), V("Que dit un zéro à un huit ? Jolie, ta ceinture.", "What did zero say to eight? Nice belt."), V("Quel est le comble pour un électricien ? De ne pas être au courant.", "I told my computer I needed a break. It froze."))); break;
            case "piece": Answer(Random.Shared.Next(2) == 0 ? V("Pile.", "Heads.") : V("Face.", "Tails.")); break; case "de": Answer(V($"J'ai fait {Random.Shared.Next(1, 7)}.", $"I rolled a {Random.Shared.Next(1, 7)}.")); break;
            // Ecran
            case "clip": SaveClip(o.HasValue ? o.Value : settings.ClipSeconds); break;
            case "replay-oui": settings.Clips = true; replayWhy = ""; dirtySettings = true; VoiceKeys(); Answer(V("Je garde les dernières secondes. Dis « clip » quand tu veux les enregistrer.", "I'm keeping the last seconds. Say “clip” to save them.")); break; case "replay-non": settings.Clips = false; dirtySettings = true; StopReplay(); VoiceKeys(); Done(V("Je ne garde plus rien.", "I'm no longer keeping anything.")); break;
            case "capture": orbUntil = 0; orbHide = Stage.Now + 0.9; Task.Delay(500).ContinueWith(_ => st.Post(() => { Keys("capture", 0x5B, 0x2C); })); Task.Delay(1300).ContinueWith(_ => st.Post(() => Done(V("Capture enregistrée dans tes images.", "Screenshot saved in your pictures.")))); break;
            // Session
            case "eteindre": Answer(V("À bientôt.", "See you soon."), 0); Task.Delay(2200).ContinueWith(_ => st.Post(() => Session("eteindre", Tools.Power.Off, true))); break; case "redemarrer": Answer(V("Je reviens tout de suite.", "Be right back."), 0); Task.Delay(2200).ContinueWith(_ => st.Post(() => Session("redemarrer", Tools.Power.Restart, true))); break; case "deconnecter": Session("deconnecter", Tools.Power.LogOff, true); break;
            case "veille": Answer(V("Bonne sieste.", "Sleep well."), 0); Task.Delay(1800).ContinueWith(_ => st.Post(() => Session("veille", () => Tools.Power.Sleep(false, st.Win.Handle), false))); break; case "verrouiller": Session("verrouiller", () => Native.LockWorkStation(), false); break;
            case "extinction": { var t = TimeSpan.FromSeconds(VoiceOrders.Wait(o.Value, DateTime.Now)); off.In(t, now); Answer(V($"J'éteindrai le PC dans {Say(t)}. Tu pourras annuler.", $"I'll shut down the PC in {Say(t)}. You can cancel.")); break; }
            case "extinction-non": { bool was = off.Armed; CancelOff(); Answer(was ? V("Extinction annulée.", "Shutdown cancelled.") : V("Aucune extinction n'est prévue.", "No shutdown is planned.")); break; } case "eveille-oui": awake.Start(null, now); awakeShown = Stage.Now; Done(V("Le PC restera éveillé.", "The PC will stay awake.")); break;
            // Temps
            case "minuteur" when o.HasValue: StartTimer(TimeSpan.FromSeconds(Math.Clamp(o.Value, 1, 86400))); Answer(V($"Minuteur de {Say(TimeSpan.FromSeconds(Math.Clamp(o.Value, 1, 86400)))}, c'est parti.", $"Timer set for {Say(TimeSpan.FromSeconds(Math.Clamp(o.Value, 1, 86400)))}.")); break; case "minuteur": Answer(V("De combien de temps ? Dis par exemple « minuteur de dix minutes ».", "For how long? Say for example “timer for ten minutes”."), 8); break;
            case "minuteur-heure": { var t = DateTime.Now.Date.AddMinutes(o.Value); if (t <= DateTime.Now) t = t.AddDays(1); StartTimer(t - DateTime.Now); Answer(V($"Je te préviens à {SayClock(t)}.", $"I'll let you know at {SayClock(t)}.")); break; }
            case "minuteur-non": { bool was = settings.TimerEnd is not null || Ringing; settings.TimerEnd = null; dirtySettings = true; if (Ringing) StopRing(); Answer(was ? V("Minuteur annulé.", "Timer cancelled.") : V("Il n'y a pas de minuteur.", "There is no timer.")); break; } case "minuteur-reste": Answer(TimerLeft is { } tl && tl > TimeSpan.Zero ? V($"Il reste {Say(tl)}.", $"{Say(tl)} left.") : V("Il n'y a pas de minuteur.", "There is no timer.")); break;
            case "heure": Answer(V($"Il est {SayClock(DateTime.Now)}.", $"It's {SayClock(DateTime.Now)}."), dear: true); break; case "date": Answer(V("Nous sommes le ", "It's ") + DateTime.Now.ToString(L.English ? "dddd, MMMM d" : "dddd d MMMM", L.Culture) + "."); break; case "meteo": SayWeather(); break;
            case "batterie": Answer(sys.Now.HasBattery || hasBattery ? V($"La batterie est à {batteryLevel} pour cent.", $"The battery is at {batteryLevel} percent.") : V("Ce PC n'a pas de batterie.", "This PC has no battery.")); break;
            case "tableau": orbBig = Stage.Now + 14; OrbStay(14); widgets.Active = true; Answer(V($"Processeur à {widgets.Cpu} pour cent, mémoire à {widgets.Memory} pour cent. Tout va bien.", $"CPU at {widgets.Cpu} percent, memory at {widgets.Memory} percent. All good."), dear: true); break;
            // Son et ecran
            case "son": sys.SetVolume(n / 100f); Done(V($"Volume à {n} pour cent.", $"Volume at {n} percent.")); break; case "son-plus" or "son-moins": { int v = (int)Math.Clamp(MathF.Round(vol * 100) + (o.Id == "son-plus" ? n : -n), 0, 100); sys.SetVolume(v / 100f); Done(V($"Volume à {v} pour cent.", $"Volume at {v} percent.")); break; }
            case "son-niveau": Answer(V($"Le volume est à {MathF.Round(vol * 100)} pour cent.", $"The volume is at {MathF.Round(vol * 100)} percent.")); break; case "son-non": if (!sys.Now.Muted) sys.ToggleMute(); orbSaid = V("Son coupé", "Muted"); OrbStay(3); break; case "son-oui": if (sys.Now.Muted) sys.ToggleMute(); Done(V("Le son est revenu.", "Sound is back.")); break;
            case "son-appli": AppVolume(o.Text, Math.Clamp(n, 0, 100)); break;
            case "micro-non": settings.VoiceMute = true; dirtySettings = true; Answer(V("Je n'écoute plus. Clique sur mon bouton pour me rallumer.", "I'm not listening any more. Click my button to turn me back on."), 0); break;
            case "lum" or "lum-plus" or "lum-moins" or "lum-niveau": { if (!sys.Now.HasBrightness) { sys.Active = true; if (Brightness.Get() is null) { Answer(V("Cet écran ne me laisse pas régler sa luminosité.", "This screen won't let me change its brightness.")); break; } } int b = sys.Now.HasBrightness ? sys.Now.Brightness : 50, v = o.Id == "lum" ? n : o.Id == "lum-plus" ? b + n : o.Id == "lum-moins" ? b - n : b; v = Math.Clamp(v, 5, 100); if (o.Id != "lum-niveau") sys.SetBrightness(v / 100f); Done(V($"Luminosité à {v} pour cent.", $"Brightness at {v} percent.")); break; }
            // Musique
            case "suivant": media.Next(); Quietly(V("Morceau suivant", "Next song")); break; case "precedent": media.Previous(); Quietly(V("Morceau précédent", "Previous song")); break; case "pause": if (track is { Playing: true }) media.Toggle(); Quietly(V("En pause", "Paused")); break; case "melange": media.Shuffle(true); Done(V("Lecture aléatoire.", "Shuffle on.")); break;
            case "lecture": if (track is null) { Go("spotify:"); Answer(V("J'ouvre Spotify.", "Opening Spotify.")); } else { if (!track.Playing) media.Toggle(); Quietly(V("C'est reparti", "Playing")); } break; case "titre": Answer(track is { } tr ? V($"C'est {tr.Title}, de {tr.Artist}.", $"This is {tr.Title}, by {tr.Artist}.") : V("Aucune musique ne joue.", "Nothing is playing.")); break;
            case "paroles": settings.Lyrics = true; dirtySettings = true; OpenCinema(); break; case "grand-lecteur": OpenCinema(); break;
            // Reseau, notifications et modes
            case "wifi-oui" or "wifi-non" or "bluetooth-oui" or "bluetooth-non": { bool on = o.Id.EndsWith("oui"), wifi = o.Id.StartsWith("wifi"); Real(o.Id, () => { Dev.Refresh(true); Task.Delay(900).ContinueWith(_ => st.Post(() => Dev.Switch(wifi ? Windows.Devices.Radios.RadioKind.WiFi : Windows.Devices.Radios.RadioKind.Bluetooth, on))); }); string what = wifi ? "Wi-Fi" : "Bluetooth"; Done(on ? V($"{what} activé.", $"{what} on.") : V($"{what} coupé.", $"{what} off.")); break; }
            case "reseau": Answer(sys.Now.Network is { Length: > 0 } net ? V($"Tu es connecté à {net}.", $"You're connected to {net}.") : V("Je ne vois pas de connexion.", "I can't see a connection.")); break;
            case "calme-oui": Hush(o.HasValue ? DateTime.Now.AddSeconds(o.Value) : null); Done(V("Je ne laisse plus passer les notifications.", "Notifications are on hold.")); break; case "calme-non": DoNotDisturb.Stop(settings, DateTime.Now); dirtySettings = true; StepCalm(); Done(V("Les notifications sont de retour.", "Notifications are back.")); break;
            case "notifications": { int c = Math.Max(inbox.Missed, away.View.Count); Answer(!settings.Notices ? V("Active d'abord les notifications dans mes réglages.", "Turn on notifications in the settings first.") : c == 0 ? V("Rien de nouveau.", "Nothing new.") : V($"Tu as {Many(c, "notification", "notifications", "", "")}.", $"You have {Many(c, "", "", "notification", "notifications")}.")); if (away.View.Count > 0) OpenAway(); break; }
            case "mode": Mode(o.Text); break; case "nuit": Mode("nuit"); break;
            // Fenetres
            case "bureau": Keys("bureau", 0x5B, 0x44); Quietly(V("Bureau", "Desktop")); break; case "fenetres": Keys("fenetres", 0x5B, 0x09); Quietly(V("Fenêtres", "Windows")); break; case "gauche": Keys("gauche", 0x5B, 0x25); Quietly(V("À gauche", "Left")); break; case "droite": Keys("droite", 0x5B, 0x27); Quietly(V("À droite", "Right")); break;
            case "reduire": Front(o.Id, h => Native.ShowWindowAsync(h, 6)); break; case "agrandir": Front(o.Id, h => Native.ShowWindowAsync(h, 3)); break; case "fermer-fenetre": Front(o.Id, h => Native.PostMessageW(h, 0x112, 0xF060, 0)); break;
            case "fermer-tout": Real("fermer-tout", () => { foreach (var e in apps.Entries.ToList()) Apps.Close(e); }); Done(V("Je ferme tout. Les applis te demanderont d'enregistrer.", "Closing everything. Apps will ask you to save.")); break;
            // Jeux et mascotte
            case "pong": if (settings.Pet == "aucun") Answer(V("Choisis d'abord une mascotte.", "Pick a pet first.")); else { Answer(V("Que le meilleur gagne.", "May the best one win."), 0); Appear(); Task.Delay(900).ContinueWith(_ => st.Post(StartPong)); } break; case "balle": Appear(); Task.Delay(700).ContinueWith(_ => st.Post(() => StartPlay(true))); Quietly(V("À toi de jouer !", "Go play!")); break; case "roulette": ShowBar(OpenRoulette); Answer(V("Voyons ce que le sort décide.", "Let's see what fate decides.")); break;
            // Ecrire
            case "ecrire": Real("ecrire " + o.Text, () => TypeText(Sentence(o.Text))); Quietly(V("C'est écrit", "Typed")); break; case "noter": settings.Note = settings.Note.Length == 0 ? Sentence(o.Text) : (settings.Note + " · " + Sentence(o.Text)) is var nt && nt.Length > 300 ? nt[^300..] : nt; dirtySettings = true; Done(V("C'est noté.", "Noted.")); break; case "copier": Keys("copier", 0x11, 0x43); Quietly(V("Copié", "Copied")); break; case "coller": Keys("coller", 0x11, 0x56); Quietly(V("Collé", "Pasted")); break;
            case "couleur": Tint(o.Text); break;
            // Internet
            case "chercher": Go("https://www.google.com/search?q=" + Url(o.Text)); Done(V("Voici ce que j'ai trouvé.", "Here is what I found.")); break; case "youtube": Go("https://www.youtube.com/results?search_query=" + Url(o.Text)); Done(V("Voici, sur YouTube.", "Here you go, on YouTube.")); break; case "spotify": Go("spotify:search:" + Url(o.Text)); Done(V("Je cherche sur Spotify.", "Searching Spotify.")); break;
            case "calcul": Answer(V("Ça fait ", "That's ") + Math.Round(o.Value, 4).ToString("0.####", L.Culture).Replace('.', L.English ? '.' : ',') + "."); break; case "question": AskWeb(o.Text); break;
            case "ouvrir": OpenSaid(o.Text); break; case "fermer": CloseSaid(o.Text); break;
        }
    }
    /// Sans parler par-dessus la musique ou une video : juste un mot a l'ecran.
    void Quietly(string s) { orbSaid = s; lastSaid = s; OrbStay(2.5); TestSay?.Invoke(s); voiceBox?.Close(); }
    static string Sentence(string s) => s.Length == 0 ? s : char.ToUpper(s[0]) + s[1..];
    void Front(string name, Action<nint> f) { nint h = Native.GetForegroundWindow(); if (TestPointer is null && (h == 0 || h == st.Win.Handle || apps.Entries.All(e => e.Windows.All(w => w.Handle != h)))) { Answer(V("Je ne vois pas de fenêtre devant.", "I can't see a window in front.")); return; } Real(name, () => f(h)); Quietly(V("Fait", "Done")); }
    void Mode(string m) {
        switch (m) {
            case "jeu": Hush(DateTime.Now.AddHours(3)); settings.Clips = true; replayWhy = ""; VoiceKeys(); Done(V("Mode jeu. Notifications en pause, et je garde tes meilleures actions.", "Game mode. Notifications paused, and I'm keeping your best moments.")); break;
            case "cinema": Hush(DateTime.Now.AddHours(3)); if (sys.Now.HasBrightness) sys.SetBrightness(0.4f); ClosePanel(); Done(V("Mode cinéma. Bon film.", "Movie mode. Enjoy the film.")); break;
            case "nuit": if (track is { Playing: true }) media.Toggle(); Hush(DoNotDisturb.Tomorrow(DateTime.Now, 8)); if (sys.Now.HasBrightness) sys.SetBrightness(0.1f); Answer(V("Bonne nuit.", "Good night."), 0, true); break;
            default: Hush(DateTime.Now.AddHours(1)); Done(V("Mode concentration, pour une heure.", "Focus mode, for one hour.")); break;
        }
        dirtySettings = true;
    }
    void Tint(string c) {
        float? hue = c switch { "rouge" or "red" => 0, "orange" => 0.07f, "jaune" or "yellow" => 0.15f, "vert" or "green" => 0.35f, "bleu" or "blue" => 0.58f, "violet" or "purple" => 0.76f, "rose" or "pink" => 0.9f, _ => null };
        if (hue is { } h) { settings.Theme = "colore"; settings.ThemeHue = h; } else settings.Theme = c switch { "clair" or "light" => "clair", "sombre" or "dark" => "sombre", "neon" => "neon", _ => "verre" }; settings.Clamp(); ApplyLook(); dirtySettings = true; Appear(); Done(V("Voilà, j'ai changé le verre.", "There, I changed the glass."));
    }
    /// Applis, sites et dossiers, meme si le nom est mal entendu.
    FoundApp? Named(string said, bool open) { var l = apps.Entries.Where(e => !open || e.Windows.Count > 0).Select(e => new FoundApp(e.Name, e.AppId)).ToList(); if (!open) l.AddRange(Catalog.All ?? []); int i = Words.Best(said, l.Select(a => a.Name).ToList(), 0.7f); return i < 0 ? null : l[i]; }
    void OpenSaid(string said) {
        string s = Words.Plain(said); foreach (var (names, what) in Places) if (names.Contains(s)) { Go(what); Done(V("Voilà.", "Here you go.")); return; }
        var app = Named(s, false); int site = Words.Best(s, Sites.Select(x => x.Name).ToList(), 0.8f); if (app is null || site >= 0 && Words.Like(s, Words.Plain(app.Name)) < 0.8f && Words.Like(s, Sites[site].Name) > 0.8f) { if (site >= 0) { Go(Sites[site].Url); Done(V($"J'ouvre {Sites[site].Name}.", $"Opening {Sites[site].Name}.")); return; } }
        if (app is null) { if (Catalog.All is null) Catalog.Refresh(() => { }); Answer(V($"Je ne trouve pas {said} sur ce PC.", $"I can't find {said} on this PC."), 7); return; }
        if (TestStart is { } t) t(app); else if (TestPointer is null) Start(app); Done(V($"J'ouvre {app.Name}.", $"Opening {app.Name}."), V($"{app.Name}, tout de suite.", $"{app.Name}, right away."));
    }
    void CloseSaid(string said) { if (Named(said, true) is not { } a || EntryOf(a) is not { Windows.Count: > 0 } e) { Answer(V($"{Sentence(said)} n'est pas ouvert.", $"{Sentence(said)} isn't open.")); return; } Real("ferme " + e.Name, () => Apps.Close(e)); Done(V($"Je ferme {e.Name}.", $"Closing {e.Name}.")); }
    void AppVolume(string said, int v) { if (TestPointer is not null) { Real($"volume {said} {v}", () => { }); return; } Task.Run(() => { var all = Mixer.Read(); int i = Words.Best(said, all.Select(a => a.Name).ToList(), 0.68f); if (i >= 0) Mixer.Set(all[i].Key, v / 100f, false); string? name = i >= 0 ? all[i].Name : null; st.Post(() => { if (name is null) Answer(V($"{Sentence(said)} ne fait pas de son en ce moment.", $"{Sentence(said)} isn't playing any sound.")); else Done(V($"{name} à {v} pour cent.", $"{name} at {v} percent.")); }); }); }
    void SaveClip(double seconds) {
        seconds = Math.Clamp(seconds, 5, 120); if (TestPointer is not null) { Real("clip " + seconds, () => { }); return; }
        if (replay is not { } r) { settings.Clips = true; replayWhy = ""; dirtySettings = true; VoiceKeys(); Answer(V("Je ne gardais pas encore l'écran. Je commence maintenant, redemande-moi au prochain moment.", "I wasn't keeping the screen yet. I'm starting now, ask me again next time.")); return; }
        double have = Math.Min(seconds, r.Held); if (have < 1) { Answer(V("Laisse-moi quelques secondes, je viens de commencer.", "Give me a few seconds, I've just started.")); return; } Quietly(V("J'enregistre le clip…", "Saving the clip…")); OrbStay(8);
        Task.Run(async () => { string? f = null; try { f = await r.Save(seconds); } catch (Exception e) { Console.Error.WriteLine($"clip : {e.Message}"); } st.Post(() => { if (f is null) { Answer(V("Le clip n'a pas pu être enregistré.", "The clip could not be saved.")); return; } lastClip = f; Award("clip"); shelf.Add([f]); Answer(V($"C'est dans la boîte. Les {Math.Round(have)} dernières secondes sont dans tes vidéos.", $"Got it. The last {Math.Round(have)} seconds are in your videos."), dear: true); }); });
    }
    string? lastClip;
    void SayWeather() {
        if (settings.City is not { } c) { Answer(V("Dis-moi d'abord ta ville : choisis-la dans la barre.", "Tell me your city first: pick it in the bar.")); ShowBar(OpenCity); return; }
        void Tell(Weather w) { string sky = L.T(Weather.Describe(w.Code, w.IsDay).Text).ToLower(L.Culture); string day = w.Days.Count > 0 ? V($" Aujourd'hui, entre {w.Days[0].Min} et {w.Days[0].Max} degrés.", $" Today, between {w.Days[0].Min} and {w.Days[0].Max} degrees.") : ""; Answer(V($"À {c.Name}, il fait {w.Temp} degrés, {sky}.", $"In {c.Name}, it's {w.Temp} degrees, {sky}.") + day); }
        if (widgets.Weather is { } now) { Tell(now); return; } Task.Run(async () => { Weather? w = null; try { w = Weather.Parse(await voiceWeb.GetStringAsync(Weather.Url(c))); } catch (Exception e) { Console.Error.WriteLine($"meteo : {e.Message}"); } st.Post(() => { if (w is null) Answer(V("La météo ne répond pas.", "The weather service isn't answering.")); else Tell(w); }); });
    }
    /// Question libre : le debut de l'article Wikipedia, si l'utilisateur l'a permis ; sinon, une recherche dans le navigateur.
    void AskWeb(string q) {
        if (!settings.VoiceWeb) { Go("https://www.google.com/search?q=" + Url(q)); Answer(V("Je te montre. Pour que je réponde moi-même, active « Réponses Wikipédia » dans mes réglages.", "Here you go. To let me answer myself, turn on “Wikipedia answers” in my settings.")); return; }
        Quietly(V("Je cherche…", "Looking it up…")); OrbStay(9); string site = $"https://{L.Code}.wikipedia.org/w/api.php?action=query&format=json&generator=search&gsrlimit=1&prop=extracts&exintro=1&explaintext=1&exsentences=2&gsrsearch=" + Url(q);
        Task.Run(async () => { string? text = null; try { using var d = System.Text.Json.JsonDocument.Parse(await voiceWeb.GetStringAsync(site)); if (d.RootElement.TryGetProperty("query", out var k)) foreach (var p in k.GetProperty("pages").EnumerateObject()) text = p.Value.TryGetProperty("extract", out var x) ? x.GetString() : null; } catch (Exception e) { Console.Error.WriteLine($"wikipedia : {e.Message}"); } text = text is null ? null : Talk.Short(text); st.Post(() => Answer(text is { Length: > 0 } ? text : V("Je n'ai rien trouvé là-dessus.", "I couldn't find anything about that."))); });
    }
    [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)] struct INPUT { public uint Type; public int Pad; public ushort Vk, Scan; public uint Flags, Time; public nint Extra; long pad2; }
    [System.Runtime.InteropServices.DllImport("user32")] static extern unsafe uint SendInput(uint n, INPUT* p, int size);
    /// Ecrit a la place du clavier dans l'appli de devant.
    static unsafe void TypeText(string s) { var l = new INPUT[s.Length * 2]; for (int i = 0; i < s.Length; i++) { l[2 * i] = new() { Type = 1, Scan = s[i], Flags = 4 }; l[2 * i + 1] = new() { Type = 1, Scan = s[i], Flags = 6 }; } fixed (INPUT* p = l) SendInput((uint)l.Length, p, sizeof(INPUT)); }

    // --- Entrainement ------------------------------------------------------------------------------
    sealed class Training { public int At, Good; public string Note = ""; public readonly List<float[]> Prints = new(); public readonly List<HeardAs> Fixes = new(); public readonly List<string> Names = new(); } Training? training; const int NameTimes = 4;
    static string[] Drill => L.English ? ["Turn the volume up", "Open Discord", "Clip the last thirty seconds", "Next song", "Set a timer for ten minutes", "Take a screenshot"] : ["Monte le son", "Ouvre Discord", "Enregistre les trente dernières secondes", "Musique suivante", "Mets un minuteur de dix minutes", "Fais une capture d'écran"];
    int LessonSteps => NameTimes + Drill.Length;
    void StartLesson() { if (voiceBox is not { } b) return; training = new(); b.Hush(); b.Wake = new(settings.VoiceName, null, settings.VoiceEase); b.Training = true; b.OnlyMine = false; Open(new("voice-train", panel?.Anchor ?? layout.Bar.X, 360, TrainRows)); }
    void EndLesson(bool keep) {
        var t = training; training = null; if (voiceBox is { } b) b.Training = false; if (t is not null && keep) {
            settings.VoiceHeard = settings.VoiceHeard.Concat(t.Names).Distinct().TakeLast(20).ToList(); settings.VoiceFixes = settings.VoiceFixes.Where(f => t.Fixes.All(x => x.Heard != f.Heard)).Concat(t.Fixes).TakeLast(40).ToList();
            if (t.Prints.Count >= 3) { int d = t.Prints[0].Length; var m = new float[d]; foreach (var p in t.Prints) if (p.Length == d) for (int i = 0; i < d; i++) m[i] += p[i]; settings.VoicePrint = VoiceEngine.Unit(m); } dirtySettings = true; }
        ApplyVoice();
    }
    void TrainHeard(Heard h) {
        if (training is not { } t || voiceBox is not { } b) return; string s = Words.Plain(h.Text); if (s.Length == 0) return;
        if (t.At < NameTimes) {
            var w = new WakeWord(settings.VoiceName, t.Names, settings.VoiceEase); if (w.Hears(h.Text, out _)) t.Good++; else if (w.Learn(h.Text) is { } x) { t.Names.Add(x); t.Good++; } else { t.Note = V($"J'ai entendu « {h.Text} ». Redis juste mon nom.", $"I heard “{h.Text}”. Just say my name again."); panel?.Update(); return; }
        } else {
            string want = Drill[t.At - NameTimes]; string got = w2(h.Text); var a = VoiceOrders.Parse(want); var g = VoiceOrders.Parse(got); if (g is not null && a is not null && g.Id == a.Id) t.Good++; else if (Words.Like(Words.Clean(got), Words.Clean(want)) > 0.35f) { t.Fixes.Add(new() { Heard = Words.Clean(got), Means = want }); t.Good++; } else { t.Note = V($"J'ai entendu « {h.Text} ». Essaie encore.", $"I heard “{h.Text}”. Try again."); panel?.Update(); return; }
        }
        string w2(string x) => new WakeWord(settings.VoiceName, t.Names, settings.VoiceEase).Hears(x, out var r) && r.Length > 0 ? r : x;
        if (b.lastPrint is { } pr) t.Prints.Add(pr); t.At++; t.Note = V($"Entendu : {h.Text}", $"Heard: {h.Text}"); if (t.At >= LessonSteps) { EndLesson(true); t.Note = ""; trained = true; } panel?.Update();
    }
    bool trained;
    List<Row> TrainRows() {
        List<Row> rows = [new() { Header = true, Text = V("Entraînement à ta voix", "Voice training"), Detail = training is { } x ? $"{x.At + 1} / {LessonSteps}" : null }];
        if (training is not { } t) { rows.Add(new() { Glyph = "\uE73E", Text = trained ? V("Je te comprends mieux maintenant", "I understand you better now") : V("Entraînement arrêté", "Training stopped") }); rows.Add(new() { Glyph = "\uE72C", Text = V("Recommencer", "Start again"), Click = StartLesson }); return rows; }
        rows.Add(new() { Glyph = "\uE720", Text = V("Dis à voix haute :", "Say out loud:") }); rows.Add(new() { Glyph = "\uE8BD", Text = t.At < NameTimes ? $"« {settings.VoiceName} »" : Drill[t.At - NameTimes], Selected = true }); rows.Add(new() { Glyph = "\uE946", Text = voiceBox?.MicTrouble is { Length: > 0 } ? V("Je n'entends pas ton micro", "I can't hear your microphone") : t.Note.Length > 0 ? t.Note : V("Parle normalement, comme d'habitude", "Speak normally, as usual") });
        rows.Add(new() { Glyph = "\uE893", Text = V("Passer", "Skip"), Click = () => { t.At++; t.Note = ""; if (t.At >= LessonSteps) { EndLesson(true); trained = true; } panel?.Update(); } }); rows.Add(new() { Glyph = "\uE711", Text = V("Arrêter", "Stop"), Click = () => { trained = false; EndLesson(false); panel?.Update(); } }); return rows;
    }

    // --- Reglages ----------------------------------------------------------------------------------
    void OpenVoice(bool help = false) => ShowBar(() => Open(help ? new("voice-help", layout.Bar.X + layout.Bar.W / 2, 380, HelpRows) : new("voice", layout.Bar.X + layout.Bar.W / 2, 360, VoiceRows)));
    Row Bar(string glyph, float min, float max, float step, Func<float> get, Action<float> set, Func<string>? value = null) => new() { Glyph = glyph, Get = () => (get() - min) / (max - min), Set = v => { set(min + MathF.Round(v * (max - min) / step) * step); SaveVoice(); }, Value = value ?? (() => L.Percent(get() * 100)) };
    Row VToggle(string text, string glyph, Func<bool> get, Action<bool> set) => new() { Text = text, Glyph = glyph, Detail = get() ? L.T("Oui") : L.T("Non"), Click = () => { set(!get()); SaveVoice(); VoiceKeys(); StepVoice(); panel?.Update(); } };
    string VoiceStatus() => !settings.Assistant ? L.T("Non") : !Pack.Ready ? Pack.Busy ? L.Percent(Pack.Progress * 100) : V("À installer", "To install") : settings.VoiceMute ? V("Micro coupé", "Mic off") : voiceBox?.State switch { null or VoiceState.Loading => V("Se prépare…", "Getting ready…"), VoiceState.Broken => V("En panne", "Not working"), _ => voiceBox.MicTrouble.Length > 0 ? voiceBox.MicDenied ? V("Micro refusé", "Mic denied") : V("Pas de micro", "No mic") : V("Écoute", "Listening") };
    Row VoiceRow() => Go(V("Assistant vocal", "Voice assistant"), "\uE720", VoiceStatus(), "voice", VoiceRows);
    List<Row> VoiceRows() {
        List<Row> rows = [new() { Header = true, Text = V("Assistant vocal", "Voice assistant"), Detail = VoiceStatus() }];
        if (!Pack.Ready) {
            rows.Add(new() { Glyph = "\uE946", Text = V("Tout se passe sur ton PC, sans Internet", "Everything runs on your PC, offline") });
            if (Pack.Busy) { rows.Add(new() { Glyph = "\uE896", Text = PackState(), Detail = L.Percent(Pack.Progress * 100) }); rows.Add(new() { Glyph = "\uE711", Text = L.T("Annuler"), Click = () => { Pack.Cancel(); panel?.Update(); } }); }
            else { rows.Add(new() { Glyph = "\uE896", Text = V("Installer le pack vocal", "Install the voice pack"), Detail = $"{VoicePack.Megabytes} {V("Mo", "MB")}", Click = InstallPack }); if (Pack.State.Length > 0) rows.Add(new() { Glyph = "\uE7BA", Text = PackState() }); }
            rows.Add(ClipRow()); return rows;
        }
        rows.Add(VToggle(V("Assistant activé", "Assistant on"), "\uE720", () => settings.Assistant, v => settings.Assistant = v)); if (!settings.Assistant) { rows.Add(ClipRow()); rows.Add(new() { Glyph = "\uE74D", Text = V("Supprimer le pack vocal", "Remove the voice pack"), Click = () => { Pack.Remove(); panel?.Update(); } }); return rows; }
        if (voiceBox?.MicDenied == true) rows.Add(Run(V("Autoriser le micro dans Windows", "Allow the microphone in Windows"), "\uE7BA", "ms-settings:privacy-microphone"));
        rows.Add(VToggle(V("Micro coupé", "Mic muted"), "\uEC54", () => settings.VoiceMute, v => settings.VoiceMute = v)); rows.Add(new() { Glyph = "\uE8D4", Text = V("S'entraîner à ma voix", "Train on my voice"), Detail = settings.VoicePrint is null ? V("Conseillé", "Recommended") : V("Fait", "Done"), Click = StartLesson }); rows.Add(new() { Glyph = "\uE897", Text = V("Tout ce que je peux dire", "Everything I can say"), Click = () => Open(new("voice-help", panel!.Anchor, 380, HelpRows)) });
        rows.Add(Go(V("Voix et caractère", "Voice and character"), "\uE77B", V($"Voix {settings.VoiceId + 1}", $"Voice {settings.VoiceId + 1}"), "voice-char", CharRows)); rows.Add(Go(V("Écoute", "Listening"), "\uE7F6", settings.VoiceName, "voice-ear", EarRows)); rows.Add(Go(V("Apparence", "Appearance"), "\uE771", L.T(OrbPlaces.First(p => p.Id == settings.OrbPlace).Name), "voice-look", OrbRows)); rows.Add(Go(V("Mes phrases", "My phrases"), "\uE8BD", settings.VoicePhrases.Count > 0 ? $"{settings.VoicePhrases.Count}" : null, "voice-mine", PhraseRows)); rows.Add(ClipRow()); return rows;
    }
    string PackState() => L.English ? Pack.State switch { "Téléchargement du pack vocal…" => "Downloading the voice pack…", "Installation…" => "Installing…", "Annulé" => "Cancelled", "Pas de connexion" => "No connection", "Il faut 2,5 Go libres" => "2.5 GB of free space needed", "Le pack ne s'ouvre pas" => "The pack won't open", "Le pack est incomplet" => "The pack is incomplete", "Le pack est encore utilisé" => "The pack is still in use", "Un fichier reçu n'est pas le bon : rien n'a été installé" => "A received file is wrong: nothing was installed", var s => s } : Pack.State;
    void InstallPack() { if (TestPointer is not null) { Real("pack", () => { }); return; } _ = Pack.Install(ok => st.Post(() => { if (ok) { settings.Assistant = true; dirtySettings = true; voiceTry = 0; VoiceKeys(); StepVoice(); Tell(V("L'assistant vocal est prêt", "The voice assistant is ready")); } panel?.Update(); })); panel?.Update(); }
    void TryVoice() { voiceBox?.Hush(); orbSaid = V("Bonjour. Tous les systèmes sont opérationnels.", "Hello. All systems are operational."); OrbStay(5); voiceBox?.Say(orbSaid, L.Code); }
    static readonly (string Fr, string En)[] Dears = [("", ""), ("monsieur", "sir"), ("madame", "madam"), ("patron", "boss"), ("chef", "chief")];
    List<Row> CharRows() => [new() { Header = true, Text = V("Voix et caractère", "Voice and character") }, new() { Cells = Enumerable.Range(0, 5).Select(i => new Cell($"{i + 1}", () => { settings.VoiceId = i; SaveVoice(); TryVoice(); panel?.Update(); }, settings.VoiceId == i)).ToList() }, new() { Cells = Enumerable.Range(5, 5).Select(i => new Cell($"{i + 1}", () => { settings.VoiceId = i; SaveVoice(); TryVoice(); panel?.Update(); }, settings.VoiceId == i)).ToList() },
        new() { Glyph = "\uE946", Text = V("Voix créée par une IA. 10 : la plus grave", "AI-made voice. 10: the deepest") }, new() { Glyph = "\uE768", Text = V("Écouter", "Listen"), Click = TryVoice }, new() { Glyph = "\uE916", Text = V("Vitesse de la voix", "Voice speed") }, Bar("", 0.8f, 1.4f, 0.02f, () => settings.VoicePace, v => settings.VoicePace = v), new() { Glyph = "\uE767", Text = V("Force de la voix", "Voice volume") }, Bar("", 0.1f, 1.2f, 0.05f, () => settings.VoiceLoud, v => settings.VoiceLoud = v),
        VToggle(V("Répond à voix haute", "Speaks out loud"), "\uE720", () => settings.VoiceSpeak, v => settings.VoiceSpeak = v), VToggle(V("Réponses courtes", "Short answers"), "\uE8BD", () => settings.VoiceShort, v => settings.VoiceShort = v), new() { Glyph = "\uE77B", Text = V("Il m'appelle", "It calls me"), Detail = settings.VoiceDear.Length == 0 ? V("Rien", "Nothing") : settings.VoiceDear, Click = () => { int i = Array.FindIndex(Dears, d => d.Fr == settings.VoiceDear || d.En == settings.VoiceDear); var d = Dears[(i + 1) % Dears.Length]; settings.VoiceDear = V(d.Fr, d.En); SaveVoice(); panel?.Update(); } }];
    static readonly string[] CallNames = ["Jarvis", "Friday", "Nova", "Atlas", "Oscar"];
    List<Row> EarRows() => [new() { Header = true, Text = V("Écoute", "Listening") }, new() { Glyph = "\uE77B", Text = V("Son nom", "Its name"), Detail = settings.VoiceName, Click = () => { typed = settings.VoiceName; Ask(new Panel("voice-name", panel!.Anchor, 340, NameRows)); } }, new() { Glyph = "\uE9E9", Text = V("Facilité à répondre à son nom", "How easily it answers to its name") }, Bar("", 0, 1, 0.05f, () => settings.VoiceEase, v => settings.VoiceEase = v),
        VToggle(V("Seulement ma voix", "Only my voice"), "\uE72E", () => settings.VoiceMine, v => { if (v && settings.VoicePrint is null) Tell(V("Entraîne-moi d'abord à ta voix", "Train me on your voice first")); else settings.VoiceMine = v; }), VToggle(V("Enchaîner sans redire son nom", "Follow up without its name"), "\uE8BD", () => settings.VoiceFollow, v => settings.VoiceFollow = v), VToggle(V("Baisser la musique quand je parle", "Lower the music when I talk"), "\uE8D6", () => settings.VoiceDuck, v => settings.VoiceDuck = v), VToggle(V("Actif pendant les jeux", "On during games"), "\uE7FC", () => settings.VoiceGames, v => settings.VoiceGames = v), VToggle(V("Raccourci Ctrl + Alt + J", "Shortcut Ctrl + Alt + J"), "\uE765", () => settings.VoiceKey, v => settings.VoiceKey = v), VToggle(V("Réponses Wikipédia (Internet)", "Wikipedia answers (Internet)"), "\uE774", () => settings.VoiceWeb, v => settings.VoiceWeb = v),
        new() { Glyph = "\uE74D", Text = V("Oublier ma voix", "Forget my voice"), Click = () => { settings.VoicePrint = null; settings.VoiceMine = false; settings.VoiceHeard = []; settings.VoiceFixes = []; SaveVoice(); Tell(V("J'ai oublié ta voix", "I forgot your voice")); panel?.Update(); } }];
    List<Row> NameRows() => [new() { Header = true, Text = V("Son nom", "Its name") }, new() { Glyph = "\uE70F", Text = V("Tape un nom", "Type a name"), Input = () => typed }, .. CallNames.Select(c => new Row { Glyph = "\uE77B", Text = c, Selected = c == settings.VoiceName, Click = () => { typed = c; SaveName(); } }), new() { Glyph = "\uE73E", Text = L.T("Enregistrer"), Click = SaveName }];
    void SaveName() { string s = typed.Trim(); if (Words.Sound(s).Length < 3) { Tell(V("Il faut un nom plus long", "The name must be longer")); return; } settings.VoiceName = s.Length > 20 ? s[..20] : s; settings.VoiceHeard = []; SaveVoice(); Open(new("voice-ear", panel?.Anchor ?? layout.Bar.X, 340, EarRows)); }
    string phraseHeard = "";
    List<Row> PhraseRows() { List<Row> rows = [new() { Header = true, Text = V("Mes phrases", "My phrases") }, new() { Glyph = "\uE710", Text = V("Ajouter une phrase", "Add a phrase"), Click = () => { typed = phraseHeard = ""; Ask(new Panel("voice-say", panel!.Anchor, 360, SayRows)); } }]; if (settings.VoicePhrases.Count == 0) rows.Add(new() { Glyph = "\uE946", Text = V("Ex. « à table » → éteins l'écran…", "E.g. “break time” → pause the music") }); rows.AddRange(settings.VoicePhrases.Select(p => new Row { Glyph = "\uE74D", Text = p.Heard, Detail = p.Means, Click = () => { settings.VoicePhrases.Remove(p); SaveVoice(); panel?.Update(); } })); return rows; }
    List<Row> SayRows() => [new() { Header = true, Text = phraseHeard.Length == 0 ? V("Ce que tu diras", "What you will say") : V("Ce qu'il fera", "What it will do") }, new() { Glyph = "\uE70F", Text = phraseHeard.Length == 0 ? V("Ex. on se motive", "E.g. let's go") : V("Ex. lance Spotify puis monte le son", "E.g. open Spotify then volume up"), Input = () => typed }, new() { Glyph = "\uE73E", Text = phraseHeard.Length == 0 ? V("Suivant", "Next") : L.T("Enregistrer"), Click = NextPhrase }];
    void NextPhrase() { string s = typed.Trim(); if (s.Length < 3) return; if (phraseHeard.Length == 0) { phraseHeard = s; typed = ""; panel?.Update(); return; } if (System.Text.RegularExpressions.Regex.Split(Words.Clean(s), " (?:puis|then) ").Any(x => VoiceOrders.Parse(x) is null)) { Tell(V("Je ne comprends pas cet ordre", "I don't understand that order")); return; } settings.VoicePhrases.RemoveAll(p => p.Heard == phraseHeard); settings.VoicePhrases.Add(new() { Heard = phraseHeard, Means = s }); SaveVoice(); Open(new("voice-mine", panel?.Anchor ?? layout.Bar.X, 340, PhraseRows)); }
    bool VoiceEnter() { if (panel is { Id: "voice-name" }) SaveName(); else if (panel is { Id: "voice-say" }) NextPhrase(); else return false; return true; }
    List<Row> HelpRows() {
        List<Row> rows = [new() { Header = true, Text = V($"Dis « {settings.VoiceName} », puis…", $"Say “{settings.VoiceName}”, then…") }]; void A(string g, string fr, string en) => rows.Add(new() { Glyph = g, Text = V(fr, en) });
        A("\uE714", "enregistre les 30 dernières secondes", "clip the last 30 seconds"); A("\uE722", "fais une capture d'écran", "take a screenshot"); A("\uE71D", "ouvre Discord · ferme Spotify", "open Discord · close Spotify"); A("\uE767", "monte le son · volume à 40 · baisse Discord à 20", "volume up · volume to 40 · set Discord to 20"); A("\uE8D6", "pause · musique suivante · c'est quoi ce titre", "pause · next song · what's this song"); A("\uE916", "minuteur de 10 minutes · quelle heure est-il", "timer for 10 minutes · what time is it");
        A("\uE706", "baisse la luminosité · météo · batterie", "brightness down · weather · battery"); A("\uE7E8", "éteins le PC dans une heure · mets en veille", "shut down the PC in one hour · go to sleep"); A("\uE72E", "verrouille · redémarre le PC", "lock · restart the PC"); A("\uE701", "coupe le Wi-Fi · active le Bluetooth", "turn off Wi-Fi · turn on Bluetooth"); A("\uE7ED", "ne pas déranger · j'ai des messages ?", "do not disturb · any messages?"); A("\uE7FC", "mode jeu · mode cinéma · bonne nuit", "game mode · movie mode · good night"); A("\uE7C4", "affiche le bureau · réduis · mets à gauche", "show desktop · minimize · snap left");
        A("\uE70F", "écris bonjour · note acheter du pain", "type hello · take a note buy bread"); A("\uE774", "cherche un clip sur YouTube", "search a song on YouTube"); A("\uE8EF", "combien font 12 fois 8 · c'est quoi un trou noir", "how much is 12 times 8 · what is a black hole"); A("\uE790", "barre en rouge · tableau de bord", "make the bar red · show the dashboard"); A("\uE76E", "lance pong · fais jouer le chat · une blague", "start pong · play with the cat · a joke"); A("\uE710", "… puis … pour enchaîner", "… then … to chain orders"); return rows;
    }
    Row ClipRow() => Go(V("Clips de l'écran", "Screen clips"), "\uE714", settings.Clips ? $"{settings.ClipSeconds} s" : L.T("Non"), "clips-set", ClipSetRows);
    List<Row> ClipSetRows() {
        List<Row> rows = [new() { Header = true, Text = V("Clips de l'écran", "Screen clips"), Detail = replayWhy.Length > 0 ? V("En panne", "Not working") : replay is not null ? V("Prêt", "Ready") : null }, VToggle(V("Garder les dernières secondes", "Keep the last seconds"), "\uE714", () => settings.Clips, v => { settings.Clips = v; replayWhy = ""; })];
        if (!settings.Clips) { rows.Add(new() { Glyph = "\uE946", Text = V("Gardé en mémoire, rien sur le disque", "Kept in memory, nothing on disk") }); return rows; }
        rows.Add(new() { Cells = new[] { 15, 30, 60, 120 }.Select(s => new Cell($"{s} s", () => { settings.ClipSeconds = s; RestartReplay(); SaveVoice(); panel?.Update(); }, settings.ClipSeconds == s)).ToList() }); rows.Add(new() { Cells = new[] { 30, 60 }.Select(s => new Cell(V($"{s} images/s", $"{s} fps"), () => { settings.ClipFps = s; RestartReplay(); SaveVoice(); panel?.Update(); }, settings.ClipFps == s)).ToList() });
        rows.Add(new() { Glyph = "\uE74E", Text = V("Enregistrer maintenant", "Save now"), Detail = "Ctrl + Alt + K", Click = () => { ClosePanel(); Do(new("clip")); } }); rows.Add(VToggle(V("Avec ma voix", "With my voice"), "\uE720", () => settings.ClipMic, v => { settings.ClipMic = v; RestartReplay(); })); rows.Add(new() { Glyph = "\uE8B7", Text = V("Ouvrir le dossier des clips", "Open the clips folder"), Click = () => { ClosePanel(); Real("dossier clips", () => { Directory.CreateDirectory(Replay.Folder); Apps.Open(Replay.Folder); }); } }); return rows;
    }
}
