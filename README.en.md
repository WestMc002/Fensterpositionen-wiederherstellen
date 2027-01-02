# Fensterpositionen wiederherstellen (Restore window positions)

[Deutsche Fassung](README.md) · **English**

<table>
  <tr>
    <td><img src="Screenshots/hell.png" alt="Main window, light mode"></td>
    <td><img src="Screenshots/dunkel.png" alt="Main window, dark mode"></td>
  </tr>
  <tr>
    <td align="center">Light</td>
    <td align="center">Dark</td>
  </tr>
</table>

Author: Günther Schoder · [www.westmc002.de](https://www.westmc002.de)

Small Windows tool that saves, aligns and restores the window positions of selected programs – in a Windows 11 design with light/dark mode and the Windows accent color.

The interface is available in German and English (Settings › General › Language).

## Features

- **Save and restore window positions** of selected programs. The program list lives in the configuration and can be extended; per program the position is taken from the open window, from its settings file (e.g. Discord, Task Manager) or from the registry (e.g. DU Meter, GPU-Z).
  - Programs that store their position in a settings file or in the registry are closed, their values are changed and the program is started again. A backup is made before every change.
  - Programs without such a file stay open; their window is measured and moved directly.
- **Add any program:** pick any open window (with a search box), its position and size are saved right away. Rename it, change its path or remove it with a right-click.
- **Only what you use:** programs that are not installed are not shown; others can be hidden with a right-click (and shown again the same way) or removed. Change the order by drag & drop or sort by name; programs can be put into collapsible groups (e.g. “Communication”) whose checkbox ticks all programs of the group at once. Groups can be moved and sorted on their own.
- **Programs with several windows:** windows can be added one by one by their title, e.g. the Steam main window and the friends list, which “Edges per program” then docks right next to it.
- **Export and import settings:** the whole configuration with program list, positions, edges and arrangements as a JSON file, e.g. as a backup or for another PC. The import shows a preview first with the full start command and write target of every program; start commands and write targets are only taken over if they already match this PC or the program is ticked in the preview, programs on network paths or behind reparse points and special cases (service restart, ending a scheduled task) are only taken over with their own switch, update settings, language and window stay local, and the current configuration is backed up before it is replaced.
- **Align windows** to the visible window edge: top, bottom, left, right, centred horizontally (“↔ Centre”) or vertically (“↕ Centre”), or “Automatic” with all edges you ticked for the program (top + bottom = full height, left + right = full width). The distance to the edge of the work area is adjustable (default 18 px). Invisible Windows borders and DPI scaling are taken into account. Your own programs have no edges preset – tick the ones you want. Each edge can get its own distance per program (e.g. left 1200 px), or take it from the window’s current position with “Measure”. An edge can also keep a distance to a neighbouring program instead of the screen edge (e.g. 18 px right of Discord). “Restore” applies these edges after restoring.
- **Align once:** click any open window (or pick it from the list of open windows) and align it without adding it to the list; nothing is saved. The page lists what was aligned recently.
- **Several arrangements**, e.g. “Work” and “Gaming”: each has its own positions and edges, switch with one click on the start page.
- **Restore without the window:** a desktop shortcut (from the arrangement menu) restores an arrangement minimised and closes again when everything worked – e.g. for the Startup folder.
- **Correction while starting:** saved alignment rules are re-applied while a program loads.
- Nothing is selected at start – only the checked programs are processed.
- Restart as administrator with one click (needed for programs running elevated).
- **Update check** against the GitHub releases (shortly after every start, or from the About window; switches under Settings › Updates); a newer version can be installed with one click (“Update now”) or automatically when the program is idle (“Update automatically”, off by default), settings are kept. Only **signed updates** are installed (signed manifest with SHA-256 of the ZIP); files are replaced atomically with a journal, and an interrupted update can be rolled back.
- **Log** in the window and as a daily log file (kept 30 days).
- **Navigation on the left** like in my other programs: “Programs”, “Edges per program” and “Align once” are pages in the main window; at the bottom “Settings” as a page of its own (General, Help and logs, Window, Updates, Backup and restore; with Save/Cancel) and “Exit”. Collapsible and pinnable.
- **Window size and position:** the window remembers its size, “maximised” and screen and starts centred on the last used screen; optionally “Remember window position”, “Default size” resets it.
- **German and English:** Settings › General › Language – Automatic (like Windows), Deutsch or English; applies after a restart. The log in the window follows the language; log files and technical details stay in German.
- Windows 11 design: light/dark mode and accent color follow Windows live; messages and questions in the same design.

## Installation

1. Download the ZIP file from the [Releases](https://github.com/WestMc002/Fensterpositionen-wiederherstellen/releases) and extract it to a folder of its own with write access (needed for the automatic update), e.g. `C:\Tools\Fensterpositionen wiederherstellen`.
2. Start `Fensterpositionen wiederherstellen.exe` with a double-click.

Requirements: Windows 10 or 11 with .NET Framework 4.x (included in Windows).

Data folder: `%LOCALAPPDATA%\Fensterpositionen wiederherstellen` (saved positions, backups, log files).

At first start no positions are saved yet: arrange your windows, check the programs and click “Save positions” first.

All programs are kept in a program list in `Positionen.json` (`_programme`); the program itself has no built-in programs. At first start the list is empty: add programs with “Add program” or import exported settings. Paths, process names and special cases (e.g. position in a settings file or the registry, service restart) can be adjusted there; the format is described in [Manual.txt](Manual.txt).

Full manual: [Manual.txt](Manual.txt) (German: [Anleitung.txt](Anleitung.txt)).

## Building from source

Run `Erstellen.bat` in the project folder. It

- compiles with the C# compiler of .NET Framework 4 (no other software needed),
- assigns the version number automatically (file version Major.Minor.Year.MonthDay; displayed and released as Major.Minor only, e.g. 2.78),
- offers “1 Nur Testbau” (test build, default after 10 seconds) or “2 Release” at the end: signed release package in `Release` (ZIP with the EXE, Anleitung.txt and Manual.txt plus the manifest; the private key stays outside the repository); the screenshots for this page (`--screenshots`, demo data) and the checks are then created in a test VM,
- backs up the project to `Backup`.

Self-test: `"Fensterpositionen wiederherstellen.exe" --self-test` (works only in the temp folder, result in `%TEMP%\Fensterpositionen wiederherstellen\Testergebnis.txt`).

## Screenshots

<table>
  <tr>
    <td><img src="Screenshots/ablauf-hell.png" alt="Aligning windows, light"></td>
    <td><img src="Screenshots/ablauf-dunkel.png" alt="Aligning windows, dark"></td>
  </tr>
  <tr><td colspan="2" align="center">Own program added, windows aligned</td></tr>
  <tr>
    <td><img src="Screenshots/kanten-hell.png" alt="Edges per program, light"></td>
    <td><img src="Screenshots/kanten-dunkel.png" alt="Edges per program, dark"></td>
  </tr>
  <tr><td colspan="2" align="center">Edges per program</td></tr>
  <tr>
    <td><img src="Screenshots/einmalig-hell.png" alt="Align once, light"></td>
    <td><img src="Screenshots/einmalig-dunkel.png" alt="Align once, dark"></td>
  </tr>
  <tr><td colspan="2" align="center">Align once</td></tr>
  <tr>
    <td><img src="Screenshots/hinzufuegen-hell.png" alt="Add program, light"></td>
    <td><img src="Screenshots/hinzufuegen-dunkel.png" alt="Add program, dark"></td>
  </tr>
  <tr><td colspan="2" align="center">Add any open window</td></tr>
  <tr>
    <td><img src="Screenshots/info-hell.png" alt="About window, light"></td>
    <td><img src="Screenshots/info-dunkel.png" alt="About window, dark"></td>
  </tr>
  <tr><td colspan="2" align="center">About window</td></tr>
</table>

The screenshots are created by the program itself from demo data (`--screenshots`, without personal data); they always show the German interface.

## Project structure
| Folder / file | Content |
|---|---|
| `Quellcode` | C# source code (interface texts in `Texte.cs`) |
| `Resources` | icon and logo |
| `Screenshots` | images for this page (demo view) |
| `Erstellen.bat` | build script |
| `Release` | signed release package (ZIP and manifest) |
| `Anleitung.txt` | manual (German) |
| `Manual.txt` | manual (English) |

## License

GNU General Public License v3.0 or later – [LICENSE](LICENSE).

© 2026 Günther Schoder

**Exception:** The GS logo (`Resources/GS-Logo.png`) is excluded from the GPL. All rights reserved; it may only be redistributed unchanged together with this program.

This project is not affiliated with or endorsed by Microsoft or the makers of the programs mentioned (DU Meter, TeamSpeak, Discord, GPU-Z, Steam). Windows is a trademark of Microsoft Corporation; all other names are trademarks of their respective owners.
