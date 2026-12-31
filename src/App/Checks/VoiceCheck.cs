using System.Diagnostics;
using LiquidWindows.Core;
using LiquidWindows.Glass;
using LiquidWindows.Shell;
using LiquidWindows.SystemState;
using LiquidWindows.Tools;
using LiquidWindows.Ui;
using LiquidWindows.Voice;
using Vortice.Direct3D11;

namespace LiquidWindows.Checks;

/// Essais de l'assistant : clip de l'ecran, ecoute et parole.
static class VoiceCheck {
    static int bad; static void Ok(bool good, string what) { if (!good) bad++; Console.WriteLine((good ? "ok    " : "ECHEC ") + what); }
    /// Garde douze secondes d'ecran, enregistre les huit dernieres dans `dir`, et mesure ce que ca coute.
    public static int Clip(string dir, string how = "") {
        Replay.TestSoft = how == "logiciel";
        string why = ""; using var r = new Replay(20, how == "60" ? 60 : 30, how == "micro", e => why = e); var p = Process.GetCurrentProcess(); Thread.Sleep(3000); p.Refresh(); var cpu = p.TotalProcessorTime; var w = Stopwatch.StartNew(); Thread.Sleep(10500); p.Refresh(); double load = (p.TotalProcessorTime - cpu).TotalSeconds / w.Elapsed.TotalSeconds / Environment.ProcessorCount * 100;
        Ok(why == "", $"l'ecran est garde ({r.Held:0.0} s) {why}"); Console.WriteLine($"      processeur {load:0.0} %, memoire {p.WorkingSet64 / 1048576} Mo, images perdues {r.Dropped}"); w.Restart();
        try { string f = r.Save(12, dir).GetAwaiter().GetResult(); Ok(new FileInfo(f).Length > 20000, $"clip en {w.Elapsed.TotalSeconds:0.0} s : {f} ({new FileInfo(f).Length / 1024} Ko)"); } catch (Exception e) { Ok(false, "clip : " + e); }
        Console.WriteLine(bad == 0 ? "CLIP OK" : $"{bad} ECHEC(S)"); return bad;
    }
    /// Garde l'ecran 80 secondes : la memoire doit se stabiliser.
    public static int Leak() { using var r = new Replay(20, 30, false, e => Ok(false, e)); var p = Process.GetCurrentProcess(); var l = new List<long>(); for (int i = 0; i < 8; i++) { Thread.Sleep(6000); p.Refresh(); l.Add(p.PrivateMemorySize64 / 1048576); } Console.WriteLine("      " + string.Join(" ", l) + " Mo"); Ok(l[7] - l[4] < 40, "la memoire se stabilise"); return bad; }
    /// Ecoute et parole, sans micro ni haut-parleur : une voix de synthese dit les ordres, le moteur doit les comprendre. `folder` : le pack vocal.
    public static int Engine(string folder, bool quick = false) {
        var pack = new VoicePack(folder); Ok(pack.Ready, "pack complet"); if (!pack.Ready) return 1; var got = new System.Collections.Concurrent.ConcurrentQueue<Heard>(); float[]? made = null; int rate = 0; var me = Process.GetCurrentProcess(); var w = Stopwatch.StartNew();
        using var e = new VoiceEngine(pack, h => { if (!h.Partial) got.Enqueue(h); }, () => { }, true) { TestPlay = (x, r) => { made = made is null ? x : made.Concat(x).ToArray(); rate = r; } }; while (e.State is VoiceState.Off or VoiceState.Loading) Thread.Sleep(20); Ok(e.State == VoiceState.Waiting, $"pret en {w.Elapsed.TotalSeconds:0.0} s {e.Trouble}");
        float[] Spoken(string t, string lang, int voice) { made = null; e.Voice = voice; e.Say(t, lang); var c = Stopwatch.StartNew(); while (made is null && c.ElapsedMilliseconds < 15000) Thread.Sleep(10); while (e.Speaking) Thread.Sleep(10); Thread.Sleep(320); var x = made!; int n = (int)((long)x.Length * 16000 / rate); var y = new float[n + 24000]; double k = (double)rate / 16000; for (int i = 0; i < n; i++) { double s = 0; int c0 = 0; for (int j = (int)(i * k); j < Math.Min(x.Length, (int)((i + 1) * k) + 1); j++) { s += x[j]; c0++; } y[i + 4000] = c0 > 0 ? (float)(s / c0) : 0; } return y; }
        List<Heard> Hear(float[] y) { got.Clear(); for (int i = 0; i < y.Length; i += 1600) { e.Feed(y[i..Math.Min(y.Length, i + 1600)]); Thread.Sleep(25); } var c = Stopwatch.StartNew(); while (e.Late > 0 && c.ElapsedMilliseconds < 8000) Thread.Sleep(10); Thread.Sleep(900); return got.ToList(); }
        (string T, string L, string Id)[] all = [("Jarvis, enregistre les trente dernières secondes.", "fr", "clip"), ("Jarvis, ouvre Discord.", "fr", "ouvrir"), ("Jarvis, monte le son.", "fr", "son-plus"), ("Jarvis, mets un minuteur de dix minutes.", "fr", "minuteur"), ("Jarvis, quelle heure est-il ?", "fr", "heure"), ("Jarvis, musique suivante.", "fr", "suivant"), ("Jarvis, éteins le PC.", "fr", "eteindre"), ("Jarvis, clip the last thirty seconds.", "en", "clip"), ("Jarvis, open Spotify.", "en", "ouvrir"), ("Jarvis, what time is it?", "en", "heure")];
        if (quick) all = all[..1]; int good = 0; foreach (var (t, l, id) in all) { e.Close(); var r = Hear(Spoken(t, l, 2)); var o = r.Count > 0 ? VoiceOrders.Parse(r[^1].Rest) : null; bool yes = o?.Id == id; if (yes) good++; Console.WriteLine($"      {(yes ? "compris" : "RATE   ")} {t} -> {(r.Count > 0 ? r[^1].Text : "(rien)")} = {o}"); } Ok(good >= all.Length * 8 / 10, $"{good} ordres compris sur {all.Length}");
        e.Close(); Ok(Hear(Spoken("Hier soir, on a mangé des pâtes devant un bon film.", "fr", 2)).Count == 0, "une phrase sans son nom est ignoree"); e.Expect(30); var follow = Hear(Spoken("Baisse un peu le volume.", "fr", 2)); Ok(follow.Count > 0 && VoiceOrders.Parse(follow[^1].Rest)?.Id == "son-moins", "il enchaine sans son nom : " + string.Join(" / ", follow.Select(x => x.Text))); e.Close();
        // Empreinte de la voix : la bonne passe, une autre non.
        e.Training = true; var p = new List<float[]>(); foreach (var t in new[] { "Jarvis, monte le son.", "Jarvis, ouvre Discord.", "Jarvis, fais une capture d'écran." }) { Hear(Spoken(t, "fr", 2)); if (e.lastPrint is { } x) p.Add(x); } e.Training = false; Ok(p.Count == 3, "trois empreintes prises"); var mean = new float[p[0].Length]; foreach (var x in p) for (int i = 0; i < mean.Length; i++) mean[i] += x[i]; e.Print = VoiceEngine.Unit(mean); e.OnlyMine = true;
        e.Close(); var mine = Hear(Spoken("Jarvis, mets la musique suivante.", "fr", 2)); Ok(mine.Count > 0, $"ma voix passe ({(mine.Count > 0 ? mine[^1].Mine : -1):0.00})"); e.Close(); Ok(Hear(Spoken("Jarvis, mets la musique suivante.", "fr", 9)).Count == 0, "une autre voix est refusee");
        me.Refresh(); var cpu = me.TotalProcessorTime; w.Restart(); for (int i = 0; i < 50; i++) { e.Feed(new float[1600]); Thread.Sleep(100); } me.Refresh(); Console.WriteLine($"      au repos : processeur {(me.TotalProcessorTime - cpu).TotalSeconds / w.Elapsed.TotalSeconds / Environment.ProcessorCount * 100:0.0} %, memoire {me.WorkingSet64 / 1048576} Mo"); Console.WriteLine(bad == 0 ? "VOIX OK" : $"{bad} ECHEC(S)"); return bad;
    }
    /// Ce que l'assistant comprend d'un fichier son (16 kHz, une voie).
    public static int Listen(string folder, string wav) {
        using var e = new VoiceEngine(new VoicePack(folder), h => { if (!h.Partial) Console.WriteLine($"      entendu : {h.Text}"); }, () => { }, true) { Training = true }; while (e.State is VoiceState.Off or VoiceState.Loading) Thread.Sleep(20); var b = File.ReadAllBytes(wav)[44..]; var x = new float[b.Length / 2 + 16000]; for (int i = 0; i < b.Length / 2; i++) x[i] = BitConverter.ToInt16(b, 2 * i) / 32768f;
        for (int i = 0; i < x.Length; i += 1600) { e.Feed(x[i..Math.Min(x.Length, i + 1600)]); Thread.Sleep(15); } while (e.Late > 0) Thread.Sleep(20); Thread.Sleep(1500); return 0;
    }
    /// Actions, reponses et dessin de l'assistant, sur une barre d'essai : aucune vraie action, ni micro.
    public static int Orb() {
        Directory.CreateDirectory("out"); var dir = Directory.CreateTempSubdirectory("lw"); L.Set("fr"); var settings = new Settings { Pinned = Apps.ImportPins(), Announce = false, Clipboard = false, City = new("Paris", "Île-de-France", 48.85, 2.35), Assistant = false, OrbHue = 0.53f };
        using var st = new Stage(); using var native = new NativeTaskbar(); using var sys = new SystemMonitor(); using var media = new MediaWatcher("LiquidWindows"); using var widgets = new WidgetData(); using var updates = new Updater(() => false); using var apps = new Apps(settings.Pinned); int w = st.Win.Bounds.Width, h = st.Win.Bounds.Height; var back = new int[w * h]; for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) back[y * w + x] = UiCheck.Backdrop(x, y, false);
        using var tex = st.Dev.CreateTexture2D(Gpu.Desc(w, h, BindFlags.ShaderResource)); st.TestSource = tex; st.Dev.ImmediateContext.UpdateSubresource(back, tex, 0, (uint)w * 4); using var tray = new Tray { Items = [] }; using var ui = new BarUi(st, apps, settings, Path.Combine(dir.FullName, "reglages.json"), native, sys, media, widgets, updates, false, tray); ui.TestPointer = new(-1, -1); ui.TestBass = ui.TestVoice = 0; string? shot = null; var saved = new ManualResetEventSlim();
        st.AfterFrame = () => { if (shot is null) return; UiCheck.Save(Gpu.Read(st.Dev, st.Win.Buffer), back, w, h, $"out/{shot}.png"); shot = null; saved.Set(); }; void Shoot(string n) { saved.Reset(); st.Post(() => shot = n); if (!saved.Wait(3000)) Ok(false, "photo " + n); } T On<T>(Func<T> f) => UiCheck.On(st, f);
        new Thread(() => {
            try {
                var did = new List<string>(); string said = ""; st.Post(() => { ui.TestSession = did.Add; ui.TestSay = s => said = s; ui.TestStart = a => did.Add("lance " + a.Name); }); Thread.Sleep(600);
                (string Say, bool Good) Tell(string s) { said = ""; did.Clear(); On(() => { ui.OnHeard(new(s, Words.Plain(s), true, -1)); return 0; }); return (said, said.Length > 0); }
                st.Post(() => ui.TestOrb = (VoiceState.Listening, 0.5f)); var t = Tell("quelle heure est-il"); Ok(t.Say.StartsWith("Il est "), "heure : " + t.Say); Thread.Sleep(900); Ok(On(() => ui.Orb.W > 100 && !st.Wanted), "il apparait sans la barre"); Shoot("orbe-petit");
                Tell("éteins le PC"); Ok(said.Contains("confirmes") && did.Count == 0, "eteindre : " + said); Tell("non"); Thread.Sleep(2600); Ok(did.Count == 0, "non : rien ne s'eteint"); Tell("éteins le PC"); Tell("oui"); Thread.Sleep(2600); Ok(did.Contains("eteindre"), "oui : il eteint (faux)");
                Tell("minuteur de dix minutes"); Ok(On(() => settings.TimerEnd is not null) && said.Contains("10 minutes"), "minuteur : " + said); Tell("annule le minuteur"); Ok(On(() => settings.TimerEnd is null), "minuteur annule : " + said); Tell("clip les 30 dernières secondes"); Ok(did.Contains("clip 30"), "clip : " + string.Join(",", did));
                Tell("ouvre youtube"); Ok(did.Any(d => d.Contains("youtube")), "site : " + string.Join(",", did)); Tell("ouvre les téléchargements"); Ok(did.Any(d => d.Contains("Downloads")), "dossier : " + string.Join(",", did)); string app = On(() => { apps.Refresh(); return apps.Entries[0].Name; }); Tell("ouvre " + app); Ok(did.Count > 0, $"appli {app} : " + string.Join(",", did));
                Tell("éteins le PC dans une heure"); Ok(did.Count == 0 && said.Contains("1 heure"), "extinction : " + said); Tell("annule l'extinction"); Ok(said.Contains("annulée"), said); Tell("mets la barre en rouge"); Ok(On(() => settings.Theme == "colore"), "couleur : " + said); st.Post(() => { settings.Theme = "verre"; }); Tell("combien font 12 fois 8"); Ok(said.Contains("96"), "calcul : " + said); Tell("note acheter du pain"); Ok(On(() => settings.Note).Contains("pain"), "note : " + said);
                On(() => { ui.OnHeard(new("Jarvis, écris j'ai déjà mangé, puis à tout à l'heure.", "ecris j ai deja mange puis a tout a l heure", true, -1)); return 0; }); Ok(did.Contains("ecrire j'ai déjà mangé, puis à tout à l'heure."), "dictee : " + string.Join(",", did)); did.Clear(); On(() => { ui.OnHeard(new("Écris bonjour à tous, Jarvis.", "ecris bonjour a tous", true, -1)); return 0; }); Ok(did.Contains("ecrire bonjour à tous"), "son nom a la fin n'est pas ecrit : " + string.Join(",", did)); said = ""; On(() => { ui.OnHeard(new("il fait beau dehors les amis", "il fait beau dehors les amis", false, -1)); return 0; }); Ok(On(() => ui.OrbSays).Contains("pas compris"), "bruit autour : un mot a l'ecran, sans parler"); Tell("mode jeu"); Ok(On(() => settings.Clips), "mode : " + said); Tell("minuteur de cinq minutes puis musique suivante"); Ok(On(() => settings.TimerEnd is not null) && said.Contains("suivant"), "deux ordres : " + said); Tell("annule le minuteur"); Tell("blablabla machin truc"); Ok(said.Length > 0 && did.Count == 0, "inconnu : " + said);
                st.Post(() => { settings.VoicePhrases.Add(new() { Heard = "on se motive", Means = "ouvre youtube" }); }); Tell("on se motive"); Ok(did.Any(d => d.Contains("youtube")), "phrase a soi : " + string.Join(",", did));
                On(() => { ui.OnHeard(new("Jarvis enregistre les trente", "enregistre les trente", true, -1, true)); return 0; }); Thread.Sleep(700); Shoot("orbe-paroles"); st.Post(() => ui.TestOrb = (VoiceState.Speaking, 0.85f)); Tell("tableau de bord"); Thread.Sleep(1800); Ok(said.Contains("Processeur"), "tableau : " + said); Thread.Sleep(300); Shoot("orbe-tableau");
                Thread.Sleep(300); st.Post(ui.Appear); Thread.Sleep(900); Tell("bonjour"); Thread.Sleep(800); Shoot("orbe-barre"); st.Post(() => { L.Set("en"); settings.Language = "en"; }); Tell("what time is it"); Ok(said.StartsWith("It's "), "anglais : " + said); Tell("tell me a joke"); Thread.Sleep(900); Shoot("orbe-anglais"); st.Post(() => { L.Set("fr"); settings.Language = "fr"; ui.TestPointer = new(-1, -1); });
                Thread.Sleep(16000); Ok(On(() => ui.Orb.W == 0), "il s'en va tout seul");
            } catch (Exception e) { Ok(false, "essai : " + e); }
            st.Post(st.Quit);
        }) { IsBackground = true }.Start(); st.Run(); Console.WriteLine(bad == 0 ? "ORBE OK" : $"{bad} ECHEC(S)"); return bad;
    }
}
