# Fensterpositionen wiederherstellen

**Deutsch** · [English version](README.en.md)

<table>
  <tr>
    <td><img src="Screenshots/hell.png" alt="Hauptfenster, hell"></td>
    <td><img src="Screenshots/dunkel.png" alt="Hauptfenster, dunkel"></td>
  </tr>
  <tr>
    <td align="center">Hell</td>
    <td align="center">Dunkel</td>
  </tr>
</table>

Autor: Günther Schoder · [www.westmc002.de](https://www.westmc002.de)

Kleines Windows-Werkzeug, das die Fensterpositionen ausgewählter Programme sichert, ausrichtet und wiederherstellt – im Windows-11-Design mit Hell/Dunkel und der Windows-Akzentfarbe.

## Funktionen

- **Fensterpositionen sichern und wiederherstellen** für ausgewählte Programme. Die Programmliste steht in der Konfiguration und lässt sich erweitern; je Programm wird die Position am offenen Fenster, in seiner Einstellungsdatei (z. B. Discord, Task-Manager) oder in der Registry (z. B. DU Meter, GPU-Z) gesichert.
  - Programme, die ihre Position in einer Einstellungsdatei oder der Registry speichern, werden beendet, die Werte geändert und das Programm wieder gestartet. Vor jeder Änderung wird eine Sicherung angelegt.
  - Programme ohne solche Datei bleiben offen; ihr Fenster wird direkt gemessen und verschoben.
- **Beliebige Programme hinzufügen:** ein geöffnetes Fenster auswählen (mit Suchfeld), Position und Größe werden gleich gespeichert. Umbenennen, Pfad ändern und entfernen per Rechtsklick.
- **Nur was du brauchst:** Programme, die nicht installiert sind, erscheinen nicht; andere lassen sich per Rechtsklick ausblenden (und genauso wieder anzeigen) oder entfernen. Die Reihenfolge lässt sich per Drag & Drop ändern oder nach Name sortieren; Programme lassen sich in einklappbare Gruppen ordnen (z. B. „Kommunikation“), deren Kästchen alle Programme der Gruppe auf einmal anhakt. Gruppen lassen sich verschieben und einzeln sortieren.
- **Programme mit mehreren Fenstern:** Fenster lassen sich einzeln über ihren Titel aufnehmen, z. B. das Steam-Hauptfenster und die Freundesliste, die dann per „Kanten je Programm“ direkt daneben angedockt wird.
- **Einstellungen exportieren und importieren:** die ganze Konfiguration mit Programmliste, Positionen, Kanten und Anordnungen als JSON-Datei, z. B. als Sicherung oder für einen anderen PC. Der Import zeigt erst eine Vorschau mit vollständigem Startbefehl und Schreibziel jedes Programms; Startbefehl und Schreibziel gelten nur, wenn sie schon so auf diesem PC stehen oder das Programm in der Vorschau angehakt ist, Programme mit Netzwerkpfad oder hinter Reparse Points und Sonderfälle (Dienst neu starten, geplante Aufgabe beenden) werden nur mit eigenem Schalter übernommen, Update-Einstellungen, Sprache und Fenster bleiben lokal, und die bisherige Konfiguration wird vor dem Ersetzen gesichert.
- **Fenster ausrichten** an der sichtbaren Fensterkante: oben, unten, links, rechts, waagerecht („↔ Mitte“) oder senkrecht („↕ Mitte“) mittig, oder „Automatisch“ mit allen Kanten, die je Programm angehakt sind (oben + unten = volle Höhe, links + rechts = volle Breite). Der Abstand zum Rand des Arbeitsbereichs ist einstellbar (Standard 18 px). Unsichtbare Windows-Fensterrahmen und DPI-Skalierung werden berücksichtigt. Eigene Programme haben keine Kanten-Vorgabe – die gewünschten selbst anhaken. Jede Kante kann je Programm einen eigenen Abstand bekommen (z. B. links 1200 px) oder ihn mit „Messen“ von der aktuellen Fensterposition übernehmen. Statt zum Bildschirmrand kann eine Kante auch einen Abstand zu einem Nachbarprogramm halten (z. B. 18 px rechts neben Discord). „Wiederherstellen“ richtet diese Kanten danach aus.
- **Einmalig ausrichten:** ein beliebiges offenes Fenster anklicken (oder aus der Liste der offenen Fenster wählen) und ausrichten, ohne es in die Liste aufzunehmen; nichts wird gespeichert. Die Seite zeigt, was zuletzt ausgerichtet wurde.
- **Mehrere Anordnungen**, z. B. „Arbeit“ und „Spielen“: jede mit eigenen Positionen und Kanten, umschaltbar auf der Startseite.
- **Wiederherstellen ohne Fenster:** eine Verknüpfung auf dem Desktop (aus dem Anordnungs-Menü) stellt eine Anordnung minimiert wieder her und beendet sich, wenn alles geklappt hat – z. B. für den Autostart-Ordner.
- **Nachkorrektur beim Start:** gespeicherte Ausrichtungen werden während der Ladephase eines Programms erneut angewandt.
- Beim Start ist nichts angehakt – bearbeitet wird nur, was angehakt ist.
- Neustart als Administrator per Klick (nötig für Programme, die mit Administratorrechten laufen).
- **Update-Prüfung** über die GitHub-Releases (kurz nach jedem Start oder im Info-Fenster; Schalter unter Einstellungen › Updates); eine neuere Version lässt sich per Klick installieren („Jetzt aktualisieren“) oder automatisch, sobald das Programm nichts zu tun hat („Automatisch aktualisieren“, Standard aus), Einstellungen bleiben erhalten. Installiert werden nur **signierte Updates** (signiertes Manifest mit SHA-256 des ZIP); die Dateien werden mit Journal ausgetauscht, ein abgebrochenes Update lässt sich zurücksetzen.
- **Protokoll** im Fenster und als Tagesdatei (30 Tage aufbewahrt).
- **Navigation links** wie in meinen anderen Programmen: „Programme“, „Kanten je Programm“ und „Einmalig ausrichten“ sind Seiten im Hauptfenster; unten „Einstellungen“ als eigene Seite (Allgemein, Hilfe und Protokolle, Fenster, Updates, Sichern und Wiederherstellen; mit Speichern/Abbrechen) und „Beenden“. Einklappbar und anpinnbar.
- **Fenstergröße und -position:** Das Fenster merkt sich Größe, „maximiert“ und Bildschirm und startet mittig auf dem zuletzt benutzten Bildschirm; optional „Fensterposition merken“, „Standardgröße“ setzt zurück.
- **Deutsch und Englisch:** Einstellungen › Allgemein › Sprache – Automatisch (wie Windows), Deutsch oder English; gilt nach einem Neustart. Das Protokoll im Fenster folgt der Sprache; Protokolldateien und technische Details bleiben deutsch.
- Windows-11-Design: Hell/Dunkel und Akzentfarbe folgen Windows sofort; Meldungen und Rückfragen im selben Design.

## Installation

1. Die ZIP-Datei aus den [Releases](https://github.com/WestMc002/Fensterpositionen-wiederherstellen/releases) herunterladen und in einen eigenen Ordner mit Schreibrechten entpacken (nötig für die automatische Aktualisierung), z. B. `C:\Tools\Fensterpositionen wiederherstellen`.
2. `Fensterpositionen wiederherstellen.exe` per Doppelklick starten.

Voraussetzungen: Windows 10 oder 11 mit .NET Framework 4.x (in Windows enthalten).

Datenordner: `%LOCALAPPDATA%\Fensterpositionen wiederherstellen` (gespeicherte Positionen, Sicherungen, Protokolldateien).

Beim ersten Start sind noch keine Positionen gespeichert: Fenster anordnen, Programme anhaken und zuerst „Positionen speichern“ anklicken.

Alle Programme stehen in einer Programmliste in `Positionen.json` (`_programme`); das Programm selbst enthält keine fest eingebauten Programme. Beim ersten Start ist die Liste leer: Programme über „Programm hinzufügen“ aufnehmen oder exportierte Einstellungen importieren. Pfade, Prozessnamen und Sonderfälle (z. B. Position in einer Einstellungsdatei oder der Registry, Dienst-Neustart) lassen sich in der Liste anpassen; der Aufbau steht in der [Anleitung](Anleitung.txt).

Ausführliche Anleitung: [Anleitung.txt](Anleitung.txt) (englisch: [Manual.txt](Manual.txt)).

## Selbst kompilieren

`Erstellen.bat` im Projektordner starten. Sie

- kompiliert mit dem C#-Compiler des .NET Framework 4 (keine weitere Software nötig),
- vergibt die Versionsnummer automatisch (Dateiversion Haupt.Neben.Jahr.MonatTag; angezeigt und im Release nur Haupt.Neben, z. B. 2.78),
- bietet am Ende „1 Nur Testbau“ (Standard nach 10 Sekunden) oder „2 Release“: signiertes Release-Paket in `Release` (ZIP mit EXE, Anleitung.txt und Manual.txt, dazu das Manifest; der private Schlüssel liegt außerhalb des Repositorys); die Screenshots für diese Seite (`--screenshots`, Beispieldaten) und die Prüfung entstehen danach in einer Test-VM,
- sichert das Projekt unter `Backup`.

Selbsttest: `"Fensterpositionen wiederherstellen.exe" --self-test` (arbeitet nur im Temp-Ordner, Ergebnis in `%TEMP%\Fensterpositionen wiederherstellen\Testergebnis.txt`).

## Screenshots

<table>
  <tr>
    <td><img src="Screenshots/ablauf-hell.png" alt="Fenster ausrichten, hell"></td>
    <td><img src="Screenshots/ablauf-dunkel.png" alt="Fenster ausrichten, dunkel"></td>
  </tr>
  <tr><td colspan="2" align="center">Eigenes Programm hinzugefügt, Fenster ausgerichtet</td></tr>
  <tr>
    <td><img src="Screenshots/kanten-hell.png" alt="Kanten je Programm, hell"></td>
    <td><img src="Screenshots/kanten-dunkel.png" alt="Kanten je Programm, dunkel"></td>
  </tr>
  <tr><td colspan="2" align="center">Kanten je Programm</td></tr>
  <tr>
    <td><img src="Screenshots/einmalig-hell.png" alt="Einmalig ausrichten, hell"></td>
    <td><img src="Screenshots/einmalig-dunkel.png" alt="Einmalig ausrichten, dunkel"></td>
  </tr>
  <tr><td colspan="2" align="center">Einmalig ausrichten</td></tr>
  <tr>
    <td><img src="Screenshots/hinzufuegen-hell.png" alt="Programm hinzufügen, hell"></td>
    <td><img src="Screenshots/hinzufuegen-dunkel.png" alt="Programm hinzufügen, dunkel"></td>
  </tr>
  <tr><td colspan="2" align="center">Beliebiges geöffnetes Fenster hinzufügen</td></tr>
  <tr>
    <td><img src="Screenshots/info-hell.png" alt="Info-Fenster, hell"></td>
    <td><img src="Screenshots/info-dunkel.png" alt="Info-Fenster, dunkel"></td>
  </tr>
  <tr><td colspan="2" align="center">Info-Fenster</td></tr>
</table>

Die Bilder erzeugt das Programm selbst aus Beispieldaten (`--screenshots`, ohne persönliche Daten, immer auf Deutsch).

## Projektaufbau
| Ordner / Datei | Inhalt |
|---|---|
| `Quellcode` | C#-Quellcode (Texte der Oberfläche in `Texte.cs`) |
| `Resources` | Icon und Logo |
| `Screenshots` | Bilder für diese Seite (Demo-Ansicht) |
| `Erstellen.bat` | Build-Skript |
| `Release` | signiertes Release-Paket (ZIP und Manifest) |
| `Anleitung.txt` | Anleitung (Deutsch) |
| `Manual.txt` | Anleitung (Englisch) |

## Lizenz

GNU General Public License v3.0 oder später – [LICENSE](LICENSE).

© 2026 Günther Schoder

**Ausnahme:** Das GS-Logo (`Resources/GS-Logo.png`) ist von der GPL ausgenommen. Alle Rechte vorbehalten; es darf nur zusammen mit diesem Programm in unveränderter Form weitergegeben werden.

Dieses Projekt ist nicht mit Microsoft oder den Herstellern der genannten Programme (DU Meter, TeamSpeak, Discord, GPU-Z, Steam) verbunden und wird nicht von ihnen unterstützt. Windows ist eine Marke der Microsoft Corporation; alle anderen Namen sind Marken ihrer jeweiligen Inhaber.
