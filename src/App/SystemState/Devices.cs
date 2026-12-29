using System.Runtime.InteropServices;
using Windows.Devices.Enumeration;
using Windows.Devices.Radios;
using Windows.Media.Devices;

namespace LiquidWindows.SystemState;

sealed record Speaker(string Id, string Name, bool Used);
/// Sorties du son, Wi-Fi et Bluetooth. Lus hors du thread d'affichage, seulement quand leur panneau est ouvert.
sealed class Devices(Action changed) {
    public volatile IReadOnlyList<Speaker> Speakers = []; volatile IReadOnlyList<Radio> radios = []; volatile Dictionary<RadioKind, bool> on = new(); int busy; long readAt = -10000; volatile bool again;
    public bool? this[RadioKind k] => on.TryGetValue(k, out var v) ? v : null;
    public void Refresh(bool now = false) {
        if (!now && Environment.TickCount64 - Volatile.Read(ref readAt) < 1500) return; if (Interlocked.Exchange(ref busy, 1) == 1) { again |= now; return; }
        Task.Run(async () => {
            try {
                do {
                    again = false;
                    try { string used = MediaDevice.GetDefaultAudioRenderId(AudioDeviceRole.Default); Speakers = (await DeviceInformation.FindAllAsync(DeviceClass.AudioRender)).Where(d => d.IsEnabled).Select(d => new Speaker(d.Id, d.Name, d.Id == used)).ToList(); } catch (Exception e) { Console.Error.WriteLine($"sorties du son : 0x{e.HResult:X8}"); }
                    try { var all = await Radio.GetRadiosAsync(); radios = all; on = all.Where(r => r.State != RadioState.Disabled).GroupBy(r => r.Kind).ToDictionary(g => g.Key, g => g.Any(r => r.State == RadioState.On)); } catch (Exception e) { Console.Error.WriteLine($"radios : 0x{e.HResult:X8}"); }
                } while (again);
            } finally { Volatile.Write(ref readAt, Environment.TickCount64); busy = 0; changed(); }
        });
    }
    public void Switch(RadioKind k, bool want) {
        on = new(on) { [k] = want }; Task.Run(async () => {
            try { if (await Radio.RequestAccessAsync() == RadioAccessStatus.Allowed) foreach (var r in radios.Where(r => r.Kind == k)) await r.SetStateAsync(want ? RadioState.On : RadioState.Off); } catch (Exception e) { Console.Error.WriteLine($"radio {k} : 0x{e.HResult:X8}"); }
            await Task.Delay(400); Refresh(true);
        });
    }
    /// Windows n'a pas d'API publique pour cela : la meme interface que son panneau du son, comme le font les autres reglages de volume.
    public void Use(Speaker s) {
        Speakers = Speakers.Select(x => x with { Used = x.Id == s.Id }).ToList();
        Task.Run(() => {
            object? o = null; try {
                int a = s.Id.IndexOf("MMDEVAPI#", StringComparison.OrdinalIgnoreCase), b = s.Id.LastIndexOf('#'); if (a < 0 || b <= a + 9) return; string id = s.Id[(a + 9)..b];
                o = Activator.CreateInstance(Type.GetTypeFromCLSID(new("870af99c-171d-4f9e-af0d-e63df40c2bc9"))!); for (int role = 0; role < 3; role++) { int r = ((IPolicyConfig)o!).SetDefault(id, role); if (r != 0) Console.Error.WriteLine($"sortie du son : 0x{r:X8}"); }
            } catch (Exception e) { Console.Error.WriteLine($"sortie du son : 0x{e.HResult:X8}"); } finally { if (o is not null) Marshal.ReleaseComObject(o); }
            Refresh(true);
        });
    }
    [ComImport, Guid("f8679f50-850a-41cf-9c72-430f290290c8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IPolicyConfig { void A(); void B(); void C(); void D(); void E(); void F(); void G(); void H(); void I(); void J(); [PreserveSig] int SetDefault([MarshalAs(UnmanagedType.LPWStr)] string id, int role); }
}
