# Liquid Windows: a liquid glass taskbar for Windows 11

Liquid Windows is a free taskbar for Windows 11 made of live liquid glass. It takes the place of the Windows taskbar, bends whatever is behind it in real time, and brings the original back when you quit.

**[Download the latest version](https://github.com/liquidwindows/Liquid-glass/releases/latest)** · [Version française](#en-français)

![Liquid Windows on a Windows 11 desktop: weather widget, taskbar and music player in liquid glass (image from the promo video)](apercu-62.jpg)

## What it does

- **Live glass:** windows, videos and animated wallpapers bend behind the bar as they move.
- **Apps:** pinned and open apps, live window previews, drag to reorder, message badges.
- **Music player:** cover, title and controls for Spotify and other Windows media players. The bar's outline takes the colours of the cover, and lyrics can light up word by word.
- **Full-screen player:** cover, lyrics and controls on the whole screen, with a ring equalizer and particles. You can move every element, change fonts, colours and background, or use it as a music screen saver.
- **App search:** type a few letters to open an app.
- **Controls:** sound, volume per app, brightness, network and battery in one panel, with a low battery alert.
- **Widgets:** weather, clock, CPU and memory, notes, calendar and timer.
- **Style:** light, dark, coloured and neon themes you can share as a small file.
- **Game mode:** effects and screen capture stop in full screen.

![The glass music player bending the large letters behind it (image from the promo video)](apercu-14.jpg)

## Install

1. Download `LiquidWindows-….zip` from the [latest release](https://github.com/liquidwindows/Liquid-glass/releases/latest), not "Source code".
2. Extract the whole folder.
3. Open `LiquidWindows.exe`, then touch the bottom of the screen with the mouse.

To quit, right-click the ⊞ button and choose **Quit**. The full guide is in the app folder (`READ-ME.md`).

The app is in English and French. It follows the language of Windows, and you can change it in "Settings", then "Langue / Language".

## Common questions

### Is Liquid Windows free?

Yes. There is no paid version and no account to create.

### Does it slow the PC down?

On the laptop it was built on (integrated AMD Radeon graphics, December 2026), the bar held 60 frames per second and added about 14% GPU load while visible. Hidden, an earlier version used 0.04% of the processor. Your PC may differ.

### Does it change Windows system files?

No. It hides the Windows taskbar while it runs. A small companion program brings the taskbar back if Liquid Windows crashes or freezes.

### Why does Windows or my antivirus show a warning?

The app is not signed with a paid certificate, so Windows may warn you on first launch. Avast has also flagged some versions by their behaviour. If your antivirus reacts, have it scan the file before you allow it.

### What does it send over the internet?

- It checks GitHub for updates. You can turn this off.
- Weather sends the city you type and its rounded position to Open-Meteo.
- Lyrics are off by default. If you turn them on, the title, artist and length of each song go to LRCLIB.

Your screen, sound and clipboard are never sent.

### Can I show it in a recording or a stream?

Yes, with the option "Visible in recordings". The glass then shows a still image of the background instead of a live one.

### What are its limits?

It works on one screen. Protected video, such as Netflix, can look black through the glass. It has been tested on Windows 11 only.

---

## En français

Liquid Windows est une barre des tâches gratuite en verre liquide pour Windows 11. Elle prend la place de la barre de Windows, déforme en direct ce qui passe derrière elle, et rend la barre d'origine quand tu la quittes.

**[Télécharger la dernière version](https://github.com/liquidwindows/Liquid-glass/releases/latest)** : prends `LiquidWindows-….zip`, extrais tout le dossier, puis ouvre `LiquidWindows.exe`. Touche le bas de l'écran avec la souris pour faire monter la barre.

- **Applis :** aperçu des fenêtres en direct, icônes à ranger, pastilles de messages.
- **Musique :** lecteur pour Spotify et d'autres, contours aux couleurs de la pochette, paroles mot par mot.
- **Plein écran :** pochette, paroles et commandes sur tout l'écran, avec égaliseur rond et particules. Tout se déplace et se personnalise, et il peut servir d'écran de veille musical.
- **Pratique :** recherche d'applis, alerte de batterie, volume par appli, météo, calendrier, minuteur, notes.
- **Style :** thèmes clair, sombre, coloré et néon, à partager entre amis.

L'appli est en français et en anglais. Elle suit la langue de Windows, et tu peux la changer dans « Réglages », puis « Langue / Language ».

L'appli n'est pas signée : Windows ou ton antivirus peut afficher un avertissement. Dans ce cas, fais analyser le fichier avant de l'autoriser. Le mode d'emploi complet est dans le dossier de l'appli (`LISEZ-MOI.md`).
